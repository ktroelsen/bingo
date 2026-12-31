using System.Net;
using System.Text.RegularExpressions;

namespace NytaarsBingo.Api.Game;

// Reads the speech out of kongehuset.dk's article: the paragraphs in <article>, not the heading, the picture
// caption or "Se også" (they mention years and words he never said).
public static partial class SpeechPage
{
    public const string End = "GUD BEVARE DANMARK";

    public static string? Parse(string html)
    {
        var from = html.IndexOf("<article class=\"article-page__main__article\"", StringComparison.Ordinal);
        if (from < 0) return null;
        var to = html.IndexOf("</article>", from, StringComparison.Ordinal);
        var article = html[from..(to < 0 ? html.Length : to)];
        article = Furniture().Replace(article, " ");
        var text = string.Join('\n', Paragraph().Matches(article).Select(m => Clean(Tag().Replace(m.Groups[1].Value, " "))).Where(p => p.Length > 0));
        return LooksWhole(text) ? text : null;
    }

    /// <summary>A half-published page or a stray copy must not settle the game.</summary>
    public static bool LooksWhole(string text) =>
        text.Length > 2000 && Clean(text).Contains(End, StringComparison.OrdinalIgnoreCase);

    static string Clean(string s) => Space().Replace(WebUtility.HtmlDecode(s), " ").Trim();

    /// <summary>The speech's address on the overview page, should this year's be named differently.</summary>
    public static string? LinkIn(string index, int year) => Link().Matches(index)
        .Where(m => m.Groups[1].Value.Contains("tale", StringComparison.OrdinalIgnoreCase) && m.Groups[1].Value.Contains(year.ToString()))
        .Select(m => m.Groups[1].Value).FirstOrDefault(u => u.StartsWith("/nyheder/", StringComparison.Ordinal));

    [GeneratedRegex(@"<(figure|figcaption|script|style|svg|header)\b.*?</\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Furniture();
    [GeneratedRegex(@"<p(?![^>]*\bclass=)(?:\s[^>]*)?>(.*?)</p>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Paragraph();
    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();
    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();
    [GeneratedRegex("href=\"([^\"#?]+)")]
    private static partial Regex Link();
}
