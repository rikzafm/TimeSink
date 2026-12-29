namespace TimeSink.Core.Dailies;

/// <summary>The Done rule: what makes a Daily done.</summary>
public enum DoneRule
{
    /// <summary>The game was open at any moment of the Game day.</summary>
    Open,

    /// <summary>The game was open for <see cref="DoneRules.PlaySeconds"/> of the Game day.</summary>
    Play10
}

/// <summary>The <c>app_dailies.done_rule</c> column's text, kept at the SQL edge, and the time Play 10 minutes asks for.</summary>
public static class DoneRules
{
    public const long PlaySeconds = 600;

    internal static DoneRule Parse(string rule) => rule == "play10" ? DoneRule.Play10 : DoneRule.Open;

    internal static string Sql(DoneRule rule) => rule == DoneRule.Play10 ? "play10" : "open";
}

/// <summary>What the user stored about a game's Daily. <c>ResetMinute</c> is the Daily reset in local minutes after midnight (0 to 1439), null until one is set.</summary>
public sealed record DailySetup(bool Enabled, int? ResetMinute, DoneRule Rule = DoneRule.Open);
