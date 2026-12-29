using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using TimeSink.Core.Flyout;
using TimeSink.Core.Usage;
using TimeSink.UI.Theming;

namespace TimeSink.UI;

public partial class App : Application
{
    public const string MutexName = @"Local\TimeSink.UI";
    private static readonly TimeSpan StandbyTimeout = TimeSpan.FromSeconds(10);

    private Mutex? _mutex;
    private EventWaitHandle? _closeEvent, _showEvent, _screenEvent;
    private RegisteredWaitHandle? _closeWait, _showWait, _screenWait;
    private System.Diagnostics.Process? _parentProcess;

    protected override void OnStartup(StartupEventArgs e)
    {
        StartupTrace.Mark("onStartup");
        base.OnStartup(e);
        // The refresh methods are async void and catch only database errors; anything else would end the process
        // from a background refresh, so a failed refresh is dropped and the next tick tries again.
        DispatcherUnhandledException += (_, args) =>
        {
            System.Diagnostics.Debug.WriteLine(args.Exception);
            args.Handled = true;
        };
        TimeSink.UI.Services.SmoothScroll.Install();

        // Story 48: formatting follows the user's Windows regional settings (never overridden, including the 12/24 h
        // clock). Threads that WPF or tasks create start from the same culture, and XAML text formatting (default en-US)
        // is told to use it too.
        var culture = ClockFormat.WindowsCulture();
        CultureInfo.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(System.Windows.Markup.XmlLanguage.GetLanguage(culture.IetfLanguageTag)));

        _mutex = new Mutex(true, MutexName, out var isFirst);
        if (!isFirst)
        {
            _mutex.Dispose();
            _mutex = null;
            Shutdown();
            return;
        }

        var standby = e.Args.Contains(FlyoutProtocol.StandbyArg);
        var keep = e.Args.Contains(FlyoutProtocol.KeepArg);

        var parentPid = FlyoutProtocol.TryGetParentPid(e.Args);
        if (!parentPid.HasValue && standby)
        {
            var agents = System.Diagnostics.Process.GetProcessesByName("TimeSink.Agent");
            if (agents.Length > 0)
                parentPid = agents[0].Id;
            else
            {
                Shutdown();
                return;
            }
        }

        if (!FlyoutLaunchArgs.TryParse(e.Args, out var launch))
        {
            // Started by hand (or standby, before the Agent says where): bottom-right of the primary work area.
            var wa = SystemParameters.WorkArea;
            var screen = new PxRect(0, 0, (int)SystemParameters.PrimaryScreenWidth, (int)SystemParameters.PrimaryScreenHeight);
            var work = new PxRect((int)wa.Left, (int)wa.Top, (int)wa.Right, (int)wa.Bottom);
            launch = new FlyoutLaunchArgs(new PxRect(work.Right - 24, work.Bottom, work.Right, work.Bottom + 24), screen, work, 96);
        }

        var prepared = Program.Prepare.GetAwaiter().GetResult();
        var themes = new ThemeService { Compact = prepared.Compact };
        themes.Apply(prepared.Theme);
        StartupTrace.Mark("themed");

        var window = new FlyoutWindow(launch, themes, prepared.DbPath, prepared.Tab, standby);
        StartupTrace.Mark("windowBuilt");

        if (parentPid.HasValue)
        {
            try
            {
                _parentProcess = System.Diagnostics.Process.GetProcessById(parentPid.Value);
                if (_parentProcess.HasExited)
                {
                    Shutdown();
                    return;
                }
                _parentProcess.EnableRaisingEvents = true;
                _parentProcess.Exited += (_, _) =>
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        try { window.Close(); } catch { }
                        Shutdown();
                    });
                };
            }
            catch (ArgumentException)
            {
                Shutdown();
                return;
            }
        }

        _closeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, FlyoutProtocol.CloseEventName);
        _closeWait = ThreadPool.RegisterWaitForSingleObject(_closeEvent,
            (_, _) => Dispatcher.BeginInvoke(window.Close), null, Timeout.Infinite, false);

        // A notification was clicked while this window shows: switch, and take the hand-off file away to say so.
        _screenEvent = new EventWaitHandle(false, EventResetMode.AutoReset, FlyoutProtocol.ScreenEventName);
        _screenWait = ThreadPool.RegisterWaitForSingleObject(_screenEvent, (_, _) => Dispatcher.BeginInvoke(() =>
        {
            try
            {
                if (FlyoutLaunchArgs.TryParseFileText(File.ReadAllText(FlyoutProtocol.HandoffPath), out var l) && window.SwitchScreen(l))
                    File.Delete(FlyoutProtocol.HandoffPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }), null, Timeout.Infinite, false);

        if (standby)
        {
            // Wait (off-screen, already rendered) for the Agent's Show signal; give up unless asked to stay.
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, FlyoutProtocol.ShowEventName);
            _showWait = ThreadPool.RegisterWaitForSingleObject(_showEvent, (_, timedOut) =>
            {
                if (timedOut) { Dispatcher.BeginInvoke(window.Close); return; }
                Dispatcher.BeginInvoke(() =>
                {
                    string text;
                    try { text = File.ReadAllText(FlyoutProtocol.HandoffPath); } catch (IOException) { window.Close(); return; }
                    if (FlyoutLaunchArgs.TryParseFileText(text, out var l)) window.Reveal(l);
                    else window.Close();
                });
            }, null, keep ? Timeout.InfiniteTimeSpan : StandbyTimeout, true);
        }

#if DEBUG
        if (Environment.GetEnvironmentVariable("TS_SCREENSHOT_SETTINGS") is { Length: > 0 } outPath)
        {
            window.Loaded += async (_, _) =>
            {
                await Task.Delay(500);
                var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
                    (int)window.ActualWidth, (int)window.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(window);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                using (var fs = File.Create(outPath)) encoder.Save(fs);
                Shutdown();
            };
        }
#endif
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _closeWait?.Unregister(null);
        _showWait?.Unregister(null);
        _screenWait?.Unregister(null);
        _closeEvent?.Dispose();
        _showEvent?.Dispose();
        _screenEvent?.Dispose();
        _parentProcess?.Dispose();
        if (_mutex is not null)
        {
            _mutex.ReleaseMutex();
            _mutex.Dispose();
        }
        base.OnExit(e);
    }
}
