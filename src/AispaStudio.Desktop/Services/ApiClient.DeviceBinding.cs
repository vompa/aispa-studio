using System.Security.Cryptography;
using System.Text;
using AispaStudio.Contracts;

namespace AispaStudio.Desktop.Services;

public sealed partial class ApiClient
{
    private static readonly WorkstationDeviceAccess UnresolvedDevice = new(false, null);
    private readonly string _deviceServer;
    private readonly OfflineCache? _deviceMetadata;
    private volatile WorkstationDeviceAccess _deviceAccess = UnresolvedDevice;
    private volatile bool _hasConfirmedOfflineDeviceState;

    public WorkstationDeviceAccess DeviceAccess => _deviceAccess;

    public bool HasConfirmedOfflineDeviceState => _hasConfirmedOfflineDeviceState;

    public bool HasUnresolvedDeviceChange => PendingAtThisServer(_deviceMetadata?.DeviceBinding) is not null;

    public event Func<WorkstationDeviceAccess, Task>? DeviceAccessChanged;

    private void ReadInitialDeviceBinding()
    {
        if (_deviceMetadata is not { DeviceBinding: { } binding } cache || binding.Server != _deviceServer || binding.Generation == Guid.Empty)
        {
            return;
        }

        try
        {
            var saved = LoadDeviceCookieStrict();
            _hasConfirmedOfflineDeviceState = cache.ReadSavedDeviceBinding() == binding && saved == CurrentDeviceCookie && (binding.Kind switch
            {
                DeviceBindingKind.Registered => saved is not null && CookieFingerprint(saved) == binding.CookieFingerprint && IsValidDevice(binding.Device),
                DeviceBindingKind.NoDevice => saved is null && binding.CookieFingerprint is null && binding.Device is null,
                _ => false,
            });
            if (_hasConfirmedOfflineDeviceState)
            {
                _deviceAccess = new(true, binding.Device);
            }
        }
        catch (Exception error) when (OfflineCache.IsOfflineStoreError(error))
        {
            _hasConfirmedOfflineDeviceState = false;
        }
    }

    protected override async Task PrepareDeviceMutationAsync(DeviceMutation mutation)
    {
        Exception? failure = null;
        var previousRetained = false;
        lock (SessionLock)
        {
            if (ServerContextClosed)
            {
                throw new IOException("Die Serververbindung wurde beendet.");
            }

            if (_deviceMetadata is null)
            {
                throw new IOException("Die Geräteänderung braucht einen lokalen Offlinebestand.");
            }

            var requestFingerprint = CookieFingerprint(mutation.PreviousRequestCookie);
            try
            {
                var stored = _deviceMetadata.ReadSavedDeviceBinding();
                var previous = PendingAtThisServer(_deviceMetadata.DeviceBinding) ?? PendingAtThisServer(stored);
                if (!mutation.Registering && previous is { Kind: DeviceBindingKind.Registering }
                    && !(_deviceAccess.IsConfirmed && _deviceAccess.Device is not null && requestFingerprint is not null)
                    && !IsReplacementCookie(previous, requestFingerprint))
                {
                    previousRetained = true;
                    throw new IOException("Die offene Registrierung lässt sich nur mit dem neu ausgegebenen Gerätekennzeichen widerrufen.");
                }

                var priorCookieKnown = true;
                string? persistedCookie = null;
                try
                {
                    persistedCookie = LoadDeviceCookieStrict();
                }
                catch (Exception error) when (mutation.Registering && OfflineCache.IsOfflineStoreError(error))
                {
                    // Die ausdrückliche Neuregistrierung kann auch einen unlesbaren alten Wert ersetzen.
                    priorCookieKnown = false;
                    ReportDeviceStoreCleanup(error);
                }

                var pending = new DeviceBindingState(_deviceServer, mutation.Generation,
                    mutation.Registering ? DeviceBindingKind.Registering : DeviceBindingKind.Revoking,
                    CookieFingerprint(persistedCookie), null, requestFingerprint, priorCookieKnown);
                var write = _deviceMetadata.WriteDeviceBinding(pending);
                previousRetained = write.PreviousRetained && priorCookieKnown;
                if (write.Confirmed)
                {
                    if (write.Error is { } cleanup)
                    {
                        ReportDeviceStoreCleanup(cleanup);
                    }
                }
                else
                {
                    failure = new IOException("Die Geräteänderung konnte lokal nicht vorbereitet werden.", write.Error);
                }
            }
            catch (Exception error) when (OfflineCache.IsOfflineStoreError(error))
            {
                failure = new IOException("Die Geräteänderung konnte lokal nicht vorbereitet werden.", error);
            }

            if (!previousRetained)
            {
                _hasConfirmedOfflineDeviceState = false;
            }
        }

        if (!previousRetained)
        {
            await PublishDeviceAccessAsync(UnresolvedDevice).ConfigureAwait(false);
        }

        if (failure is not null)
        {
            throw failure;
        }
    }

    protected override Task ShowConfirmedDeviceAsync(SharedDeviceDto? device) => PublishDeviceAccessAsync(new(true, device));

    protected override void ConfirmDeviceMutation(DeviceMutation mutation, string? cookie, SharedDeviceDto? device) =>
        SaveConfirmedDevice(mutation.Generation, cookie, device);

