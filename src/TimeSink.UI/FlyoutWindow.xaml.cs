using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using TimeSink.Core.Backup;
using TimeSink.Core.Devices;
using TimeSink.Core.Sync;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using TimeSink.Core.Data;
using TimeSink.Core.Flyout;
using TimeSink.Core.Ipc;
using TimeSink.Core.Settings;
using TimeSink.Core.Theming;
using TimeSink.Core.Usage;
using TimeSink.UI.Services;
using TimeSink.UI.Theming;
using TimeSink.UI.Views;

namespace TimeSink.UI;

public partial class FlyoutWindow : Window
{
    private const int DipWidth = 420, DipHeight = 620;
    private FlyoutLaunchArgs _launch;
    private IntPtr _hwnd;
    private bool _placed;
    private bool _revealed;
    private bool _rendered;
    private LiveState? _live;
    private LiveState Live => _live ??= new LiveState(PipeNames.For(Environment.GetEnvironmentVariable("TIMESINK_DB")));

    private readonly ThemeService _themes;
    private bool _isSyncing;
    private Storyboard? _syncSpinStoryboard;
    private readonly DispatcherTimer _footerTimer = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly string _dbPath;
    private readonly Dictionary<ShellTab, UIElement> _bodies = new();

    /// <param name="standby">Build and render off-screen, then wait for <see cref="Reveal"/>.</param>
    public FlyoutWindow(FlyoutLaunchArgs launch, ThemeService themes, string dbPath, ShellTab initialTab, bool standby = false)
    {
        StartupTrace.Mark("ctor");
        _launch = launch;
        _themes = themes;
        _dbPath = dbPath;
        _revealed = !standby;
        InitializeComponent();
        StartupTrace.Mark("xamlLoaded");
        if (standby)
        {
            ShowActivated = false;
            Left = Top = OffScreen;
        }
        SourceInitialized += OnSourceInitialized;
        ContentRendered += OnContentRendered;
        Deactivated += (_, _) => { if (_revealed && !KeepOpen && !TestKeepOpenActive && DateTime.UtcNow >= _switchedUntil) Close(); };
        Closing += (_, _) => _closing = true;
        PreviewKeyDown += OnFlyoutPreviewKeyDown;
        Header.SettingsButton.Click += (_, _) => ToggleSettings();
        AddAppButton.Click += (_, _) => ShowAddApp();
        ArrangeHeader(AppSettings.ForFile(_dbPath).Get(Setting.Header));
        Live.GamesOnly = AppSettings.ForFile(_dbPath).Get(Setting.GamesOnly);
        ShowGamesState();
        Header.GamesButton.Click += (_, _) => ToggleGamesOnly();

        try
        {
            using var devConn = Db.CreateConnection(_dbPath, Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly);
            using var devCmd = devConn.CreateCommand();
            devCmd.CommandText = "SELECT COALESCE((SELECT value FROM settings WHERE key = 'device.id'), (SELECT device_id FROM devices WHERE is_local = 1));";
            Live.LocalDeviceId = devCmd.ExecuteScalar() as string;
        }
        catch { }

        var hasOtherDevice = CheckHasOtherDevice(_dbPath);
        var syncOn = AppSettings.ForFile(_dbPath).Get(Setting.SyncEnabled);
        var storedScope = SettingsStore.Get(_dbPath, Setting.DeviceScope.Key);
        if (storedScope != null)
        {
            Live.DeviceScope = AppSettings.ForFile(_dbPath).Get(Setting.DeviceScope);
        }
        else
        {
            Live.DeviceScope = hasOtherDevice ? TimeSink.Core.Devices.DeviceScope.All : TimeSink.Core.Devices.DeviceScope.This;
        }

        UpdateDeviceScopeVisibility(hasOtherDevice || syncOn);
        UpdateDeviceScopeButtons();

        Header.ThisDeviceRadio.Checked += (_, _) => SetDeviceScope(TimeSink.Core.Devices.DeviceScope.This);
        Header.AllDevicesRadio.Checked += (_, _) => SetDeviceScope(TimeSink.Core.Devices.DeviceScope.All);

        foreach (RadioButton b in Header.TabBar.Children)
        {
            var tab = Enum.Parse<ShellTab>((string)b.Tag);
            b.IsChecked = tab == initialTab;
            b.Checked += (_, _) => Select(tab, persist: true);
        }
        FooterSyncButton.Click += async (_, _) => await OnFooterSyncClickedAsync();
        _footerTimer.Tick += (_, _) => UpdateFooterStatus();
        _footerTimer.Start();
        UpdateFooterStatus();
        Live.Changed += () => Dispatcher.InvokeAsync(UpdateFooterStatus);
        Select(initialTab, persist: false);
        Closed += (_, _) =>
        {
            _footerTimer.Stop();
            _live?.Dispose();
        };
#if DEBUG
        if (Environment.GetEnvironmentVariable("TS_OPENSETTINGS") == "1") Loaded += (_, _) => ToggleSettings();
        if (Environment.GetEnvironmentVariable("TS_OPENICON") == "1") Loaded += (_, _) => { ToggleSettings(); _settings!.OpenIconPicker(); }; // test aid
        if (Environment.GetEnvironmentVariable("TS_OPENLOOK") is { Length: > 0 } look) Loaded += (_, _) => { ToggleSettings(); _settings!.OpenLookPicker(look); }; // test aid: a row id
        if (Environment.GetEnvironmentVariable("TS_OPENADD") == "1") Loaded += (_, _) => ShowAddApp(); // test aid (decision 115)
#endif
    }

