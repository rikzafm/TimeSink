using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using TimeSink.Core.Apps;
using TimeSink.Core.Dailies;
using TimeSink.Core.Settings;
using TimeSink.Core.Theming;
using TimeSink.UI.Controls;
using TimeSink.UI.Services;
using TimeSink.UI.Theming;
using static TimeSink.UI.Controls.DailiesUi;
using static TimeSink.UI.Services.TimeText;

namespace TimeSink.UI.Views;

/// <summary>
/// The Dailies card on Today and, for Gacha games never set up, the setup card under it (boards Main and CardStates). Core
/// decides what they say (<see cref="DailiesCard"/>, <see cref="DailyPhrases"/>); this draws it. The countdown moves with
/// <see cref="Tick"/> and needs no new query; what is typed into the setup card survives every refresh.
/// </summary>
internal sealed class DailiesCardView : StackPanel
{
    private const int MaxRows = 4;

    private readonly string _dbPath;
    private readonly ThemeService _themes;
    private readonly Action _changed, _openScreen;
    private readonly AppCatalogue _catalogue;
    private readonly ContentControl _card = new() { Focusable = false }, _setup = new() { Focusable = false };
    private readonly Dictionary<long, string> _typed = new(); // setup card: what stands in each game's field

    private DailiesCard _data = DailiesCard.Nothing;
    private Func<string?, string?> _otherDevice = _ => null;
    private bool? _folded; // set once the user folds here, so a query that ran before the write cannot undo it
    private string _cardKey = "", _setupKey = "";
    private TextBlock? _timer; // the countdown, moved every second without rebuilding the card

    public DailiesCardView(string dbPath, ThemeService themes, Action changed, Action openScreen)
    {
        _dbPath = dbPath;
        _themes = themes;
        _changed = changed;
        _openScreen = openScreen;
        _catalogue = new AppCatalogue(dbPath, Win32Desktop.Instance, AppIcons.Source(dbPath));
        Children.Add(_card);
        Children.Add(_setup);
        Visibility = Visibility.Collapsed;
    }

    /// <summary>Shows <paramref name="data"/>, or nothing when it is null (a past day).</summary>
    /// <param name="otherDevice">The short name of a device that is not this one; null for this one.</param>
    public void Update(DailiesCard? data, long nowUtc, Func<string?, string?> otherDevice)
    {
        _data = data ?? DailiesCard.Nothing;
        _otherDevice = otherDevice;
        Visibility = _data.Dailies.Count + _data.Setup.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AppIcons.Load(_dbPath, _data.Dailies.Left.Take(MaxRows).Select(d => d.AppId).Concat(_data.Setup.Select(g => g.AppId)));
        RenderCard(nowUtc);
        RenderSetup();
    }

    /// <summary>Moves the countdown. True when a reset has passed since the last query, so the data must be read again.</summary>
    public bool Tick(long nowUtc)
    {
        if (_data.Dailies.Count == 0) return false;
        if (_data.Dailies.Left.Concat(_data.Dailies.Done).Any(d => d.NextResetUtc <= nowUtc)) return true;
        RenderCard(nowUtc);
        return false;
    }

    // ---- the Dailies card ----------------------------------------------------------------------------------

