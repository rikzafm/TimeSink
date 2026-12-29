namespace TimeSink.Core.Theming;

/// <summary>
/// String keys of the Dailies card, its setup card and the Dailies screen. Built-in themes must define all of them; values
/// with <c>{n}</c> are composed by the view or by <c>DailyPhrases</c>.
/// </summary>
public static class DailiesStringKeys
{
    public const string Title = "dailiesTitle";
    public const string OneLeft = "dailiesOneLeft";
    public const string Left = "dailiesLeft";
    public const string DoneOf = "dailiesDoneOf";
    public const string NextResetIn = "dailiesNextResetIn";
    public const string NextResetAt = "dailiesNextResetAt";
    public const string ResetsIn = "dailiesResetsIn";
    public const string OneDone = "dailiesOneDone";
    public const string AllDone = "dailiesAllDone";
    public const string More = "dailiesMore";
    public const string OnDevice = "dailiesOnDevice";
    public const string Fold = "dailiesFold";
    public const string Unfold = "dailiesUnfold";
    public const string OpenScreen = "dailiesOpenScreen";

    public const string NotOpened = "dailiesNotOpened";
    public const string NotOpenedSince = "dailiesNotOpenedSince";
    public const string NotOpenedSinceYesterday = "dailiesNotOpenedSinceYesterday";
    public const string Playing = "dailiesPlaying";
    public const string Played = "dailiesPlayed";
    public const string Opened = "dailiesOpened";
    public const string OpenedOn = "dailiesOpenedOn";

    public const string SetupOne = "dailiesSetupOne";
    public const string SetupMany = "dailiesSetupMany";
    public const string SetupBodyOne = "dailiesSetupBodyOne";
    public const string SetupBody = "dailiesSetupBody";
    public const string SetupPlaceholder = "dailiesSetupPlaceholder";
    public const string SetupField = "dailiesSetupField";
    public const string SetupNotNow = "dailiesSetupNotNow";
    public const string SetupTrack = "dailiesSetupTrack";

    public const string Back = "dailiesBack";
    public const string Reminders = "dailiesReminders";
    public const string TileNextReset = "dailiesTileNextReset";
    public const string TileDone = "dailiesTileDone";
    public const string TileNextReminder = "dailiesTileNextReminder";
    public const string TileDoneValue = "dailiesTileDoneValue";
    public const string Off = "dailiesOff";
    public const string None = "dailiesNone";
    public const string Empty = "dailiesEmpty";
    public const string ToDoHeader = "dailiesToDoHeader";
    public const string DoneHeader = "dailiesDoneHeader";
    public const string History = "dailiesHistory";
    public const string Legend = "dailiesLegend";
    public const string LegendDone = "dailiesLegendDone";
    public const string LegendMissed = "dailiesLegendMissed";
    public const string LegendToday = "dailiesLegendToday";
    public const string Footer = "dailiesFooter";

    public static readonly IReadOnlyList<string> All =
    [
        Title, OneLeft, Left, DoneOf, NextResetIn, NextResetAt, ResetsIn, OneDone, AllDone, More, OnDevice, Fold, Unfold, OpenScreen,
        NotOpened, NotOpenedSince, NotOpenedSinceYesterday, Playing, Played, Opened, OpenedOn,
        SetupOne, SetupMany, SetupBodyOne, SetupBody, SetupPlaceholder, SetupField, SetupNotNow, SetupTrack,
        Back, Reminders, TileNextReset, TileDone, TileNextReminder, TileDoneValue, Off, None, Empty, ToDoHeader, DoneHeader, History,
        Legend, LegendDone, LegendMissed, LegendToday, Footer,
    ];
}
