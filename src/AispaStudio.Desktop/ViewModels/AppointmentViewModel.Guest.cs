using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Gast ohne Namen (Gruppe, Firmen-Event): Name im Termin nachtragen ----------
public partial class AppointmentViewModel
{
    private CustomerSearchViewModel? _guestSearch;

    public bool IsPlaceholder => Appointment.PlaceholderGuest is not null;

    /// <summary>„Gast 3 · Name folgt“ statt des Namens der buchenden Person.</summary>
    public static string GuestName(AppointmentDto a, ITranslator? translator = null) =>
        a.PlaceholderGuest is { } number ? (translator ?? Translations.German).Translate(TextKeys.Keys.Appointment.Guest.Placeholder, new { number }) : a.CustomerName;

    public string BookedBy => T(TextKeys.Keys.Appointment.View.BookedBy, new { customerName = Appointment.CustomerName });

    public CustomerSearchViewModel GuestSearch
    {
        get
        {
            if (_guestSearch is null)
            {
                _guestSearch = new CustomerSearchViewModel(Api, Time);
            }

            return _guestSearch;
        }
    }

    [RelayCommand]
    private async Task NameGuestAsync()
    {
        if (GuestSearch.Customer is not { } customer)
        {
            GuestSearch.Error = T(TextKeys.Keys.Appointment.View.Error);
            FocusRequested?.Invoke(CustomerSearchViewModel.SearchBox);
            return;
        }

        Error = null;
        var result = await Api.PutAsync<GroupBookingResult>($"api/appointments/{Appointment.Id}/guest", new AssignGuestRequest(customer.Id))
            .ConfigureAwait(true);
        await GroupDoneAsync(result).ConfigureAwait(true);
    }
}