    /// <summary>False while a warm standby UI is still off-screen.</summary>
    public bool IsRevealed => _revealed;

    /// <summary>Test aid: TS_KEEPOPEN=1 stops the flyout closing when it loses focus (so it can be screenshotted).</summary>
#if DEBUG
    private static readonly bool TestKeepOpen = Environment.GetEnvironmentVariable("TS_KEEPOPEN") == "1";
#endif

    private static bool TestKeepOpenActive =>
#if DEBUG
        TestKeepOpen;
#else
        false;
#endif


    private void Select(ShellTab tab, bool persist)
    {
        if (!_bodies.TryGetValue(tab, out var body))
            _bodies[tab] = body = CreateBody(tab);
        Body.Content = body;
        _current = tab;
        foreach (var other in _bodies.Values) if (!ReferenceEquals(other, body)) StopBody(other);
        if (_rendered) StartBody(body); // before first render, OnContentRendered starts it
        if (persist)
        {
            SerialWriter.Run(() => AppSettings.ForFile(_dbPath).Set(Setting.LastTab, tab));
        }
    }

    private static void StopBody(UIElement body) => (body as ILiveView)?.Stop();

    private static void StartBody(UIElement body) => (body as ILiveView)?.Start();

    // Built on first visit only.
    private UIElement CreateBody(ShellTab tab) => tab switch
    {
        ShellTab.Today => new TodayView(_dbPath, _themes, Live, ShowAppDetail, ShowAppSettings, ShowDailies),
        ShellTab.Week => new WeekView(_dbPath, _themes, Live, OpenDayInToday, ShowAppDetail),
        ShellTab.Month => new MonthView(_dbPath, _themes, Live, this, ShowAppDetail),
        ShellTab.Year => new YearView(_dbPath, _themes, Live, ShowAppDetail),
        ShellTab.All => new AllView(_dbPath, _themes, Live, this, ShowAppDetail),
        _ => throw new ArgumentOutOfRangeException(nameof(tab)),
    };

    /// <summary>The header Games button: flips the filter for every view, remembers it, and has the views re-query.</summary>
    private void ToggleGamesOnly()
    {
        var on = !Live.GamesOnly;
        Live.GamesOnly = on;
        ShowGamesState();
        SerialWriter.Run(() => AppSettings.ForFile(_dbPath).Set(Setting.GamesOnly, on));
        Live.NotifyDataChanged();
        RefreshActiveBody();
    }

