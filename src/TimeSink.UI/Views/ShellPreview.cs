using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TimeSink.Core.Settings;
using TimeSink.Core.Theming;
using TimeSink.UI.Controls;
using TimeSink.UI.Services;
using TimeSink.UI.Theming;

namespace TimeSink.UI.Views;

/// <summary>
/// The flyout as it would look: the real header and the real Today tab with the user's own data, in a layout and header that
/// are not applied yet. For looking at only; the Settings page shows it scaled down.
/// </summary>
public sealed class ShellPreview : Border
{
    public const double FullWidth = 420, FullHeight = 620;

    private readonly ShellHeader _header = new();
    private readonly Wordmark _footerTitle = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
    private readonly TodayView _today;

    public ShellPreview(string dbPath, ThemeService themes, LiveState live, bool showsDeviceSwitch)
    {
        var settings = AppSettings.ForFile(dbPath);
        Layout = settings.Get(Setting.TodayLayout);
        HeaderStyle = settings.Get(Setting.Header);

        Width = FullWidth;
        Height = FullHeight;
        IsHitTestVisible = false;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.None);
        SetResourceReference(BackgroundProperty, "Brush.Surface");
        SetResourceReference(BorderBrushProperty, "Brush.Border");
        SetResourceReference(BorderThicknessProperty, "Thickness.Border");

        _header.DeviceScopeControl.Visibility = showsDeviceSwitch ? Visibility.Visible : Visibility.Collapsed;
        var all = live.DeviceScope == TimeSink.Core.Devices.DeviceScope.All;
        (all ? _header.AllDevicesRadio : _header.ThisDeviceRadio).IsChecked = true;
        _header.GamesButton.Tag = live.GamesOnly ? "on" : null;
        ((RadioButton)_header.TabBar.Children[0]).IsChecked = true;

        _today = new TodayView(dbPath, themes, live, preview: Layout) { Focusable = false };

        var footer = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(14, 6, 14, 6), Height = 39 };
        footer.SetResourceReference(BorderBrushProperty, "Brush.BorderSoft");
        var add = new TextBlock { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        add.SetResourceReference(TextBlock.TextProperty, "Str.AddApp");
        add.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent");
        add.SetResourceReference(TextBlock.FontFamilyProperty, "FontFamily.Ui");
        add.SetResourceReference(TextBlock.FontSizeProperty, "Double.FontSize.Small");
        var line = new Grid();
        line.Children.Add(add);
        line.Children.Add(_footerTitle);
        footer.Child = line;

        var dock = new DockPanel();
        DockPanel.SetDock(_header, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        dock.Children.Add(_header);
        dock.Children.Add(footer);
        dock.Children.Add(_today);
        Child = dock;
        Show(Layout, HeaderStyle);
        Loaded += (_, _) => _today.Start();
    }

    public TodayLayout Layout { get; private set; }
    public HeaderStyle HeaderStyle { get; private set; }

    public void Show(TodayLayout layout, HeaderStyle header)
    {
        (Layout, HeaderStyle) = (layout, header);
        _today.SetLayout(layout);
        _header.Arrange(header);
        _footerTitle.Visibility = header == HeaderStyle.OneRow ? Visibility.Visible : Visibility.Collapsed;
    }
}