    protected override async Task<bool> ObserveDeviceAsync(string? sentCookie, SharedDeviceDto? device)
    {
        DeviceBindingState? pending;
        string? savedCookie;
        var fingerprint = CookieFingerprint(sentCookie);
        lock (SessionLock)
        {
            if (ServerContextClosed)
            {
                return false;
            }

            try
            {
                // Eine nicht lesbare Ablage kann einen offenen Vorgang enthalten. Ein leeres GET würde ihn nicht klären.
                var stored = _deviceMetadata?.ReadSavedDeviceBinding();
                pending = PendingAtThisServer(_deviceMetadata?.DeviceBinding) ?? PendingAtThisServer(stored);
                savedCookie = LoadDeviceCookieStrict();
            }
            catch (Exception error) when (OfflineCache.IsOfflineStoreError(error))
            {
                ReportDeviceStoreCleanup(error);
                _hasConfirmedOfflineDeviceState = false;
                return false;
            }

            if (device is null && savedCookie is not null && savedCookie != sentCookie)
            {
                _hasConfirmedOfflineDeviceState = false;
                if (sentCookie is null && !_deviceAccess.IsConfirmed)
                {
                    RestoreDeviceCookieFromStore(savedCookie);
                }

                return false;
            }

            var observationResolvesChange = pending?.Kind switch
            {
                DeviceBindingKind.Registering => device is not null && savedCookie == sentCookie
                    && IsReplacementCookie(pending, fingerprint),
                DeviceBindingKind.Revoking => device is null && fingerprint == pending.PreviousRequestFingerprint
                    && (savedCookie is null || savedCookie == sentCookie),
                _ => true,
            };
            if (!observationResolvesChange)
            {
                return false;
            }

            var prior = _deviceMetadata?.DeviceBinding;
            _hasConfirmedOfflineDeviceState = _hasConfirmedOfflineDeviceState && prior is not null && prior.Device == device
                && prior.Server == _deviceServer && prior.CookieFingerprint == fingerprint && savedCookie == sentCookie;
        }

        await ShowConfirmedDeviceAsync(device).ConfigureAwait(false);
        lock (SessionLock)
        {
            if (ServerContextClosed)
            {
                return false;
            }

            if (savedCookie is not null && savedCookie != sentCookie)
            {
                return true;
            }

            if (device is null && (sentCookie is not null || savedCookie is not null))
            {
                ClearObservedDeviceCookie();
            }

            if (device is null || savedCookie == sentCookie)
            {
                var existing = _deviceMetadata?.DeviceBinding;
                var generation = existing?.Server == _deviceServer && existing.Generation != Guid.Empty
                    ? existing.Generation
                    : Guid.NewGuid();
                SaveConfirmedDevice(generation, device is null ? null : sentCookie, device);
            }
        }

        return true;
    }

    protected override void ReportDeviceStoreCleanup(Exception failure) => LocalStateFailed?.Invoke(failure);

    private void SaveConfirmedDevice(Guid generation, string? cookie, SharedDeviceDto? device)
    {
        if (_deviceMetadata is null)
        {
            return;
        }

        var binding = new DeviceBindingState(_deviceServer, generation,
            device is null ? DeviceBindingKind.NoDevice : DeviceBindingKind.Registered, CookieFingerprint(cookie), device);
        if (_hasConfirmedOfflineDeviceState && _deviceMetadata.DeviceBinding == binding)
        {
            return;
        }

        var write = _deviceMetadata.WriteDeviceBinding(binding);
        _hasConfirmedOfflineDeviceState = false;
        if (!write.Confirmed)
        {
            throw new IOException("Die bestätigte Gerätevorgabe konnte lokal nicht gespeichert werden.", write.Error);
        }

        var cleanup = write.Error;
        if (cleanup is not null)
        {
            try
            {
                if (LoadDeviceCookieStrict() != cookie)
                {
                    throw new IOException("Das gespeicherte Gerätekennzeichen stimmt nicht mit der Bestätigung überein.");
                }
            }
            catch (Exception checkFailure) when (OfflineCache.IsOfflineStoreError(checkFailure))
            {
                throw new IOException("Die beiden Ablagen der Gerätebestätigung stimmen nicht nachweislich überein.",
                    new AggregateException(cleanup, checkFailure));
            }
        }

        _hasConfirmedOfflineDeviceState = true;
        if (cleanup is not null)
        {
            ReportDeviceStoreCleanup(cleanup);
        }
    }

    private async Task PublishDeviceAccessAsync(WorkstationDeviceAccess access)
    {
        Func<WorkstationDeviceAccess, Task>? handlers;
        lock (SessionLock)
        {
            if (ServerContextClosed || _deviceAccess == access)
            {
                return;
            }

            _deviceAccess = access;
            handlers = DeviceAccessChanged;
        }

        if (handlers is not null)
        {
            await Task.WhenAll(handlers.GetInvocationList().Cast<Func<WorkstationDeviceAccess, Task>>()
                .Select(async notify => await notify(access).ConfigureAwait(false))).ConfigureAwait(false);
        }
    }

    private static bool IsReplacementCookie(DeviceBindingState pending, string? fingerprint) =>
        pending.PreviousCookieKnown && fingerprint is not null && fingerprint != pending.CookieFingerprint
        && fingerprint != pending.PreviousRequestFingerprint;

    private DeviceBindingState? PendingAtThisServer(DeviceBindingState? binding) =>
        binding is { Kind: DeviceBindingKind.Registering or DeviceBindingKind.Revoking } && binding.Server == _deviceServer ? binding : null;

    private static string? CookieFingerprint(string? cookie) =>
        cookie is null ? null : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cookie)));
}
