using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- „Auskunft als PDF“ und „Stammblatt als PDF“ in der Kundenkarte (PDF-Ausgaben C und E, ADR 0092) ----------
public partial class CustomersViewModel
{
    /// <summary>
    /// Knopfblock der Datenschutz-Auskunft der ausgewählten Person; ohne Senden: die Leitung übergibt die Auskunft persönlich oder schickt sie selbst.
    /// Ob Gesundheitsangaben darin stehen, entscheidet die API nach dem Recht der angemeldeten Person.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDataAccessOpen))]
    public partial DocumentActionsViewModel? DataAccessDocument { get; private set; }

    /// <summary>Meldung nach dem Speichern oder Drucken („Gespeichert: Auskunft-Eva-Muster.pdf“), vom Bildschirmleser angesagt.</summary>
    [ObservableProperty]
    public partial string? DataAccessMessage { get; private set; }

    public bool IsDataAccessOpen => DataAccessDocument is not null;

    /// <summary>Erklärsatz der Karte „Auskunft über gespeicherte Daten“; die Rechtsgrundlage nennt die API nach dem Sitz des Unternehmens.</summary>
    [ObservableProperty]
    public partial string DataAccessNotice { get; private set; } = DataAccessText(null, translator ?? Translations.German);

    /// <summary>Ohne Antwort der API steht der Satz ohne Rechtsgrundlage da, statt eine falsche zu nennen.</summary>
    private static string DataAccessText(string? basis, ITranslator texts) =>
        basis is null ? texts.Translate(TextKeys.Keys.Customers.DataAccess.Notice) : texts.Translate(TextKeys.Keys.Customers.DataAccess.NoticeWithBasis, new { basis });

    [RelayCommand]
    private async Task ToggleDataAccessAsync()
    {
        DataAccessMessage = null;
        DataAccessDocument = DataAccessDocument is null && Selected is { } customer
            ? new DocumentActionsViewModel(DataAccessSource(customer, Translator), api, Dialogs, translator: Translator) { ShowToast = text => DataAccessMessage = text }
            : null;
        if (DataAccessDocument is null)
        {
            return;
        }

        var tenant = await api.GetAsync<AispaStudio.Contracts.TenantDto>("api/tenant").ConfigureAwait(true);
        DataAccessNotice = DataAccessText(tenant.Value?.DisclosureBasis, Translator);
    }

    /// <summary>
    /// „…“ › „Daten als Datei (JSON)“: die Daten, die die Person selbst bereitgestellt hat (Art. 20 DSGVO), als Datei über den Speicherdialog des Fensters; der Server rechnet Inhalt und Dateinamen.
    /// Die Meldung steht auch als Toast, weil der Block der Auskunft dabei nicht offen sein muss.
    /// </summary>
    [RelayCommand]
    private async Task SaveDataExportAsync()
    {
        if (Selected is not { } customer)
        {
            return;
        }

        var result = await api.GetFileAsync($"api/customers/{customer.Id}/export").ConfigureAwait(true);
        if (result.Value is not { } file)
        {
            Error = result.Error ?? T(TextKeys.Keys.Export.File.NotCreated);
            return;
        }

        if (Export.Files is not { } files)
        {
            Error = T(TextKeys.Keys.Export.File.NotSaved);
            return;
        }

        var name = file.FileName ?? "Daten.json";
        try
        {
            if (await files.SaveAsync(name, T(TextKeys.Keys.Customers.DataAccess.JsonType), ["*.json"], file.Content).ConfigureAwait(true))
            {
                DataAccessMessage = T(TextKeys.Keys.Common.State.SavedFile, new { name = files.SavedName(name) });
                Toast.Show(DataAccessMessage);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Error = T(TextKeys.Keys.Export.File.NotSaved);
        }
    }

    /// <summary>Knopfblock des Stammblatts (Kontakt, Wünsche, nächste Termine, letzte Besuche; keine Gesundheitsdaten) der ausgewählten Person; ohne Senden, es ist für das Team.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMasterSheetOpen))]
    public partial DocumentActionsViewModel? MasterSheetDocument { get; private set; }

    [ObservableProperty]
    public partial string? MasterSheetMessage { get; private set; }

    public bool IsMasterSheetOpen => MasterSheetDocument is not null;

    [RelayCommand]
    private void ToggleMasterSheet()
    {
        MasterSheetMessage = null;
        MasterSheetDocument = MasterSheetDocument is null && Selected is { } customer
            ? new DocumentActionsViewModel(MasterSheetSource(customer, Translator), api, Dialogs, translator: Translator) { ShowToast = text => MasterSheetMessage = text }
            : null;
    }

    internal static DocumentSource MasterSheetSource(AispaStudio.Contracts.CustomerDto customer, ITranslator? translator = null) =>
        new((translator ?? Translations.German).Translate(TextKeys.Keys.Customers.DataAccess.MasterSheetTitle, new { name = customer.InHouseName ?? "" }), $"api/customers/{customer.Id}/card/pdf");

    internal static DocumentSource DataAccessSource(AispaStudio.Contracts.CustomerDto customer, ITranslator? translator = null) =>
        new((translator ?? Translations.German).Translate(TextKeys.Keys.Customers.DataAccess.DisclosureTitle, new { name = customer.InHouseName ?? "" }), $"api/customers/{customer.Id}/history/pdf");
}
