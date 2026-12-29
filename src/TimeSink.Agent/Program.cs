using TimeSink.Agent.Native;
using TimeSink.Core.Data;
using TimeSink.Core.Flyout;
using TimeSink.Core.Icons;
using TimeSink.Core.Ipc;
using TimeSink.Core.Settings;

namespace TimeSink.Agent;

internal static class Program
{
    private static uint s_taskbarCreated;
    private static nint s_hwnd;
    private static nint s_icon;
    private static Db? s_db;
    private static TrackingHost? s_tracking;
    private static IpcServer? s_ipc;
    private static string s_pipeName = "";
    private static BackupScheduler? s_backup;
    private static AlertHost? s_alerts;
    private static SteamScanHost? s_steam;
    private static SyncAgentHost? s_sync;
    private static string s_dbPath = "";
    private static FlyoutHost? s_flyout;
    private static string s_tip = AppName;
    private static string? s_balloonScreen; // where a click on the last balloon leads

    private const uint IconResourceVersion = 0x00030000; // the version CreateIconFromResourceEx requires
    private const uint TrayCallback = NativeMethods.WM_APP + 1;
    private const uint SetIconMessage = NativeMethods.WM_APP + 4; // WM_APP + 2/3 are TrackingHost's
    private static string s_requestedIcon = IconCatalogue.DefaultId;
    private const string AppName = "TimeSink";
    private const uint IdOpen = 1, IdQuit = 2;
    private const string ClassName = "TimeSink.Agent.MessageWindow";

    private static int Main(string[] args)
    {
        // Spike/diagnostic: prove AOT + SQLite end to end without a tray. `--smoke <dbPath>`.
        if (args.Length == 2 && args[0] == "--smoke")
            return Smoke(args[1]);

        NativeMethods.SetProcessDpiAwarenessContext(NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

        using var mutex = new Mutex(true, @"Local\TimeSink.Agent", out var isFirst);
        if (!isFirst) return 0;

        // `--db <path>` overrides the database location (testing).
        var dbPath = args.Length == 2 && args[0] == "--db" ? args[1] : Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TimeSink", "timesink.db");
        s_dbPath = dbPath;
        var scratch = args.Length == 2 && args[0] == "--db" ? dbPath : null;
        if (scratch is not null) Environment.SetEnvironmentVariable("TIMESINK_DB", scratch); // inherited by the UI we spawn
        s_pipeName = PipeNames.For(scratch);
        s_db = Db.Open(dbPath);

        SeedAutostart(dbPath);
        LowerPower();
        return RunMessageLoop();
    }

    // Not for `--db` scratch runs: tests must not write the real Run key.
    private static void SeedAutostart(string dbPath)
    {
        if (Environment.GetEnvironmentVariable("TIMESINK_DB") is not null) return;
        try
        {
            var exe = Environment.ProcessPath;
            if (exe is null) return;
            new Autostart(new RegistryRunKey(), exe).Reconcile(new FileSettingsSource(dbPath));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Log.Error(ex.Message);
        }
    }

    /// <summary>implementation.md 6.6: below-normal priority and EcoQoS.</summary>
    private static unsafe void LowerPower()
    {
        var self = NativeMethods.GetCurrentProcess();
        NativeMethods.SetPriorityClass(self, NativeMethods.BELOW_NORMAL_PRIORITY_CLASS);
        var state = new PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = 1, StateMask = 1 };
        NativeMethods.SetProcessInformation(self, 4, &state, (uint)sizeof(PROCESS_POWER_THROTTLING_STATE));
    }

    private static int Smoke(string dbPath)
    {
        using var db = Db.Open(dbPath);
        db.InsertApp(@"c:\smoke\test.exe", "Smoke", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        return db.GetApps().Count == 1 && db.SchemaVersion == 1 ? 0 : 1;
    }

    private static unsafe int RunMessageLoop()
    {
        s_taskbarCreated = NativeMethods.RegisterWindowMessage("TaskbarCreated");
        var instance = NativeMethods.GetModuleHandle(0);
        s_icon = LoadTrayIcon(AppSettings.ForFile(s_dbPath).Get(Setting.AppIcon));
        if (s_icon == 0) s_icon = NativeMethods.LoadIcon(0, NativeMethods.IDI_APPLICATION); // never add the tray entry without an icon

        fixed (char* className = ClassName)
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = instance,
                lpszClassName = className,
            };
            if (NativeMethods.RegisterClassEx(&wc) == 0) return 2;
        }

