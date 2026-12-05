using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Export der Kassa-Listen für die Leitung (Export/Import, Aufgabe D; Menü „Ausgabe“ T-125) ----------
public partial class PosViewModel
{
    private ExportViewModel? _export;

    /// <summary>
    /// Die Listen im Menü „Ausgabe“ der Kopfzeile: Belege, Umsatz, Tagesabschlüsse und Gutscheinbestand der gewählten Kasse. Nur für Inhaberin und Geschäftsführung (<see cref="OwnerLevel"/>) und mit gewählter Kasse;
    /// sonst fehlt die Gruppe. Der Zeitraum ist der Belegtag des Reiters „Belege“, der Pfad wird beim Klick gebildet; die Bestätigung ist der Toast der Shell.
    /// </summary>
    public ExportViewModel? Export => OwnerLevel && Register is not null
        ? _export ??= new ExportViewModel(_api, ExportOptions(), translator: Translator)
        {
            Saved = ShowToast,
            Failed = text => Error = text,
            Files = Files,
        }
        : null;

    public bool HasExport => Export is not null;

    /// <summary>Die Gruppe „Gutscheinliste“ im Menü: wer sie drucken darf (Kassenaufsicht oder „Berichte mit Beträgen“); der Server verlangt dasselbe.</summary>
    public bool ShowsVoucherListGroup => MayPrintVoucherList;

    /// <summary>Der Knopf „Ausgabe“ steht, wenn mindestens eine Gruppe da ist; sonst fehlt er.</summary>
    public bool HasOutput => ShowsVoucherListGroup || HasExport;

    /// <summary>Zwischen den Gruppen „Gutscheinliste“ und „Listen“ steht ein Trenner, solange beide da sind.</summary>
    public bool ShowsOutputSeparator => ShowsVoucherListGroup && HasExport;

    /// <summary>Der Speicherdialog des Fensters; die Ansicht setzt ihn beim Einhängen und er gilt für die Listen (auch wenn sie erst danach entstehen).</summary>
    public IFileSaver? Files
    {
        get;
        set
        {
            field = value;
            if (_export is not null)
            {
                _export.Files = value;
            }
        }
    }

    private void NotifyOutputChanged()
    {
        OnPropertyChanged(nameof(ShowsVoucherListGroup));
        OnPropertyChanged(nameof(HasExport));
        OnPropertyChanged(nameof(HasOutput));
        OnPropertyChanged(nameof(ShowsOutputSeparator));
    }

    private List<ExportOption> ExportOptions() =>
    [
        .. ListExportOptions.Pair(T(TextKeys.Keys.Pos.Export.ReceiptList), format => ExportPath("receipts", format, withDay: true), Translator),
        .. ListExportOptions.Pair(T(TextKeys.Keys.Pos.View.PairLabel), format => ExportPath("revenue-days", format, withDay: true), Translator),
        .. ListExportOptions.Pair(T(TextKeys.Keys.Pos.View.PairLabel2), format => ExportPath("revenue-payments", format, withDay: true), Translator),
        .. ListExportOptions.Pair(T(TextKeys.Keys.Pos.View.PairLabel3), format => ExportPath("revenue-treatments", format, withDay: true), Translator),
        .. ListExportOptions.Pair(T(TextKeys.Keys.Pos.View.PairLabel4), format => ExportPath("day-closings", format, withDay: true), Translator),
        .. ListExportOptions.Pair(T(TextKeys.Keys.Pos.Export.VoucherStock), format => ExportPath("vouchers", format, withDay: false), Translator),
    ];

    private string ExportPath(string list, string format, bool withDay)
    {
        var range = withDay ? $"&from={ListExportOptions.Day(ReceiptDay)}&until={ListExportOptions.Day(ReceiptDay)}" : "";
        return $"api/pos/locations/{Register?.LocationId}/export?list={list}{range}&format={format}";
    }
}
