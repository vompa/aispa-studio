using AispaStudio.Contracts;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Export der Kassa-Listen für die Leitung (Export/Import, Aufgabe D; Menü „Ausgabe“ T-125, Fenster T-529) ----------
public partial class PosViewModel
{
    /// <summary>Die zuletzt gewählte Liste und der Dateityp; sie gelten bis zum Abmelden oder Beenden.</summary>
    private string _exportList = "receipts";

    private bool _exportExcel = true;

    /// <summary>„Listen exportieren …“: nur für Inhaberin und Geschäftsführung (<see cref="OwnerLevel"/>) und mit gewählter Kasse.</summary>
    public bool HasExport => OwnerLevel && Register is not null;

    /// <summary>Der Eintrag „Gutscheinliste“ im Menü: wer sie drucken darf (Kassenaufsicht oder „Berichte mit Beträgen“); der Server verlangt dasselbe.</summary>
    public bool ShowsVoucherListGroup => MayPrintVoucherList;

    /// <summary>Der Knopf „Ausgabe“ steht, wenn mindestens ein Eintrag da ist; sonst fehlt er.</summary>
    public bool HasOutput => ShowsVoucherListGroup || HasExport;

    /// <summary>Der Speicherdialog des Fensters; die Ansicht setzt ihn beim Einhängen.</summary>
    public IFileSaver? Files { get; set; }

    /// <summary>Das Export-Fenster ist zu; die Ansicht gibt den Fokus an „Ausgabe“ zurück.</summary>
    public event EventHandler? ExportClosed;

    /// <summary>
    /// Öffnet das Fenster „Kassa-Listen exportieren“ für den Standort der gewählten Kasse. Vorbelegt ist heute, im Reiter „Belege“ der dort eingestellte Tag.
    /// Die Kassen kommen frisch vom Server, weil die Datei auch stillgelegte und andernorts betriebene Kassen des Standorts enthält.
    /// </summary>
    [RelayCommand]
    private async Task OpenExportAsync()
    {
        if (!HasExport || Register is not { } register || Dialogs is not { } dialogs)
        {
            return;
        }

        var registers = (await _api.GetAsync<List<CashRegisterDto>>("api/pos/registers").ConfigureAwait(true)).Value ?? [.. Registers];
        var start = new PosExportStart(
            _locations.FirstOrDefault(l => l.Id == register.LocationId)?.Name ?? "",
            register.LocationId,
            [.. registers.Where(r => r.LocationId == register.LocationId)],
            _exportList,
            _exportExcel,
            IsReceipts ? ReceiptDay : Today,
            Today);
        var target = new PosExportTarget(_api, Files, ShowToast, text => Error = text);
        PosExportDialogViewModel? dialog = null;
        await dialogs.ShowAsync(done => dialog = new PosExportDialogViewModel(start, target, done, Translator)).ConfigureAwait(true);
        if (dialog is null)
        {
            return;
        }

        _exportList = dialog.Selected!;
        _exportExcel = dialog.IsExcel;
        ExportClosed?.Invoke(this, EventArgs.Empty);
    }

    private void NotifyOutputChanged()
    {
        OnPropertyChanged(nameof(ShowsVoucherListGroup));
        OnPropertyChanged(nameof(HasExport));
        OnPropertyChanged(nameof(HasOutput));
    }
}
