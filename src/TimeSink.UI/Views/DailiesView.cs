using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using TimeSink.Core.Dailies;
using TimeSink.Core.Devices;
using TimeSink.Core.Settings;
using TimeSink.Core.Theming;
using TimeSink.Core.Usage;
using TimeSink.UI.Controls;
using TimeSink.UI.Services;
using TimeSink.UI.Theming;
using static TimeSink.UI.Controls.DailiesUi;
using static TimeSink.UI.Services.TimeText;

namespace TimeSink.UI.Views;

/// <summary>
/// The Dailies screen: a full-flyout overlay with every Daily, what is left and what is done, its last seven Game days and the
/// next reset and reminder (board Dailies). A row opens that game's App settings.
/// </summary>
internal sealed class DailiesView : UserControl
{
    private const int RefreshEverySeconds = 30;

    private sealed record Data(DailiesResult Dailies, long? NextReminder, bool RemindersOn, Dictionary<string, (string Name, bool IsLocal)> Devices);

    private readonly string _dbPath;
    private readonly ThemeService _themes;
    private readonly Action _close, _openReminders;
    private readonly Action<long> _openGame;
    private readonly UsageSnapshotLoader _loader;
    private readonly LiveViewDriver _driver;
    private readonly StackPanel _list = new() { Margin = new Thickness(14, 4, 14, 10) };
    private Data? _data;
    private string _key = "";
    private int _sinceRefresh;

    public DailiesView(string dbPath, ThemeService themes, LiveState live, Action close, Action<long> openGame, Action openReminders)
    {
        _dbPath = dbPath;
        _themes = themes;
        _close = close;
        _openGame = openGame;
        _openReminders = openReminders;
        SetResourceReference(BackgroundProperty, "Brush.Surface");
        Focusable = true;
        FocusVisualStyle = null;

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Content = _list };
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
        var footer = Footer();
        Grid.SetRow(scroll, 1);
        Grid.SetRow(footer, 2);
        layout.Children.Add(Header());
        layout.Children.Add(scroll);
        layout.Children.Add(footer);
        Content = layout;

