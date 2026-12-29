using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TimeSink.Core.Dailies;

namespace TimeSink.UI.Controls;

/// <summary>Small pieces the Dailies card, the Dailies screen and the DAILIES section share. Buttons made here take keyboard focus and show it.</summary>
internal static class DailiesUi
{
    public const string Tick = "M4,13 L9.5,18.5 L20,7";
    public const string ChevronRight = "M1.5,1.5 L5.5,5.5 L1.5,9.5";
    public const string ChevronLeft = "M8,1 L1,8 L8,15";
    public const string ChevronDown = "M1.5,1.5 L6,6 L10.5,1.5";
    public const string ChevronUp = "M1.5,6 L6,1.5 L10.5,6";

    public static TextBlock Text(string text, string sizeKey = "Double.FontSize.Small", string brushKey = "Brush.TextMuted", FontWeight? weight = null)
    {
        var t = new TextBlock { Text = text, FontWeight = weight ?? FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        t.SetResourceReference(TextBlock.FontFamilyProperty, "FontFamily.Ui");
        t.SetResourceReference(TextBlock.FontSizeProperty, sizeKey);
        return t;
    }

    public static Path Line(string data, string brushKey, double width, double height, double stroke = 1.7)
    {
        var p = new Path
        {
            Data = Geometry.Parse(data), Width = width, Height = height, Stretch = Stretch.Uniform, StrokeThickness = stroke, VerticalAlignment = VerticalAlignment.Center,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        };
        p.SetResourceReference(Shape.StrokeProperty, brushKey);
        return p;
    }

    /// <summary>A button that looks like what is inside it. Focus from the keyboard draws an accent edge.</summary>
    public static Button Bare(object content, string name, Action click)
    {
        var b = new Button { Content = content, Template = BareTemplate, Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = null, HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent };
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Turns a control on, or off and dimmed. A control inside one that is off is not dimmed a second time.</summary>
    public static void Enable(FrameworkElement control, bool on)
    {
        control.IsEnabled = on;
        if (on) control.ClearValue(UIElement.OpacityProperty);
        else control.SetResourceReference(UIElement.OpacityProperty, "Double.Opacity.Disabled");
    }

    /// <summary>A filled or outlined text button.</summary>
    public static Button Push(string text, bool primary, Action click)
    {
        var b = Bare(Text(text, brushKey: primary ? "Brush.OnAccent" : "Brush.TextMuted", weight: primary ? FontWeights.Bold : FontWeights.Normal), text, click);
        b.Height = 28;
        b.Padding = new Thickness(primary ? 12 : 8, 0, primary ? 12 : 8, 0);
        b.SetResourceReference(Control.BackgroundProperty, primary ? "Brush.Accent" : "Brush.Panel");
        b.SetResourceReference(Control.BorderBrushProperty, primary ? "Brush.Accent" : "Brush.Border");
        return b;
    }

    /// <summary>The field's frame. It turns to the warning colour while the text is no time and to the accent while it has focus.</summary>
    public static Border Field(ResetTimeBox box, UIElement content)
    {
        var frame = new Border { BorderThickness = new Thickness(1), Child = content, VerticalAlignment = VerticalAlignment.Center };
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
        frame.SetResourceReference(Border.CornerRadiusProperty, "CornerRadius.Small");
        void Edge() => frame.SetResourceReference(Border.BorderBrushProperty, box.Invalid ? "Brush.Warning" : box.IsKeyboardFocused ? "Brush.Accent" : "Brush.Border");
        box.TextChanged += (_, _) => Edge();
        box.IsKeyboardFocusedChanged += (_, _) => Edge();
        Edge();
        return frame;
    }

    public static Border Card(Thickness padding, UIElement child)
    {
        var card = new Border { BorderThickness = new Thickness(1), Padding = padding, Child = child };
        card.SetResourceReference(Border.BackgroundProperty, "Brush.SurfaceAlt");
        card.SetResourceReference(Border.BorderBrushProperty, "Brush.BorderSoft");
        card.SetResourceReference(Border.CornerRadiusProperty, "CornerRadius.Medium");
        return card;
    }

    /// <summary>A row under a hairline.</summary>
    public static Border Ruled(UIElement child, double gap, double pad)
    {
        var line = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, gap, 0, 0), Padding = new Thickness(0, pad, 0, 0), Child = child };
        line.SetResourceReference(Border.BorderBrushProperty, "Brush.BorderSoft");
        return line;
    }

    /// <summary>Lays children out in one row; the one at <paramref name="star"/> takes the room that is left.</summary>
    public static Grid Row(int star, params UIElement[] children)
    {
        var g = new Grid();
        for (var i = 0; i < children.Length; i++)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = i == star ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetColumn(children[i], i);
            g.Children.Add(children[i]);
        }
        return g;
    }

    /// <summary>One Game day of the history: filled when done, an outline when missed or still open, nothing before the app was added.</summary>
    public static Border Cell(DailyCell cell)
    {
        var b = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(3), Margin = new Thickness(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        switch (cell)
        {
            case DailyCell.Done: b.SetResourceReference(Border.BackgroundProperty, "Brush.Heat3"); break;
            case DailyCell.CurrentDone: b.SetResourceReference(Border.BackgroundProperty, "Brush.Accent"); break;
            case DailyCell.Missed: Outline("Brush.Border"); break;
            case DailyCell.CurrentLeft: Outline("Brush.TextMuted"); break;
        }
        return b;

        void Outline(string key)
        {
            b.BorderThickness = new Thickness(1);
            b.SetResourceReference(Border.BorderBrushProperty, key);
        }
    }

    private static readonly ControlTemplate BareTemplate = MakeTemplate();

    private static ControlTemplate MakeTemplate()
    {
        Binding From(string path) => new(path) { RelativeSource = RelativeSource.TemplatedParent };
        var border = new FrameworkElementFactory(typeof(Border), "Edge");
        border.SetResourceReference(Border.CornerRadiusProperty, "CornerRadius.Small");
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetBinding(Border.BackgroundProperty, From("Background"));
        border.SetBinding(Border.BorderBrushProperty, From("BorderBrush"));
        border.SetBinding(Border.PaddingProperty, From("Padding"));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(FrameworkElement.HorizontalAlignmentProperty, From("HorizontalContentAlignment"));
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("Brush.Accent"), "Edge"));
        template.Triggers.Add(focus);
        return template;
    }
}
