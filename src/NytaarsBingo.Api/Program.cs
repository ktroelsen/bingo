using System.Reflection;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using NytaarsBingo.Api.Auth;
using NytaarsBingo.Api.Game;
using NytaarsBingo.Api.Storage;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

// Everything the app writes (the game, data-protection keys) lives under App_Data.
// The deploy skips App_Data (msdeploy skip rule), so it survives redeploys on Simply.
// Override with Storage__DataDir to point somewhere else (tests use a temp dir).
var dataDir = builder.Configuration["Storage:DataDir"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(dataDir);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new JsonDoc<GameDoc>(Path.Combine(dataDir, "game.json")));
builder.Services.AddSingleton<Sync>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<Sync>());
builder.Services.AddSingleton<IClaude, ClaudeApi>();
builder.Services.AddSingleton<Finder>();
builder.Services.AddHttpClient("sources", c =>
{
    c.Timeout = TimeSpan.FromSeconds(20);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("NytaarsBingo/1.0");
});

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Persist cookie-encryption keys, otherwise every IIS app-pool recycle forgets who you are.
builder.Services.AddDataProtection()
    .SetApplicationName("nytaarsbingo")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDir, "keys")));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "nytaarsbingo_auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromDays(30);
        o.SlidingExpiration = true;
        // This is an API for a SPA: answer 401/403 instead of redirecting to a login page.
        o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthEndpoints.AdminPolicy, p => p.RequireAuthenticatedUser().RequireClaim("admin", "true"));

// Guessing the admin code: a cap on attempts per minute here, and a lockout after wrong codes (LoginGuard).
builder.Services.AddSingleton<LoginGuard>();
var attemptsPerMinute = builder.Configuration.GetValue("Auth:LoginAttemptsPerMinute", 10);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(AuthEndpoints.JoinRateLimit, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = attemptsPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// Serve the built React frontend from wwwroot (the deploy copies web/dist → wwwroot), so frontend and
// API share one origin. sw.js/index.html/manifest revalidate; hashed /assets are cached forever.
var staticFiles = new StaticFileOptions
{
    ContentTypeProvider = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider
    {
        Mappings = { [".webmanifest"] = "application/manifest+json" },
    },
    OnPrepareResponse = ctx =>
    {
        if (ctx.File.Name is "sw.js" or "index.html" or "manifest.webmanifest")
            ctx.Context.Response.Headers.CacheControl = "no-cache";
        else if (ctx.Context.Request.Path.StartsWithSegments("/assets"))
            ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    },
};
// Let's Encrypt (HTTPS at Simply): Simply puts its challenge files in the site's .well-known folder, but the
// app answers every request on the site, so it hands them out itself – extensionless, as plain text. The deploy
// never touches .well-known. Storage:WellKnownDir overrides the folder (tests).
// (An endpoint, not static-file middleware: the SPA fallback route would claim the request first.)
var wellKnown = builder.Configuration["Storage:WellKnownDir"] ?? Path.Combine(app.Environment.ContentRootPath, ".well-known");
Directory.CreateDirectory(wellKnown);
var wellKnownFiles = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(wellKnown,
    Microsoft.Extensions.FileProviders.Physical.ExclusionFilters.None);
app.MapGet("/.well-known/{**path}", (string? path) =>
    // The file provider refuses paths that leave the folder.
    wellKnownFiles.GetFileInfo(path ?? "") is { Exists: true, IsDirectory: false, PhysicalPath: { } file }
        ? Results.File(file, "text/plain")
        : Results.NotFound());

app.UseDefaultFiles();
app.UseStaticFiles(staticFiles);

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "dev",
}));

app.MapAuthEndpoints();
app.MapGameEndpoints();

// Unknown /api routes are real 404s; everything else is a client-side route → index.html.
app.MapFallback("/api/{**rest}", () => Results.NotFound());
app.MapFallbackToFile("index.html", staticFiles);

app.Run();

public partial class Program;
