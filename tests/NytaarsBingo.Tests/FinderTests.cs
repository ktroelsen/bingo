using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NytaarsBingo.Api.Game;

namespace NytaarsBingo.Tests;

public class FakeClaude : IClaude
{
    public bool Configured { get; set; } = true;
    public TaskCompletionSource<(Found, List<WebPage>)> Answer { get; set; } = new();
    public Task<(Found Answer, List<WebPage> Pages)> FindAsync(string prompt, CancellationToken ct) => Answer.Task.WaitAsync(ct);
}

public class FinderTests
{
    const string News = "https://nyheder.dk/talen";
    static string Speech(string word) => $"I aften vil jeg tale om {word}.\n\n" + string.Concat(Enumerable.Range(1, 60).Select(i => $"Det her er en lang sætning om {word} med nummer {i}. ")) + "\n\nGud bevare Danmark";
    static List<WebPage> Site(string word) => [new("https://andet.dk", "Intet her"), new(News,
        $"Menu Isabella\n**I aften vil jeg tale om {word}** ...\n![Politi](x.jpg)\n# Læs talen\n{Speech($"[{word}](https://x.dk/Ukraine)")}\n\nLæs også: Australien")];
    static Found Yes(string word) => new(true, News, $"i aften, vil jeg tale om {word}");

    static async Task<JsonElement> Settled(HttpClient c)
    {
        for (var i = 0; i < 200; i++)
        {
            var s = await BingoFactory.State(c);
            if (!s.GetProperty("claude").GetProperty("busy").GetBoolean()) return s;
            await Task.Delay(20);
        }
        throw new TimeoutException();
    }
    static string? Url(JsonElement s) => s.GetProperty("speech") is { ValueKind: JsonValueKind.Object } x ? x.GetProperty("url").GetString() : null;

    [Fact]
    public void The_speech_is_cut_out_of_the_page_word_for_word()
    {
        var (text, url) = Finder.Cut(Yes("Grønland"), Site("Grønland"))!.Value;
        Assert.Equal(News, url);
        Assert.StartsWith("I aften vil jeg tale om Grønland.", text);
        Assert.EndsWith("Gud bevare Danmark", text);
        foreach (var w in new[] { "Isabella", "Politi", "Ukraine", "Australien", "https", "Læs" }) Assert.DoesNotContain(w, text);
        Assert.Null(Finder.Cut(Yes("Grønland") with { Whole = false }, Site("Grønland")));
        Assert.Null(Finder.Cut(Yes("Norge"), Site("Grønland")));                                       // an opening that is not there
        Assert.Null(Finder.Cut(Yes("Grønland"), [new(News, "I aften vil jeg tale om Grønland. Gud bevare Danmark")])); // an excerpt
        Assert.Null(Finder.Cut(Yes("Grønland"), []));                                                  // never opened
    }

    [Fact]
    public void Only_a_fetched_page_of_text_counts()
    {
        static WebPage? Read(string json) => ClaudeApi.PageIn(JsonDocument.Parse(json).RootElement);
        Assert.Equal(new WebPage("https://a.dk", "Hej"), Read("""{"type":"web_fetch_tool_result","content":{"type":"web_fetch_result","url":"https://a.dk","content":{"type":"document","source":{"type":"text","media_type":"text/plain","data":"Hej"}}}}"""));
        Assert.Null(Read("""{"type":"web_fetch_tool_result","content":{"type":"web_fetch_result","url":"https://a.dk","content":{"type":"document","source":{"type":"base64","data":"aGVq"}}}}"""));
        Assert.Null(Read("""{"type":"web_fetch_tool_result","content":{"type":"web_fetch_tool_result_error","error_code":"url_not_accessible"}}"""));
        Assert.Null(Read("""{"type":"web_search_tool_result","content":[]}"""));
    }

    [Fact]
    public async Task Claude_settles_the_game_and_a_new_fetch_settles_it_again()
    {
        var claude = new FakeClaude();
        using var f0 = new BingoFactory();
        using var f = f0.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IClaude>(claude)));
        var c = f.CreateClient();
        await c.PostAsJsonAsync("/api/auth/join", new { name = "Dommer" });
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsync("/api/speech/claude", null)).StatusCode);
        await c.PostAsJsonAsync("/api/auth/admin", new { code = BingoFactory.AdminCode });
        f0.Clock.Now = new(2026, 12, 31, 17, 20, 0, TimeSpan.Zero);
        async Task<JsonElement> Ask(Found found, List<WebPage> pages, Func<Task>? meanwhile = null)
        {
            claude.Answer = new();
            (await c.PostAsync("/api/speech/claude", null)).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsync("/api/speech/claude", null)).StatusCode); // one at a time
            f0.Clock.Now += TimeSpan.FromSeconds(30);
            if (meanwhile is not null) await meanwhile();
            claude.Answer.SetResult((found, pages));
            return await Settled(c);
        }

        var s = await Ask(new(false, null, null), []);
        Assert.Null(Url(s));
        Assert.Contains("fandt ikke", s.GetProperty("claude").GetProperty("error").GetString());

        // Last year's speech in this year's article.
        f0.Site["https://www.kongehuset.dk/nyheder/laes-h-m-kongens-nytaarstale-2025"] = $"<article class=\"article-page__main__article\"><p>{Speech("Norge")}</p></article>";
        s = await Ask(Yes("Norge"), Site("Norge"));
        Assert.Null(Url(s));
        Assert.Contains("2025", s.GetProperty("claude").GetProperty("error").GetString());

        s = await Ask(Yes("Grønland"), Site("Grønland"));
        Assert.Equal(News, Url(s));
        Assert.Equal(JsonValueKind.Null, s.GetProperty("claude").GetProperty("error").ValueKind);
        Assert.False(s.GetProperty("speech").GetProperty("rehearsal").GetBoolean());

        // A failed fetch leaves the result alone; kongehuset.dk's own text replaces it, also when it comes while Claude is looking.
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/speech/fetch", new { rehearsal = false })).StatusCode);
        Assert.Equal(News, Url(await BingoFactory.State(c)));
        s = await Ask(Yes("Grønland"), Site("Grønland"), async () =>
        {
            f0.Site["https://www.kongehuset.dk/nyheder/laes-h-m-kongens-nytaarstale-2026"] = $"<article class=\"article-page__main__article\"><p>{Speech("Færøerne")}</p></article>";
            (await c.PostAsJsonAsync("/api/speech/fetch", new { rehearsal = false })).EnsureSuccessStatusCode();
        });
        Assert.Contains("kongehuset.dk", Url(s));
    }
}
