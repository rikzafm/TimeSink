namespace TimeSink.Core.Dailies;

/// <summary>One Game day in a Daily's history. <c>Blank</c> days ended before the app was added; the current Game day is <c>CurrentLeft</c> or <c>CurrentDone</c>.</summary>
public enum DailyCell { Blank, Missed, Done, CurrentLeft, CurrentDone }

/// <summary>
/// One Daily as it stands now. <c>AppId</c> is the Main app. <c>PlayedSeconds</c> is the time open inside the current Game day,
/// overlaps counted once. <c>OpenedUtc</c> and <c>DeviceId</c> are the start and Device of the first Session that touches the
/// current Game day, or null when none does: this Device's first Session if it has one, so another Device is named only when the
/// game was opened nowhere else. <c>OpenedUtc</c> lies before the Daily reset when the game was left open across it.
/// <c>EverOpened</c> is false until the game has its first Session on any Device, and <c>ChangedUtc</c> is when its Daily was set up or
/// last changed; the reminders go by both. <c>Cells</c> are the last Game days, oldest first, the current one last.
/// </summary>
public sealed record Daily(long AppId, string Name, DoneRule Rule, bool Done, bool PlayingNow, long PlayedSeconds,
    long? OpenedUtc, string? DeviceId, long GameDayStartUtc, long NextResetUtc, int ResetMinute, bool EverOpened, long ChangedUtc, IReadOnlyList<DailyCell> Cells);

/// <summary>Every Daily: those left by soonest reset then name, those done by name.</summary>
public sealed record DailiesResult(IReadOnlyList<Daily> Left, IReadOnlyList<Daily> Done)
{
    public int Count => Left.Count + Done.Count;

    /// <summary>The soonest reset among the Dailies left, or among all of them when none are left; null without Dailies.</summary>
    public long? NextResetUtc => (Left.Count > 0 ? Left : Done).Min(d => (long?)d.NextResetUtc);
}
