using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using TimeSink.Core.Apps;
using TimeSink.Core.Dailies;
using TimeSink.UI.Controls;
using TimeSink.UI.Services;

namespace TimeSink.UI.Views;

/// <summary>The DAILIES section of the App settings screen, there only while the app's type is Gacha (board GameSetup). Every change is stored at once.</summary>
public sealed partial class AddAppView
{
    private UIElement DailiesSection(TrackedEntry app)
    {
        DailySetup setup;
        try { setup = DailyStore.Get(_dbPath, app.Id) ?? new DailySetup(true, null); }
        catch (Microsoft.Data.Sqlite.SqliteException) { return new Border(); } // busy, or not migrated by the Agent yet

        Action<DailySetup> save = _ => { }; // the controls below are built before the functions that need all of them
        Action<int> step = _ => { };

        // Track dailies
        var track = new ToggleButton { IsChecked = setup.Enabled, Focusable = true };
        track.SetResourceReference(StyleProperty, "ToggleSwitch");
        AutomationProperties.SetName(track, TimeText.Str(AddAppStrings.DailiesTrack));

        // Resets every day at
        var box = new ResetTimeBox { Width = 72, Height = 32, Minute = setup.ResetMinute };
        AutomationProperties.SetName(box, TimeText.Str(AddAppStrings.DailiesResetLabel));
        var earlier = StepButton("M2,6 L10,6", AddAppStrings.DailiesEarlier, -1);
        var later = StepButton("M2,6 L10,6 M6,2 L6,10", AddAppStrings.DailiesLater, 1);
        var resetSub = Text(null, "Double.FontSize.Small", "Brush.TextMuted");
        AutomationProperties.SetLiveSetting(resetSub, AutomationLiveSetting.Polite);

        // Counts as done when
        var ruleSub = Text(null, "Double.FontSize.Small", "Brush.TextMuted");
        var rule = RuleDropdown(() => setup.Rule, picked => save(setup with { Rule = picked }));

        var trackRow = SettingsRow(GroupRow(first: true), AddAppStrings.DailiesTrack, AddAppStrings.DailiesTrackSub, track);
        var resetRow = SettingsRow(GroupRow(first: false), AddAppStrings.DailiesReset, resetSub, DailiesUi.Field(box, DailiesUi.Row(1, earlier, box, later)));
        var ruleRow = SettingsRow(GroupRow(first: false), AddAppStrings.DailiesDone, ruleSub, rule.Control);

        save = Save;
        step = Step;
        track.Click += (_, _) => Save(setup with { Enabled = track.IsChecked == true });
        box.Entered += minute => Save(setup with { ResetMinute = minute });
        box.TextChanged += (_, _) => Say();

        var countdown = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        countdown.Tick += (_, _) => Say();
        var card = Card();
        card.Loaded += (_, _) => countdown.Start();
        card.Unloaded += (_, _) => countdown.Stop();
        var rows = new StackPanel();
        rows.Children.Add(trackRow);
        rows.Children.Add(resetRow);
        rows.Children.Add(ruleRow);
        card.Child = rows;
        Show();

        var label = Text(StrKey(AddAppStrings.Dailies), "Double.FontSize.Small", "Brush.TextMuted");
        label.Margin = new Thickness(0, 0, 0, 8);
        var section = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        section.Children.Add(label);
        section.Children.Add(card);
        return section;

        void Step(int hours)
        {
            box.Commit(); // a time still being typed counts first
            if (setup.ResetMinute is { } minute && !box.Invalid) Save(setup with { ResetMinute = ResetTime.Shift(minute, hours) });
        }

        Button StepButton(string glyph, string name, int hours)
        {
            var b = DailiesUi.Bare(DailiesUi.Line(glyph, "Brush.TextSoft", 9, 9, 1.8), TimeText.Str(name), () => step(hours));
            b.Width = 38;
            b.Height = 32;
            b.HorizontalContentAlignment = HorizontalAlignment.Center;
            return b;
        }

        void Save(DailySetup changed)
        {
            if (_catalogue.ApplyChange(AppChange.SetDaily(app.Id, changed)) == CatalogueOutcome.Done) setup = changed;
            Show(); // a busy database: back to what is stored
        }

        void Show()
        {
            track.IsChecked = setup.Enabled;
            foreach (var row in new[] { (FrameworkElement)resetRow, (FrameworkElement)ruleRow })
                DailiesUi.Enable(row, setup.Enabled);
            if (box.Minute != setup.ResetMinute) box.Minute = setup.ResetMinute;
            ruleSub.Text = TimeText.Str(setup.Rule == DoneRule.Play10 ? AddAppStrings.DailiesPlaySub : AddAppStrings.DailiesOpenSub);
            rule.Refresh();
            Say();
        }

        // The line under "Resets every day at": the time left, or what is wrong with the text.
        void Say()
        {
            var culture = CultureInfo.CurrentCulture;
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            resetSub.Text = box.Invalid ? TimeText.Str(AddAppStrings.DailiesResetBad, ResetTime.Format(180, culture))
                : (box.Typed ?? setup.ResetMinute) is { } minute ? TimeText.Str(AddAppStrings.DailiesResetIn, ResetTime.Countdown(ResetTime.Next(minute, now, TimeZoneInfo.Local) - now))
                : TimeText.Str(AddAppStrings.DailiesResetNone);
            resetSub.SetResourceReference(TextBlock.ForegroundProperty, box.Invalid ? "Brush.Warning" : "Brush.TextMuted");
            foreach (var b in new[] { earlier, later }) DailiesUi.Enable(b, box.Typed is not null);
        }
    }