    private void ArrangeHeader(HeaderStyle style)
    {
        Header.Arrange(style);
        FooterTitle.Visibility = style == HeaderStyle.OneRow ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>A layout or header was applied in Settings: show it now, behind the page.</summary>
    private void ApplyLook()
    {
        var settings = AppSettings.ForFile(_dbPath);
        ArrangeHeader(settings.Get(Setting.Header));
        (_bodies.GetValueOrDefault(ShellTab.Today) as TodayView)?.SetLayout(settings.Get(Setting.TodayLayout));
    }

    /// <summary>The Settings page, built on first use.</summary>
    private SettingsView OpenedSettings() => _settings ??= new SettingsView(_themes, _dbPath, () => ToggleSettings(), ShowDailies,
        () => new ShellPreview(_dbPath, _themes, Live, Header.DeviceScopeControl.Visibility == Visibility.Visible), ApplyLook);

    private void ShowGamesState()
    {
        Header.GamesButton.Tag = Live.GamesOnly ? "on" : null;
        System.Windows.Automation.AutomationProperties.SetItemStatus(Header.GamesButton, Live.GamesOnly ? "On" : "Off");
    }

    private void SetDeviceScope(TimeSink.Core.Devices.DeviceScope scope)
    {
        if (Live.DeviceScope == scope) return;
        Live.DeviceScope = scope;
        SerialWriter.Run(() => AppSettings.ForFile(_dbPath).Set(Setting.DeviceScope, scope));
        UpdateDeviceScopeButtons();
        UpdateFooterStatus();
        Live.NotifyDataChanged();
        RefreshActiveBody();
    }

    private void RefreshActiveBody()
    {
        (Body.Content as TodayView)?.Refresh();
        (Body.Content as WeekView)?.Refresh();
        (Body.Content as MonthView)?.Refresh();
        (Body.Content as YearView)?.Refresh();
        (Body.Content as AllView)?.Refresh();
    }

    private static string Str(string key, params object[] args) => TimeText.Str(key, args);

    private void StartSyncAnimation()
    {
        if (_syncSpinStoryboard == null)
        {
            var anim = new DoubleAnimation
            {
                From = 0,
                To = 360,
                Duration = TimeSpan.FromSeconds(1),
                RepeatBehavior = RepeatBehavior.Forever
            };
            Storyboard.SetTarget(anim, FooterSyncRotate);
            Storyboard.SetTargetProperty(anim, new PropertyPath(RotateTransform.AngleProperty));
            _syncSpinStoryboard = new Storyboard();
            _syncSpinStoryboard.Children.Add(anim);
        }
        _syncSpinStoryboard.Begin();
    }

    private void StopSyncAnimation()
    {
        _syncSpinStoryboard?.Stop();
        FooterSyncRotate.Angle = 0;
    }

    private void UpdateFooterStatus()
    {
        if (_isSyncing)
        {
            FooterSyncText.Text = "Syncing...";
            FooterSyncButton.SetResourceReference(ForegroundProperty, "Brush.Accent");
            StartSyncAnimation();
            return;
        }

        StopSyncAnimation();

        var settings = AppSettings.ForFile(_dbPath);
        var syncOn = settings.Get(Setting.SyncEnabled);
        var syncState = settings.Get(Setting.SyncState) ?? "";

        if (!syncOn)
        {
            FooterSyncText.Text = "Sync off";
            FooterSyncButton.SetResourceReference(ForegroundProperty, "Brush.TextMuted");
            return;
        }

        if (syncState.Contains("error", StringComparison.OrdinalIgnoreCase))
        {
            FooterSyncText.Text = "Sync error";
            FooterSyncButton.SetResourceReference(ForegroundProperty, "Brush.Warning");
            return;
        }

        var lastExport = settings.Get(Setting.SyncLastExportUtc);
        // Newest remote file we actually read (its own time), not when we last looked at it.
        var lastRemoteFile = NewestRemoteFileUtc();
        var lastSyncUtc = Math.Max(lastExport, lastRemoteFile);

        if (lastSyncUtc <= 0)
        {
            FooterSyncText.Text = "Never";
            FooterSyncButton.SetResourceReference(ForegroundProperty, "Brush.TextMuted");
            return;
        }

        FooterSyncText.Text = TimeAgo(lastSyncUtc);
        FooterSyncButton.SetResourceReference(ForegroundProperty, "Brush.TextMuted");
    }

    private long NewestRemoteFileUtc()
    {
        long newest = 0;
        try
        {
            using var conn = Db.CreateConnection(_dbPath, Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT last_file_utc FROM devices WHERE is_local = 0 AND last_file_utc IS NOT NULL;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var secs = DeviceIdentity.ParseStoredTime(r.GetValue(0))?.ToUnixTimeSeconds() ?? 0;
                if (secs > newest) newest = secs;
            }
        }
        catch (Exception ex)
        {
            StartupTrace.Log($"flyout: reading last_file_utc failed: {ex.Message}");
        }
        return newest;
    }

    private async Task OnFooterSyncClickedAsync()
    {
        if (_isSyncing) return;

        var settings = AppSettings.ForFile(_dbPath);
        var syncOn = settings.Get(Setting.SyncEnabled);
        var folder = settings.Get(Setting.SyncFolder) ?? "";
        var syncState = settings.Get(Setting.SyncState) ?? "";

        if (!syncOn || string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder) || syncState.Contains("error", StringComparison.OrdinalIgnoreCase))
        {
            // Open Devices & Sync settings
            if (_settings == null || Overlay.Content != _settings)
            {
                ToggleSettings();
            }
            _settings?.OpenDevicesSync();
            return;
        }

        _isSyncing = true;
        UpdateFooterStatus();

        var start = DateTimeOffset.UtcNow;
        await Task.Run(TriggerDirectSync);

        var elapsed = DateTimeOffset.UtcNow - start;
        if (elapsed.TotalMilliseconds < 600)
        {
            await Task.Delay(600 - (int)elapsed.TotalMilliseconds);
        }

        _isSyncing = false;
        UpdateFooterStatus();
        Live.NotifyDataChanged();
    }