        s_hwnd = NativeMethods.CreateWindowEx(0, ClassName, null, 0, 0, 0, 0, 0,
            0, 0, instance, 0); // hidden top-level (never shown): message-only windows do not receive the TaskbarCreated broadcast
        if (s_hwnd == 0) return 3;

        AddTrayIcon();
        s_flyout = new FlyoutHost(new WindowsFlyoutPort(s_hwnd), InstantOpen);

        s_ipc = new IpcServer(s_pipeName, () => s_tracking?.CurrentState ?? new StateMessage(false, []), Log.Error);
        s_ipc.IconRequested += id => { s_requestedIcon = IconCatalogue.Resolve(id); NativeMethods.PostMessage(s_hwnd, SetIconMessage, 0, 0); };
        s_ipc.Start();
        s_tracking = new TrackingHost(s_db!, s_hwnd, s_ipc.Publish);
        s_tracking.Start();
        s_backup = new BackupScheduler(s_dbPath, s_hwnd);
        s_backup.Start();
        s_alerts = new AlertHost(s_db!, s_hwnd, ShowBalloon, SetDailiesTip);
        s_alerts.Start();
        s_steam = new SteamScanHost(s_dbPath);
        s_steam.Start();
        s_sync = new SyncAgentHost(s_dbPath, s_hwnd);
        s_ipc.SyncRequested += () => s_sync.SyncNow();
        s_ipc.SyncPassphraseSet += passphrase =>
        {
            try
            {
                s_sync?.OnSyncPassphraseSet(passphrase);
            }
            catch (Exception ex)
            {
                Log.Error($"sync passphrase set: {ex.Message}");
            }
        };
        s_ipc.SyncPassphraseCleared += () =>
        {
            try
            {
                s_sync?.OnSyncPassphraseCleared();
            }
            catch (Exception ex)
            {
                Log.Error($"sync passphrase clear: {ex.Message}");
            }
        };
        s_sync.Start();

        MSG msg;
        while (NativeMethods.GetMessageW(&msg, 0, 0, 0) > 0)
            NativeMethods.DispatchMessageW(&msg);