    private Action? _closeMenu; // the open Done rule menu; the window sees Esc first and asks TryGoBack to close it

    /// <summary>The Done rule as a dropdown with the look of the Type one, and usable from the keyboard.</summary>
    private (UIElement Control, Action Refresh) RuleDropdown(Func<DoneRule> current, Action<DoneRule> pick)
    {
        static string Name(DoneRule rule) => rule == DoneRule.Play10 ? TimeText.Str(AddAppStrings.DailiesPlay, DoneRules.PlaySeconds / 60) : TimeText.Str(AddAppStrings.DailiesOpen);

        var label = Text(null, "Double.FontSize.Body", "Brush.Text");
        label.FontWeight = FontWeights.SemiBold;
        var chevron = DailiesUi.Line(DailiesUi.ChevronDown, "Brush.TextMuted", 12, 7, 2);
        var popup = new Popup { Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, Width = 150 };
        var closedAt = DateTime.MinValue;
        var face = DailiesUi.Bare(DailiesUi.Row(0, label, chevron), "", () =>
        {
            if (DateTime.UtcNow - closedAt >= TimeSpan.FromMilliseconds(300)) popup.IsOpen = true; // the press that closed it must not open it again
        });
        face.Width = 150;
        face.Height = 36;
        face.Padding = new Thickness(9, 0, 9, 0);
        face.SetResourceReference(BackgroundProperty, "Brush.Surface");
        face.SetResourceReference(BorderBrushProperty, "Brush.Border");
        popup.PlacementTarget = face;

        var menu = new StackPanel();
        foreach (var rule in new[] { DoneRule.Open, DoneRule.Play10 })
        {
            var item = DailiesUi.Bare(Text(null, "Double.FontSize.Body", "Brush.Text"), Name(rule), () =>
            {
                popup.IsOpen = false;
                face.Focus();
                if (rule != current()) pick(rule);
            });
            item.Tag = rule;
            item.Height = 34;
            item.Padding = new Thickness(9, 0, 9, 0);
            ((TextBlock)item.Content).Text = Name(rule);
            item.MouseEnter += (_, _) => item.SetResourceReference(BackgroundProperty, "Brush.SurfaceAlt");
            item.MouseLeave += (_, _) => item.Background = Brushes.Transparent;
            menu.Children.Add(item);
        }
        KeyboardNavigationForMenu(menu);
        var frame = new Border { BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 0, 8), Child = menu };
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        frame.SetResourceReference(Border.CornerRadiusProperty, "CornerRadius.Small");
        popup.Child = frame;
        popup.Opened += (_, _) => Dispatcher.BeginInvoke(() => menu.Children.OfType<Button>().First(i => Equals(i.Tag, current())).Focus(), DispatcherPriority.Input);
        popup.Opened += (_, _) => _closeMenu = () => { popup.IsOpen = false; face.Focus(); };
        popup.Closed += (_, _) => { closedAt = DateTime.UtcNow; _closeMenu = null; };

        void Refresh()
        {
            label.Text = Name(current());
            AutomationProperties.SetName(face, $"{TimeText.Str(AddAppStrings.DailiesDone)}: {label.Text}");
            foreach (var item in menu.Children.OfType<Button>())
                ((TextBlock)item.Content).SetResourceReference(TextBlock.ForegroundProperty, Equals(item.Tag, current()) ? "Brush.Accent" : "Brush.Text");
        }
        Refresh();
        var host = new Grid();
        host.Children.Add(face);
        host.Children.Add(popup);
        return (host, Refresh);
    }

    private static void KeyboardNavigationForMenu(DependencyObject menu)
    {
        System.Windows.Input.KeyboardNavigation.SetDirectionalNavigation(menu, System.Windows.Input.KeyboardNavigationMode.Cycle);
        System.Windows.Input.KeyboardNavigation.SetTabNavigation(menu, System.Windows.Input.KeyboardNavigationMode.Cycle);
    }
}
