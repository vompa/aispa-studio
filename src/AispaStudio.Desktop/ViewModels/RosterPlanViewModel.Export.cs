using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Knopf „Exportieren“: Dialog mit Vorschau (Brief 5.27a, ADR 0123, T-346) ----------
public sealed partial class RosterPlanViewModel
{
    /// <summary>Der Speicherdialog des Fensters; die Ansicht setzt ihn beim Einhängen, der Export-Dialog speichert darüber.</summary>
    public IFileSaver? Files { get; set; }

    /// <summary>Zeichnet die PDF-Seiten der Vorschau; Tests setzen einen eigenen.</summary>
    public IPdfPageRenderer PdfRenderer { get; init; } = new PdfiumPageRenderer();

    /// <summary>Öffnet den Druckdialog; ohne Angabe der von Windows (ADR 0101).</summary>
    public IDocumentPrinter? Printer { get; init; }

    /// <summary>
    /// Die Arten, die die angemeldete Person darf, in der Reihenfolge des Dialogs. Auf der Personenkarte nur die Tabelle für Inhaberin und Geschäftsführung; im Wochenplan der Aushang für die
    /// Standortleitung, der persönliche Plan für sie oder für Personen mit Mitarbeitendenprofil und Kalenderrecht („Mein Dienstplan“, sonst antwortet der Server mit 403), „Dienste am Tag“ für alle mit Kalender und die Tabelle für Inhaberin und Geschäftsführung.
    /// </summary>
    public IReadOnlyList<RosterExportKind> ExportKinds => IsCard
        ? _context.IsOwnerLevel ? [RosterExportKind.Table] : []
        :
        [
            .. _context.CanPlan ? [RosterExportKind.Notice] : Array.Empty<RosterExportKind>(),
            .. _context.CanPlan || (_context.User.EmployeeId is not null && _context.User.Rights.Contains(AccessRight.ViewCalendar))
                ? [RosterExportKind.Personal]
                : Array.Empty<RosterExportKind>(),
            .. _context.User.Rights.Contains(AccessRight.ViewCalendar) ? [RosterExportKind.DutyDay] : Array.Empty<RosterExportKind>(),
            .. _context.IsOwnerLevel ? [RosterExportKind.Table] : Array.Empty<RosterExportKind>(),
        ];

    /// <summary>Der Knopf „Exportieren“ steht nur, wenn es mindestens eine Art gibt.</summary>
    public bool CanExport => ExportKinds.Count > 0;

    /// <summary>Öffnet den Dialog für Standort und Woche; er bleibt nach jeder Aktion offen und gibt beim Schließen die Vorschau frei.</summary>
    [RelayCommand]
    private async Task OpenExportAsync()
    {
        if (!CanExport || SelectedLocation is not { Id: { } locationId } location || Dialogs is not { } dialogs)
        {
            return;
        }

        var own = _context.User.EmployeeId;
        var setup = new RosterExportSetup(locationId, location.Label, WeekStart, _week, ExportKinds, own,
            _week?.Employees.FirstOrDefault(r => r.EmployeeId == own)?.DisplayName ?? _context.User.DisplayName, _context.CanPlan, TodayAt(locationId), _employeeId);
        var services = new RosterExportServices(_context.Api, PdfRenderer, Printer ?? new WindowsPrintDialogPrinter(Translator), Files, _context.Time, text => _context.Toast.Show(text));
        RosterExportDialogViewModel? dialog = null;
        await dialogs.ShowAsync(done => dialog = new RosterExportDialogViewModel(setup, services, done, Translator)).ConfigureAwait(true);
        dialog?.Dispose();
    }
}
