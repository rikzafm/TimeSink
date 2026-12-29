using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using TimeSink.Core.Dailies;

namespace TimeSink.UI.Controls;

/// <summary>
/// The field a Daily reset is typed into. It reads any time <see cref="ResetTime.TryParse"/> accepts and shows it in the user's
/// clock format. Enter or leaving the field hands over a valid time and redraws it; text that is not a time stays as typed and is
/// never handed over. Escape brings the stored time back (<see cref="Restore"/>, called by the window, which sees Escape first).
/// </summary>
internal sealed class ResetTimeBox : TextBox
{
    private int? _stored;

    public ResetTimeBox()
    {
        BorderThickness = new Thickness(0);
        Background = Brushes.Transparent;
        TextAlignment = TextAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        FontWeight = FontWeights.SemiBold;
        MaxLength = 14;
        SetResourceReference(ForegroundProperty, "Brush.Text");
        SetResourceReference(TextBoxBase.CaretBrushProperty, "Brush.Text");
        SetResourceReference(FontFamilyProperty, "FontFamily.Ui");
        SetResourceReference(FontSizeProperty, "Double.FontSize.Body");
        GotKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(SelectAll);
        LostKeyboardFocus += (_, _) => Commit();
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            if (Commit()) MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        };
    }

    /// <summary>Whether an emptied field means no time. If not, leaving it empty brings the stored time back.</summary>
    public bool AllowEmpty { get; init; }

    /// <summary>The stored reset in minutes after midnight, or null when none is. Setting it redraws the text.</summary>
    public int? Minute
    {
        get => _stored;
        set { _stored = value; Text = value is { } m ? ResetTime.Format(m, CultureInfo.CurrentCulture) : ""; }
    }

    /// <summary>The time the text reads as now, or null when it is empty or no time.</summary>
    public int? Typed => ResetTime.TryParse(Text, CultureInfo.CurrentCulture, out var m) ? m : null;

    /// <summary>True when there is text and it is not a time.</summary>
    public bool Invalid => Text.Trim().Length > 0 && Typed is null;

    /// <summary>A new valid time was entered.</summary>
    public event Action<int>? Entered;

    /// <summary>Takes over the typed time. False when the text is no time; an emptied field takes the stored time back.</summary>
    public bool Commit()
    {
        if (Text.Trim().Length == 0) { Minute = AllowEmpty ? null : _stored; return true; }
        if (Typed is not { } typed) return false;
        var changed = typed != _stored;
        Minute = typed;
        if (changed) Entered?.Invoke(typed);
        return true;
    }

    /// <summary>Escape: puts the stored time back. When it is already shown, leaves the field.</summary>
    public void Restore()
    {
        var before = Text;
        Minute = _stored;
        if (Text == before) Keyboard.ClearFocus();
        else SelectAll();
    }
}
