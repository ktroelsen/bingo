using NytaarsBingo.Api.Storage;

namespace NytaarsBingo.Api.Game;

// Looks for the published speech at kongehuset.dk once a minute from the moment he starts until it is there.
public class Sync(IHttpClientFactory http, JsonDoc<GameDoc> doc, IConfiguration config, TimeProvider clock, ILogger<Sync> log) : BackgroundService
{
    static readonly TimeSpan Every = TimeSpan.FromMinutes(1), GiveUpAfter = TimeSpan.FromDays(2);

    public int Year => config.GetValue<int>("Speech:Year");
    public DateTimeOffset StartsAt => config.GetValue<DateTimeOffset>("Speech:StartsAt");
    public bool Started => clock.GetUtcNow() >= StartsAt;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        // Never once he has started: the boards on the table are what counts then.
        if (!Started) await doc.UpdateAsync(g => { if (Rules.AddMissingBonus(g, Random.Shared)) g.Version++; return 0; }, ct);
        if (!config.GetValue("Sync:Background", true)) return;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (Started && clock.GetUtcNow() < StartsAt + GiveUpAfter)
                {
                    await EndRehearsalAsync(ct);
                    if ((await doc.ReadAsync(ct)).Speech is null) await FetchAsync(Year, ct);
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { log.LogError(ex, "Sync failed"); } // never stop looking
            await Task.Delay(Every, clock, ct);
        }
    }

    /// <summary>A rehearsal somebody forgot to clear must not be in the way when he starts.</summary>
    public async Task EndRehearsalAsync(CancellationToken ct)
    {
        var early = StartsAt - TimeSpan.FromMinutes(5);
        static bool Leftover(GameDoc g, DateTimeOffset early) => g.Speech is { Rehearsal: true } || g.Calls.Any(c => c.At < early);
        if (!Leftover(await doc.ReadAsync(ct), early)) return;
        await doc.UpdateAsync(g =>
        {
            if (g.Speech is { Rehearsal: true }) g.Speech = null;
            g.Calls.RemoveAll(c => c.At < early);
            g.Version++;
            return 0;
        }, ct);
    }

    /// <summary>Null when it is in place, otherwise why not.</summary>
    public async Task<string?> FetchAsync(int year, CancellationToken ct)
    {
        string? error;
        try
        {
            var url = string.Format(config["Speech:Page"]!, year);
            var html = await GetAsync(url, ct);
            if (html is null && SpeechPage.LinkIn(await GetAsync(config["Speech:Index"]!, ct) ?? "", year) is { } link)
                html = await GetAsync(url = new Uri(new Uri(url), link).ToString(), ct);
            if (html is not null && SpeechPage.Parse(html) is { } text)
            {
                await SetAsync(text, year, url, ct);
                return null;
            }
            error = html is null ? $"Talen fra {year} er ikke på kongehuset.dk endnu." : "Siden er der, men talen ser ikke hel ud endnu.";
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            log.LogWarning(ex, "kongehuset.dk did not answer");
            error = "Kongehuset.dk svarede ikke. Prøv igen, eller sæt teksten ind selv.";
        }
        await doc.UpdateAsync(g => { g.CheckedAt = clock.GetUtcNow(); g.CheckError = error; g.Version++; return 0; }, ct);
        return error;
    }

    public Task SetAsync(string text, int year, string? url, CancellationToken ct) => doc.UpdateAsync(g =>
    {
        Put(g, text, year, url);
        g.Version++;
        return 0;
    }, ct);

    /// <summary>Everything is worked out from the text whenever it is shown, so a new one settles the game afresh.</summary>
    public void Put(GameDoc g, string text, int year, string? url)
    {
        var now = clock.GetUtcNow();
        g.Speech = new() { Text = text, Year = year, Url = url, At = now, Rehearsal = year != Year };
        g.CheckedAt = now;
        g.CheckError = null;
        g.ClaudeError = null;
    }

    /// <summary>An earlier year's speech, to compare with; null if it cannot be had just now.</summary>
    public async Task<string?> TextOfAsync(int year, CancellationToken ct)
    {
        try { return await GetAsync(string.Format(config["Speech:Page"]!, year), ct) is { } html ? SpeechPage.Parse(html) : null; }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested)) { return null; }
    }

    async Task<string?> GetAsync(string url, CancellationToken ct)
    {
        using var res = await http.CreateClient("sources").GetAsync(url, ct);
        if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadAsStringAsync(ct);
    }
}
