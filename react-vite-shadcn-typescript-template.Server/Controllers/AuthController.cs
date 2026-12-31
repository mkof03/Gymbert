using System.Security.Claims;
using System.Security.Cryptography;
using Gymbert;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Gymbert.Controllers;

[ApiController, Route("api/auth")]
public sealed class AuthController(Providers config, IStore store, HevyApi hevy, IAntiforgery csrf,
    IDataProtectionProvider keys, Conversation chat) : ControllerBase
{
    const string StateCookie = "__Host-gymbert.state";
    const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;
    ITimeLimitedDataProtector State => keys.CreateProtector("Hevy.state").ToTimeLimitedDataProtector();

    [AllowAnonymous, HttpGet("session")]
    public async Task<IActionResult> Session()
    {
        var ticket = await HttpContext.AuthenticateAsync();
        var account = ticket.Succeeded ? store.Get(User.Identity!.Name!) : null;
        return Ok(new {
            configured = config.Hevy, demoAvailable = config.Local(HttpContext),
            csrfToken = csrf.GetAndStoreTokens(HttpContext).RequestToken,
            user = account == null ? null : new { name = account.Demo ? "Local demo" : "Hevy", account.Demo },
            expiresInSeconds = (ticket.Properties?.ExpiresUtc - DateTimeOffset.UtcNow)?.TotalSeconds
        });
    }

    [AllowAnonymous, HttpPost("login")]
    public IActionResult Login()
    {
        if (!config.Hevy) return StatusCode(503);
        var state = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var lifetime = TimeSpan.FromMinutes(10);
        Response.Cookies.Append(StateCookie, State.Protect(state, lifetime), new()
            { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, Path = "/", MaxAge = lifetime });
        return Ok(new { url = QueryHelpers.AddQueryString("https://hevy.com/oauth/authorize",
            new Dictionary<string,string?> { ["client_id"] = config.ClientId, ["redirect_uri"] = config.Callback, ["state"] = state }) });
    }

    [AllowAnonymous, HttpGet("callback")]
    public async Task<IActionResult> Callback(string? code, string? state)
    {
        var cookie = Request.Cookies[StateCookie];
        Response.Cookies.Delete(StateCookie, new() { Secure = true, Path = "/" });
        if (!config.Hevy || cookie == null || string.IsNullOrWhiteSpace(code)) return Redirect("/?authError=1");
        try
        {
            if (!Providers.Matches(state, State.Unprotect(cookie))) return Redirect("/?authError=1");
            var result = await hevy.Exchange(code);
            var id = config.Owner(result.UserId!);
            await store.Locked(id, async () =>
            {
                var existing = store.Get(id);
                var account = existing ?? new Account { Id = id };
                account.Tokens = result.Tokens;
                account.Warning = null;
                await SignIn(account, existing == null);
            });
            return Redirect("/");
        }
        catch (Exception e) when (e is CryptographicException or InvalidDataException or HttpRequestException
            or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            return Redirect("/?authError=1");
        }
    }

    [AllowAnonymous, HttpPost("demo")]
    public async Task<IActionResult> Demo()
    {
        if (!config.Local(HttpContext) || User.Identity!.IsAuthenticated) return NotFound();
        var user = new Account { Id = "demo:" + Guid.NewGuid(), Ready = true };
        await chat.Workout(user, Fixtures.Run(0));
        await SignIn(user, true);
        return Ok();
    }
    async Task SignIn(Account account, bool create)
    {
        if (create) store.Create(account);
        else store.Save(account);
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, account.Id),
            new Claim(ClaimTypes.NameIdentifier, account.Generation)], Scheme);
        await HttpContext.SignInAsync(Scheme, new ClaimsPrincipal(identity));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var id = User.Identity!.Name!;
        if (id.StartsWith("demo:")) await store.Locked(id, () => { store.Delete(id); return Task.CompletedTask; });
        await HttpContext.SignOutAsync();
        return Ok();
    }
}

