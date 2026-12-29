using TimeSink.Agent.Native;
using TimeSink.Core.Alerts;
using TimeSink.Core.Dailies;
using TimeSink.Core.Data;
using TimeSink.Core.Flyout;

namespace TimeSink.Agent;

/// <summary>
/// Goal/limit alerts, the weekly summary (story 41) and the dailies reminders: every 30 s asks <see cref="AlertEngine"/> and
/// <see cref="DailyReminders"/> what is due and shows it as a tray balloon, and keeps the tooltip's dailies line up to date. Runs on the message-loop thread next to tracking (same database connection), cheap: two settings
/// reads when both switches are off, a few small queries otherwise. Notifies only; nothing is ever blocked.
/// </summary>
internal sealed class AlertHost
{
    private const nuint TimerId = 3;
    private const uint CheckMs = 30 * 1000;

    private readonly AlertEngine _engine;
    private readonly DailyReminders _dailies;
    private readonly nint _hwnd;
    private readonly Action<string, string, string?> _show;
    private readonly Action<string?> _status;

    /// <param name="show">Shows a balloon: its title, its body and the flyout screen a click on it opens (null for the normal one).</param>
    /// <param name="status">Takes the dailies line of the tooltip after every check; null when there is none.</param>
    public AlertHost(Db db, nint hwnd, Action<string, string, string?> show, Action<string?> status)
    {
        _engine = new AlertEngine(db, TimeZoneInfo.Local);
        _dailies = new DailyReminders(db, TimeZoneInfo.Local, UserClock.Format);
        _hwnd = hwnd;
        _show = show;
        _status = status;
    }

    public void Start()
    {
        NativeMethods.SetTimer(_hwnd, TimerId, CheckMs, 0);
        Check();
    }

    public void Stop() => NativeMethods.KillTimer(_hwnd, TimerId);

    /// <summary>Handles a window message; returns true if consumed.</summary>
    public bool HandleMessage(uint msg, nuint wParam)
    {
        if (msg != NativeMethods.WM_TIMER || wParam != TimerId) return false;
        Check();
        return true;
    }

    private void Check()
    {
        try
        {
            foreach (var n in _engine.Check(DateTimeOffset.UtcNow))
            {
                Log.Info($"alert shown: {n.Kind}");
                _show(n.Title, n.Body, null);
            }
        }
        catch (Exception ex) { Log.Error($"alerts: {ex.GetType().Name}: {ex.Message}"); }

        try
        {
            var check = _dailies.Check(DateTimeOffset.UtcNow);
            _status(check.Status);
            if (check.Notice is not { } notice) return;
            Log.Info("dailies reminder shown");
            _show(notice.Title, notice.Body, FlyoutLaunchArgs.DailiesScreen);
        }
        catch (Exception ex) { Log.Error($"dailies: {ex.GetType().Name}: {ex.Message}"); }
    }
}
