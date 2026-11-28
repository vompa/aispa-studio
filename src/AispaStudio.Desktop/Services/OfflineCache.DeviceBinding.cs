using AispaStudio.Contracts;

namespace AispaStudio.Desktop.Services;

public enum DeviceBindingKind
{
    Registering = 1,
    Revoking,
    Registered,
    NoDevice,
}

/// <summary>Servergebundene Bestätigung oder dauerhaft vorbereitete Änderung eines Empfangsgeräts.</summary>
public sealed record DeviceBindingState(string Server, Guid Generation, DeviceBindingKind Kind,
    string? CookieFingerprint, SharedDeviceDto? Device, string? PreviousRequestFingerprint = null, bool PreviousCookieKnown = true);

public sealed partial class OfflineCache
{
    internal DeviceBindingState? DeviceBinding
    {
        get
        {
            lock (_lock)
            {
                return TryRecoverState() ? State.DeviceBinding : null;
            }
        }
    }

    internal DeviceBindingState? ReadSavedDeviceBinding()
    {
        lock (_lock)
        {
            RequireLoadedState();
            return _store.LoadStrict().DeviceBinding;
        }
    }

    internal void ClearDeviceBinding()
    {
        lock (_lock)
        {
            RequireLoadedState();
            _state = State with { DeviceBinding = null, SharedDevice = null };
            Persist();
        }
    }

    internal (bool Confirmed, bool PreviousRetained, Exception? Error) WriteDeviceBinding(DeviceBindingState binding)
    {
        lock (_lock)
        {
            RequireLoadedState();
            var previous = State;
            var wasDirty = _dirty;
            var previousSave = _lastSave;
            var next = previous with
            {
                DeviceBinding = binding,
                SharedDevice = binding.Kind is DeviceBindingKind.Registered or DeviceBindingKind.NoDevice
                    ? binding.Device
                    : previous.SharedDevice,
            };
            _state = next;
            Exception? writeFailure = null;
            try
            {
                Persist();
            }
            catch (Exception error) when (IsOfflineStoreError(error))
            {
                writeFailure = error;
            }

            try
            {
                var saved = _store.LoadStrict();
                if (saved.DeviceBinding == binding && saved.SharedDevice == next.SharedDevice)
                {
                    return (true, false, writeFailure);
                }

                if (saved.DeviceBinding == previous.DeviceBinding && saved.SharedDevice == previous.SharedDevice)
                {
                    _state = previous;
                    _dirty = wasDirty;
                    _lastSave = previousSave;
                    return (false, true, writeFailure);
                }
            }
            catch (Exception readFailure) when (IsOfflineStoreError(readFailure))
            {
                writeFailure = writeFailure is null
                    ? readFailure
                    : new AggregateException(writeFailure, readFailure);
            }

            // Ohne Nachweis bleibt die Änderung offen. Andere Cache-Schreibvorgänge dürfen keine unbestätigte Gerätefreigabe speichern.
            _state = binding.Kind is DeviceBindingKind.Registering or DeviceBindingKind.Revoking
                ? next
                : previous with
                {
                    DeviceBinding = previous.DeviceBinding is { Kind: DeviceBindingKind.Registering or DeviceBindingKind.Revoking }
                    ? previous.DeviceBinding
                    : null
                };
            _dirty = wasDirty;
            _lastSave = previousSave;
            return (false, false, writeFailure);
        }
    }

    internal static bool IsOfflineStoreError(Exception error) =>
        error is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException or System.Text.Json.JsonException;
}
