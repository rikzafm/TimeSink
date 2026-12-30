using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TimeSink.Core.Settings;
using TimeSink.Core.Theming;
using TimeSink.UI.Controls;
using static TimeSink.UI.Services.TimeText;

namespace TimeSink.UI.Views;

/// <summary>
/// The "Today layout" and "Header" pages: the options over a live, scaled-down flyout. Choosing an option only previews it;
/// Apply saves the setting. The preview keeps the other of the two settings as it is.
/// </summary>
public sealed class LookPickerView : UserControl
{
    private const double Scale = 0.72;

    private readonly string _dbPath;
    private readonly SettingRow _row;
    private readonly ShellPreview _preview;
    private readonly Action<string> _applied;
    private readonly StackPanel _options = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _about = DailiesUi.Text("");
    private readonly Button _apply;
    private string _current, _shown;

    public LookPickerView(string dbPath, SettingRow row, ShellPreview preview, Action<string> applied, Action close)
    {
        (_dbPath, _row, _preview, _applied) = (dbPath, row, preview, applied);
        _current = _shown = SettingsCatalogue.Read(dbPath, row);
        SetResourceReference(BackgroundProperty, "Brush.Surface");

        var back = DailiesUi.Bare(DailiesUi.Text(Str(SettingsStrings.LookBack), "Double.FontSize.Body", "Brush.Accent"), Str(SettingsStrings.LookBack), close);
        back.HorizontalAlignment = HorizontalAlignment.Left;
        back.VerticalAlignment = VerticalAlignment.Center;
        back.Padding = new Thickness(6, 4, 6, 4);
        var title = DailiesUi.Text(row.Label, "Double.FontSize.Body", "Brush.Text", FontWeights.SemiBold);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        var top = new Grid { Height = 44, Margin = new Thickness(10, 0, 10, 0) };
        top.Children.Add(back);
        top.Children.Add(title);
        var head = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = top };
        head.SetResourceReference(Border.BorderBrushProperty, "Brush.BorderSoft");

        foreach (var option in row.OptionList)
        {
            var chip = new RadioButton { Content = option.Label, GroupName = "look" + row.Id, IsChecked = option.Value == _shown, Style = (Style)Application.Current.FindResource("SegButton"), Margin = new Thickness(2, 0, 2, 0), Focusable = true };
            chip.Checked += (_, _) => { _shown = option.Value; Refresh(); };
            _options.Children.Add(chip);
        }
        _about.HorizontalAlignment = HorizontalAlignment.Center;
        _about.Margin = new Thickness(0, 5, 0, 8);

        var stage = new Border { Width = ShellPreview.FullWidth * Scale, Height = ShellPreview.FullHeight * Scale, HorizontalAlignment = HorizontalAlignment.Center, ClipToBounds = true };
        _preview.LayoutTransform = new ScaleTransform(Scale, Scale);
        TextOptions.SetTextFormattingMode(_preview, TextFormattingMode.Ideal);
        stage.Child = _preview;

        _apply = DailiesUi.Push(Str(SettingsStrings.LookApply), primary: true, Apply);
        _apply.HorizontalContentAlignment = HorizontalAlignment.Center;
        var reset = DailiesUi.Push(Str(SettingsStrings.IconReset), primary: false, () => Choose(row.Default));
        reset.Margin = new Thickness(0, 0, 8, 0);
        var buttons = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        buttons.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(_apply, 1);
        buttons.Children.Add(reset);
        buttons.Children.Add(_apply);

        var body = new StackPanel { Margin = new Thickness(16, 10, 16, 12) };
        body.Children.Add(_options);
        body.Children.Add(_about);
        body.Children.Add(stage);
        body.Children.Add(buttons);

        var page = new DockPanel();
        DockPanel.SetDock(head, Dock.Top);
        page.Children.Add(head);
        page.Children.Add(body);
        Content = page;
        Refresh();
    }

    private void Choose(string value)
    {
        for (var i = 0; i < _row.OptionList.Count; i++)
            if (_row.OptionList[i].Value == value) ((RadioButton)_options.Children[i]).IsChecked = true;
    }

    private void Refresh()
    {
        if (_row.Setting == Setting.TodayLayout) _preview.Show(Setting.TodayLayout.Parse(_shown), _preview.HeaderStyle);
        else _preview.Show(_preview.Layout, Setting.Header.Parse(_shown));
        var about = Str(SettingsStrings.LookAbout(_shown));
        _about.Text = _shown == _current ? Str(SettingsStrings.LookInUse, about) : about;
        DailiesUi.Enable(_apply, _shown != _current);
    }

    private void Apply()
    {
        var (path, row, value) = (_dbPath, _row, _shown);
        _apply.IsEnabled = false;
        // Shown as applied only once it is saved; a failed write leaves the page as it was.
        Task.Run(() => SettingsCatalogue.Write(path, row, value)).ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully) { _current = value; _applied(value); }
            Refresh();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }
}
