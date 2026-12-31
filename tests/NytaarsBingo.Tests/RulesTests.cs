using NytaarsBingo.Api.Game;

namespace NytaarsBingo.Tests;

public class RulesTests
{
    static bool Says(string word, string text) => Words.Find(word)!.Regex.IsMatch(text);

    [Theory]
    [InlineData("Krig/-en", "midt i krigen.", true)]
    [InlineData("Krig/-en", "krigens gru", false)]
    [InlineData("Grønland", "Grønlands folk", false)]
    [InlineData("NATO", "vores NATO-allierede og NATO’s styrker", false)]
    [InlineData("NATO", "i NATO, sammen", true)]
    [InlineData("Trusler/Truslen", "truslen fra øst", true)]
    [InlineData("Grøn/-ne omstilling", "den grønne omstilling", true)]
    [InlineData("Dronning Mary", "Dronning\u00a0Mary og jeg", true)]
    [InlineData("Unge", "de yngste og ungerne", false)]
    [InlineData("AI", "AI-agenter", false)]
    public void Only_the_exact_form_counts(string word, string text, bool said) => Assert.Equal(said, Says(word, text));

    [Fact]
    public void The_word_list_is_sound()
    {
        Assert.Equal(413, Words.All.Count);
        Assert.All(Words.All, w => Assert.Matches(w.Regex, w.Forms[0]));
        Assert.Equal((1, 4, 12, 25), (Words.Find("Grønland")!.Points, Words.Find("Kærlighed")!.Points, Words.Find("Mette Frederiksen")!.Points, Words.Find("Skibidi")!.Points));
    }

    [Fact]
    public void Boards_have_no_word_twice_and_no_two_are_alike()
    {
        foreach (var (kind, size) in new[] { (Kind.Bingo, 8), (Kind.Points, 12) })
        {
            List<Board> all = [];
            for (var i = 1; i <= 100; i++)
            {
                var words = Rules.Draw(kind, new Random(i), all);
                Assert.Equal(size, words.Distinct().Count());
                var ws = words.Select(w => Words.Find(w)!).ToList();
                Assert.DoesNotContain(ws, a => ws.Any(b => a != b && Words.Clash(a, b)));
                if (kind == Kind.Points) Assert.Equal([4, 4, 3, 1], new[] { ws.Count(w => w.Odds <= 1.25), ws.Count(w => w.Odds is > 1.25 and <= 2.5), ws.Count(w => w.Odds is > 2.5 and < 10), ws.Count(w => w.Odds >= 10) });
                all.Add(new Board { Id = $"{i}", Kind = kind, Words = words });
            }
            Assert.Equal(100, all.Select(b => string.Join(',', b.Words.Order())).Distinct().Count());
        }
    }

    static readonly string[] W = ["Grønland", "Europa", "Verden", "Børn", "Unge", "Isabella", "Ukraine", "Australien", "Soldater"];
    static Board Bingo(string id, params int[] words) => new() { Id = id, Kind = Kind.Bingo, Words = [.. words.Select(i => W[i])] };

    [Fact]
    public void Equal_boards_come_in_the_order_they_fell_and_share_when_the_same_word_settles_it()
    {
        var g = new GameDoc
        {
            Boards = [Bingo("late", 0, 1, 2, 3, 4, 5, 6, 8), Bingo("first", 0, 1, 2, 3, 4, 5, 6, 7), Bingo("tie", 7, 0, 6, 3, 4, 1, 5, 2), Bingo("short", 0, 1, 2, 3, 4, 5, 7, 8)],
            Speech = new() { Text = "Grønland Europa Verden Børn Unge Isabella Ukraine Australien Soldater" },
        };
        g.Boards[3].Words[7] = "Zelenskyj";
        var t = Rules.Table(g, Kind.Bingo, Rules.Hits(g)).ToDictionary(s => s.Id);
        Assert.Equal((1, 1, 3, null), (t["first"].FullRank, t["tie"].FullRank, t["late"].FullRank, t["short"].FullRank));
        Assert.Equal((1, 1, 3, 4), (t["first"].Rank, t["tie"].Rank, t["late"].Rank, t["short"].Rank));
        Assert.Equal("Australien", t["first"].FullWord);
        // Row 1 of three boards is complete at "Verden"; the smallest number they missed then settles it. "tie" needs its middle row.
        Assert.Equal((3, 2, 1, 4), (t["first"].LineRank, t["late"].LineRank, t["short"].LineRank, t["tie"].LineRank));
    }

    [Fact]
    public void The_bonus_word_wins_outright_and_the_smallest_number_left_settles_it_between_two()
    {
        var g = new GameDoc
        {
            Boards = [Bingo("full", 0, 1, 2, 3, 4, 5, 6, 7), Bingo("later", 8), Bingo("sooner", 8)],
            Speech = new() { Text = "Grønland Europa Verden Børn Unge Isabella Ukraine Australien Skibidi Dolly Parton" },
        };
        (g.Boards[1].Bonus, g.Boards[2].Bonus) = ("Dolly Parton", "Skibidi");
        foreach (var b in g.Boards.Skip(1)) b.Words = ["Soldater", "NATO", "EU", "Mor", "Far", "Norge", "Jord/-en", "Skole/-r"];
        g.Boards[1].Words[0] = "Johnny Reimar";
        var t = Rules.Table(g, Kind.Bingo, Rules.Hits(g));
        // "later" misses a smaller number than "sooner" does, and that counts before who was first.
        Assert.Equal([("later", 1), ("sooner", 2), ("full", 3)], t.Select(s => (s.Id, s.Rank)));
        Assert.Equal((true, false, 1), (t[0].Bonus, t[2].Bonus, t[2].FullRank));
    }

