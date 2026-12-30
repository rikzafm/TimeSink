using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TimeSink.Core.Settings;
using TimeSink.Core.Theming;
using TimeSink.Core.Usage;
using TimeSink.UI.Controls;
using TimeSink.UI.Services;
using static TimeSink.UI.Services.TimeText;

namespace TimeSink.UI.Views;

/// <summary>
/// The top of Today in its four arrangements (<see cref="TodayLayout"/>). Every arrangement uses the same pieces - date, total,
/// running pill, hourly chart - so a value is set once in <c>Redraw</c> whatever the layout; <see cref="Compose"/> only moves them.
/// </summary>
public partial class TodayView
{
    private TodayLayout _layout;
    private bool _chartOpen; // Timeline: the hourly chart is shown instead of the bar

    // Pieces the Classic layout does not have
    private readonly DayAxis _axis = new() { HourLabel = h => Hour(h % 24) };
    private readonly DayTimeline _localBar = new(), _otherBar = new();
    private readonly TextBlock _vs = new(), _onBoth = new(), _firstValue = new(), _longestValue = new();
    private readonly ContentControl _longestIcon = new() { Focusable = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
    private readonly StackPanel _facts = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _devices = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private StackPanel _asleep = null!;
    private Button _fold = null!;
    private System.Windows.Shapes.Path _foldGlyph = null!;

    private bool AllDevices => _live.DeviceScope == TimeSink.Core.Devices.DeviceScope.All;

    private void InitLayouts(TodayLayout layout, bool preview)
    {
        _layout = layout;
        _chartOpen = !preview && AppSettings.ForFile(_dbPath).Get(Setting.TodayChartOpen);

        var first = Fact(StringKeys.TodayFirstApp, null, _firstValue);
        first.ToolTip = TileFirstBox.ToolTip;
        first.MouseLeftButtonUp += (_, _) => { if (_result?.FirstApp is { } f) JumpToApp(f.AppId); };
        var longest = Fact(StringKeys.TodayLongest, _longestIcon, _longestValue);
        longest.ToolTip = TileLongestBox.ToolTip;
        longest.Margin = new Thickness(18, 0, 0, 0);
        longest.MouseLeftButtonUp += (_, _) => { if (_result?.Longest is { } l) JumpToApp(l.AppId); };
        _facts.Children.Add(first);
        _facts.Children.Add(longest);

        foreach (var text in new[] { _vs, _onBoth })
        {
            Themed(text, "Brush.TextMuted", 11);
            text.VerticalAlignment = VerticalAlignment.Center;
        }
        _vs.Cursor = System.Windows.Input.Cursors.Hand;
        _vs.Background = Brushes.Transparent;
        _vs.ToolTip = TileVsBox.ToolTip;
        _vs.MouseLeftButtonUp += (_, _) => ShowPreviousDay();

        // The hatched swatch and its text, taken out of the chart's legend
        _asleep = (StackPanel)LegendAsleepText.Parent;
        _asleep.VerticalAlignment = VerticalAlignment.Center;

        foreach (var bar in new[] { _localBar, _otherBar })
        {
            bar.SetResourceReference(DayTimeline.TrackBrushProperty, "Brush.BorderSoft");
            bar.SetResourceReference(DayTimeline.SelectedBrushProperty, "Brush.Accent");
            bar.ToolTip = _tip;
            ToolTipService.SetInitialShowDelay(bar, 80);
            ToolTipService.SetPlacement(bar, System.Windows.Controls.Primitives.PlacementMode.Top);
            bar.HourHovered += OnHourHovered;
            bar.HourClicked += OnHourClicked;
        }
        _localBar.SetResourceReference(DayTimeline.OnBrushProperty, "Brush.Heat3");
        _localBar.SetResourceReference(DayTimeline.NowBrushProperty, "Brush.Accent");
        _localBar.SetResourceReference(DayTimeline.AsleepBrushProperty, "Brush.TextMuted");
        foreach (var brush in new[] { DayTimeline.OnBrushProperty, DayTimeline.NowBrushProperty, DayTimeline.AsleepBrushProperty })
            _otherBar.SetResourceReference(brush, "Brush.DeviceB");

        _foldGlyph = DailiesUi.Line(DailiesUi.ChevronDown, "Brush.TextSoft", 12, 8);
        _fold = DailiesUi.Bare(_foldGlyph, "", ToggleChart);
        _fold.Width = _fold.Height = 28;
        _fold.HorizontalContentAlignment = HorizontalAlignment.Center;
        _fold.Margin = new Thickness(6, 0, -7, 0);

        TotalBlock.Background = Brushes.Transparent; // the whole number answers to the pointer
        IsVisibleChanged += (_, _) => Blink();
        Compose();
    }

    /// <summary>Another arrangement was applied in Settings, or is being previewed.</summary>
    public void SetLayout(TodayLayout layout)
    {
        if (layout == _layout) return;
        _layout = layout;
        Compose();
        if (_result is not null) Redraw();
    }

    private void ToggleChart()
    {
        _chartOpen = !_chartOpen;
        var open = _chartOpen;
        SerialWriter.Run(() => AppSettings.ForFile(_dbPath).Set(Setting.TodayChartOpen, open));
        Compose();
        if (_result is not null) Redraw();
    }

    // ---- arranging the pieces ------------------------------------------------------------------------------

    private void Compose()
    {
        HeadTop.Children.Clear();
        HeadBottom.Children.Clear();
        foreach (var piece in new FrameworkElement[] { Nav, TotalBlock, RunningPill, DeviceSummaryRow, ChartCard, Chart, Axis, LegendPanel, StatTilesGrid, _axis, _localBar, _otherBar, _vs, _onBoth, _facts, _devices, _asleep, _fold })
            Detach(piece);

        var classic = _layout == TodayLayout.Classic;
        Page.Margin = new Thickness(16, _layout is TodayLayout.Tidy or TodayLayout.Timeline ? 8 : 10, 16, 12);
        if (classic) TotalMain.SetResourceReference(TextBlock.FontSizeProperty, "Double.FontSize.Display");
        else TotalMain.FontSize = _layout == TodayLayout.Timeline ? 28 : 30;
        TotalSeconds.Margin = new Thickness(4, 0, 0, classic ? 6 : 4);
        _axis.Margin = new Thickness(0, 2, 0, 0);

        switch (_layout)
        {
            case TodayLayout.Tidy: ComposeTidy(); break;
            case TodayLayout.SideBySide: ComposeSideBySide(); break;
            case TodayLayout.Timeline: ComposeTimeline(); break;
            default: ComposeClassic(); break;
        }
        ShowScopePieces();
    }

    private void ComposeClassic()
    {
        HeadTop.Children.Add(Nav);
        HeadTop.Children.Add(Ends(TotalBlock, RunningPill, new Thickness(0, 2, 0, 6)));
        HeadTop.Children.Add(DeviceSummaryRow);
        SizeChart(62, 3);
        Chart.Margin = new Thickness(0, 0, 0, 2);
        ChartStack.Children.Add(Chart);
        ChartStack.Children.Add(Axis);
        ChartStack.Children.Add(LegendPanel);
        LegendPanel.Children.Add(_asleep);
        HeadTop.Children.Add(ChartCard);
        HeadBottom.Children.Add(StatTilesGrid);
    }

    private void ComposeTidy()
    {
        HeadTop.Children.Add(Ends(Nav, RunningPill, new Thickness(0), 24));
        HeadTop.Children.Add(Ends(TotalBlock, Either(_vs, _onBoth), new Thickness(0, 0, 0, 4), 38));
        SizeChart(52, 3);
        HeadTop.Children.Add(Chart);
        HeadTop.Children.Add(_axis);
        HeadTop.Children.Add(Ends(Either(_facts, _devices), _asleep, new Thickness(0, 6, 0, 12), 18));
    }

    private void ComposeSideBySide()
    {
        var left = new StackPanel();
        left.Children.Add(Nav);
        left.Children.Add(Ends(TotalBlock, null, new Thickness(0, 1, 0, 0), 36));
        left.Children.Add(Ends(Either(_vs, _onBoth), null, new Thickness(0), 17));

        var right = new StackPanel();
        SizeChart(56, 2);
        _axis.Margin = new Thickness(0);
        right.Children.Add(Chart);
        right.Children.Add(_axis);

        var halves = new Grid();
        halves.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 160 });
        halves.ColumnDefinitions.Add(new ColumnDefinition());
        right.Margin = new Thickness(16, 0, 0, 0);
        Grid.SetColumn(right, 1);
        halves.Children.Add(left);
        halves.Children.Add(right);
        HeadTop.Children.Add(halves);
        HeadTop.Children.Add(Ends(Either(_facts, _devices), RunningPill, new Thickness(0, 10, 0, 12), 24));
    }

    private void ComposeTimeline()
    {
        var pill = new StackPanel { Orientation = Orientation.Horizontal };
        pill.Children.Add(RunningPill);
        pill.Children.Add(_fold);
        HeadTop.Children.Add(Ends(TotalBlock, pill, new Thickness(0), 34));
        HeadTop.Children.Add(Ends(Nav, Either(_vs, _devices), new Thickness(0, 2, 0, 9), 17));
        if (_chartOpen)
        {
            SizeChart(52, 3);
            HeadTop.Children.Add(Chart);
            HeadTop.Children.Add(_axis);
            HeadTop.Children.Add(Ends(Either(_facts, _onBoth), _asleep, new Thickness(0, 6, 0, 10), 18));
        }
        else
        {
            HeadTop.Children.Add(_localBar);
            HeadTop.Children.Add(_otherBar);
            _axis.Margin = new Thickness(0, 3, 0, 10);
            HeadTop.Children.Add(_axis);
        }
        var name = Str(_chartOpen ? StringKeys.TodayChartHide : StringKeys.TodayChartShow);
        _foldGlyph.Data = Geometry.Parse(_chartOpen ? DailiesUi.ChevronUp : DailiesUi.ChevronDown);
        _fold.ToolTip = name;
        AutomationProperties.SetName(_fold, name);
    }

    private void SizeChart(double height, double gap)
    {
        Chart.Height = height;
        Chart.ColumnGap = gap;
        Chart.Margin = new Thickness(0);
    }

    /// <summary>One piece on the left and one on the right of a line; without a height the line is as tall as they are.</summary>
    private static Grid Ends(UIElement left, UIElement? right, Thickness margin, double height = double.NaN)
    {
        var line = new Grid { Margin = margin, Height = height };
        line.ColumnDefinitions.Add(new ColumnDefinition());
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.Children.Add(left);
        if (right is not null)
        {
            Grid.SetColumn(right, 1);
            line.Children.Add(right);
        }
        return line;
    }

    /// <summary>Two pieces in one place: the first shows for this PC, the second for all devices (<see cref="ShowScopePieces"/>).</summary>
    private static Grid Either(FrameworkElement thisPc, FrameworkElement allDevices)
    {
        var place = new Grid { VerticalAlignment = VerticalAlignment.Center };
        place.Children.Add(thisPc);
        place.Children.Add(allDevices);
        return place;
    }

    private void ShowScopePieces()
    {
        _vs.Visibility = _facts.Visibility = AllDevices ? Visibility.Collapsed : Visibility.Visible;
        _onBoth.Visibility = _devices.Visibility = AllDevices ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void Detach(FrameworkElement piece)
    {
        switch (piece.Parent)
        {
            case System.Windows.Controls.Panel panel: panel.Children.Remove(piece); break;
            case Decorator holder: holder.Child = null; break;
            case ContentControl host: host.Content = null; break;
        }
        Grid.SetColumn(piece, 0); // it may have stood on the right of a line
    }

    private static StackPanel Fact(string label, ContentControl? icon, TextBlock value)
    {
        var fact = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand };
        var name = Themed(new TextBlock { VerticalAlignment = VerticalAlignment.Center }, "Brush.TextMuted", 11);
        name.SetResourceReference(TextBlock.TextProperty, "Str." + char.ToUpperInvariant(label[0]) + label[1..]);
        fact.Children.Add(name);
        if (icon is not null) fact.Children.Add(icon);
        Themed(value, "Brush.Text", 13);
        value.FontWeight = FontWeights.SemiBold;
        value.Margin = new Thickness(6, 0, 0, 0);
        value.VerticalAlignment = VerticalAlignment.Center;
        fact.Children.Add(value);
        return fact;
    }

    private static TextBlock Themed(TextBlock text, string brush, double size)
    {
        text.FontSize = size;
        text.SetResourceReference(TextBlock.ForegroundProperty, brush);
        text.SetResourceReference(TextBlock.FontFamilyProperty, "FontFamily.Ui");
        return text;
    }

    // ---- filling them --------------------------------------------------------------------------------------

    /// <summary>The values only the newer layouts show. <c>Redraw</c> sets the shared ones.</summary>
    private void RedrawLayout(TodayResult r)
    {
        ShowScopePieces();
        TotalBlock.ToolTip = Str(AllDevices ? StringKeys.TodayUptimeAll : StringKeys.TodayUptime);

        _vs.Inlines.Clear();
        var delta = new System.Windows.Documents.Run(TileVs.Text) { FontWeight = FontWeights.SemiBold };
        delta.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, r.UptimeVsYesterdaySeconds >= 0 ? "Brush.Accent" : "Brush.Warning");
        _vs.Inlines.Add(delta);
        _vs.Inlines.Add(" " + Str(StringKeys.TodayVsYesterday));

        _firstValue.Text = TileFirst.Text;
        _longestValue.Text = r.Longest is { } l ? UsageText.HoursMinutes(l.Seconds) : Str(StringKeys.TileNone);
        _longestIcon.Content = r.Longest is { } app ? AppIcons.Icon(app.AppId, 14) : null;
        _longestIcon.Visibility = _longestIcon.Content is null ? Visibility.Collapsed : Visibility.Visible;

        _onBoth.Text = r.OnBothSeconds > 0 ? Str(StringKeys.SummaryOnBoth, UsageText.HoursMinutes(r.OnBothSeconds)) : "";
        RedrawDevices(r);
        RedrawBars(r);
        Blink();
    }

    private void RedrawDevices(TodayResult r)
    {
        _devices.Children.Clear();
        if (!AllDevices || r.DeviceUptimes is not { Count: > 0 } uptimes) return;
        foreach (var (id, up) in uptimes.OrderByDescending(u => IsLocalDevice(u.Key)))
        {
            var local = IsLocalDevice(id);
            var item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(_devices.Children.Count > 0 ? 12 : 0, 0, 0, 0) };
            item.Children.Add(new DeviceMarker { IsLocal = local, Width = 7, Height = 7, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
            item.Children.Add(Themed(new TextBlock { Text = DeviceText(id, local, up), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 200, TextTrimming = TextTrimming.CharacterEllipsis }, "Brush.TextSoft", 11));
            _devices.Children.Add(item);
        }
    }

    /// <summary>"Mac 2h 10m · off 05:00"</summary>
    private string DeviceText(string id, bool local, DeviceUptime up) =>
        $"{GetDeviceName(id, local)} {UsageText.HoursMinutes(up.UptimeSeconds)}" + ((_day is not null || !up.IsLive) && up.LastActiveUtc is { } last ? $" · off {Clock(last)}" : "");

    private void RedrawBars(TodayResult r)
    {
        var other = r.DeviceIntervals?.Where(d => !IsLocalDevice(d.Key)).ToList() ?? [];
        var two = AllDevices && other.Count > 0;
        _localBar.Height = _otherBar.Height = two ? 4 : 8;
        _otherBar.Margin = new Thickness(0, 2, 0, 0);
        _otherBar.Visibility = two ? Visibility.Visible : Visibility.Collapsed;
        _otherBar.On = Spans(r, other.SelectMany(d => d.Value));
        _otherBar.Asleep = Naps(r, id => !IsLocalDevice(id));
        _localBar.Asleep = Naps(r, id => !two || IsLocalDevice(id));
        MoveNow(r, r.NowUtc);
    }

    private static List<(double, double)> Spans(TodayResult r, IEnumerable<UptimeInterval> on) =>
        on.Select(i => (r.DayFraction(i.StartUtc), i.EndUtc >= r.DayEndUtc ? 1 : r.DayFraction(i.EndUtc))).ToList();

    private static List<(double, double)> Naps(TodayResult r, Func<string?, bool> of) =>
        r.SleepBands.Where(b => of(b.DeviceId)).Select(b => (r.DayFraction(b.StartUtc), b.EndUtc >= r.DayEndUtc ? 1 : r.DayFraction(b.EndUtc))).ToList();

    /// <summary>Per-second: this PC's bar grows to now, and the time under it moves along.</summary>
    private void MoveNow(TodayResult r, long nowUtc)
    {
        var live = _day is null;
        var bar = _layout == TodayLayout.Timeline && !_chartOpen;
        _axis.NowFraction = live && bar ? r.DayFraction(nowUtc) : 0;
        _axis.NowLabel = live && bar ? Clock(nowUtc) : "";
        if (!bar) return;
        var on = AllDevices && r.DeviceIntervals is { Count: > 1 } byDevice
            ? byDevice.Where(d => IsLocalDevice(d.Key)).SelectMany(d => d.Value)
            : r.UptimeIntervals ?? [];
        if (live && !r.GamesOnly) on = on.Select(i => i.EndUtc >= r.NowUtc ? i with { EndUtc = Math.Max(i.EndUtc, nowUtc) } : i);
        _localBar.On = Spans(r, on);
        _localBar.NowFrom = live ? TimeText.Local(nowUtc).Hour / 24.0 : 1;
    }

    // ---- the running dot -----------------------------------------------------------------------------------

    private bool _blinking;

    /// <summary>
    /// The dot of the running pill blinks and sends out a ring while something runs. Only while the flyout is really on screen: a
    /// warm standby window stays idle. It stands still when Windows' animation effects are off.
    /// </summary>
    private void Blink()
    {
        var on = _driver is { Started: true } && IsVisible && _day is null && _result is { RunningCount: > 0 } && SystemParameters.ClientAreaAnimation
            && Window.GetWindow(this) is not FlyoutWindow { IsRevealed: false };
        if (on == _blinking) return;
        _blinking = on;
        if (RunningRing.RenderTransform is not ScaleTransform { IsFrozen: false }) RunningRing.RenderTransform = new ScaleTransform(1, 1);
        var ring = (ScaleTransform)RunningRing.RenderTransform;
        RunningDot.BeginAnimation(OpacityProperty, on ? Pulse((0, 1), (0.45, 1), (0.7, 0.3), (0.85, 0.3), (1, 1)) : null);
        RunningRing.BeginAnimation(OpacityProperty, on ? Pulse((0, 0.7), (0.7, 0), (1, 0)) : null);
        ring.BeginAnimation(ScaleTransform.ScaleXProperty, on ? Pulse((0, 0.55), (0.7, 1.5), (1, 1.5)) : null);
        ring.BeginAnimation(ScaleTransform.ScaleYProperty, on ? Pulse((0, 0.55), (0.7, 1.5), (1, 1.5)) : null);
    }

    private static DoubleAnimationUsingKeyFrames Pulse(params (double At, double Value)[] frames)
    {
        var pulse = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(1.6), RepeatBehavior = RepeatBehavior.Forever };
        foreach (var (at, value) in frames) pulse.KeyFrames.Add(new LinearDoubleKeyFrame(value, KeyTime.FromPercent(at)));
        Timeline.SetDesiredFrameRate(pulse, 20); // enough for a dot, and a third of the work
        return pulse;
    }
}
