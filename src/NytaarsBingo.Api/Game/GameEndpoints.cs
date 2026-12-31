using NytaarsBingo.Api.Auth;
using NytaarsBingo.Api.Storage;

namespace NytaarsBingo.Api.Game;

public record WordView(string Text, int Points, int Chance, Hit? Hit);
public record SpeechView(int Year, string? Url, DateTimeOffset At, bool Rehearsal, int Danmark);
public record StateView(int Version, DateTimeOffset StartsAt, bool Locked, List<Board> Boards, List<WordView> Words,
    List<Standing> Bingo, List<Standing> Points, SpeechView? Speech, DateTimeOffset? CheckedAt, string? CheckError, ClaudeView Claude);
/// <summary>Ready: there is a key on the server.</summary>
public record ClaudeView(bool Ready, bool Busy, string? Error);

public record NewBoards(Kind Kind, int Count, List<string>? Names);
public record BoardEdit(string? Name, string? Joker, int? Danmark);
/// <summary>Number: 1 is the likeliest. Boards: where it stands. Bingo, Bonus, ForPoints: where it can be drawn.</summary>
public record WordRow(string Text, double Odds, int Points, int Number, List<string> Boards, bool Bingo, bool Bonus, bool ForPoints);
/// <summary>Old: the word to change; null adds one.</summary>
public record WordEdit(string? Old, string? Text, double Odds);
public record CallRequest(string Word, bool Said);
public record FetchRequest(bool Rehearsal);
public record PasteRequest(string? Text);

public static class GameEndpoints
{
    const int MaxBoards = 100;

    static StateView View(GameDoc g, Sync sync, Finder finder)
    {
        var hits = Rules.Hits(g);
        var words = Rules.InPlay(g).Select(Words.Of(g).Find).OfType<Word>()
            .Select(w => new WordView(w.Text, w.Points, w.Chance, hits.GetValueOrDefault(w.Text))).ToList();
        return new(g.Version, sync.StartsAt, sync.Started, [.. g.Boards.OrderBy(b => b.Kind).ThenBy(b => b.No)], words,
            Rules.Table(g, Kind.Bingo, hits), Rules.Table(g, Kind.Points, hits),
            g.Speech is { } s ? new(s.Year, s.Url, s.At, s.Rehearsal, Rules.DanmarkCount(g)!.Value) : null, g.CheckedAt, g.CheckError,
            new(finder.Configured, finder.Busy(g), g.ClaudeError));
    }

    static IResult Bad(string text) => Results.Problem(text, statusCode: 400);

    public static void MapGameEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        var admin = app.MapGroup("/api").RequireAuthorization(AuthEndpoints.AdminPolicy);

        api.MapGet("/state", async (HttpContext http, JsonDoc<GameDoc> doc, Sync sync, Finder finder, CancellationToken ct) =>
        {
            var g = await doc.ReadAsync(ct);
            var etag = $"\"{g.Version}-{(sync.Started ? 1 : 0)}\""; // the lock alone is news
            http.Response.Headers.ETag = etag;
            http.Response.Headers.CacheControl = "no-cache";
            return http.Request.Headers.IfNoneMatch == etag ? Results.StatusCode(304) : Results.Ok(View(g, sync, finder));
        });

        // A change that answers the new state; the change returns why not, or null.
        static async Task<IResult> Change(JsonDoc<GameDoc> doc, Sync sync, Finder finder, Func<GameDoc, string?> change, CancellationToken ct)
        {
            var (error, g) = await doc.UpdateAsync(g =>
            {
                var error = change(g);
                if (error is null) g.Version++;
                return (error, g);
            }, ct);
            return error is null ? Results.Ok(View(g, sync, finder)) : Bad(error);
        }

