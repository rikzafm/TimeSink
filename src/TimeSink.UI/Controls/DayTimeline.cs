using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace TimeSink.UI.Controls;

/// <summary>
/// One device's day as a slim 24-hour bar (Timeline layout): on in one colour, the running hour in another, asleep hatched.
/// Answers to the pointer by hour, like <see cref="HourlyBars"/>. It lines up with the session strips under the apps.
/// </summary>
public sealed class DayTimeline : FrameworkElement
{
    private const double Slop = 4; // the bar is a few pixels tall: the pointer may miss it by this much

    private static DependencyProperty Reg<T>(string name, T def = default!) =>
        DependencyProperty.Register(name, typeof(T), typeof(DayTimeline), new FrameworkPropertyMetadata(def, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty OnProperty = Reg<IReadOnlyList<(double Start, double End)>?>(nameof(On));
    public static readonly DependencyProperty AsleepProperty = Reg<IReadOnlyList<(double Start, double End)>?>(nameof(Asleep));
    public static readonly DependencyProperty NowFromProperty = Reg(nameof(NowFrom), 1.0);
    public static readonly DependencyProperty SelectedHourProperty = Reg(nameof(SelectedHour), -1);
    private static readonly DependencyProperty HoveredHourProperty = Reg("HoveredHour", -1);
    public static readonly DependencyProperty OnBrushProperty = Reg<Brush?>(nameof(OnBrush));
    public static readonly DependencyProperty NowBrushProperty = Reg<Brush?>(nameof(NowBrush));
    public static readonly DependencyProperty AsleepBrushProperty = Reg<Brush?>(nameof(AsleepBrush));
    public static readonly DependencyProperty TrackBrushProperty = Reg<Brush?>(nameof(TrackBrush));
    public static readonly DependencyProperty SelectedBrushProperty = Reg<Brush?>(nameof(SelectedBrush));

    /// <summary>When the device was on, as fractions of the day.</summary>
    public IReadOnlyList<(double Start, double End)>? On { get => (IReadOnlyList<(double, double)>?)GetValue(OnProperty); set => SetValue(OnProperty, value); }
    public IReadOnlyList<(double Start, double End)>? Asleep { get => (IReadOnlyList<(double, double)>?)GetValue(AsleepProperty); set => SetValue(AsleepProperty, value); }

    /// <summary>Time on from here is drawn in <see cref="NowBrush"/>: the start of the running hour, 1 for none.</summary>
    public double NowFrom { get => (double)GetValue(NowFromProperty); set => SetValue(NowFromProperty, value); }
    public int SelectedHour { get => (int)GetValue(SelectedHourProperty); set => SetValue(SelectedHourProperty, value); }
    public Brush? OnBrush { get => (Brush?)GetValue(OnBrushProperty); set => SetValue(OnBrushProperty, value); }
    public Brush? NowBrush { get => (Brush?)GetValue(NowBrushProperty); set => SetValue(NowBrushProperty, value); }
    public Brush? AsleepBrush { get => (Brush?)GetValue(AsleepBrushProperty); set => SetValue(AsleepBrushProperty, value); }
    public Brush? TrackBrush { get => (Brush?)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public Brush? SelectedBrush { get => (Brush?)GetValue(SelectedBrushProperty); set => SetValue(SelectedBrushProperty, value); }

    public event Action<int, Point>? HourHovered;
    public event Action<int>? HourClicked;

    public DayTimeline() => Cursor = Cursors.Hand;

    private int HourAt(Point p) => ActualWidth <= 0 || p.X < 0 || p.X >= ActualWidth ? -1 : Math.Clamp((int)(p.X / ActualWidth * 24), 0, 23);

    protected override HitTestResult? HitTestCore(PointHitTestParameters hit)
    {
        var p = hit.HitPoint;
        return p.X >= 0 && p.X <= ActualWidth && p.Y >= -Slop && p.Y <= ActualHeight + Slop ? new PointHitTestResult(this, p) : null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = e.GetPosition(this);
        var h = HourAt(p);
        SetValue(HoveredHourProperty, h);
        HourHovered?.Invoke(h, p);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        SetValue(HoveredHourProperty, -1);
        HourHovered?.Invoke(-1, default);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (HourAt(e.GetPosition(this)) is >= 0 and var h) HourClicked?.Invoke(h);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        if (w <= 0 || h <= 0) return;
        ChartSupport.HitArea(dc, w, h);
        var clip = new RectangleGeometry(new Rect(0, 0, w, h), h / 2, h / 2);
        clip.Freeze();
        dc.PushClip(clip);
        dc.DrawRectangle(TrackBrush, null, new Rect(0, 0, w, h));
        foreach (var (a, b) in Asleep ?? []) Hatch(dc, Span(a, b));
        foreach (var (a, b) in On ?? [])
        {
            if (Math.Min(b, NowFrom) > a) dc.DrawRectangle(OnBrush, null, Span(a, Math.Min(b, NowFrom)));
            if (b > Math.Max(a, NowFrom)) dc.DrawRectangle(NowBrush, null, Span(Math.Max(a, NowFrom), b));
        }
        dc.Pop();

        var hover = (int)GetValue(HoveredHourProperty);
        if (hover >= 0 && hover != SelectedHour) Outline(dc, hover, 0.45);
        if (SelectedHour >= 0) Outline(dc, SelectedHour, 1);

        Rect Span(double a, double b)
        {
            var x = Math.Clamp(a, 0, 1) * w;
            return new Rect(x, 0, Math.Max(1, Math.Clamp(b, 0, 1) * w - x), h);
        }
    }

    private void Hatch(DrawingContext dc, Rect r)
    {
        if (AsleepBrush is null) return;
        var pen = new Pen(AsleepBrush, 1.2);
        pen.Freeze();
        dc.PushClip(new RectangleGeometry(r));
        for (var x = r.Left - r.Height; x < r.Right; x += 3) dc.DrawLine(pen, new Point(x, r.Bottom), new Point(x + r.Height, r.Top));
        dc.Pop();
    }

    private void Outline(DrawingContext dc, int hour, double opacity)
    {
        if (SelectedBrush is null) return;
        dc.PushOpacity(opacity);
        dc.DrawRoundedRectangle(null, new Pen(SelectedBrush, 1.5), new Rect(hour / 24.0 * ActualWidth, -2, ActualWidth / 24, ActualHeight + 4), 2, 2);
        dc.Pop();
    }
}

/// <summary>The hours under a day's chart: each label centred on its hour, the ends flush, and one that would touch another left out.</summary>
public sealed class DayAxis : FrameworkElement
{
    private const double FontSize = 10, Clearance = 4;

    private static DependencyProperty Reg<T>(string name, T def = default!) =>
        DependencyProperty.Register(name, typeof(T), typeof(DayAxis), new FrameworkPropertyMetadata(def, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty NowFractionProperty = Reg(nameof(NowFraction), 0.0);
    public static readonly DependencyProperty NowLabelProperty = Reg(nameof(NowLabel), "");
    private static readonly DependencyProperty LabelBrushProperty = Reg<Brush?>("LabelBrush"), NowBrushProperty = Reg<Brush?>("NowBrush");
    private static readonly DependencyProperty LabelFontProperty = Reg<FontFamily?>("LabelFont");

    /// <summary>Where the current time is written among the hours; 0 for not at all.</summary>
    public double NowFraction { get => (double)GetValue(NowFractionProperty); set => SetValue(NowFractionProperty, value); }
    public string NowLabel { get => (string)GetValue(NowLabelProperty); set => SetValue(NowLabelProperty, value); }

    /// <summary>Text of an hour from 0 to 24.</summary>
    public Func<int, string> HourLabel { get; init; } = h => h.ToString();

    public DayAxis()
    {
        Height = 14;
        SetResourceReference(LabelBrushProperty, "Brush.TextMuted");
        SetResourceReference(NowBrushProperty, "Brush.Accent");
        SetResourceReference(LabelFontProperty, "FontFamily.Numbers");
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        if (w <= 0) return;
        var taken = new List<(double From, double To)>();
        if (NowFraction > 0 && NowLabel.Length > 0) Draw(NowFraction, NowLabel, true);
        foreach (var hour in new[] { 0, 24, 12, 6, 18 }) Draw(hour / 24.0, HourLabel(hour), false);

        void Draw(double at, string label, bool now)
        {
            var t = ChartSupport.Text(this, label, (FontFamily?)GetValue(LabelFontProperty), FontSize, (Brush?)GetValue(now ? NowBrushProperty : LabelBrushProperty), now ? FontWeights.Bold : FontWeights.Normal);
            var x = Math.Clamp(at * w - t.Width / 2, 0, Math.Max(0, w - t.Width));
            if (taken.Any(s => x < s.To + Clearance && x + t.Width > s.From - Clearance)) return;
            taken.Add((x, x + t.Width));
            dc.DrawText(t, new Point(x, (ActualHeight - t.Height) / 2));
        }
    }
}
