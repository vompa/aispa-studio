using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Der Handscanner tippt auch in „Menge“ und „Gezählt“ und schließt mit Enter ab (T-524). Die Ansicht merkt sich den Wert beim Betreten des Feldes und, was vor dem letzten
/// Tippschwall dort stand, und fragt bei Enter das Modell, ob dort ein Code steht.
/// </summary>
internal static class ScanGuard
{
    /// <summary>So lange Pause liegt zwischen dem Tippen eines Menschen und dem ersten Zeichen des Scanners; dessen Zeichen folgen dichter.</summary>
    private const long PauseMilliseconds = 200;

    /// <summary>
    /// <paramref name="take"/> bekommt das Feld, seinen Wert beim Betreten und den Text vor dem letzten Tippschwall; wahr heißt: es war ein Scan, die Taste ist verbraucht.
    /// </summary>
    public static void Attach(Control root, Func<TextBox, string, string, bool> take)
    {
        var before = "";
        var typed = "";
        var last = 0L;
        root.AddHandler(InputElement.TextInputEvent, (_, e) =>
        {
            if (e.Source is not TextBox field)
            {
                return;
            }

            var now = Environment.TickCount64;
            if (now - last >= PauseMilliseconds)
            {
                // Noch ohne das neue Zeichen; eine Markierung wird gleich überschrieben und zählt nicht mehr dazu.
                var text = field.Text ?? "";
                var (start, end) = (Math.Min(field.SelectionStart, field.SelectionEnd), Math.Max(field.SelectionStart, field.SelectionEnd));
                typed = end > start && end <= text.Length ? text.Remove(start, end - start) : text;
            }

            last = now;
        }, RoutingStrategies.Tunnel);
        root.AddHandler(InputElement.GotFocusEvent, (_, e) =>
        {
            if (e.Source is TextBox field)
            {
                before = field.Text ?? "";
            }
        });
        // Im Tunnel, damit Enter nach einem Scan nicht noch etwas anderes auslöst.
        root.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && e.Source is TextBox field && take(field, before, typed))
            {
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
    }
}
