using System.Windows;
using System.Windows.Media;

namespace TimeSink.UI.Controls;

/// <summary>
/// The Dailies card's logo: a 12 x 12 pixel drawing, an exclamation mark while Dailies are left and a tick when all are done
/// (design/dailies/README.md). Every cell is the same whole number of device pixels with no anti-aliasing, so it stays crisp
/// at any scaling. Its three tones come from one theme colour.
/// </summary>
internal sealed class QuestMarker : FrameworkElement
{
    private const int Cells = 12;

    // a = light, b = base, c = dark, . = empty
    private static readonly string[] LeftMap =
    [
        "....aaaa....", "...abbbbc...", "...abbbbc...", "...abbbbc...", "...abbbbc...", "....abbc....",
        "....abbc....", ".....bc.....", "............", "....abbc....", "....abbc....", ".....cc.....",
    ];

    private static readonly string[] DoneMap =
    [
        "............", "..........ab", ".........abb", "........abbc", "ab.....abbc.", "abb...abbc..",
        ".abb.abbc...", "..abbbbc....", "...abbc.....", "....bc......", "............", "............",
    ];

    public static readonly DependencyProperty BaseBrushProperty = DependencyProperty.Register(
        nameof(BaseBrush), typeof(Brush), typeof(QuestMarker), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly bool _done;

    public QuestMarker(bool done)
    {
        _done = done;
        Width = Height = 24;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        SetResourceReference(BaseBrushProperty, done ? "Brush.Accent" : "Brush.Warning");
    }

    public Brush? BaseBrush
    {
        get => (Brush?)GetValue(BaseBrushProperty);
        set => SetValue(BaseBrushProperty, value);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (BaseBrush is not SolidColorBrush { Color: var color }) return;
        var tones = new Dictionary<char, Brush> { ['a'] = Mix(color, Colors.White, 0.5), ['b'] = Mix(color, color, 0), ['c'] = Mix(color, Colors.Black, 0.35) };

        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var cell = Math.Max(1, Math.Floor(ActualWidth * scale / Cells)) / scale; // whole device pixels
        var inset = Math.Floor((ActualWidth - cell * Cells) / 2 * scale) / scale;
        var map = _done ? DoneMap : LeftMap;
        for (var y = 0; y < Cells; y++)
            for (var x = 0; x < Cells; x++)
                if (tones.TryGetValue(map[y][x], out var tone))
                    dc.DrawRectangle(tone, null, new Rect(inset + x * cell, inset + y * cell, cell, cell));
    }

    private static SolidColorBrush Mix(Color from, Color to, double amount)
    {
        byte Channel(byte a, byte b) => (byte)Math.Round(a + (b - a) * amount);
        var brush = new SolidColorBrush(Color.FromRgb(Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B)));
        brush.Freeze();
        return brush;
    }
}
