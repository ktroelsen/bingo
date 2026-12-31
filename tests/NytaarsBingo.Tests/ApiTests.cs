using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NytaarsBingo.Api.Game;

namespace NytaarsBingo.Tests;

public class ApiTests
{
    const string Url = "https://www.kongehuset.dk/nyheder/laes-h-m-kongens-nytaarstale-";

    // Built like kongehuset.dk's page, with words around the speech that he never says.
    static string Page(string speech) => $"""
        <main><p>Isabella</p><article class="article-page__main__article"><header><h1>Læs nytårstalen 2026</h1></header>
        <p class="share-buttons__container__title">Del Ukraine</p><figure><figcaption><p>Foto: Politi</p></figcaption></figure>
        <p>{speech}&nbsp;</p><p>{string.Concat(Enumerable.Repeat("Og s&#xE5; videre. ", 200))}</p>
        <p style="text-align: center;"><br>GUD BEVARE DANMARK</p></article></main><p>Se også: Australien</p>
        """;

    static async Task<JsonElement> Ok(Task<HttpResponseMessage> call)
    {
        var res = await call;
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.IsSuccessStatusCode, text);
        return JsonDocument.Parse(text).RootElement;
    }
    static JsonElement? Hit(JsonElement s, string word) => s.GetProperty("words").EnumerateArray()
        .Where(w => w.GetProperty("text").GetString() == word).Select(w => (JsonElement?)w.GetProperty("hit")).SingleOrDefault();

    [Fact]
    public async Task Boards_are_the_admins_to_make_and_everyones_to_fill_in_until_the_speech()
    {
        using var f = new BingoFactory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient().GetAsync("/api/state")).StatusCode);
        var guest = await f.JoinedAsync("Anna");
        var make = new { kind = "Points", count = 14, names = new[] { "Anna", " Bo ", "" } };
        Assert.Equal(HttpStatusCode.Forbidden, (await guest.PostAsJsonAsync("/api/boards", make)).StatusCode);
        var admin = await f.AdminAsync();
        var s = await Ok(admin.PostAsJsonAsync("/api/boards", make));
        Assert.Equal(14, s.GetProperty("boards").GetArrayLength());
        Assert.Equal("Bo", s.GetProperty("boards")[1].GetProperty("name").GetString());

        var word = s.GetProperty("boards")[0].GetProperty("words")[0].GetString();
        await Ok(guest.PutAsJsonAsync("/api/boards/P1", new { name = "Anna", joker = word, danmark = 6 }));
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PutAsJsonAsync("/api/boards/P1", new { joker = "Findes ikke" })).StatusCode);

        var etag = (await guest.GetAsync("/api/state")).Headers.ETag!;
        async Task<HttpStatusCode> Again()
        {
            var req = new HttpRequestMessage(HttpMethod.Get, "/api/state");
            req.Headers.IfNoneMatch.Add(etag);
            return (await guest.SendAsync(req)).StatusCode;
        }
        Assert.Equal(HttpStatusCode.NotModified, await Again());
        f.Clock.Now = new(2026, 12, 31, 17, 0, 0, TimeSpan.Zero); // 18:00 in Denmark
        Assert.Equal(HttpStatusCode.OK, await Again());
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PutAsJsonAsync("/api/boards/P1", new { name = "Anna", joker = (string?)null, danmark = 6 })).StatusCode);
    }

    [Fact]
    public async Task The_calls_count_until_the_text_is_out()
    {
        using var f = new BingoFactory();
        var admin = await f.AdminAsync();
        var s = await Ok(admin.PostAsJsonAsync("/api/boards", new { kind = "Bingo", count = 30 }));
        Assert.Equal(HttpStatusCode.Forbidden, (await (await f.JoinedAsync()).PostAsJsonAsync("/api/calls", new { word = "Ukraine", said = true })).StatusCode);
        s = await Ok(admin.PostAsJsonAsync("/api/calls", new { word = "Ukraine", said = true }));
        Assert.Equal(JsonValueKind.Object, Hit(s, "Ukraine")!.Value.ValueKind);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/speech/fetch", new { rehearsal = false })).StatusCode);
        f.Site[Url + "2026"] = Page("Vi tænker p&#xE5; Gr&#xF8;nland");
        s = await Ok(admin.PostAsJsonAsync("/api/speech/fetch", new { rehearsal = false }));
        Assert.Contains("Grønland", Hit(s, "Grønland")!.Value.GetProperty("quote").GetString());
        // Neither the call nor the words around the speech count.
        foreach (var w in new[] { "Ukraine", "Isabella", "Politi/-et", "Australien", "2026" }) Assert.Equal(JsonValueKind.Null, Hit(s, w)!.Value.ValueKind);
        Assert.Equal(1, s.GetProperty("speech").GetProperty("danmark").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/calls", new { word = "Ukraine", said = true })).StatusCode);
    }

    [Fact]
    public async Task A_new_address_is_found_on_the_overview_and_half_a_speech_is_refused()
    {
        using var f = new BingoFactory();
        var admin = await f.AdminAsync();
        f.Site["https://www.kongehuset.dk/monarkiet-i-danmark/nytaarstaler/"] =
            "<a href=\"/kalender/nytaarstale-2026\">x</a><a href=\"/nyheder/laes-kongens-tale-2025\">x</a><a href=\"/nyheder/laes-kongens-tale-2026#\">x</a>";
        f.Site["https://www.kongehuset.dk/nyheder/laes-kongens-tale-2026"] = "<article class=\"article-page__main__article\"><p>Følger snart</p></article>";
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/speech/fetch", new { rehearsal = false })).StatusCode);
        f.Site["https://www.kongehuset.dk/nyheder/laes-kongens-tale-2026"] = Page("Hej");
        await Ok(admin.PostAsJsonAsync("/api/speech/fetch", new { rehearsal = false }));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/speech/fetch", new { rehearsal = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/speech", new { text = "Godt nytår" })).StatusCode);
    }

    [Fact]
    public async Task A_forgotten_rehearsal_is_cleared_when_he_starts()
    {
        using var f = new BingoFactory();
        var admin = await f.AdminAsync();
        await Ok(admin.PostAsJsonAsync("/api/calls", new { word = "Ukraine", said = true }));
        f.Site[Url + "2025"] = Page("Sidste år");
        var s = await Ok(admin.PostAsJsonAsync("/api/speech/fetch", new { rehearsal = true }));
        Assert.True(s.GetProperty("speech").GetProperty("rehearsal").GetBoolean());
        f.Clock.Now = new(2026, 12, 31, 17, 0, 0, TimeSpan.Zero);
        await f.Services.GetRequiredService<Sync>().EndRehearsalAsync(default);
        s = await BingoFactory.State(admin);
        Assert.Equal(JsonValueKind.Null, s.GetProperty("speech").ValueKind);
        await Ok(admin.PostAsJsonAsync("/api/calls", new { word = "Ukraine", said = true }));
    }
}
