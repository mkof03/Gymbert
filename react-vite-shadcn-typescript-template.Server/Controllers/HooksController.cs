using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gymbert.Controllers;

[ApiController, AllowAnonymous, IgnoreAntiforgeryToken, Route("api/hooks")]
public sealed class HooksController(Providers config, IStore store, Conversation conversation, Telegram telegram) : ControllerBase
{
    record Completion(string? Type, Guid UserId, Guid WorkoutId);

    [HttpPost("hevy"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Hevy()
    {
        if (!config.Hevy) return NotFound();
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer);
        var raw = buffer.ToArray();
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(config.Secret!), raw);
        if (!Providers.Matches(Request.Headers["Hevy-Signature"], "sha256=" + Convert.ToHexStringLower(mac))) return Unauthorized();
        Completion? item;
        try { item = JsonSerializer.Deserialize<Completion>(raw, JsonSerializerOptions.Web); }
        catch (JsonException) { return BadRequest(); }
        if (item == null || item.UserId == Guid.Empty || item.WorkoutId == Guid.Empty) return BadRequest();
        if (item.Type != "workout.created") return Ok();
        store.Schedule(config.Owner(item.UserId.ToString()), item.WorkoutId.ToString());
        return Ok();
    }

    public record Peer(long Id, string? Type);
    public record Message(Peer? Chat, Peer? From, string? Text);
    public record Update([property: JsonPropertyName("update_id")] long UpdateId, Message? Message);

    [HttpPost("telegram"), RequestSizeLimit(65536)]
    public async Task<IActionResult> Receive(Update update)
    {
        if (!config.Telegram) return NotFound();
        if (!Providers.Matches(Request.Headers["X-Telegram-Bot-Api-Secret-Token"], config.Hook!)) return Unauthorized();
        if (update.Message is not { Chat: { Type: "private", Id: > 0 } chat, From: { } from, Text: { } input }
            || chat.Id != from.Id || input.Trim().Length is 0 or > 400) return Ok();
        var link = input.StartsWith("/start ", StringComparison.Ordinal) ? input[7..].Trim() : null;
        var owner = store.FindTelegram(chat.Id, link);
        if (owner == null) return Ok();
        await store.Locked(owner, async () =>
        {
            var a = store.Get(owner);
            if (a == null || a.Demo || a.Updates.Contains(update.UpdateId)) return;
            string reply;
            if (link != null)
            {
                if (a.Link != Identifiers.Hash(link) || a.LinkUntil <= DateTimeOffset.UtcNow || a.Telegram != null ||
                    store.FindTelegram(chat.Id) != null) return;
                a.Telegram = chat.Id;
                a.Link = null;
                reply = "Linked. Finish setup on the web to start chatting.";
            }
            else
            {
                if (a.Telegram != chat.Id || !a.Ready) return;
                reply = await conversation.Reply(a, input.Trim(), "telegram");
            }
            a.Updates.Add(update.UpdateId);
            if (a.Updates.Count > 128) a.Updates.RemoveAt(0);
            store.Save(a);
            await telegram.Send(a, reply);
        });
        return Ok();
    }
}