        s_sync?.Dispose();
        s_steam?.Dispose();
        s_ipc?.Dispose();
        s_db?.Dispose();
        return 0;
    }

    private static unsafe void AddTrayIcon()
    {
        var nid = NewNotifyData();
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_ADD, &nid);
    }

    /// <summary>Shows a tray balloon (a toast on current Windows) from the tray icon. Local only: no network, no toast package.</summary>
    private static unsafe void ShowBalloon(string title, string body, string? screen)
    {
        s_balloonScreen = screen;
        var nid = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = s_hwnd,
            uID = 1,
            uFlags = NativeMethods.NIF_INFO,
            dwInfoFlags = NativeMethods.NIIF_INFO,
        };
        for (var i = 0; i < Math.Min(title.Length, 63); i++) nid.szInfoTitle[i] = title[i];
        for (var i = 0; i < Math.Min(body.Length, 255); i++) nid.szInfo[i] = body[i];
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, &nid);
    }

    /// <summary>Builds the tray HICON for an icon id at the system small-icon size. 0 (no icon) if the frame cannot be loaded.</summary>
    private static unsafe nint LoadTrayIcon(string id)
    {
        var px = NativeMethods.GetSystemMetricsForDpi(NativeMethods.SM_CXSMICON, NativeMethods.GetDpiForSystem());
        var frame = IconCatalogue.ReadFrame(id, px);
        fixed (byte* p = frame)
            return NativeMethods.CreateIconFromResourceEx(p, (uint)frame.Length, true, IconResourceVersion, px, px, 0);
    }

    /// <summary>The UI applied a new icon: swap it on the live tray entry and free the old handle.</summary>
    private static unsafe void ApplyTrayIcon()
    {
        var fresh = LoadTrayIcon(s_requestedIcon);
        if (fresh == 0) return;
        var old = s_icon;
        s_icon = fresh;
        var nid = new NOTIFYICONDATAW { cbSize = (uint)sizeof(NOTIFYICONDATAW), hWnd = s_hwnd, uID = 1, uFlags = NativeMethods.NIF_ICON, hIcon = fresh };
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, &nid);
        if (old != 0) NativeMethods.DestroyIcon(old);
    }

    private static unsafe void RemoveTrayIcon()
    {
        var nid = NewNotifyData();
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, &nid);
    }

    private static unsafe NOTIFYICONDATAW NewNotifyData()
    {
        var nid = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = s_hwnd,
            uID = 1,
            uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP,
            uCallbackMessage = TrayCallback,
            hIcon = s_icon,
        };
        WriteTip(&nid);
        return nid;
    }

    private static unsafe void WriteTip(NOTIFYICONDATAW* nid)
    {
        for (var i = 0; i < Math.Min(s_tip.Length, 127); i++) nid->szTip[i] = s_tip[i];
    }

    /// <summary>Puts the dailies line under the app name in the tray tooltip, or takes it away. After an Explorer restart <see cref="AddTrayIcon"/> writes it again.</summary>
    private static unsafe void SetDailiesTip(string? line)
    {
        var tip = line is null ? AppName : AppName + "\n" + line;
        if (tip == s_tip) return;
        s_tip = tip;
        var nid = new NOTIFYICONDATAW { cbSize = (uint)sizeof(NOTIFYICONDATAW), hWnd = s_hwnd, uID = 1, uFlags = NativeMethods.NIF_TIP };
        WriteTip(&nid);
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, &nid);
    }

    private static void ShowMenu()
    {
        var menu = NativeMethods.CreatePopupMenu();
        NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, IdOpen, "Open");
        NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, IdQuit, "Quit");
        NativeMethods.GetCursorPos(out var pt);
        NativeMethods.SetForegroundWindow(s_hwnd); // required so the menu dismisses on outside click
        var cmd = (uint)NativeMethods.TrackPopupMenu(menu,
            NativeMethods.TPM_RETURNCMD | NativeMethods.TPM_RIGHTBUTTON | NativeMethods.TPM_BOTTOMALIGN,
            pt.X, pt.Y, 0, s_hwnd, 0);
        NativeMethods.DestroyMenu(menu);
        Handle(cmd);
    }

    private static void Handle(uint command)
    {
        if (command == IdOpen) s_flyout?.OnTrayClick();
        else if (command == IdQuit) NativeMethods.DestroyWindow(s_hwnd);
    }

    private static bool InstantOpen() => AppSettings.ForFile(s_dbPath).Get(Setting.InstantOpen);

    [System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static nint WndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        if (msg == s_taskbarCreated && s_taskbarCreated != 0)
        {
            AddTrayIcon(); // Explorer restarted: tray icons were wiped.
            return 0;
        }
        if (s_tracking is { } tracking && tracking.HandleMessage(msg, wParam))
            return msg == NativeMethods.WM_POWERBROADCAST ? 1 : 0;
        if (s_backup is { } backup && backup.HandleMessage(msg, wParam)) return 0;
        if (s_alerts is { } alerts && alerts.HandleMessage(msg, wParam)) return 0;
        if (s_sync is { } sync && sync.HandleMessage(msg)) return 0;
        switch (msg)
        {
            case TrayCallback:
                var ev = (uint)(lParam & 0xFFFF);
                if (ev == NativeMethods.WM_RBUTTONUP || ev == NativeMethods.WM_CONTEXTMENU) ShowMenu();
                else if (ev == NativeMethods.WM_LBUTTONUP) s_flyout?.OnTrayClick();
                else if (ev == NativeMethods.NIN_BALLOONUSERCLICK) s_flyout?.OnNotificationClick(s_balloonScreen);
                else if (ev == NativeMethods.WM_MOUSEMOVE) s_flyout?.OnTrayHover();
                return 0;
            case SetIconMessage:
                ApplyTrayIcon();
                return 0;
            case NativeMethods.WM_DESTROY:
                s_sync?.Dispose();
                s_backup?.Stop();
                s_alerts?.Stop();
                s_tracking?.Stop();
                RemoveTrayIcon();
                NativeMethods.PostQuitMessage(0);
                return 0;
        }
        return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
    }
}