    private void TriggerDirectSync()
    {
        try
        {
            using var ev = System.Threading.EventWaitHandle.OpenExisting(AgentSignals.SyncNowEventName);
            ev.Set();
        }
        catch { }

        try
        {
            var settings = AppSettings.ForFile(_dbPath);
            if (settings.Get(Setting.SyncEnabled))
            {
                var folder = settings.Get(Setting.SyncFolder);
                if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
                {
                    SyncWriter.Write(_dbPath, folder, DateTimeOffset.UtcNow);
                    var files = Directory.GetFiles(folder, "*" + SyncWriter.Extension);
                    foreach (var file in files)
                    {
                        if (file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                        if (SyncReader.IsConflictCopy(file)) continue;
                        if (SyncReader.IsPlaceholder(file)) continue;
                        SyncReader.Import(file, _dbPath, TimeZoneInfo.Local);
                    }
                    using var autoMergeDb = Db.Open(_dbPath);
                    DeviceIdentity.MergeMatchingCrossDeviceApps(autoMergeDb);
                }
            }
        }
        catch (Exception ex)
        {
            Trace.WriteLine("Direct sync error: " + ex);
        }
    }

    private static string TimeAgo(long utcSeconds)
    {
        if (utcSeconds <= 0) return "never";
        var span = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(utcSeconds);
        if (span.TotalSeconds < 60) return "just now";
        if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes} min ago";
        if (span.TotalHours < 24) return $"{(int)span.TotalHours} h ago";
        return $"{(int)span.TotalDays} d ago";
    }

