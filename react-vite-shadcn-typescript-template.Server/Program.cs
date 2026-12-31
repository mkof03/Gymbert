using Gymbert;
using Gymbert.Data;
using Gymbert.Data.DatabaseContext;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
var protection = services.AddDataProtection().SetApplicationName("Gymbert.v1");
var keyPath = builder.Configuration["DataProtection:KeyDirectory"];
var thumbprint = builder.Configuration["DataProtection:CertificateThumbprint"];
if (!string.IsNullOrWhiteSpace(keyPath) || !string.IsNullOrWhiteSpace(thumbprint))
{
    if (string.IsNullOrWhiteSpace(keyPath) || !Path.IsPathFullyQualified(keyPath) || string.IsNullOrWhiteSpace(thumbprint))
        throw new InvalidOperationException("Set both an absolute DataProtection key directory and a certificate thumbprint.");
    protection.PersistKeysToFileSystem(new DirectoryInfo(keyPath)).ProtectKeysWithCertificate(thumbprint);
}
var connection = builder.Configuration.GetConnectionString("Gymbert");
if (string.IsNullOrWhiteSpace(connection))
    throw new InvalidOperationException("Configure ConnectionStrings:Gymbert for SQL Server.");
services.AddDbContextFactory<GymbertContext>(options => options.UseSqlServer(connection));
services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
services.AddEndpointsApiExplorer();
services.AddSwaggerGen();
services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
services.AddAntiforgery(o =>
{
    o.HeaderName = "X-CSRF-TOKEN";
    o.Cookie.Name = "__Host-gymbert.csrf";
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Strict;
});
services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "__Host-gymbert";
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.ExpireTimeSpan = TimeSpan.FromDays(7);
    o.SlidingExpiration = false;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnValidatePrincipal = c =>
    {
        var sp = c.HttpContext.RequestServices;
        var id = c.Principal!.Identity!.Name!;
        var config = sp.GetRequiredService<Providers>();
        if (!sp.GetRequiredService<IStore>().Valid(id, c.Principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value)
            || !(id.StartsWith("demo:") ? config.Local(c.HttpContext) : config.Hevy))
            c.RejectPrincipal();
        return Task.CompletedTask;
    };
});
services.AddHttpClient("providers", c => c.Timeout = TimeSpan.FromSeconds(8))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    .RemoveAllLoggers();
services.AddSingleton<Providers>();
services.AddSingleton<IStore, EfStore>();
services.AddSingleton<HevyApi>();
services.AddSingleton<Telegram>();
services.AddSingleton<Conversation>();
services.AddHostedService<WorkoutWorker>();

var app = builder.Build();
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseHttpsRedirection();
app.Use(async (ctx, next) =>
{
    if (!(app.Environment.IsDevelopment() && ctx.Request.Path.StartsWithSegments("/swagger")))
        ctx.Response.Headers.ContentSecurityPolicy = "default-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; style-src 'self' 'unsafe-inline'; img-src 'self' data:";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    ctx.Response.Headers.XFrameOptions = "DENY";
    if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.Headers.CacheControl = "no-cache, no-store";
    await next();
});
app.UseDefaultFiles();
app.UseStaticFiles();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapFallbackToFile("/index.html").AllowAnonymous();
app.Run();

public partial class Program;