        // Anyone may fill in a board (a paper board's owner has no phone at hand) – until he starts speaking.
        api.MapPut("/boards/{id}", (string id, BoardEdit e, JsonDoc<GameDoc> doc, Sync sync, Finder finder, HttpContext http, CancellationToken ct) => Change(doc, sync, finder, g =>
        {
            if (g.Boards.Find(b => b.Id == id) is not { } b) return "Pladen findes ikke længere.";
            var name = Rules.CleanName(e.Name);
            if (name is null && !string.IsNullOrWhiteSpace(e.Name)) return "Navnet må højst være 30 tegn.";
            var joker = string.IsNullOrEmpty(e.Joker) ? null : e.Joker;
            if (b.Kind == Kind.Bingo && (joker is not null || e.Danmark is not null)) return "Jokeren hører til pointspillet.";
            if (joker is not null && !b.Words.Contains(joker)) return "Jokeren skal være et ord på pladen.";
            if (e.Danmark is < 0 or > 99) return "Gæt et tal fra 0 til 99.";
            if (sync.Started && (joker != b.Joker || e.Danmark != b.Danmark)) return "Talen er begyndt, så joker og gæt ligger fast.";
            if (sync.Started && name != b.Name && !AuthEndpoints.IsAdmin(http.User)) return "Talen er begyndt, så kun admin kan ændre navne.";
            (b.Name, b.Joker, b.Danmark) = (name, joker, e.Danmark);
            return null;
        }, ct));

