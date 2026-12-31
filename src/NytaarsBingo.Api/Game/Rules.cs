namespace NytaarsBingo.Api.Game;

/// <summary>Where a word fell. At: its place in the speech (or in the order of the calls).</summary>
public record Hit(int At, int Count, string? Quote);

/// <summary>Rank 1 is best; equal boards share it. LastWord: the word that brought it to this many. High: the highest number that has fallen, null when none has. LineRank/FullRank: bingo only, null until reached.</summary>
public record Standing(string Id, int Rank, int Hits, int Points, int? LineRank, int? FullRank, string? LineWord, string? FullWord, string? LastWord, int? High, bool Bonus = false);

public static class Rules
{
    /// <summary>Bingo: a 3×3 board with the bonus word in the middle, which a row does not need, so row 2 has two words.</summary>
    public static readonly int[][] Lines = [[0, 1, 2], [3, 4], [5, 6, 7]];
    const double BingoMaxOdds = 1.5;

    // Points boards all have the same mix, so they are equally good: how many, from which odds.
    static readonly (int Count, double Min, double Max)[] Mix = [(4, 1, 1.25), (4, 1.4, 2.5), (3, 3, 8), (1, 10, 1000)];

    public static string? CleanName(string? name)
    {
        var n = string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return n.Length is > 0 and <= 30 && !n.Any(char.IsControl) ? n : null;
    }

    public static List<string> Draw(Kind kind, Random random, IEnumerable<Board> others)
    {
        var taken = others.Where(b => b.Kind == kind).Select(b => Key(b.Words)).ToHashSet();
        while (true)
        {
            List<Word> picked = [];
            var parts = kind == Kind.Bingo ? [(8, 1, BingoMaxOdds)] : Mix;
            foreach (var (count, min, max) in parts)
            {
                var pool = Words.All.Where(w => w.Odds >= min && w.Odds <= max).ToArray();
                random.Shuffle(pool);
                var want = picked.Count + count;
                foreach (var w in pool)
                {
                    if (picked.Count == want) break;
                    if (!picked.Any(p => Words.Clash(p, w))) picked.Add(w);
                }
            }
            var words = picked.Select(w => w.Text).ToArray();
            random.Shuffle(words);
            if (!taken.Contains(Key(words))) return [.. words]; // no two boards alike
        }
    }

    const double BonusMinOdds = 25;

    /// <summary>A wild word for the middle, not on the board already and, while there are enough, not on another board either.</summary>
    public static string DrawBonus(Board board, Random random, IEnumerable<Board> others)
    {
        var words = board.Words.Select(Words.Find).OfType<Word>().ToList();
        var pool = Words.All.Where(w => w.Odds >= BonusMinOdds && !words.Any(x => Words.Clash(x, w))).ToArray();
        var used = others.Select(b => b.Bonus).ToHashSet();
        var free = pool.Where(w => !used.Contains(w.Text)).ToArray();
        return random.GetItems(free.Length > 0 ? free : pool, 1)[0].Text;
    }

    /// <summary>Boards from before there was a bonus word get one, keeping their number and words.</summary>
    public static bool AddMissingBonus(GameDoc g, Random random)
    {
        var missing = g.Boards.Where(b => b is { Kind: Kind.Bingo, Bonus: null }).ToList();
        foreach (var b in missing) b.Bonus = DrawBonus(b, random, g.Boards);
        return missing.Count > 0;
    }

    /// <summary>Every word in play, the bonus words too.</summary>
    public static IEnumerable<string> InPlay(GameDoc g) => g.Boards.SelectMany(Fields).Distinct();

    static IEnumerable<string> Fields(Board b) => b.Bonus is { } x ? b.Words.Append(x) : b.Words;

    /// <summary>What settles a tie: the highest number among the fields that had fallen by then, the middle too; if two share it, the next highest, and so on.
    /// As of a moment, so a prize once won stays won. Counted down from 999 with three digits each, so the best text sorts first.</summary>
    static string High(Board b, Dictionary<string, Hit> hits, int at) => string.Concat(Said(b, hits, at).Select(n => (999 - n).ToString("000")));

    static IEnumerable<int> Said(Board b, Dictionary<string, Hit> hits, int at) =>
        Fields(b).Where(w => hits.TryGetValue(w, out var h) && h.At <= at).Select(w => Words.Find(w)?.Chance ?? 0).OrderDescending();

    static int? Highest(Board b, Dictionary<string, Hit> hits) => Said(b, hits, int.MaxValue).Cast<int?>().FirstOrDefault();

    static string Key(IEnumerable<string> words) => string.Join('|', words.Order(StringComparer.Ordinal));

