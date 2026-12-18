using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

public sealed partial class DeviceRecoveryDialogViewModel(IWorkstationApi api, IReadOnlyList<LocationDto> locations,
    Func<bool> isCurrentLogin, Action<ConfirmResult> answer, ITranslator? translator = null)
    : ConfirmDialogViewModel(RequestIn(translator ?? Translations.German), answer)
{
    private readonly ITranslator _text = translator ?? Translations.German;

    private static ConfirmRequest RequestIn(ITranslator text) => new(text.Translate(TextKeys.Keys.Devices.Recovery.Title),
        text.Translate(TextKeys.Keys.Devices.Recovery.Message), text.Translate(TextKeys.Keys.Devices.Recovery.Confirm), IsDestructive: false);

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
            Error = _text.Translate(TextKeys.Keys.Devices.Recovery.NameMissing);
            RequestFocus("RecoveryDeviceName");
            return;
        }
        if (Location is not { } location || !Locations.Any(allowed => allowed.Id == location.Id))
        {
            Error = _text.Translate(TextKeys.Keys.Devices.Recovery.LocationMissing);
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

            Error = result.Error ?? _text.Translate(TextKeys.Keys.Devices.Recovery.NotConfirmed);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or AggregateException)
        {
            Error = _text.Translate(TextKeys.Keys.Devices.Recovery.StoreNotConfirmed);
        }
        finally
        {
            IsSaving = false;
        }
    }
}
