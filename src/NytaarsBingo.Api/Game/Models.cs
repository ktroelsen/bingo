namespace NytaarsBingo.Api.Game;

public enum Kind { Bingo, Points }

// The whole game: App_Data/game.json. Version moves on every change, so idle phones get 304.
public class GameDoc
{
    public int Version { get; set; } = 1;
    public List<string> People { get; set; } = [];
    public List<Board> Boards { get; set; } = [];
    /// <summary>The whole word list once the admin has changed it; null is Seed/words.tsv.</summary>
    public List<WordEntry>? Words { get; set; }
    /// <summary>Words the caller has ticked off during the speech, in order.</summary>
    public List<Call> Calls { get; set; } = [];
    /// <summary>The published text. Once here, it decides everything and the calls no longer count.</summary>
    public Speech? Speech { get; set; }
    public DateTimeOffset? CheckedAt { get; set; }
    public string? CheckError { get; set; }
    /// <summary>Set while Claude is searching for the speech; the error is why the last search gave nothing.</summary>
    public DateTimeOffset? ClaudeSince { get; set; }
    public string? ClaudeError { get; set; }
}

public class Board
{
    public required string Id { get; set; } // "B1", "P1"
    public Kind Kind { get; set; }
    public int No { get; set; }
    public string? Name { get; set; }
    public List<string> Words { get; set; } = [];
    /// <summary>Bingo only: the wild word in the middle. Said, it wins outright; it is never needed for a row or a full board.</summary>
    public string? Bonus { get; set; }
    /// <summary>Points only: the word that counts double.</summary>
    public string? Joker { get; set; }
    /// <summary>Points only, settles ties: how many times he says Danmark/-s.</summary>
    public int? Danmark { get; set; }
}

public record Call(string Word, DateTimeOffset At);

public class Speech
{
    public required string Text { get; set; }
    public int Year { get; set; }
    public string? Url { get; set; }
    public DateTimeOffset At { get; set; }
    /// <summary>A rehearsal on an earlier year's speech; the real one replaces it.</summary>
    public bool Rehearsal { get; set; }
}
