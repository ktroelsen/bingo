using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace NytaarsBingo.Api.Game;

/// <summary>A word on the boards. "Krig/-en" counts as "krig" and "krigen", nothing else.</summary>
public partial record Word(string Text, double Odds)
{
    public string[] Forms { get; } = FormsOf(Text);
    public int Points { get; } = Math.Clamp((int)Math.Round(Odds, MidpointRounding.AwayFromZero), 1, 25);

    /// <summary>Its own number from 1 (the wildest) to the number of words (the surest), by the odds. Settles ties.</summary>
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

public static class Words
{
    public static readonly List<Word> All = Load();
    static readonly Dictionary<string, Word> ByText = All.ToDictionary(w => w.Text);
    public static readonly Word Danmark = new("Danmark/-s", 1);

    public static Word? Find(string? text) => text is not null && ByText.TryGetValue(text, out var w) ? w : null;

    static List<Word> Load()
    {
        using var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Seed.words.tsv")!);
        return [.. s.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r').Split('\t'))
            // The file is sorted by odds; equal odds keep its order, so every word has a number of its own.
            .Reverse().Select((p, i) => new Word(p[0], double.Parse(p[1], CultureInfo.InvariantCulture)) { Chance = i + 1 }).Reverse()];
    }

    /// <summary>Saying one also says the other ("Kong Harald" and "Harald"), so they never share a board.</summary>
    public static bool Clash(Word a, Word b) => a.Forms.Any(f => b.Regex.IsMatch(f)) || b.Forms.Any(f => a.Regex.IsMatch(f));
}