    private void UpdateDeviceScopeButtons()
    {
        Header.ThisDeviceRadio.IsChecked = Live.DeviceScope == TimeSink.Core.Devices.DeviceScope.This;
        Header.AllDevicesRadio.IsChecked = Live.DeviceScope == TimeSink.Core.Devices.DeviceScope.All;
    }

    private void UpdateDeviceScopeVisibility(bool visible)
    {
        Header.DeviceScopeControl.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    private static bool CheckHasOtherDevice(string dbPath)
    {
        try
        {
            using var conn = Db.CreateConnection(dbPath, Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM devices WHERE is_local = 0;";
            var count = (long)(cmd.ExecuteScalar() ?? 0L);
            return count > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Week's "open this day" link: switch to the Today tab showing that day.</summary>
    private void OpenDayInToday(DateOnly day)
    {
        foreach (RadioButton b in Header.TabBar.Children)
            if ((string)b.Tag == nameof(ShellTab.Today)) b.IsChecked = true;
        (_bodies.GetValueOrDefault(ShellTab.Today) as TodayView)?.ShowDay(day);
    }

    /// <summary>Set while a native dialog (file picker) is open so losing activation does not close the flyout.</summary>
    public bool KeepOpen { get; set; }

    // Add app covers the whole flyout; closing it returns to whatever was underneath.
    // The view is built once and kept (its icons and installed list are expensive); OnShown resets the per-visit state.
    private AddAppView? _addApp;

    private void ShowAddApp()
    {
        _addApp ??= new AddAppView(_themes, _dbPath, () =>
        {
            SetOverlay(null);
            Live.NotifyDataChanged(); // names, merges and tracked apps may have changed underneath
        });
        _addApp.OnShown();
        SetOverlay(_addApp);
    }

    public void OpenAddAppTracked()
    {
        if (_settings is not null && (ReferenceEquals(Overlay.Content, _settings) || ReferenceEquals(Body.Content, _settings)))
            ToggleSettings();
        ShowAddApp();
        _addApp?.ShowTracked();
    }

    public void OpenAddAppTrackedSynced(bool returnToDevicesSync = false)
    {
        _addApp = new AddAppView(_themes, _dbPath, () =>
        {
            if (returnToDevicesSync)
            {
                SetOverlay(_settings);
                _settings?.OpenDevicesSync();
            }
            else
            {
                SetOverlay(null);
            }
            Live.NotifyDataChanged();
        });
        _addApp.OnShown();
        SetOverlay(_addApp);
        _addApp.ShowTrackedSynced();
    }

    /// <summary>
    /// Shows or clears a full-flyout screen. The tab body underneath is collapsed while one is up: WPF would otherwise
    /// recompose it on every scroll frame of the overlay (Year > Wrapped's card is expensive to redraw).
    /// </summary>
    private void SetOverlay(UIElement? screen)
    {
        Overlay.Content = screen;
        Body.Visibility = screen is null ? Visibility.Visible : Visibility.Collapsed;
    }

    // The app detail page (double-click a row in All, Week, Month, Year Matrix, Year Pace) covers the whole flyout; Back or Esc returns.
    private void ShowAppDetail(long appId) =>
        ShowAppDetail(appId, AppDetailRange.Matrix, null);

    private void ShowAppDetail(long appId, AppDetailRange initialRange, DateOnly? initialAnchor) =>
        SetOverlay(new AppDetailView(_dbPath, _themes, Live, appId, () => SetOverlay(null), initialRange, initialAnchor));

    // App-specific settings opened from Today row action pill
    private void ShowAppSettings(long appId) => ShowAppSettings(appId, null);

    /// <param name="under">The screen closing the settings returns to; null for the tab.</param>
    private void ShowAppSettings(long appId, UIElement? under)
    {
        void Back()
        {
            SetOverlay(under);
            Live.NotifyDataChanged();
        }
        var addApp = new AddAppView(_themes, _dbPath, Back);
        addApp.ShowAppSettingsDirect(appId, Back);
        SetOverlay(addApp);
    }

    // ---- the Dailies screen: from the card on Today, from Settings > Games, and from a notification ----

    private DailiesView? _dailies;

    public void ShowDailies()
    {
        _dailies ??= new DailiesView(_dbPath, _themes, Live, CloseDailies, id => ShowAppSettings(id, _dailies), () => ShowReminderSettings());
        SetOverlay(_dailies);
    }

    /// <summary>Its way back says Today, so that is where it leads, also when it was opened over another tab.</summary>
    private void CloseDailies() => SwitchToTab(ShellTab.Today);

    private bool _settingsOverDailies; // Settings was opened by "Reminders": closing it returns to the Dailies screen

    private void ShowReminderSettings()
    {
        OpenedSettings();
        _settingsOverDailies = true;
        SetOverlay(_settings);
        _settings!.ScrollToSection(SettingsCatalogue.Dailies);
    }

    private void CloseSettings()
    {
        var back = _settingsOverDailies;
        _settingsOverDailies = false;
        if (back) ShowDailies();
        else SetOverlay(null);
        RefreshActiveBody(); // a switch may have changed what Today shows
    }

    /// <summary>
    /// The Agent asks a flyout that is showing for another screen (a notification was clicked). False when the window is on its way
    /// out; the Agent then opens a new one.
    /// </summary>
    public bool SwitchScreen(FlyoutLaunchArgs launch)
    {
        if (_closing || !_revealed) return false;
        _switchedUntil = DateTime.UtcNow.AddSeconds(1); // the click took the focus away, and that must not close the flyout now
        OpenLaunchScreen(launch);
        Activate();
        return true;
    }

    private bool _closing;
    private DateTime _switchedUntil = DateTime.MinValue;

    private void OpenLaunchScreen(FlyoutLaunchArgs launch)
    {
        if (launch.Screen == FlyoutLaunchArgs.DailiesScreen) ShowDailies();
    }

    private SettingsView? _settings;
    private ShellTab _current;

    // The Settings page covers the full flyout as an overlay with its own header (< Back, Settings).
    private void ToggleSettings()
    {
        if (_settings is not null && (ReferenceEquals(Overlay.Content, _settings) || ReferenceEquals(Body.Content, _settings)))
        {
            if (_settings.TryCloseSubView()) return;
            CloseSettings();
            return;
        }
        OpenedSettings();
        _settingsOverDailies = false;
        SetOverlay(_settings);
    }
    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        StartupTrace.Mark("sourceInit");
        _hwnd = new WindowInteropHelper(this).Handle;

        // Rounded corners (Windows 11); ignored on Windows 10.
        var pref = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(_hwnd, 33, ref pref, sizeof(int));

        if (_revealed) Place();
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
    }

    private const double OffScreen = -32000;

    /// <summary>Standby only: move the already-rendered window next to the tray icon and take focus.</summary>
    public void Reveal(FlyoutLaunchArgs launch)
    {
        if (_revealed) return;
        var signalled = DateTime.Now;
        _launch = launch;
        _revealed = true;
        var hasOther = CheckHasOtherDevice(_dbPath) || AppSettings.ForFile(_dbPath).Get(Setting.SyncEnabled);
        UpdateDeviceScopeVisibility(hasOther);
        Place();
        Activate();
        (Body.Content as TodayView)?.ResetToToday(); // the flyout opens on the live day
        RefreshActiveBody(); // data went stale while waiting off-screen
        OpenLaunchScreen(launch);
        // Report once the move has been processed and the frame is idle.
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, () =>
            StartupTrace.FlushRevealed((DateTime.Now - signalled).TotalMilliseconds));
    }

    // The anchor monitor's DPI may differ from the DPI WPF started with; WM_DPICHANGED makes WPF
    // rescale, so re-apply the physical-pixel placement afterwards.
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_DPICHANGED = 0x02E0;
        if (msg == WM_DPICHANGED && _placed) Dispatcher.BeginInvoke(Place);
        return IntPtr.Zero;
    }

    private void Place()
    {
        var size = new PxSize((int)Math.Round(DipWidth * _launch.Dpi / 96.0), (int)Math.Round(DipHeight * _launch.Dpi / 96.0));
        var r = FlyoutPlacement.Compute(_launch.Anchor, _launch.Monitor, _launch.Work, size);
        const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;
        SetWindowPos(_hwnd, IntPtr.Zero, r.Left, r.Top, r.Width, r.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        _placed = true;
    }

    private void OnContentRendered(object? sender, EventArgs e)
    {
        _rendered = true;
        // Data loading starts only after the first frame is on screen, so it never delays first paint.
        if (Body.Content is TodayView today) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, today.Start);
        if (Body.Content is WeekView week) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, week.Start);
        if (Body.Content is MonthView monthView) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, monthView.Start);
        if (Body.Content is YearView yearBody) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, yearBody.Start);
        if (Body.Content is AllView allBody) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, allBody.Start);
        if (!_revealed)
        {
            StartupTrace.FlushStandbyReady();
            return;
        }
        Activate();
        StartupTrace.FlushShown();
        OpenLaunchScreen(_launch); // after the first frame, like the data
    }



    private void OnFlyoutPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        var shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        var alt = (Keyboard.Modifiers & ModifierKeys.Alt) != 0;

        // 1. Direct tab switching: Ctrl+1 .. Ctrl+5
        if (ctrl && !alt && !shift && e.Key >= Key.D1 && e.Key <= Key.D5)
        {
            e.Handled = true;
            var targetTab = (ShellTab)(e.Key - Key.D1);
            SwitchToTab(targetTab);
            return;
        }

        // 2. Tab cycling: Ctrl+Tab and Ctrl+Shift+Tab
        if (ctrl && !alt && e.Key == Key.Tab)
        {
            e.Handled = true;
            CycleTab(forward: !shift);
            return;
        }

        // 3. Toggle Settings: Ctrl+,
        if (ctrl && !alt && !shift && e.Key == Key.OemComma)
        {
            e.Handled = true;
            ToggleSettings();
            return;
        }

        // Search Settings: Ctrl+F, while Settings is open
        if (ctrl && !alt && !shift && e.Key == Key.F && Overlay.Content is SettingsView open)
        {
            e.Handled = true;
            open.FocusSearch();
            return;
        }

        // 4. Add App: Ctrl+N
        if (ctrl && !alt && !shift && e.Key == Key.N)
        {
            e.Handled = true;
            ShowAddApp();
            return;
        }

        // 5. Toggle Games: Ctrl+G
        if (ctrl && !alt && !shift && e.Key == Key.G)
        {
            e.Handled = true;
            ToggleGamesOnly();
            return;
        }

        // 6. Date navigation: Alt+Left / Alt+Right
        var key = e.Key == Key.System || e.Key == Key.None ? e.SystemKey : e.Key;
        if (alt && !ctrl && !shift && (key == Key.Left || key == Key.Right))
        {
            // If an overlay is open and Alt+Left was pressed, treat it as Go Back
            if (key == Key.Left && Overlay.Content is not null)
            {
                e.Handled = true;
                HandleGoBack();
                return;
            }

            e.Handled = true;
            var step = key == Key.Left ? -1 : 1;
            NavigateDate(step);
            return;
        }

        // 7. Secondary Go Back: Backspace outside text input
        if (!ctrl && !alt && !shift && e.Key == Key.Back && !IsTextInputElement(Keyboard.FocusedElement))
        {
            if (Overlay.Content is not null || BodyIsDrilldown())
            {
                e.Handled = true;
                HandleGoBack();
                return;
            }
        }

        // 8. Shortcuts guide: '?' (Shift+/)
        if (!ctrl && !alt && shift && (e.Key == Key.OemQuestion || e.Key == Key.Divide) && !IsTextInputElement(Keyboard.FocusedElement))
        {
            e.Handled = true;
            ToggleKeyboardGuide();
            return;
        }

        // 9. ESC navigation
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            HandleEscape();
            return;
        }
    }

    private void ToggleKeyboardGuide()
    {
        if (_settings is not null && (ReferenceEquals(Overlay.Content, _settings) || ReferenceEquals(Body.Content, _settings)))
        {
            if (_settings.TryCloseKeyboardGuide()) return;
            _settings.OpenKeyboardGuide();
            return;
        }

        ToggleSettings();
        _settings?.OpenKeyboardGuide();
    }

    private void HandleEscape()
    {
        // A reset time is never blanked: Esc brings the stored one back first
        if (Keyboard.FocusedElement is Controls.ResetTimeBox reset)
        {
            reset.Restore();
            return;
        }

        // Two-step text input handling
        if (Keyboard.FocusedElement is TextBox tb)
        {
            if (!string.IsNullOrEmpty(tb.Text))
            {
                tb.Text = "";
            }
            else
            {
                LeaveTextField();
            }
            return;
        }

        if (Keyboard.FocusedElement is PasswordBox pb)
        {
            if (!string.IsNullOrEmpty(pb.Password))
            {
                pb.Password = "";
            }
            else
            {
                LeaveTextField();
            }
            return;
        }

        HandleGoBack();
    }

    /// <summary>Takes the focus out of a text field for good: the window would otherwise give it back to the element it remembers, and Esc would never get further.</summary>
    private void LeaveTextField()
    {
        FocusManager.SetFocusedElement(this, null);
        Keyboard.ClearFocus();
        Focus();
    }

    private static bool IsTextInputElement(IInputElement? element) =>
        element is TextBoxBase or PasswordBox;

    private void HandleGoBack()
    {
        if (Overlay.Content is SettingsView settings)
        {
            if (settings.TryCloseSubView() || settings.TryClearSearch()) return;
            CloseSettings();
            return;
        }

        if (Overlay.Content is AddAppView addApp)
        {
            if (addApp.TryGoBack()) return;
            SetOverlay(null);
            Live.NotifyDataChanged();
            return;
        }

        if (Overlay.Content is AppDetailView detail)
        {
            if (detail.TryGoBack()) return;
            SetOverlay(null);
            return;
        }

        if (Overlay.Content is DailiesView)
        {
            CloseDailies();
            return;
        }

        if (Overlay.Content is not null)
        {
            SetOverlay(null);
            return;
        }

        if (Body.Content is TodayView today && today.TryGoBack())
            return;

        if (Body.Content is WeekView week && week.TryGoBack())
            return;

        // Dismiss / close flyout
        Close();
    }

    private void SwitchToTab(ShellTab tab)
    {
        SetOverlay(null);
        foreach (RadioButton b in Header.TabBar.Children)
        {
            if (Enum.TryParse<ShellTab>((string)b.Tag, out var t) && t == tab)
            {
                b.IsChecked = true;
                break;
            }
        }
    }

    private void CycleTab(bool forward)
    {
        var current = (int)_current;
        var next = forward ? (current + 1) % 5 : (current + 4) % 5;
        SwitchToTab((ShellTab)next);
    }

    private void NavigateDate(int step)
    {
        if (Body.Content is TodayView today)
        {
            today.NavigateDay(step);
        }
        else if (Body.Content is WeekView week)
        {
            week.NavigateWeek(step);
        }
        else if (Body.Content is MonthView month)
        {
            month.NavigateMonth(step);
        }
        else if (Body.Content is YearView year)
        {
            year.NavigateYear(step);
        }
    }

    private bool BodyIsDrilldown()
    {
        if (Body.Content is TodayView today && today.IsDrilldown) return true;
        if (Body.Content is WeekView week && week.IsDrilldown) return true;
        return false;
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