    [Fact]
    public void Every_word_has_its_own_chance_and_the_smallest_one_left_settles_a_tie()
    {
        Assert.Equal(Enumerable.Range(1, 413), Words.All.Select(w => w.Chance).Order());
        Assert.All(Words.All.Zip(Words.All.Skip(1)), p => Assert.True(p.First.Odds <= p.Second.Odds && p.First.Chance > p.Second.Chance));
        var g = new GameDoc
        {
            Boards = [Bingo("wild", 0, 1, 2, 3, 4, 5, 6, 8), Bingo("near", 0, 1, 2, 3, 4, 5, 6, 7), Bingo("full", 0, 1, 2, 3, 4, 5, 6, 6), Bingo("full2", 0, 1, 2, 3, 4, 5, 6, 6)],
            Speech = new() { Text = "Grønland Europa Verden Børn Unge Isabella Ukraine" },
        };
        (g.Boards[2].Bonus, g.Boards[3].Bonus) = ("Johnny Reimar", "Kina"); // all eight said: only the bonus is left
        var t = Rules.Table(g, Kind.Bingo, Rules.Hits(g));
        Assert.Equal([("full", 1), ("full2", 2), ("wild", 3), ("near", 4)], t.Select(s => (s.Id, s.Rank)));
        Assert.Equal(("Ukraine", Words.Find("Soldater")!.Chance), (t[2].LastWord, t[2].Low));
        Assert.Equal((1, 2), (t[0].FullRank, t[1].FullRank));
    }

    [Fact]
    public void The_first_full_board_wins_but_short_of_that_the_smallest_number_does()
    {
        var g = new GameDoc
        {
            Boards = [Bingo("early", 0, 1, 2, 3, 4, 5, 6, 8), Bingo("late", 0, 1, 2, 3, 4, 5, 7, 6), Bingo("second", 0, 1, 2, 3, 4, 5, 6, 7), Bingo("first", 0, 1, 2, 3, 4, 5, 6, 6)],
            Speech = new() { Text = "Grønland Europa Verden Børn Unge Isabella Ukraine Australien" },
        };
        g.Boards[0].Words[7] = "Politi/-et"; // likelier than Soldater, which "late" misses
        g.Boards[1].Words[7] = "Soldater";
        (g.Boards[2].Bonus, g.Boards[3].Bonus) = ("Johnny Reimar", "Kina"); // the smaller number is no help to the later one
        Assert.Equal([("first", 1), ("second", 2), ("late", 3), ("early", 4)], Rules.Table(g, Kind.Bingo, Rules.Hits(g)).Select(s => (s.Id, s.Rank)));
    }

    [Fact]
    public void Old_boards_get_a_wild_bonus_word_and_keep_the_rest()
    {
        var g = new GameDoc { Boards = [.. Enumerable.Range(0, 14).Select(i => Bingo($"B{i}", 0, 1, 2, 3, 4, 5, 6, 7)), new Board { Id = "P1", Kind = Kind.Points }] };
        Assert.True(Rules.AddMissingBonus(g, new Random(1)));
        Assert.False(Rules.AddMissingBonus(g, new Random(2)));
        var bonus = g.Boards.Take(14).Select(b => b.Bonus!).ToList();
        Assert.Equal(14, bonus.Distinct().Count());
        Assert.All(bonus, x => Assert.True(Words.Find(x)!.Odds >= 25));
        Assert.Null(g.Boards[14].Bonus);
        Assert.Equal(W[..8], g.Boards[0].Words);
    }

    [Fact]
    public void The_joker_counts_double_and_the_danmark_guess_settles_ties()
    {
        Board P(string id, string? joker, int? guess) => new() { Id = id, Kind = Kind.Points, Words = ["Kærlighed", "Hygge/-r", "Grønland"], Joker = joker, Danmark = guess };
        var g = new GameDoc
        {
            Boards = [P("a", null, 9), P("b", "Kærlighed", 7), P("c", "Kærlighed", 2), P("d", "Hygge/-r", 3), P("e", null, null)],
            Speech = new() { Text = "Kærlighed til Grønland, Danmark og Danmarks natur. Gud bevare Danmark" },
        };
        var t = Rules.Table(g, Kind.Points, Rules.Hits(g)).ToDictionary(s => s.Id);
        Assert.Equal(3, Rules.DanmarkCount(g));
        Assert.Equal((9, 9, 5), (t["b"].Points, t["c"].Points, t["d"].Points));
        Assert.Equal((2, 1, 3, 4, 5), (t["b"].Rank, t["c"].Rank, t["d"].Rank, t["a"].Rank, t["e"].Rank));
    }
}
