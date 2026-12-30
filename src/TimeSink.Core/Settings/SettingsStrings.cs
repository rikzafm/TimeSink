namespace TimeSink.Core.Settings;

/// <summary>String-table keys of the Settings page's backup, restore, export and delete flows (decision 114). Built-in themes must define all of them.</summary>
public static class SettingsStrings
{
    public const string BackingUp = "setBackingUp";
    public const string BackupDone = "setBackupDone";
    public const string BackupFailedShort = "setBackupFailedShort";
    public const string BackupFailed = "setBackupFailed";
    public const string BackUp = "setBackUp";
    public const string RestoreTitle = "setRestoreTitle";
    public const string RestoreFilter = "setRestoreFilter";
    public const string RestoreCannot = "setRestoreCannot";
    public const string RestoreDetail = "setRestoreDetail";
    public const string RestoreUpgrade = "setRestoreUpgrade";
    public const string RestoreBody = "setRestoreBody";
    public const string Cancel = "setCancel";
    public const string Merge = "setMerge";
    public const string Replace = "setReplace";
    public const string Ok = "setOk";
    public const string Replacing = "setReplacing";
    public const string Merging = "setMerging";
    public const string Restoring = "setRestoring";
    public const string Replaced = "setReplaced";
    public const string SafetyCopy = "setSafetyCopy";
    public const string Merged = "setMerged";
    public const string RestoreFailed = "setRestoreFailed";
    public const string ReplaceFinished = "setReplaceFinished";
    public const string MergeFinished = "setMergeFinished";
    public const string ExportTitle = "setExportTitle";
    public const string ExportBody = "setExportBody";
    public const string Json = "setJson";
    public const string Csv = "setCsv";
    public const string ExportFolderTitle = "setExportFolderTitle";
    public const string ExportSavedTwo = "setExportSavedTwo";
    public const string ExportJsonTitle = "setExportJsonTitle";
    public const string ExportJsonFilter = "setExportJsonFilter";
    public const string ExportSaved = "setExportSaved";
    public const string ExportFailed = "setExportFailed";
    public const string ExportResultTitle = "setExportResultTitle";
    public const string DeleteTitle = "setDeleteTitle";
    public const string DeleteBody = "setDeleteBody";
    public const string DeleteEverything = "setDeleteEverything";
    public const string DeleteDone = "setDeleteDone";
    public const string DeleteFailed = "setDeleteFailed";
    public const string ChooseFile = "setChooseFile";
    public const string ExportButton = "setExportButton";
    public const string DeleteButton = "setDeleteButton";
    public const string OpenButton = "setOpenButton";
    public const string UninstallButton = "setUninstallButton";
    public const string UninstallTitle = "setUninstallTitle";
    public const string UninstallBody = "setUninstallBody";
    public const string UninstallConfirm = "setUninstallConfirm";
    public const string UninstallMissing = "setUninstallMissing";
    public const string OpenFailed = "setOpenFailed";
    public const string IconTitle = "setIconTitle";
    public const string IconSubtitle = "setIconSubtitle";
    public const string IconApply = "setIconApply";
    public const string IconReset = "setIconReset";
    public const string LookBack = "setLookBack";
    public const string LookApply = "setLookApply";
    public const string LookInUse = "setLookInUse";

    /// <summary>One line about a layout or header, by its stored value.</summary>
    public static string LookAbout(string value) => "setLookAbout" + value;

    public const string DevicesSyncButton = "setDevicesSyncButton";
    public const string DevicesSyncTitle = "setDevicesSyncTitle";
    public const string SyncFolderTitle = "setSyncFolderTitle";
    public const string SyncFolderDesc = "setSyncFolderDesc";
    public const string SyncChange = "setSyncChange";
    public const string SyncNow = "setSyncNow";
    public const string Syncing = "setSyncing";
    public const string Synced = "setSynced";
    public const string UpToDate = "setUpToDate";
    public const string Pending = "setPending";
    public const string OnlyTwoSupported = "setOnlyTwoSupported";
    public const string NoOtherFound = "setNoOtherFound";
    public const string NoOtherFoundHint = "setNoOtherFoundHint";
    public const string ForgetDevice = "setForgetDevice";
    public const string DeleteDeviceHistory = "setDeleteDeviceHistory";
    public const string DeleteDeviceHistoryConfirm = "setDeleteDeviceHistoryConfirm";
    public const string RenameDevice = "setRenameDevice";
    public const string SyncFootnote = "setSyncFootnote";
    public const string MergeHintBoth = "setMergeHintBoth";
    public const string MergeHintDesc = "setMergeHintDesc";
    public const string MergeButton = "setMergeButton";
    public const string LastSync = "setLastSync";

    public const string Search = "setSearch";
    public const string SearchNone = "setSearchNone";
    public const string SearchClear = "setSearchClear";

    public const string DailiesOwnSwitch = "setDailiesOwnSwitch";
    public const string DailiesShared = "setDailiesShared";
    public const string DailiesNoGames = "setDailiesNoGames";
    public const string DailiesOneGame = "setDailiesOneGame";
    public const string DailiesGames = "setDailiesGames";

    public static readonly IReadOnlyList<string> All =
    [
        BackingUp, BackupDone, BackupFailedShort, BackupFailed, BackUp, RestoreTitle, RestoreFilter, RestoreCannot, RestoreDetail, RestoreUpgrade, RestoreBody, Cancel, Merge, Replace, Ok, Replacing, Merging, Restoring, Replaced, SafetyCopy, Merged, RestoreFailed, ReplaceFinished, MergeFinished, ExportTitle, ExportBody, Json, Csv, ExportFolderTitle, ExportSavedTwo, ExportJsonTitle, ExportJsonFilter, ExportSaved, ExportFailed, ExportResultTitle, DeleteTitle, DeleteBody, DeleteEverything, DeleteDone, DeleteFailed, ChooseFile, ExportButton, DeleteButton, OpenButton, UninstallButton, UninstallTitle, UninstallBody, UninstallConfirm, UninstallMissing, OpenFailed, IconTitle, IconSubtitle, IconApply, IconReset,
        LookBack, LookApply, LookInUse, .. Enum.GetNames<Theming.TodayLayout>().Concat(Enum.GetNames<Theming.HeaderStyle>()).Select(LookAbout),
        DevicesSyncButton, DevicesSyncTitle, SyncFolderTitle, SyncFolderDesc, SyncChange, SyncNow, Syncing, Synced, UpToDate, Pending, OnlyTwoSupported, NoOtherFound, NoOtherFoundHint, ForgetDevice, DeleteDeviceHistory, DeleteDeviceHistoryConfirm, RenameDevice, SyncFootnote, MergeHintBoth, MergeHintDesc, MergeButton, LastSync,
        Search, SearchNone, SearchClear,
        DailiesOwnSwitch, DailiesShared, DailiesNoGames, DailiesOneGame, DailiesGames,
    ];
}
