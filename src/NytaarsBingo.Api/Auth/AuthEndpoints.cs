using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using NytaarsBingo.Api.Storage;
using NytaarsBingo.Api.Game;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace NytaarsBingo.Api.Auth;

// No passwords: you say your name, and boards with that name are shown as yours. Making boards, calling words
// and fetching the speech need the admin code (Admin:Code), which adds "admin" to the same cookie.
public static class AuthEndpoints
{
    public const string JoinRateLimit = "join";
    public const string AdminPolicy = "admin";
    const string AdminClaim = "admin";

    public static bool IsAdmin(ClaimsPrincipal user) => user.HasClaim(AdminClaim, "true");

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");

        auth.MapPost("/join", async (JoinRequest body, HttpContext http, JsonDoc<GameDoc> doc, CancellationToken ct) =>
        {
            if (Rules.CleanName(body.Name) is not { } typed)
                return Results.Problem("Skriv dit navn eller dine initialer (højst 30 tegn).", statusCode: 400);
            // "kasper" is the Kasper who is already playing.
            var name = await doc.UpdateAsync(g =>
            {
                if (g.People.Find(p => p.Equals(typed, StringComparison.CurrentCultureIgnoreCase)) is { } known) return known;
                if (g.People.Count >= 200) return null;
                g.People.Add(typed);
                g.Version++;
                return typed;
            }, ct);
            if (name is null) return Results.Problem("Der er ikke plads til flere spillere.", statusCode: 400);
            await SignInAsync(http, name, admin: false);
            return Results.Ok(new MeResponse(name, false));
        }).RequireRateLimiting(JoinRateLimit);

        // The admin code on top of your name. Wrong codes lock like a password (LoginGuard).
        auth.MapPost("/admin", async (AdminRequest body, HttpContext http, ClaimsPrincipal user, IConfiguration config, LoginGuard guard) =>
        {
            if (config["Admin:Code"] is not { Length: > 0 } code)
                return Results.Problem("Admin-koden er ikke sat op på serveren.", statusCode: 503);

            var ip = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            if (guard.LockedFor(ip) is { } wait)
            {
                var minutes = (int)Math.Ceiling(wait.TotalMinutes);
                http.Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString();
                return Results.Problem($"For mange forkerte koder. Prøv igen om {minutes} {(minutes == 1 ? "minut" : "minutter")}.",
                    statusCode: StatusCodes.Status429TooManyRequests);
            }
            if (!Same(body.Code ?? "", code))
            {
                guard.Failed(ip);
                return Results.Problem("Forkert admin-kode.", statusCode: 401);
            }
            guard.Succeeded(ip);
            var name = user.Identity!.Name!;
            await SignInAsync(http, name, admin: true);
            return Results.Ok(new MeResponse(name, true));
        }).RequireAuthorization().RequireRateLimiting(JoinRateLimit);

        // Back to an ordinary viewer (a borrowed phone), keeping the name.
        auth.MapPost("/admin/leave", async (HttpContext http, ClaimsPrincipal user) =>
        {
            var name = user.Identity!.Name!;
            await SignInAsync(http, name, admin: false);
            return Results.Ok(new MeResponse(name, false));
        }).RequireAuthorization();

        auth.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync();
            return Results.NoContent();
        });

        auth.MapGet("/me", (ClaimsPrincipal user) => Results.Ok(new MeResponse(user.Identity!.Name!, IsAdmin(user))))
            .RequireAuthorization();
    }

    static Task SignInAsync(HttpContext http, string name, bool admin)
    {
        var claims = new List<Claim> { new(ClaimTypes.Name, name) };
        if (admin) claims.Add(new Claim(AdminClaim, "true"));
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return http.SignInAsync(new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = true });
    }

    // Constant time, so the time an answer takes says nothing about the code.
    static bool Same(string given, string code) =>
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(given)), SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}

public record JoinRequest(string? Name);
public record AdminRequest(string? Code);
public record MeResponse(string Name, bool Admin);