    private void RenderCard(long now)
    {
        var d = _data.Dailies;
        if (d.Count == 0) { _card.Content = null; _cardKey = ""; _timer = null; return; }

        var allDone = d.Left.Count == 0;
        var folded = !allDone && (_folded ?? _data.Folded);
        var urgent = !allDone && DailyPhrases.IsUrgent(d.Left[0], now);
        var title = Str(DailyPhrases.Headline(d));
        var timer = DailyPhrases.Timer(d, now);
        var rows = folded ? [] : d.Left.Take(MaxRows).Select(g => (Game: g, Status: Str(DailyPhrases.Status(g, now, TimeZoneInfo.Local, Clock)), Time: ResetTime.Countdown(g.NextResetUtc - now))).ToList();
        var done = folded || allDone ? "" : string.Join(", ", d.Done.Select(g => _otherDevice(g.DeviceId) is { } other ? Str(DailiesStringKeys.OnDevice, g.Name, other) : g.Name));

        var key = string.Join('\n', rows.Select(r => $"{r.Game.AppId} {r.Game.Name} {r.Status} {r.Time} {AppIcons.Get(r.Game.AppId) is not null}").Prepend($"{title} {folded} {urgent} {d.Left.Count} {done}"));
        if (key == _cardKey) { if (_timer is not null) _timer.Text = timer; return; } // only the seconds moved
        _cardKey = key;

        var headline = Text(title, brushKey: "Brush.Text", weight: FontWeights.Bold);
        headline.Margin = new Thickness(8, 0, 6, 0);
        var trailing = _timer = Text(timer, "Double.FontSize.Body", urgent ? "Brush.Warning" : "Brush.TextSoft", FontWeights.SemiBold);
        trailing.SetResourceReference(TextBlock.FontFamilyProperty, "FontFamily.Numbers");
        System.Windows.Documents.Typography.SetNumeralAlignment(trailing, FontNumeralAlignment.Tabular); // the digits do not jump
        trailing.ToolTip = Str(DailiesStringKeys.NextReset);
        trailing.HorizontalAlignment = HorizontalAlignment.Right;
        trailing.Margin = new Thickness(8, 0, 2, 0);
        var open = Bare(Row(3, new QuestMarker(allDone), headline, Line(ChevronRight, "Brush.TextMuted", 6, 10), trailing), $"{title}. {Str(DailiesStringKeys.OpenScreen)}", _openScreen);
        open.Uid = "open";
        open.Height = 28;
        open.Margin = new Thickness(-3, -2, 0, -2);
        open.Padding = new Thickness(2, 0, 0, 0);

        var body = new StackPanel();
        if (allDone) body.Children.Add(open);
        else
        {
            var foldName = Str(folded ? DailiesStringKeys.Unfold : DailiesStringKeys.Fold);
            var fold = Bare(Line(folded ? ChevronDown : ChevronUp, "Brush.TextSoft", 12, 8), foldName, () => SetFolded(!folded, now));
            fold.Uid = "fold";
            fold.ToolTip = foldName;
            fold.Width = fold.Height = 28;
            fold.HorizontalContentAlignment = HorizontalAlignment.Center;
            fold.Margin = new Thickness(4, -3, -7, -3);
            body.Children.Add(Row(0, open, fold));
        }

        foreach (var (game, status, time) in rows)
        {
            var tile = AppTile.Tracked(_themes, game.AppId, game.Name, TileStyle.Mini);
            tile.VerticalAlignment = VerticalAlignment.Center;
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 8, 0) };
            texts.Children.Add(Text(game.Name, "Double.FontSize.Body", "Brush.Text", FontWeights.SemiBold));
            texts.Children.Add(Text(status, brushKey: game.PlayingNow ? "Brush.Accent" : "Brush.TextMuted"));
            body.Children.Add(Ruled(Row(1, tile, texts, Text(time, "Double.FontSize.Body", DailyPhrases.IsUrgent(game, now) ? "Brush.Warning" : "Brush.Text", FontWeights.SemiBold)), 6, 7));
        }
        if (!folded && d.Left.Count > MaxRows)
        {
            var text = Str(DailiesStringKeys.More, d.Left.Count - MaxRows);
            var more = Bare(Text(text), $"{text}. {Str(DailiesStringKeys.OpenScreen)}", _openScreen);
            more.Uid = "more";
            more.HorizontalAlignment = HorizontalAlignment.Left;
            more.Margin = new Thickness(-3, 0, 0, 0);
            more.Padding = new Thickness(2, 1, 2, 1);
            body.Children.Add(Ruled(more, 6, 4));
        }
        if (done.Length > 0)
        {
            var names = Text(done);
            names.TextWrapping = TextWrapping.Wrap;
            names.Margin = new Thickness(6, 0, 0, 0);
            var tick = Line(DailiesUi.Tick, "Brush.Accent", 10, 8, 2);
            tick.VerticalAlignment = VerticalAlignment.Top;
            tick.Margin = new Thickness(0, 4, 0, 0);
            body.Children.Add(Ruled(Row(1, tick, names), 7, 7));
        }

        var card = Card(new Thickness(12, 8, 12, 8), body);
        if (urgent) card.SetResourceReference(Border.BorderBrushProperty, "Brush.Warning");
        card.Margin = new Thickness(0, 0, 0, 10);
        AutomationProperties.SetName(card, Str(DailiesStringKeys.Title));
        Swap(_card, card);
    }

    private void SetFolded(bool folded, long now)
    {
        _folded = folded;
        var path = _dbPath;
        SerialWriter.Run(() => AppSettings.ForFile(path).Set(Setting.DailiesFolded, folded));
        RenderCard(now);
    }

    /// <summary>Replaces what a host shows and gives the keyboard focus back to the control that had it.</summary>
    private static void Swap(ContentControl host, FrameworkElement content)
    {
        var focused = host.IsKeyboardFocusWithin && Keyboard.FocusedElement is UIElement e ? e.Uid : "";
        host.Content = content;
        if (focused.Length > 0)
            host.Dispatcher.BeginInvoke(() => Find(content, focused)?.Focus(), DispatcherPriority.Loaded);
    }

    private static UIElement? Find(DependencyObject root, string uid)
    {
        if (root is UIElement { Uid: var id } e && id == uid) return e;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            if (Find(child, uid) is { } found) return found;
        return null;
    }

    // ---- the setup card ------------------------------------------------------------------------------------

    private void RenderSetup()
    {
        var games = _data.Setup;
        var key = string.Join('\n', games.Select(g => $"{g.AppId} {g.Name} {AppIcons.Get(g.AppId) is not null}"));
        if (key == _setupKey) return;
        _setupKey = key;
        if (games.Count == 0) { _setup.Content = null; _typed.Clear(); return; }

        var one = games.Count == 1;
        var headline = Text(one ? Str(DailiesStringKeys.SetupOne, games[0].Name) : Str(DailiesStringKeys.SetupMany, games.Count), brushKey: "Brush.Text", weight: FontWeights.Bold);
        headline.Margin = new Thickness(8, 0, 0, 0);
        var hint = Text(Str(one ? DailiesStringKeys.SetupBodyOne : DailiesStringKeys.SetupBody));
        hint.TextWrapping = TextWrapping.Wrap;
        hint.Margin = new Thickness(0, 3, 0, 0);
        var body = new StackPanel();
        body.Children.Add(Row(1, new QuestMarker(false), headline));
        body.Children.Add(hint);

        var fields = new List<(long AppId, ResetTimeBox Box)>();
        var track = Push(Str(DailiesStringKeys.SetupTrack), primary: true, () => Store(fields));
        void Check() => Enable(track, fields.Any(f => f.Box.Typed is not null) && !fields.Any(f => f.Box.Invalid));
        foreach (var game in games)
        {
            var id = game.AppId;
            var box = new ResetTimeBox { AllowEmpty = true, Width = 78, Height = 26, Text = _typed.GetValueOrDefault(id, ""), Uid = "field" + id };
            AutomationProperties.SetName(box, Str(DailiesStringKeys.SetupField, game.Name));
            var placeholder = Text(Str(DailiesStringKeys.SetupPlaceholder), "Double.FontSize.Body");
            placeholder.HorizontalAlignment = HorizontalAlignment.Center;
            placeholder.IsHitTestVisible = false;
            void Hint() => placeholder.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            box.TextChanged += (_, _) => { _typed[id] = box.Text; Hint(); Check(); };
            Hint();
            fields.Add((id, box));

            var tile = AppTile.Tracked(_themes, id, game.Name, TileStyle.Mini);
            tile.VerticalAlignment = VerticalAlignment.Center;
            var name = Text(game.Name, "Double.FontSize.Body", "Brush.Text", FontWeights.SemiBold);
            name.Margin = new Thickness(10, 0, 8, 0);
            var stack = new Grid();
            stack.Children.Add(placeholder);
            stack.Children.Add(box);
            body.Children.Add(Ruled(Row(1, tile, name, Field(box, stack)), 6, 6));
        }
        Check();

        var notNow = Push(Str(DailiesStringKeys.SetupNotNow), primary: false, () => Skip(games.Select(g => g.AppId).ToList()));
        notNow.Margin = new Thickness(0, 0, 6, 0);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(notNow);
        buttons.Children.Add(track);
        body.Children.Add(Ruled(buttons, 6, 8));

        var card = Card(new Thickness(12, 10, 12, 10), body);
        card.Margin = new Thickness(0, 0, 0, 10);
        AutomationProperties.SetName(card, headline.Text);
        Swap(_setup, card);
    }

    private void Store(List<(long AppId, ResetTimeBox Box)> fields)
    {
        var blank = new List<long>();
        foreach (var (id, box) in fields)
        {
            if (box.Typed is not { } minute) blank.Add(id);
            else if (_catalogue.ApplyChange(AppChange.SetDaily(id, new DailySetup(true, minute))) != CatalogueOutcome.Done) return; // busy: the card stays, so the user can try again
        }
        Skip(blank);
    }

    private void Skip(List<long> ids)
    {
        if (ids.Count > 0) DailiesCard.Skip(_dbPath, ids);
        _changed();
    }
}
