using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Gast anonymisieren: nur Inhaber und Geschäftsführung; die Karte eines anonymisierten Gastes ist nur noch lesbar ----------
public partial class CustomersViewModel
{
    /// <summary>Der Gast ist anonymisiert („Gelöschter Gast“): Bearbeiten, Buchen und Kassieren fehlen.</summary>
    public bool IsAnonymized => Selected?.DeletedAt is not null;

    /// <summary>Hinweis im Kopf der Karte, z. B. „Anonymisiert am 10.11.2026“.</summary>
    public string? AnonymizedNotice => Selected?.DeletedAt is { } at
        ? T(TextKeys.Keys.Customers.Anonymize.Notice, new { date = DayLayout.Local(at, time.LocalTimeZone).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) })
        : null;

    /// <summary>Der Menüeintrag „Gast anonymisieren …“; der Server prüft dieselbe Ebene (403).</summary>
    public bool MayAnonymize => User?.Access?.Role is StaffRole.Owner or StaffRole.GeneralManager && !IsAnonymized;

    /// <summary>Rückfrage, dann POST; Zeile und Karte schließen sofort, die Liste lädt nach dem Erfolg neu, ein 409 zeigt das Offene.</summary>
    [RelayCommand]
    private async Task AskAnonymizeAsync()
    {
        if (Selected is not { } customer || !MayAnonymize)
        {
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Customers.View.Text),
            T(TextKeys.Keys.Customers.Anonymize.Message, new { name = customer.InHouseName }),
            T(TextKeys.Keys.Customers.View.Text2))).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        // Die Anonymisierung braucht auf dem Server einige Sekunden: Zeile und Karte verschwinden gleich, ein Fehler stellt sie wieder her.
        var index = Results.IndexOf(customer);
        if (index >= 0)
        {
            Results.RemoveAt(index);
        }

        var (search, row) = (_searchVersion, index >= 0 ? 1 : 0);
        CountByHand(-row, -1);

        Selected = null;
        var result = await api.PostAsync<object>($"api/customers/{customer.Id}/anonymize", null).ConfigureAwait(true);
        if (!result.Ok)
        {
            Error = result.Error;
            if (search == _searchVersion)
            {
                CountByHand(row, 1);
            }

            if (index >= 0 && Results.All(c => c.Id != customer.Id))
            {
                Results.Insert(Math.Min(index, Results.Count), customer);
            }

            Selected = customer;
            return;
        }

        // Der Stand für die Arbeit ohne Verbindung kennt den Gast noch mit Namen: sofort entfernen, nicht erst beim nächsten Laden.
        api.Offline?.RemoveCustomers([customer.Id]);
        Error = null;

        await SearchAsync(Query).ConfigureAwait(true);
    }
}
