using System.Windows;
using System.Windows.Controls;
using TimeSink.Core.Theming;

namespace TimeSink.UI.Controls;

/// <summary>
/// What stands above every tab: the title, the device switch, the Games and Settings buttons and the tabs, in one of two
/// arrangements. It only lays them out; the flyout gives them their behaviour, and the Settings preview shows a second one.
/// </summary>
public partial class ShellHeader : UserControl
{
    public ShellHeader()
    {
        InitializeComponent();
        for (var i = 0; i < TabBar.Children.Count; i++)
        {
            TabBar.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(TabBar.Children[i], i);
        }
        // Radio buttons with the same group name in one window are one group, and the preview must not switch the real ones.
        ThisDeviceRadio.GroupName = AllDevicesRadio.GroupName = "DeviceScope" + Guid.NewGuid().ToString("N");
        Arrange(HeaderStyle.TwoRows);
    }

    public void Arrange(HeaderStyle style)
    {
        var one = style == HeaderStyle.OneRow;
        Title.Visibility = one ? Visibility.Collapsed : Visibility.Visible;
        Tools.Margin = one ? new Thickness(0, 0, 10, 0) : new Thickness(0, 12, 10, 4);
        Grid.SetRow(TabStrip, one ? 0 : 1);
        Grid.SetColumnSpan(TabStrip, one ? 1 : 2);
        TabStrip.Margin = new Thickness(8, 0, one ? 0 : 8, 0);
        TabStrip.HorizontalAlignment = one ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        TabStrip.BorderThickness = new Thickness(0, 0, 0, one ? 0 : 1);
        Edge.BorderThickness = new Thickness(0, 0, 0, one ? 1 : 0);
        foreach (var column in TabBar.ColumnDefinitions) column.Width = one ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        foreach (RadioButton tab in TabBar.Children)
        {
            if (one) tab.Padding = new Thickness(8, 14, 8, 13);
            else tab.ClearValue(PaddingProperty); // the style's own
        }
    }
}
