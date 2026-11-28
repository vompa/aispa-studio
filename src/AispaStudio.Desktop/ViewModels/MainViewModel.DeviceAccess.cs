using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

public partial class MainViewModel
{
    private bool _observingDeviceAccess;
    private bool _deviceAccessUsesDispatcher;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanShowContent), nameof(IsOffline), nameof(CanShowDialogs))]
    public partial bool IsDeviceAccessBlocked { get; private set; }

    [ObservableProperty]
    public partial string? DeviceAccessMessage { get; private set; }

    private bool ShowDeviceAccessCard => IsOffline && IsDeviceAccessBlocked;

    public bool CanShowDialogs => !IsDeviceAccessBlocked || Content is LoginViewModel { IsDeviceRecovery: true };

    private void ObserveDeviceAccess()
    {
        if (!_observingDeviceAccess)
        {
            _deviceAccessUsesDispatcher = SynchronizationContext.Current is AvaloniaSynchronizationContext;
            api.DeviceAccessChanged += OnDeviceAccessChangedAsync;
            _observingDeviceAccess = true;
        }
    }

    private async Task OnDeviceAccessChangedAsync(WorkstationDeviceAccess access)
    {
        if (_deviceAccessUsesDispatcher && !Dispatcher.UIThread.CheckAccess())
        {
            await Dispatcher.UIThread.InvokeAsync(() => ApplyDeviceAccess(access));
        }
        else
        {
            ApplyDeviceAccess(access);
        }
    }

    private void ApplyDeviceAccess(WorkstationDeviceAccess access)
    {
        if (!CanStart || access != api.DeviceAccess)
        {
            return;
        }

        Device = access.Device;
        if (!access.IsConfirmed)
        {
            BlockDeviceAccess();
            return;
        }

        if (Content is ShellViewModel shell)
        {
            shell.ApplyDeviceAccess(access.Device);
            // Die Abmeldung kann hinter der Geräteänderung warten. Der Callback muss ihren FIFO-Platz zuerst freigeben.
            _ = ApplyIdleDeadlineAsync();
        }

        if (Content is not LoginViewModel { IsDeviceRecovery: true })
        {
            IsDeviceAccessBlocked = false;
        }
    }

    private async Task ApplyIdleDeadlineAsync()
    {
        try
        {
            await TickAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            CrashLog.Default.Write("Abmeldung nach neuer Leerlaufvorgabe", ex);
        }
    }

    private void BlockDeviceAccess(string? reason = null)
    {
        IdleSecondsLeft = null;
        const string Instruction = "Melden Sie sich online mit einem Konto an, das Zugänge verwalten darf.";
        DeviceAccessMessage = reason is null ? $"Der Stand des Empfangsgeräts muss bestätigt werden. {Instruction}" : $"{reason} {Instruction}";
        IsDeviceAccessBlocked = true;
    }

    [RelayCommand]
    private async Task BeginDeviceRecoveryAsync()
    {
        if (!CanStart || !ShowDeviceAccessCard)
        {
            return;
        }

        // Eine bestehende Personensitzung beenden, bevor aus dem Sperrbildschirm eine neue Anmeldung beginnt.
        await SignOutAsync().ConfigureAwait(true);
        if (CanStart && IsDeviceAccessBlocked)
        {
            await ShowLoginAsync(deviceRecovery: true).ConfigureAwait(true);
        }
    }

    private async Task CompleteDeviceRecoveryAsync(CurrentUser user)
    {
        var login = Content;
        bool IsCurrentLogin() => CanStart && ReferenceEquals(Content, login) && api.SessionCookie is not null;

        if (!IsCurrentLogin())
        {
            return;
        }

        if (!user.Rights.Contains(AccessRight.ManageStaff))
        {
            await SignOutAsync().ConfigureAwait(true);
            DeviceAccessMessage = "Dieses Konto darf keine Zugänge verwalten. Verwenden Sie ein entsprechend berechtigtes Konto.";
            return;
        }

        var locations = await api.GetAsync<List<LocationDto>>("api/locations").ConfigureAwait(true);
        if (!IsCurrentLogin())
        {
            return;
        }
        if (!locations.Ok || locations.CachedAt is not null || locations.Value is not { Count: > 0 } allowed)
        {
            await SignOutAsync().ConfigureAwait(true);
            DeviceAccessMessage = "Die Standorte konnten nicht online geladen werden. Prüfen Sie die Verbindung und melden Sie sich erneut an.";
            return;
        }

        var answer = await DialogHost.ShowAsync(complete => new DeviceRecoveryDialogViewModel(api, allowed, IsCurrentLogin, complete)).ConfigureAwait(true);
        if (!IsCurrentLogin())
        {
            return;
        }

        if (answer.IsConfirmed && api.DeviceAccess is { IsConfirmed: true, Device: not null })
        {
            await ShowShellAsync(user).ConfigureAwait(true);
        }
        else
        {
            await SignOutAsync().ConfigureAwait(true);
        }
    }
}