    public static Dictionary<string, Hit> Hits(GameDoc g)
    {
        if (g.Speech is not { Text: var text })
            return g.Calls.Select((c, i) => (c.Word, Hit: new Hit(i, 1, null))).ToDictionary(x => x.Word, x => x.Hit);
        var hits = new Dictionary<string, Hit>();
        foreach (var word in InPlay(g))
        {
            if (Words.Find(word) is not { } w) continue;
            var m = w.Regex.Matches(text);
            // The word counts when it has been said in full.
            if (m.Count > 0) hits[word] = new(m[0].Index + m[0].Length, m.Count, Quote(text, m[0].Index, m[0].Length));
        }
        return hits;
    }

    public static int? DanmarkCount(GameDoc g) => g.Speech is { } s ? Words.Danmark.Regex.Count(s.Text) : null;

    static string Quote(string text, int at, int length)
    {
        const int Around = 45;
        var from = Math.Max(0, at - Around);
        while (from > 0 && from < at && !char.IsWhiteSpace(text[from - 1])) from++;
        var to = Math.Min(text.Length, at + length + Around);
        while (to < text.Length && to > at + length && !char.IsWhiteSpace(text[to])) to--;
        return (from > 0 ? "… " : "") + text[from..to].ReplaceLineEndings(" ").Trim() + (to < text.Length ? " …" : "");
    }

    public static List<Standing> Table(GameDoc g, Kind kind, Dictionary<string, Hit> hits)
    {
        var boards = g.Boards.Where(b => b.Kind == kind).ToList();
        return kind == Kind.Bingo ? Bingo(boards, hits) : Points(boards, hits, DanmarkCount(g));
    }

    static List<Standing> Bingo(List<Board> boards, Dictionary<string, Hit> hits)
    {
        var rows = boards.Select(b =>
        {
            // When a set of places was complete: the last of its words to fall; null when one is missing.
            (int At, string Word)? Done(IEnumerable<int> places)
            {
                var ws = places.Select(i => b.Words[i]).ToList();
                if (!ws.All(hits.ContainsKey)) return null;
                var last = ws.MaxBy(w => hits[w].At)!;
                return (hits[last].At, last);
            }
            var line = Lines.Select(Done).Where(x => x is not null).OrderBy(x => x!.Value.At).FirstOrDefault();
            var last = b.Words.Where(hits.ContainsKey).MaxBy(w => hits[w].At);
            var lastAt = last is null ? -1 : hits[last].At;
            var full = Done(Enumerable.Range(0, b.Words.Count));
            var count = b.Words.Count(hits.ContainsKey);
            var bonusAt = b.Bonus is { } x && hits.TryGetValue(x, out var h) ? h.At : int.MaxValue;
            var high = High(b, hits, int.MaxValue);
            return (Board: b, Line: line, Full: full, Hits: count, Last: last, High: high, Bonus: bonusAt < int.MaxValue,
                // The bonus word beats everything, then the first full board, then most words. The highest number said settles
                // a tie; who got there first counts only for a full board, or when even that is equal.
                Key: (bonusAt < int.MaxValue ? (0, 0) : (1, full?.At ?? int.MaxValue), -count, high, lastAt),
                LineKey: line is { } l ? (l.At, High(b, hits, l.At)) : Never,
                FullKey: full is { } f ? (f.At, High(b, hits, f.At)) : Never);
        }).ToList();
        return [.. rows.Select(r => new Standing(r.Board.Id, 1 + rows.Count(o => o.Key.CompareTo(r.Key) < 0), r.Hits, 0,
                r.Line is null ? null : 1 + rows.Count(o => o.LineKey.CompareTo(r.LineKey) < 0),
                r.Full is null ? null : 1 + rows.Count(o => o.FullKey.CompareTo(r.FullKey) < 0),
                r.Line?.Word, r.Full?.Word, r.Last, Highest(r.Board, hits), r.Bonus))
            .OrderBy(s => s.Rank)];
    }

    static readonly (int, string) Never = (int.MaxValue, "");

    static List<Standing> Points(List<Board> boards, Dictionary<string, Hit> hits, int? danmark)
    {
        var rows = boards.Select(b => (Board: b, Hits: b.Words.Count(hits.ContainsKey),
            Points: b.Words.Where(hits.ContainsKey).Sum(w => Words.Find(w)!.Points * (w == b.Joker ? 2 : 1)),
            // Ties go to the closest guess; no guess is the worst guess, and before the text is out nobody knows. Then the highest number said.
            High: High(b, hits, int.MaxValue),
            Off: danmark is { } d ? b.Danmark is { } guess ? Math.Abs(guess - d) : int.MaxValue : 0)).ToList();
        return [.. rows.Select(r => new Standing(r.Board.Id,
                1 + rows.Count(o => o.Points > r.Points || (o.Points == r.Points && (o.Off < r.Off || (o.Off == r.Off && string.CompareOrdinal(o.High, r.High) < 0)))), r.Hits, r.Points, null, null, null, null, null, Highest(r.Board, hits)))
            .OrderBy(s => s.Rank)];
    }
}
