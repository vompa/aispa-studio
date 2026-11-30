using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

public sealed partial class DeviceRecoveryDialogViewModel(IWorkstationApi api, IReadOnlyList<LocationDto> locations,
    Func<bool> isCurrentLogin, Action<ConfirmResult> answer)
    : ConfirmDialogViewModel(new("Empfangsgerät neu anmelden",
        "Wählen Sie den Standort dieses PCs und die Zeit bis zur Abmeldung ohne Eingabe.",
        "Gerät anmelden", IsDestructive: false), answer)
{
    public IReadOnlyList<LocationDto> Locations { get; } = locations;

    public IReadOnlyList<int> IdleChoices { get; } = [2, 5, 10, 15, 30, 60];

    [ObservableProperty]
    public partial LocationDto? Location { get; set; }

    [ObservableProperty]
    public partial string DeviceName { get; set; } = "Empfang";

    [ObservableProperty]
    public partial int IdleMinutes { get; set; } = SharedDeviceInput.DefaultIdleMinutes;

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    public partial bool IsSaving { get; private set; }

    protected override bool CanCancel() => !IsSaving;

    [RelayCommand]
    private async Task RegisterAsync()
    {
        if (!isCurrentLogin())
        {
            return;
        }

        var name = DeviceName.Trim();
        if (name.Length == 0)
        {
            Error = "Bitte einen Namen für das Gerät eintragen.";
            RequestFocus("RecoveryDeviceName");
            return;
        }
        if (Location is not { } location || !Locations.Any(allowed => allowed.Id == location.Id))
        {
            Error = "Bitte einen Standort wählen.";
            RequestFocus("RecoveryDeviceLocation");
            return;
        }

        Error = null;
        IsSaving = true;
        try
        {
            var result = await api.RegisterDeviceAsync(new SharedDeviceInput(name, location.Id, IdleMinutes)).ConfigureAwait(true);
            if (isCurrentLogin() && result.Ok && api.DeviceAccess is { IsConfirmed: true, Device: not null })
            {
                Answer(new(ConfirmChoice.Confirmed));
                return;
            }

            Error = result.Error ?? "Die Neuanmeldung des Geräts konnte nicht bestätigt werden.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or AggregateException)
        {
            Error = "Der Gerätestand konnte auf diesem PC nicht bestätigt werden. Prüfen Sie den lokalen Speicher und versuchen Sie es erneut.";
        }
        finally
        {
            IsSaving = false;
        }
    }
}
