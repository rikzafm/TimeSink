using System.Windows;
using System.Windows.Media;

namespace TimeSink.UI.Controls;

/// <summary>
/// The TimeSink title: "Time" stands level, each letter of "Sink" is a step lower and a step darker. Drawn from fixed outlines,
/// so it needs no font. The colours of "Sink" are worked out from the accent, so every accent and the light theme work.
/// </summary>
public sealed class Wordmark : FrameworkElement
{
    private const double NaturalWidth = 83, NaturalHeight = 21, Baseline = 14;

    // One outline per letter, the baseline at 0 and the steps of "Sink" already in it. The Mac app has the same (TitleMark.swift).
    private static readonly Geometry[] Letters = new[]
    {
        "M7.55 -9.55V0H3.77V-9.55H0.27V-12.5H11.09V-9.55Z",
        "M16.28 -11.33Q16.28 -10.55 15.71 -10.06Q15.14 -9.57 14.2 -9.57Q13.3 -9.57 12.72 -10.08Q12.14 -10.58 12.14 -11.33Q12.14 -12.1 12.7 -12.57Q13.26 -13.05 14.2 -13.05Q15.14 -13.05 15.71 -12.57Q16.28 -12.1 16.28 -11.33ZM12.35 0V-8.93H16.06V0Z",
        "M29.52 0V-5.14Q29.52 -5.79 29.29 -6.11Q29.06 -6.42 28.54 -6.42Q28.02 -6.42 27.74 -6.04Q27.45 -5.65 27.45 -4.96V0H23.74V-5.06Q23.74 -6.42 22.8 -6.42Q22.24 -6.42 21.95 -6.03Q21.66 -5.63 21.66 -4.89V0H17.95V-8.93H21.66V-7.51H21.7Q21.91 -7.89 22.36 -8.28Q22.82 -8.66 23.4 -8.9Q23.97 -9.14 24.64 -9.14Q25.59 -9.14 26.24 -8.77Q26.89 -8.39 27.33 -7.58Q27.8 -8.33 28.58 -8.74Q29.37 -9.14 30.33 -9.14Q31.73 -9.14 32.48 -8.23Q33.23 -7.31 33.23 -5.59V0Z",
        "M38.21 -3.41Q38.31 -2.83 38.87 -2.51Q39.44 -2.18 40.37 -2.18Q41.67 -2.18 42.83 -2.68V-0.32Q41.48 0.22 39.55 0.22Q37.22 0.22 35.92 -0.98Q34.62 -2.17 34.62 -4.26Q34.62 -5.7 35.19 -6.8Q35.76 -7.9 36.88 -8.52Q38 -9.14 39.35 -9.14Q40.74 -9.14 41.72 -8.6Q42.71 -8.06 43.22 -7.09Q43.73 -6.11 43.73 -4.8V-3.41ZM40.44 -5.35Q40.44 -6.9 39.33 -6.9Q38.87 -6.9 38.56 -6.47Q38.24 -6.05 38.19 -5.35Z",
        "M54.13 -2.78Q54.13 -1.54 53.46 -0.61Q52.8 0.31 51.59 0.76Q50.39 1.22 48.7 1.22Q46.74 1.22 45.11 0.56V-2.87Q45.89 -2.29 46.84 -1.94Q47.79 -1.59 48.61 -1.59Q49.23 -1.59 49.57 -1.81Q49.91 -2.03 49.91 -2.46Q49.91 -2.77 49.74 -3Q49.57 -3.23 49.23 -3.43Q48.88 -3.63 47.95 -3.98Q44.93 -5.14 44.93 -7.73Q44.93 -9.54 46.31 -10.62Q47.69 -11.71 50.01 -11.71Q50.66 -11.71 51.21 -11.66Q51.76 -11.6 52.21 -11.53Q52.66 -11.45 53.47 -11.23V-8.05Q51.89 -8.91 50.37 -8.91Q49.74 -8.91 49.35 -8.68Q48.97 -8.44 48.97 -8.03Q48.97 -7.64 49.28 -7.38Q49.59 -7.12 50.57 -6.71Q52.52 -5.93 53.32 -5Q54.13 -4.06 54.13 -2.78Z",
        "M59.35 -9.13Q59.35 -8.35 58.78 -7.86Q58.21 -7.37 57.27 -7.37Q56.37 -7.37 55.79 -7.88Q55.21 -8.38 55.21 -9.13Q55.21 -9.9 55.77 -10.37Q56.33 -10.85 57.27 -10.85Q58.21 -10.85 58.78 -10.37Q59.35 -9.9 59.35 -9.13ZM55.42 2.2V-6.73H59.13V2.2Z",
        "M66.8 3.6V-1.27Q66.8 -2.1 66.56 -2.46Q66.31 -2.82 65.75 -2.82Q65.27 -2.82 65 -2.45Q64.73 -2.07 64.73 -1.49V3.6H61.02V-5.33H64.73V-3.93H64.76Q65.21 -4.7 65.96 -5.12Q66.71 -5.54 67.59 -5.54Q70.52 -5.54 70.52 -1.85V3.6Z",
        "M78.03 5.2 76.04 0.61H76.01V5.2H72.29V-8.01H76.01V0.47H76.04L77.84 -3.73H82.03L79.61 0.36L82.17 5.2Z",
    }.Select(d => { var g = Geometry.Parse(d); g.Freeze(); return g; }).ToArray();

    private static readonly double[] Depth = [0, 0.31, 0.65, 1];

    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(nameof(Scale), typeof(double), typeof(Wordmark),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly DependencyProperty TextBrushProperty = Ink("TextBrush"), TopBrushProperty = Ink("TopBrush");

    private static DependencyProperty Ink(string name) => DependencyProperty.Register(name, typeof(Brush), typeof(Wordmark),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Scale { get => (double)GetValue(ScaleProperty); set => SetValue(ScaleProperty, value); }

    public Wordmark()
    {
        SnapsToDevicePixels = false;
        UseLayoutRounding = false;
        SetResourceReference(TextBrushProperty, "Brush.Text");
        SetResourceReference(TopBrushProperty, "Brush.Accent");
        SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty, "Str.AppName");
    }

    protected override Size MeasureOverride(Size available) => new(NaturalWidth * Scale, NaturalHeight * Scale);

    protected override void OnRender(DrawingContext dc)
    {
        if (GetValue(TextBrushProperty) is not Brush text || GetValue(TopBrushProperty) is not SolidColorBrush top) return;
        var deep = Deep(top.Color);
        dc.PushTransform(new ScaleTransform(Scale, Scale));
        dc.PushTransform(new TranslateTransform(0, Baseline));
        for (var i = 0; i < Letters.Length; i++)
            dc.DrawGeometry(i < 4 ? text : new SolidColorBrush(Mix(top.Color, deep, Depth[i - 4])), null, Letters[i]);
        dc.Pop();
        dc.Pop();
    }

    /// <summary>The accent as it looks at the bottom: darker and a little richer (lime #c6f26b becomes #7fac33).</summary>
    private static Color Deep(Color c)
    {
        static byte Sink(byte v) => (byte)Math.Round(255 * 0.73 * Math.Pow(v / 255.0, 1.5));
        return Color.FromRgb(Sink(c.R), Sink(c.G), Sink(c.B));
    }

    private static Color Mix(Color a, Color b, double t) =>
        Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