        admin.MapPost("/boards", (NewBoards n, JsonDoc<GameDoc> doc, Sync sync, Finder finder, CancellationToken ct) => Change(doc, sync, finder, g =>
        {
            var names = (n.Names ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(Rules.CleanName).ToList();
            if (names.Contains(null)) return "Hvert navn må højst være 30 tegn.";
            var count = Math.Max(n.Count, names.Count);
            if (count < 1) return "Vælg mindst én plade.";
            if (count + g.Boards.Count(b => b.Kind == n.Kind) > MaxBoards) return $"Der kan højst være {MaxBoards} plader i hvert spil.";
            var no = g.Boards.Where(b => b.Kind == n.Kind).Select(b => b.No).DefaultIfEmpty(0).Max();
            var before = g.Boards.Count;
            // All of them or none: what is changed here is kept, also when the answer is no.
            string No(string why) { g.Boards.RemoveRange(before, g.Boards.Count - before); return why; }
            for (var i = 0; i < count; i++)
            {
                no++;
                if (Rules.Draw(Words.Of(g), n.Kind, Random.Shared, g.Boards) is not { } words)
                    return No("Der er for få ord til så mange forskellige plader. Tilføj flere ord, eller lav færre plader.");
                g.Boards.Add(new Board
                {
                    Id = $"{(n.Kind == Kind.Bingo ? "B" : "P")}{no}", Kind = n.Kind, No = no,
                    Name = names.ElementAtOrDefault(i), Words = words,
                });
            }
            Rules.AddMissingBonus(g, Random.Shared);
            if (g.Boards.Any(b => b is { Kind: Kind.Bingo, Bonus: null })) return No("Der er ingen ord til bonusfeltet. Tilføj et med odds på mindst 25.");
            return null;
        }, ct));

        admin.MapDelete("/boards/{id}", (string id, JsonDoc<GameDoc> doc, Sync sync, Finder finder, CancellationToken ct) =>
            Change(doc, sync, finder, g => g.Boards.RemoveAll(b => b.Id == id) > 0 ? null : "Pladen findes ikke længere.", ct));

        admin.MapDelete("/boards", (Kind kind, JsonDoc<GameDoc> doc, Sync sync, Finder finder, CancellationToken ct) =>
            Change(doc, sync, finder, g => { g.Boards.RemoveAll(b => b.Kind == kind); return null; }, ct));

        // The word list, all of it. It is fixed once he has started: the boards on the table are what counts then.
        admin.MapGet("/words", async (JsonDoc<GameDoc> doc, CancellationToken ct) =>
        {
            var g = await doc.ReadAsync(ct);
            return Words.Of(g).All.Select(w =>
            {
                var (bingo, bonus, points) = Rules.Uses(w);
                return new WordRow(w.Text, w.Odds, w.Points, w.Chance, [.. g.Boards.Where(b => b.Words.Contains(w.Text) || b.Bonus == w.Text).Select(b => b.Id)], bingo, bonus, points);
            }).ToList();
        });
        const string Fixed = "Talen er begyndt, så ordene ligger fast.";
        admin.MapPut("/words", (WordEdit e, JsonDoc<GameDoc> doc, Sync sync, Finder finder, CancellationToken ct) =>
            Change(doc, sync, finder, g => sync.Started ? Fixed : Words.Edit(g, e.Old, new(e.Text ?? "", e.Odds)), ct));
        admin.MapDelete("/words", (string text, JsonDoc<GameDoc> doc, Sync sync, Finder finder, CancellationToken ct) =>
            Change(doc, sync, finder, g => sync.Started ? Fixed : Words.Edit(g, text, null), ct));

        admin.MapPost("/calls", (CallRequest c, JsonDoc<GameDoc> doc, Sync sync, Finder finder, TimeProvider clock, CancellationToken ct) => Change(doc, sync, finder, g =>
        {
            if (g.Speech is not null) return "Teksten er hentet, så den afgør ordene nu.";
            if (Words.Of(g).Find(c.Word) is null) return "Ordet er ikke med i spillet.";
            var had = g.Calls.Any(x => x.Word == c.Word);
            if (c.Said && !had) g.Calls.Add(new(c.Word, clock.GetUtcNow()));
            if (!c.Said) g.Calls.RemoveAll(x => x.Word == c.Word);
            return null;
        }, ct));

        admin.MapDelete("/calls", (JsonDoc<GameDoc> doc, Sync sync, Finder finder, CancellationToken ct) =>
            Change(doc, sync, finder, g => { g.Calls.Clear(); return null; }, ct));

        // Now, instead of at the next minute – or last year's speech, as a rehearsal.
        admin.MapPost("/speech/fetch", async (FetchRequest f, JsonDoc<GameDoc> doc, Sync sync, Finder finder, CancellationToken ct) =>
        {
            if (f.Rehearsal && (await doc.ReadAsync(ct)).Speech is { Rehearsal: false }) return Bad("Årets tale er allerede hentet.");
            var error = await sync.FetchAsync(f.Rehearsal ? sync.Year - 1 : sync.Year, ct);
            return error is null ? Results.Ok(View(await doc.ReadAsync(ct), sync, finder)) : Bad(error);
        });

        // For when kongehuset.dk is slow: Claude searches in the background, and the page polls. Before he starts it looks for last year's.
        admin.MapPost("/speech/claude", async (JsonDoc<GameDoc> doc, Sync sync, Finder finder, TimeProvider clock, CancellationToken ct) =>
        {
            if (!finder.Configured) return Bad("Det kræver CLAUDE_API_KEY på serveren.");
            var (year, since) = (sync.Started ? sync.Year : sync.Year - 1, clock.GetUtcNow());
            var started = false;
            var res = await Change(doc, sync, finder, g =>
            {
                if (finder.Busy(g)) return "Claude leder allerede.";
                if (!sync.Started && g.Speech is { Rehearsal: false }) return "Årets tale er allerede hentet.";
                (g.ClaudeSince, g.ClaudeError) = (since, null);
                started = true;
                return null;
            }, ct);
            if (started) finder.Start(year, since);
            return res;
        });

        admin.MapPost("/speech", async (PasteRequest p, JsonDoc<GameDoc> doc, Sync sync, Finder finder, CancellationToken ct) =>
        {
            var text = p.Text?.Trim() ?? "";
            if (text.Length > 100_000 || !SpeechPage.LooksWhole(text)) return Bad("Det ligner ikke hele talen. Kopiér det hele, til og med “Gud bevare Danmark”.");
            await sync.SetAsync(text, sync.Year, null, ct);
            return Results.Ok(View(await doc.ReadAsync(ct), sync, finder));
        });

        admin.MapDelete("/speech", (JsonDoc<GameDoc> doc, Sync sync, Finder finder, CancellationToken ct) =>
            Change(doc, sync, finder, g => { g.Speech = null; return null; }, ct));
    }
}
