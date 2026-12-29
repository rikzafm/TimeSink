using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using TimeSink.Core.Settings;
using TimeSink.UI.Controls;
using static TimeSink.UI.Services.TimeText;

namespace TimeSink.UI;

/// <summary>The search box under the Settings title. Typing hides the rows, and the sections, that do not match (<see cref="SettingsSearch"/>).</summary>
public sealed partial class SettingsView
{
    private readonly TextBox _search = new();
    private readonly TextBlock _noMatch = new() { Visibility = Visibility.Collapsed, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 28, 16, 0) };

    /// <summary>Ctrl+F. Nothing happens while a screen or a dialog covers the page.</summary>
    public void FocusSearch()
    {
        if (Children.Count > 2) return;
        _search.Focus();
        _search.SelectAll();
    }

    /// <summary>Going back empties the search first, also when the box has lost the focus. False when it was empty.</summary>
    public bool TryClearSearch()
    {
        if (_search.Text.Length == 0) return false;
        _search.Text = "";
        return true;
    }

    private UIElement BuildSearch()
    {
        // The look of the Add app search boxes, one size smaller to sit above the page.
        _search.BorderThickness = new Thickness(0);
        _search.Background = Brushes.Transparent;
        _search.VerticalContentAlignment = VerticalAlignment.Center;
        _search.SetResourceReference(Control.ForegroundProperty, "Brush.Text");
        _search.SetResourceReference(TextBoxBase.CaretBrushProperty, "Brush.Text");
        _search.SetResourceReference(Control.FontFamilyProperty, "FontFamily.Ui");
        _search.SetResourceReference(Control.FontSizeProperty, "Double.FontSize.Body");
        AutomationProperties.SetName(_search, Str(SettingsStrings.Search));

        var magnifier = DailiesUi.Line("M11,4 A7,7 0 1 0 11,18 A7,7 0 1 0 11,4 M20,20 L16.5,16.5", "Brush.TextMuted", 15, 15, 1.8);
        magnifier.Margin = new Thickness(0, 0, 8, 0);
        var hint = DailiesUi.Text(Str(SettingsStrings.Search), "Double.FontSize.Body");
        hint.IsHitTestVisible = false;
        hint.Margin = new Thickness(2, 0, 0, 0);
        var field = new Grid();
        field.Children.Add(_search);
        field.Children.Add(hint);
        var clear = DailiesUi.Bare(DailiesUi.Line("M2,2 L10,10 M10,2 L2,10", "Brush.TextMuted", 9, 9, 1.6), Str(SettingsStrings.SearchClear), () => { _search.Text = ""; _search.Focus(); });
        clear.Width = clear.Height = 22;
        clear.HorizontalContentAlignment = HorizontalAlignment.Center;
        clear.Visibility = Visibility.Collapsed;

        var frame = new Border { Height = 34, Margin = new Thickness(14, 10, 14, 2), Padding = new Thickness(11, 0, 6, 0), BorderThickness = new Thickness(1), Child = DailiesUi.Row(1, magnifier, field, clear) };
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.SurfaceAlt");
        frame.SetResourceReference(Border.CornerRadiusProperty, "CornerRadius.Medium");
        void Edge() => frame.SetResourceReference(Border.BorderBrushProperty, _search.IsKeyboardFocused ? "Brush.Accent" : "Brush.Border");
        _search.IsKeyboardFocusedChanged += (_, _) => Edge();
        Edge();

        _noMatch.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextMuted");
        _noMatch.SetResourceReference(TextBlock.FontFamilyProperty, "FontFamily.Ui");
        _noMatch.SetResourceReference(TextBlock.FontSizeProperty, "Double.FontSize.Body");
        AutomationProperties.SetLiveSetting(_noMatch, AutomationLiveSetting.Polite);

        _search.TextChanged += (_, _) =>
        {
            var empty = _search.Text.Length == 0;
            hint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            clear.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            Filter(_search.Text);
        };
        return frame;
    }

    private void Filter(string query)
    {
        var shown = SettingsSearch.Match(query, SettingsCatalogue.Rows);
        foreach (var (section, panel) in _sections)
        {
            var first = true;
            foreach (var row in SettingsCatalogue.InSection(section))
            {
                var on = shown.Contains(row.Id);
                _rows[row.Id].Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                if (!on) continue;
                _rows[row.Id].BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0); // the hairline is between rows that show
                first = false;
            }
            panel.Visibility = first ? Visibility.Collapsed : Visibility.Visible;
        }
        _noMatch.Text = Str(SettingsStrings.SearchNone, query.Trim());
        _noMatch.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _scroll.ScrollToTop();
    }
}
