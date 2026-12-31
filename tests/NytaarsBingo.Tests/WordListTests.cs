using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NytaarsBingo.Api.Game;

namespace NytaarsBingo.Tests;

public class WordListTests
{
    static async Task<List<WordRow>> List(HttpClient c) => (await c.GetFromJsonAsync<List<WordRow>>("/api/words"))!;
    static Task<HttpResponseMessage> Put(HttpClient c, string? old, string text, double odds) => c.PutAsJsonAsync("/api/words", new { old, text, odds });
    static Task<HttpResponseMessage> Delete(HttpClient c, string text) => c.DeleteAsync($"/api/words?text={Uri.EscapeDataString(text)}");

    [Fact]
    public async Task The_admin_adds_changes_and_removes_words_until_he_starts()
    {
        using var f = new BingoFactory();
        Assert.Equal(HttpStatusCode.Forbidden, (await (await f.JoinedAsync()).GetAsync("/api/words")).StatusCode);
        var c = await f.AdminAsync();
        Assert.Equal(413, (await List(c)).Count);

        (await Put(c, null, "  Vinterbadning/-en ", 1.02)).EnsureSuccessStatusCode();
        var all = await List(c);
        Assert.Equal(("Vinterbadning/-en", 1, true, false), (all[0].Text, all[0].Number, all[0].Bingo, all[0].Bonus)); // the likeliest now
        Assert.Equal(Enumerable.Range(1, 414), all.Select(w => w.Number));
        (await Put(c, "Vinterbadning/-en", "Vinterbad", 60)).EnsureSuccessStatusCode();
        Assert.True((await List(c)).Single(w => w.Text == "Vinterbad").Bonus);
        (await Delete(c, "Vinterbad")).EnsureSuccessStatusCode();
        (await Delete(c, "Krig/-en")).EnsureSuccessStatusCode();
        Assert.Equal(412, (await List(c)).Count);

        foreach (var (text, odds) in new[] { ("", 2d), ("grønland", 2), ("Fest 🎉", 2), ("/-en", 2), ("Fest/", 2), ("a/b/c", 2), ("Fest", 0.5), ("Fest", 5000) })
            Assert.Equal(HttpStatusCode.BadRequest, (await Put(c, null, text, odds)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(c, "Krig/-en", "Krige", 2)).StatusCode); // gone

        f.Clock.Now = new(2026, 12, 31, 17, 0, 0, TimeSpan.Zero);
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(c, null, "Fest", 2)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Delete(c, "Grønland")).StatusCode);
    }

    [Fact]
    public async Task A_word_on_a_board_can_be_changed_there_but_not_removed()
    {
        using var f = new BingoFactory();
        var c = await f.AdminAsync();
        (await c.PostAsJsonAsync("/api/boards", new { kind = "Points", count = 1 })).EnsureSuccessStatusCode();
        var word = (await List(c)).First(w => w.Boards.Count > 0).Text;
        (await c.PutAsJsonAsync("/api/boards/P1", new { name = "Anna", joker = word })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/calls", new { word, said = true })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await Delete(c, word)).StatusCode);

        (await Put(c, word, "Vinterbad", 7)).EnsureSuccessStatusCode();
        var s = await BingoFactory.State(c);
        var b = s.GetProperty("boards")[0];
        Assert.Contains("Vinterbad", b.GetProperty("words").EnumerateArray().Select(w => w.GetString()));
        Assert.Equal("Vinterbad", b.GetProperty("joker").GetString());
        Assert.Equal((1, 14), (s.GetProperty("points")[0].GetProperty("hits").GetInt32(), s.GetProperty("points")[0].GetProperty("points").GetInt32()));

        // "Vinterbad" would be said with it, so one board cannot have both.
        var other = b.GetProperty("words").EnumerateArray().Select(w => w.GetString()!).First(w => w != "Vinterbad");
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(c, other, "Kongens Vinterbad", 3)).StatusCode);
    }

    [Fact]
    public async Task Too_few_words_is_an_answer_and_not_an_endless_draw()
    {
        using var f = new BingoFactory();
        var c = await f.AdminAsync();
        var bingo = (await List(c)).Where(w => w.Bingo).ToList();
        foreach (var w in bingo.Skip(9)) (await Delete(c, w.Text)).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/boards", new { kind = "Bingo", count = 1 })).EnsureSuccessStatusCode();
        var res = await c.PostAsJsonAsync("/api/boards", new { kind = "Bingo", count = 14 }); // nine words make nine boards at most
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("for få ord", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        Assert.Equal(1, (await BingoFactory.State(c)).GetProperty("boards").GetArrayLength());
    }
}
