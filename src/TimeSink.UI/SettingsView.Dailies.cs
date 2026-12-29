using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using TimeSink.Core.Dailies;
using TimeSink.Core.Data;
using TimeSink.Core.Settings;
using TimeSink.Core.Usage;
using TimeSink.UI.Controls;
using static TimeSink.UI.Services.TimeText;

namespace TimeSink.UI;

/// <summary>The Gacha dailies section: which rows are dimmed, what it says about the other device, and the way to the Dailies screen.</summary>
public sealed partial class SettingsView
{
    private TextBlock? _dailiesGames;

    /// <summary>Brings a section's heading to the top of the page.</summary>
    public void ScrollToSection(string section) => Dispatcher.BeginInvoke(() =>
    {
        _search.Text = "";
        if (!_sections.TryGetValue(section, out var target) || _scroll.Content is not UIElement page) return;
        _scroll.UpdateLayout();
        _scroll.ScrollToVerticalOffset(target.TranslatePoint(new Point(0, 0), page).Y);
    }, DispatcherPriority.Loaded);

    private FrameworkElement BuildDailiesGamesControl()
    {
        _dailiesGames = DailiesUi.Text("");
        _dailiesGames.FontSize = 12; // as the other rows' values
        var chevron = DailiesUi.Text("\u203a", weight: FontWeights.SemiBold);
        chevron.FontSize = 14;
        chevron.Margin = new Thickness(4, 0, 0, 0);
        var b = DailiesUi.Bare(DailiesUi.Row(0, _dailiesGames, chevron), SettingsCatalogue.Find("dailiesGames").Label, () => _openDailies?.Invoke());
        b.Padding = new Thickness(9, 4, 9, 4);
        return b;
    }

    /// <summary>With dailies off on this PC the other rows are dimmed and do nothing.</summary>
    private void DimDailies(bool on)
    {
        foreach (var (id, (row, _)) in _dailiesRows)
            if (id != "dailiesEnabled") DailiesUi.Enable(row, on);
    }

    private void RefreshDailies()
    {
        if (_dailiesRows.Count == 0) return;
        DimDailies(SettingsCatalogue.Read(_dbPath, SettingsCatalogue.Find("dailiesEnabled")) == "true");
        var path = _dbPath;
        Task.Run(() =>
        {
            try
            {
                using var c = Db.CreateConnection(path, SqliteOpenMode.ReadOnly);
                using var cmd = c.CreateCommand();
                cmd.CommandText = "SELECT platform FROM devices WHERE is_local = 0 AND state = 'active' LIMIT 1";
                var other = cmd.ExecuteScalar() as string;
                var count = DailiesQuery.Run(new UsageContext(DateTimeOffset.UtcNow, TimeZoneInfo.Local, null, () => null, () => WeekStart.Mon, dbPath: path)).Count;
                return (Other: other is null ? null : other == "macos" ? "Mac" : "PC", Count: (int?)count);
            }
            catch (SqliteException) { return (Other: null, Count: (int?)null); }
        }).ContinueWith(t =>
        {
            var (other, count) = t.Result;
            if (count is null) return; // a busy database: keep what is shown
            Describe("dailiesEnabled", other is null ? null : Str(SettingsStrings.DailiesOwnSwitch, other));
            Describe("dailiesGames", other is null ? null : Str(SettingsStrings.DailiesShared, other));
            _dailiesGames!.Text = count switch { 0 => Str(SettingsStrings.DailiesNoGames), 1 => Str(SettingsStrings.DailiesOneGame), _ => Str(SettingsStrings.DailiesGames, count) };
        }, TaskScheduler.FromCurrentSynchronizationContext());

        void Describe(string id, string? text)
        {
            if (_dailiesRows[id].Description is { } line) line.Text = text ?? SettingsCatalogue.Find(id).Description;
        }
    }
}
