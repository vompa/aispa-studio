using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>Zeiten einer Woche (R05 Slice 99): Übersicht für alle im Bereich Team und die Zeiten einer Person auf ihrer Karte; das Verhalten steht im Modell.</summary>
public partial class TimesheetView : UserControl
{
    /// <summary>Luft um die gewählte Zelle nach dem Rollen (ihr Abstand zu den Nachbarn); ohne sie stünde ihr Rand auf der Kante, und das Runden des Layouts schöbe ihn darüber.</summary>
    private const double CellAir = 4;

    /// <summary>Waagrechter Stand der Tabelle, bevor <see cref="RevealOpenCell"/> sie verschoben hat.</summary>
    private double? _offsetBeforeReveal;

    private double _revealedWidth;

    public TimesheetView()
    {
        InitializeComponent();
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is TimesheetViewModel times)
            {
                StorageFileSaver.BindWindow(times.Files, times, window, saver => times.Files = saver);
            }
        });
    }

    /// <summary>
    /// Rollt die gewählte Zelle ins Bild. Von der Breite der Ansicht ist nur der Teil bis <paramref name="visibleWidth"/> zu sehen, der Rest liegt unter etwas anderem;
    /// um so viel bekommt die Tabelle rechts Rollweg, sonst kämen die letzten Tage nicht darunter hervor. Ohne gewählte Zelle fällt der zusätzliche Rollweg weg, und eine
    /// verschobene Tabelle steht wieder wie vorher.
    /// </summary>
    public void RevealOpenCell(double visibleWidth)
    {
        var covered = Math.Max(0, Bounds.Width - visibleWidth);
        var cell = this.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Classes.Contains("tcell") && b.Classes.Contains("open"));
        TimesTable.Margin = new Thickness(0, 0, cell is null ? 0 : covered, 0);
        if (cell is null)
        {
            if (_offsetBeforeReveal is { } before)
            {
                UpdateLayout();
                TimesTableScroll.Offset = TimesTableScroll.Offset.WithX(before);
                _offsetBeforeReveal = null;
            }

            return;
        }

        UpdateLayout();
        // Bei anderer sichtbarer Breite (Fenster) zuerst zurück, sonst bliebe die Tabelle weiter verschoben als nötig; ein anderer Tag bei gleicher Breite verschiebt nur nach Bedarf.
        if (_offsetBeforeReveal is { } start && visibleWidth != _revealedWidth)
        {
            TimesTableScroll.Offset = TimesTableScroll.Offset.WithX(start);
        }

        _revealedWidth = visibleWidth;
        cell.BringIntoView(new Rect(cell.Bounds.Size).Inflate(CellAir));
        UpdateLayout();
        if (cell.TranslatePoint(new Point(cell.Bounds.Width + CellAir, 0), this) is { } right && right.X > visibleWidth)
        {
            _offsetBeforeReveal ??= TimesTableScroll.Offset.X;
            TimesTableScroll.Offset = TimesTableScroll.Offset.WithX(Math.Ceiling(TimesTableScroll.Offset.X + right.X - visibleWidth));
        }
    }
}
