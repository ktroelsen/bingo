using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace NytaarsBingo.Api.Game;

/// <summary>A word on the boards. "Krig/-en" counts as "krig" and "krigen", nothing else.</summary>
public partial record Word(string Text, double Odds)
{
    public string[] Forms { get; } = FormsOf(Text);
    public int Points { get; } = Math.Clamp((int)Math.Round(Odds, MidpointRounding.AwayFromZero), 1, 25);

    /// <summary>Its own number from 1 (the likeliest) to the number of words (the wildest), by the odds. Settles ties.</summary>
    public int Chance { get; init; }

    static string[] FormsOf(string text)
    {
        // "Grøn/-ne omstilling" → "Grøn omstilling", "Grønne omstilling"
        if (Suffix().Match(text) is { Success: true } m)
            return [m.Groups[1].Value + m.Groups[3].Value, m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value];
        return text.Split('/'); // "Trusler/Truslen"
    }

    Regex? _regex;
    // The exact form, as Danske Spil settles it: "NATO" is neither "NATO-landene" nor "NATO’s".
    public Regex Regex => _regex ??= new(
        $@"(?<![\w-])(?:{string.Join('|', Forms.OrderByDescending(f => f.Length).Select(f => Regex.Escape(f).Replace("\\ ", @"\s+")))})(?!\w|-\w|['’]\w)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [GeneratedRegex(@"^(\S+?)/-(\S+)(.*)$")]
    private static partial Regex Suffix();
}

/// <summary>How a word is kept: in Seed/words.tsv, and in the game once the admin has changed the list.</summary>
public record WordEntry(string Text, double Odds);

/// <summary>The words by their odds, the likeliest first. Equal odds keep the order they came in, so every word has a number of its own.</summary>
public class WordList(IEnumerable<WordEntry> entries)
{
    public List<Word> All { get; } = [.. entries.OrderBy(e => e.Odds).Select((e, i) => new Word(e.Text, e.Odds) { Chance = i + 1 })];
    Dictionary<string, Word>? _byText;
    public Word? Find(string? text) => text is not null && (_byText ??= All.ToDictionary(w => w.Text)).TryGetValue(text, out var w) ? w : null;
}

public static partial class Words
{
    public static readonly WordList Seed = new(Load());
    public static readonly Word Danmark = new("Danmark/-s", 1);

    // The list the admin has made, kept until it changes: building it anew for every poll would be waste.
    static (string Key, WordList List)? _edited;

    /// <summary>The words this game is played with.</summary>
    public static WordList Of(GameDoc g)
    {
        if (g.Words is not { } entries) return Seed;
        var key = string.Join('\n', entries);
        if (_edited is { } e && e.Key == key) return e.List;
        var list = new WordList(entries);
        _edited = (key, list);
        return list;
    }

    static IEnumerable<WordEntry> Load()
    {
        using var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Seed.words.tsv")!);
        return [.. s.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r').Split('\t'))
            .Select(p => new WordEntry(p[0], double.Parse(p[1], CultureInfo.InvariantCulture)))];
    }

    /// <summary>Saying one also says the other ("Kong Harald" and "Harald"), so they never share a board.</summary>
    public static bool Clash(Word a, Word b) => a.Forms.Any(f => b.Regex.IsMatch(f)) || b.Forms.Any(f => a.Regex.IsMatch(f));

    /// <summary>Adds a word (old is null), changes one, or removes one (now is null). Null when it is done, otherwise why not.</summary>
    public static string? Edit(GameDoc g, string? old, WordEntry? now)
    {
        List<WordEntry> list = g.Words ?? [.. Seed.All.Select(w => new WordEntry(w.Text, w.Odds))];
        var at = old is null ? -1 : list.FindIndex(e => e.Text == old);
        if (old is not null && at < 0) return "Ordet er ikke på listen længere.";
        var on = g.Boards.Where(b => old is not null && (b.Words.Contains(old) || b.Bonus == old)).ToList();
        string Names(List<Board> boards) => string.Join(", ", boards.Take(5).Select(b => b.Id)) + (boards.Count > 5 ? $" og {boards.Count - 5} til" : "");
        if (now is null)
        {
            if (on.Count > 0) return $"“{old}” står på plade {Names(on)}. Slet pladerne først, eller ret ordet til et andet.";
            list.RemoveAt(at);
            g.Calls.RemoveAll(c => c.Word == old);
            g.Words = list;
            return null;
        }

        var text = string.Join(' ', (now.Text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        // Only letters the PDF's font has, and "/" and "-" only where they make forms: "Krig/-en", "Trusler/Truslen".
        if (text.Length > 40 || !Allowed().IsMatch(text)) return "Skriv ordet med bogstaver eller tal, højst 40 tegn. Bøjninger skrives som “Krig/-en”.";
        if (now.Odds is not (>= 1 and <= 1000)) return "Odds skal være et tal fra 1 til 1000.";
        if (list.Where((e, i) => i != at && e.Text.Equals(text, StringComparison.OrdinalIgnoreCase)).Any()) return $"“{text}” er allerede på listen.";
        var word = new Word(text, now.Odds);
        var words = Of(g);
        var clash = on.Where(b => b.Words.Append(b.Bonus).Where(w => w != old).Select(words.Find).OfType<Word>().Any(w => Clash(w, word))).ToList();
        if (clash.Count > 0) return $"“{text}” overlapper med et andet ord på plade {Names(clash)}.";

        var entry = new WordEntry(text, Math.Round(now.Odds, 2));
        if (at < 0) list.Add(entry); else list[at] = entry;
        foreach (var b in on)
        {
            b.Words = [.. b.Words.Select(w => w == old ? text : w)];
            if (b.Bonus == old) b.Bonus = text;
            if (b.Joker == old) b.Joker = text;
        }
        g.Calls = [.. g.Calls.Select(c => c.Word == old ? c with { Word = text } : c)];
        g.Words = list;
        return null;
    }

    [GeneratedRegex(@"^[0-9A-Za-zÀ-ÖØ-öø-ÿ][0-9A-Za-zÀ-ÖØ-öø-ÿ .'&-]*(/-?[0-9A-Za-zÀ-ÖØ-öø-ÿ][0-9A-Za-zÀ-ÖØ-öø-ÿ .'&-]*)?$")]
    private static partial Regex Allowed();
}
