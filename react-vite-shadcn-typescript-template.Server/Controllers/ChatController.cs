using System.Security.Claims;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Gymbert.Controllers;

public record ActionRequest(string? Text = null, bool Enabled = false, int Index = 0, string? Channel = null);

[ApiController, Route("api/chat")]
public sealed class ChatController(IStore store, Providers config, Conversation chat) : ControllerBase
{
    IActionResult ViewOf(Account a) => Ok(StateOf(a));

    object StateOf(Account a) => new
    {
        a.Ready, a.Paused, a.Entries, a.Warning, a.Demo,
        linked = a.Telegram != null, telegramAvailable = a.Demo || config.Telegram,
        aiAvailable = config.CanGenerate(a.Demo), ai = a.AiConversationConsent,
        fixtures = a.Demo ? Fixtures.Scenarios : []
    };

    [HttpGet]
    public IActionResult Read() => store.Get(User.Identity!.Name!) is { } user ? ViewOf(user) : Unauthorized();

    [HttpPost("reply-stream")]
    public async Task<IActionResult> ReplyStream(ActionRequest request)
    {
        if (request.Text?.Trim() is not { Length: > 0 and <= 400 } text) return BadRequest();
        var id = User.Identity!.Name!;
        IActionResult result = BadRequest();
        await store.Locked(id, async () =>
        {
            var a = store.Get(id);
            if (a == null || a.Generation != User.FindFirstValue(ClaimTypes.NameIdentifier)) { result = Unauthorized(); return; }
            var simulated = request.Channel == "telegram";
            if (!a.Ready || (simulated && (!a.Demo || a.Telegram == null))) return;
            Response.ContentType = "application/x-ndjson";
            Response.Headers.CacheControl = "no-store";
            async Task Write(object value)
            {
                if (HttpContext.RequestAborted.IsCancellationRequested) return;
                try
                {
                    await Response.WriteAsync(JsonSerializer.Serialize(value, new JsonSerializerOptions(JsonSerializerDefaults.Web)) + "\n", HttpContext.RequestAborted);
                    await Response.Body.FlushAsync(HttpContext.RequestAborted);
                }
                catch (Exception exception) when (exception is IOException or OperationCanceledException) { }
            }
            await chat.ReplyStream(a, text, simulated ? "telegram" : "web",
                account => Write(new { type = "accepted", state = StateOf(account) }),
                chunk => Write(new { type = "delta", text = chunk }));
            await Write(new { type = "done", state = StateOf(a) });
            result = new EmptyResult();
        });
        return result;
    }

    [HttpPost("{actionName}")]
    public async Task<IActionResult> Change(string actionName, ActionRequest request)
    {
        var id = User.Identity!.Name!;
        IActionResult result = BadRequest();
        await store.Locked(id, async () =>
        {
            var a = store.Get(id);
            if (a == null || a.Generation != User.FindFirstValue(ClaimTypes.NameIdentifier)) { result = Unauthorized(); return; }
            switch (actionName)
            {
                case "finish":
                    a.Ready = true;
                    break;
                case "reply" when a.Ready && request.Text?.Trim() is { Length: > 0 and <= 400 } text:
                    var simulated = request.Channel == "telegram";
                    if (simulated && (!a.Demo || a.Telegram == null)) return;
                    await chat.Reply(a, text, simulated ? "telegram" : "web");
                    break;
                case "fixture" when a.Demo && !a.Paused && request.Index >= 0 && request.Index < Fixtures.Scenarios.Length:
                    await chat.Workout(a, Fixtures.Run(request.Index));
                    break;
                case "pause":
                    a.Paused = request.Enabled;
                    break;
                case "ai" when config.CanGenerate(a.Demo) || !request.Enabled:
                    a.AiConversationConsent = request.Enabled;
                    break;
                case "link" when a.Demo:
                    a.Telegram = -1;
                    break;
                case "link" when config.Telegram && a.Telegram == null:
                    var key = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
                    a.Link = Identifiers.Hash(key);
                    a.LinkUntil = DateTimeOffset.UtcNow.AddMinutes(10);
                    store.Save(a);
                    result = Ok(new { url = $"https://t.me/{config.Bot}?start={key}" });
                    return;
                case "unlink":
                    a.Telegram = null;
                    a.Link = null;
                    a.Updates.Clear();
                    a.Warning = null;
                    break;
                case "clear":
                    a.Entries.Clear();
                    break;
                case "delete":
                    store.Delete(id);
                    await HttpContext.SignOutAsync();
                    result = Ok();
                    return;
                default: return;
            }
            store.Save(a);
            result = ViewOf(a);
        });
        return result;
    }
}