        // Every device and every game, whatever the scope switch and the Games filter say: the query takes only the clock from here.
        _loader = UsageSnapshotLoader.ForDb(dbPath, () => live.RunningIds, SignInTime.Cached, () => false, () => DeviceScope.All, () => live.LocalDeviceId);
        _driver = new LiveViewDriver(live, themes, _loader, TimeSpan.FromSeconds(1), Refresh, () => Render(force: true), onTick: OnTick);
        Loaded += (_, _) => { _driver.Start(); if (!IsKeyboardFocusWithin) Focus(); };
        Unloaded += (_, _) => _driver.Stop();
    }

    private async void Refresh()
    {
        _sinceRefresh = 0;
        var path = _dbPath;
        if (await _loader.Refresh(c =>
            {
                var dailies = DailiesQuery.Run(c);
                var settings = ReminderSettings.From(AppSettings.ForFile(path));
                return new Data(dailies, DailyReminders.Next(dailies, settings, c.Now, c.Zone), settings.AnyOn, DeviceInfoService.Load(path));
            }, d => _data = d)) Render();
    }

    private void OnTick()
    {
        if (_data is null) return;
        var now = _loader.Now.ToUnixTimeSeconds();
        if (++_sinceRefresh >= RefreshEverySeconds || _data.Dailies.Left.Concat(_data.Dailies.Done).Any(d => d.NextResetUtc <= now)) Refresh();
        else Render();
    }

    // ---- frame ---------------------------------------------------------------------------------------------

    private FrameworkElement Header()
    {
        var back = new StackPanel { Orientation = Orientation.Horizontal };
        back.Children.Add(Line(ChevronLeft, "Brush.Accent", 8, 14, 1.8));
        var today = Text(Str(DailiesStringKeys.Back), "Double.FontSize.Body", "Brush.Accent");
        today.Margin = new Thickness(8, 0, 0, 0);
        back.Children.Add(today);
        var backButton = Bare(back, Str(DailiesStringKeys.Back), _close);
        var title = Text(Str(DailiesStringKeys.Title), "Double.FontSize.Body", "Brush.Text", FontWeights.SemiBold);
        title.FontSize = 14; // as the App detail header
        title.HorizontalAlignment = HorizontalAlignment.Center;
        var reminders = Bare(Text(Str(DailiesStringKeys.Reminders), brushKey: "Brush.TextSoft"), Str(DailiesStringKeys.Reminders), _openReminders);
        foreach (var b in new[] { backButton, reminders })
        {
            b.Height = 28;
            b.Padding = new Thickness(8, 0, 8, 0);
            b.VerticalAlignment = VerticalAlignment.Center;
        }
        backButton.HorizontalAlignment = HorizontalAlignment.Left;
        reminders.HorizontalAlignment = HorizontalAlignment.Right;
        var bar = new Grid { Margin = new Thickness(10, 0, 10, 0) };
        bar.Children.Add(backButton);
        bar.Children.Add(title);
        bar.Children.Add(reminders);
        return bar;
    }

    private static FrameworkElement Footer()
    {
        var note = Text(Str(DailiesStringKeys.Footer));
        note.FontSize = 12; // as the App detail footer
        var bar = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(14, 0, 14, 0), Child = note };
        bar.SetResourceReference(Border.BorderBrushProperty, "Brush.BorderSoft");
        return bar;
    }

    // ---- content -------------------------------------------------------------------------------------------

    /// <summary>Draws the last result at the time it is now. Nothing is rebuilt until a word or an icon changes, so focus and scrolling stay put.</summary>
    private void Render(bool force = false)
    {
        if (_data is not { } data) return;
        var now = _loader.Now.ToUnixTimeSeconds();
        var d = data.Dailies;
        AppIcons.Load(_dbPath, d.Left.Concat(d.Done).Select(g => g.AppId));

        var next = d.NextResetUtc is { } reset ? ResetTime.Countdown(reset - now) : Str(DailiesStringKeys.None);
        var reminder = data.NextReminder is { } at ? Clock(at) : Str(d.Count == 0 || data.RemindersOn ? DailiesStringKeys.None : DailiesStringKeys.Off);
        var lines = d.Left.Concat(d.Done).ToDictionary(g => g.AppId, g => (Status: Str(DailyPhrases.Status(g, now, TimeZoneInfo.Local, Clock, OtherDevice(data, g))), Time: ResetTime.Countdown(g.NextResetUtc - now)));
        var key = $"{next} {reminder} {d.Left.Count}\n" + string.Join('\n', d.Left.Concat(d.Done).Select(g => $"{g.AppId} {g.Name} {lines[g.AppId]} {string.Join(',', g.Cells)} {AppIcons.Get(g.AppId) is not null}"));
        if (!force && key == _key) return;
        _key = key;

        var focused = _list.IsKeyboardFocusWithin && Keyboard.FocusedElement is UIElement e ? e.Uid : "";
        _list.Children.Clear();
        var tiles = new Tiles();
        tiles.Add(Str(DailiesStringKeys.TileNextReset), next);
        tiles.Add(Str(DailiesStringKeys.TileDone), Str(DailiesStringKeys.TileDoneValue, d.Done.Count, d.Count));
        tiles.Add(Str(DailiesStringKeys.TileNextReminder), reminder);
        _list.Children.Add(tiles.Panel);

        if (d.Count == 0)
        {
            var empty = Text(Str(DailiesStringKeys.Empty));
            empty.TextWrapping = TextWrapping.Wrap;
            empty.TextAlignment = TextAlignment.Center;
            empty.Margin = new Thickness(16, 28, 16, 0);
            _list.Children.Add(empty);
            return;
        }
        Section(DailiesStringKeys.ToDoHeader, d.Left, 16);
        Section(DailiesStringKeys.DoneHeader, d.Done, 14);
        _list.Children.Add(Legend());
        if (focused.Length > 0)
            Dispatcher.BeginInvoke(() => _list.Children.OfType<UIElement>().FirstOrDefault(c => c.Uid == focused)?.Focus(), DispatcherPriority.Loaded);

        void Section(string header, IReadOnlyList<Daily> games, double gap)
        {
            if (games.Count == 0) return;
            var label = Text(Str(header, games.Count));
            label.Margin = new Thickness(0, gap, 0, 4);
            _list.Children.Add(label);
            foreach (var g in games) _list.Children.Add(GameRow(g, lines[g.AppId].Status, lines[g.AppId].Time, now));
        }
    }

    private static string? OtherDevice(Data data, Daily g) =>
        g.DeviceId is not { } id || DeviceInfoService.IsLocal(data.Devices, id, null) ? null : DeviceInfoService.GetName(data.Devices, id, isLocal: false);

    private Button GameRow(Daily g, string status, string time, long now)
    {
        var tile = AppTile.Tracked(_themes, g.AppId, g.Name, TileStyle.Mini);
        tile.Width = tile.Height = 28;
        tile.VerticalAlignment = VerticalAlignment.Center;

        var line = new StackPanel { Orientation = Orientation.Horizontal };
        if (g.Done)
        {
            var tick = Line(DailiesUi.Tick, "Brush.Accent", 10, 8, 2);
            tick.Margin = new Thickness(0, 0, 5, 0);
            line.Children.Add(tick);
        }
        line.Children.Add(Text(status, brushKey: g is { PlayingNow: true, Done: false } ? "Brush.Accent" : "Brush.TextMuted"));
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 8, 0) };
        texts.Children.Add(Text(g.Name, "Double.FontSize.Body", "Brush.Text", FontWeights.SemiBold));
        texts.Children.Add(line);

        var cells = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var c in g.Cells) cells.Children.Add(Cell(c));
        var counted = g.Cells.Count(c => c != DailyCell.Blank);
        var history = Str(DailiesStringKeys.History, g.Cells.Count(c => c is DailyCell.Done or DailyCell.CurrentDone), counted);
        cells.ToolTip = history;
        AutomationProperties.SetName(cells, history);

        var left = Text(time, "Double.FontSize.Body", DailyPhrases.IsUrgent(g, now) ? "Brush.Warning" : "Brush.Text", FontWeights.SemiBold);
        left.MinWidth = 54;
        left.Margin = new Thickness(10, 0, 0, 0);
        left.TextAlignment = TextAlignment.Right;

        var id = g.AppId;
        var row = Bare(Row(1, tile, texts, cells, left), $"{g.Name}. {status}. {Str(DailiesStringKeys.ResetsIn, time)}. {history}", () => _openGame(id));
        row.Uid = "game" + id;
        row.Height = 48;
        row.Margin = new Thickness(-5, 0, -5, 0);
        row.Padding = new Thickness(4, 0, 4, 0);
        row.MouseEnter += (_, _) => row.SetResourceReference(BackgroundProperty, "Brush.SurfaceAlt");
        row.MouseLeave += (_, _) => row.Background = System.Windows.Media.Brushes.Transparent;
        return row;
    }

    private static FrameworkElement Legend()
    {
        var parts = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (cell, text) in new[] { (DailyCell.Done, DailiesStringKeys.LegendDone), (DailyCell.Missed, DailiesStringKeys.LegendMissed), (DailyCell.CurrentLeft, DailiesStringKeys.LegendToday) })
        {
            var swatch = Cell(cell);
            swatch.Margin = new Thickness(12, 0, 5, 0);
            parts.Children.Add(swatch);
            parts.Children.Add(Small(Str(text)));
        }
        var row = Row(0, Small(Str(DailiesStringKeys.Legend)), parts);
        row.Margin = new Thickness(0, 14, 0, 0);
        return row;

        static TextBlock Small(string text)
        {
            var t = Text(text);
            t.FontSize = 10;
            return t;
        }
    }

    /// <summary>The three stat tiles, as on the App detail page.</summary>
    private sealed class Tiles
    {
        public System.Windows.Controls.Primitives.UniformGrid Panel { get; } = new() { Rows = 1, Margin = new Thickness(-4, 0, -4, 0) };

        public void Add(string label, string value)
        {
            var name = Text(label);
            name.FontSize = 10;
            var number = Text(value, "Double.FontSize.Body", "Brush.Text", FontWeights.SemiBold);
            number.Margin = new Thickness(0, 2, 0, 0);
            var texts = new StackPanel();
            texts.Children.Add(name);
            texts.Children.Add(number);
            var tile = Card(new Thickness(10, 7, 10, 7), texts);
            tile.Margin = new Thickness(4, 0, 4, 0);
            Panel.Children.Add(tile);
        }
    }
}
