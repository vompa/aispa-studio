using System.Net;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text.Json;
using AispaStudio.Contracts;

namespace AispaStudio.Client;

public partial class HttpApiClient
{
    private const string SharedDevicePath = "api/auth/shared-device";
    protected const string QuickSwitchStatePath = "api/auth/quick-switch";
    private const string UnconfirmedDevice = "Der Server hat die Änderung des Empfangsgeräts nicht eindeutig bestätigt.";
    private const string ClosedDeviceContext = "Die Serververbindung wurde beendet.";
    private long _deviceRevision;
    private bool _changingDevice;

    protected sealed record DeviceMutation(Guid Generation, bool Registering, string? PreviousRequestCookie);

    private async Task<ApiResult<T>> ChangeDeviceAsync<T>(HttpMethod method, SharedDeviceInput? input, CancellationToken ct)
    {
        var (turn, finished) = ReserveCookieChange();
        await turn.ConfigureAwait(false);
        try
        {
            ct.ThrowIfCancellationRequested();
            SessionTransport transport;
            DeviceMutation mutation;
            var requestUri = new Uri(BaseAddress, Versioned(SharedDevicePath));
            lock (SessionLock)
            {
                if (ServerContextClosed)
                {
                    return new(default, ClosedDeviceContext, HttpStatusCode.Conflict);
                }

                transport = CopyTransport(allowRedirects: false);
                mutation = new(Guid.NewGuid(), method == HttpMethod.Post, transport.Cookies.GetCookies(requestUri)[DeviceCookieName]?.Value);
                _deviceRevision++;
                _changingDevice = true;
            }

            using var requestTransport = transport;
            await PrepareDeviceMutationAsync(mutation).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            lock (SessionLock)
            {
                if (ServerContextClosed)
                {
                    return new(default, ClosedDeviceContext, HttpStatusCode.Conflict);
                }
            }

            Cookie? issued = null;
            var correctResponse = false;
            var result = await SendAsync<T>(method, SharedDevicePath, input, transport, SessionVersion, ct,
                inspectDeviceResponse: response =>
                {
                    correctResponse = IsResponseFor(response, requestUri);
                    if (correctResponse && mutation.Registering)
                    {
                        issued = ReadIssuedDeviceCookie(response, requestUri);
                    }
                },
                readDeviceJson: DeserializeDeviceResponse<T>).ConfigureAwait(false);
            if (!result.Ok)
            {
                return result;
            }

            var device = result.Value as SharedDeviceDto;
            if (!correctResponse || (mutation.Registering
                    ? result.Status != HttpStatusCode.OK || !IsValidDevice(device) || input is null
                        || device.LocationId != input.LocationId || device.IdleMinutes != input.IdleMinutes
                        || issued is null || issued.Value == mutation.PreviousRequestCookie
                    : result.Status != HttpStatusCode.NoContent))
            {
                return new(default, UnconfirmedDevice, HttpStatusCode.BadGateway);
            }

            lock (SessionLock)
            {
                if (ServerContextClosed)
                {
                    return new(default, ClosedDeviceContext, HttpStatusCode.Conflict);
                }

                ApplyDeviceCookie(issued);
            }

            await ShowConfirmedDeviceAsync(device).ConfigureAwait(false);
            lock (SessionLock)
            {
                if (ServerContextClosed)
                {
                    return new(default, ClosedDeviceContext, HttpStatusCode.Conflict);
                }

                SaveDeviceCookie(issued?.Value);
                ConfirmDeviceMutation(mutation, issued?.Value, device);
            }

            return result;
        }
        finally
        {
            lock (SessionLock)
            {
                _changingDevice = false;
            }

            finished.SetResult();
        }
    }

    protected async Task<ApiResult<T>> ReadQuickSwitchStateAsync<T>(CancellationToken ct)
    {
        var requestUri = new Uri(BaseAddress, Versioned(QuickSwitchStatePath));
        SessionTransport transport;
        long revision;
        long session;
        bool canObserve;
        string? sentCookie;
        lock (SessionLock)
        {
            transport = CopyTransport(allowRedirects: false);
            revision = _deviceRevision;
            session = SessionVersion;
            canObserve = !_changingDevice;
            sentCookie = transport.Cookies.GetCookies(requestUri)[DeviceCookieName]?.Value;
        }

        using var requestTransport = transport;
        var correctResponse = false;
        var result = await SendAsync<T>(HttpMethod.Get, QuickSwitchStatePath, null, transport, session, ct,
            inspectDeviceResponse: response => correctResponse = IsResponseFor(response, requestUri),
            readDeviceJson: ParseQuickSwitchState<T>).ConfigureAwait(false);
        if (!result.Ok)
        {
            return result;
        }

        if (!correctResponse || result.Status != HttpStatusCode.OK || result.Value is not QuickSwitchState state
            || (state.Device is { } device && (sentCookie is null || !IsValidDevice(device))))
        {
            return new(default, UnconfirmedDevice, HttpStatusCode.BadGateway);
        }

        if (!canObserve)
        {
            return new(default, UnconfirmedDevice, HttpStatusCode.Conflict);
        }

        var (turn, finished) = ReserveCookieChange();
        await turn.ConfigureAwait(false);
        try
        {
            lock (SessionLock)
            {
                if (revision != _deviceRevision || !IsCurrentSession(session)
                    || sentCookie != _transport.Cookies.GetCookies(requestUri)[DeviceCookieName]?.Value)
                {
                    return new(default, UnconfirmedDevice, HttpStatusCode.Conflict);
                }
            }

            return await ObserveDeviceAsync(sentCookie, state.Device).ConfigureAwait(false)
                ? result
                : new(default, UnconfirmedDevice, HttpStatusCode.Conflict);
        }
        finally
        {
            finished.SetResult();
        }
    }

    protected virtual Task PrepareDeviceMutationAsync(DeviceMutation mutation) => Task.CompletedTask;

    private static T? DeserializeDeviceResponse<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, ApiJson.Options);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static T? ParseQuickSwitchState<T>(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var value = document.RootElement;
            if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("device", out var device)
                || device.ValueKind is not (JsonValueKind.Null or JsonValueKind.Object)
                || !value.TryGetProperty("people", out var people) || people.ValueKind != JsonValueKind.Array
                || value.EnumerateObject().Count(property => property.Name.Equals("device", StringComparison.OrdinalIgnoreCase)) != 1
                || value.EnumerateObject().Count(property => property.Name.Equals("people", StringComparison.OrdinalIgnoreCase)) != 1
                || (device.ValueKind == JsonValueKind.Null && people.GetArrayLength() != 0)
                || people.EnumerateArray().Any(person => person.ValueKind != JsonValueKind.Object || !person.TryGetProperty("role", out _)))
            {
                return default;
            }

            var result = value.Deserialize<T>(ApiJson.Options);
            if (result is QuickSwitchState state && state.People.All(person => person is not null
                    && !string.IsNullOrWhiteSpace(person.UserId) && !string.IsNullOrWhiteSpace(person.DisplayName) && Enum.IsDefined(person.Role)))
            {
                return result;
            }
        }
        catch (JsonException)
        {
            // Eine unvollständige Antwort kann keine lokale Geräteentscheidung begründen.
        }

        return default;
    }

    protected virtual Task ShowConfirmedDeviceAsync(SharedDeviceDto? device) => Task.CompletedTask;

    protected virtual void ConfirmDeviceMutation(DeviceMutation mutation, string? cookie, SharedDeviceDto? device)
    {
    }

    protected virtual Task<bool> ObserveDeviceAsync(string? sentCookie, SharedDeviceDto? device) => Task.FromResult(true);

    protected virtual void ReportDeviceStoreCleanup(Exception failure)
    {
    }

    protected string? LoadDeviceCookieStrict() => _deviceStore.LoadStrict();

    private string? LoadInitialDeviceCookie()
    {
        try
        {
            return _deviceStore.Load();
        }
        catch (Exception error) when (IsDeviceCookieStoreError(error))
        {
            return null;
        }
    }

    protected string? CurrentDeviceCookie
    {
        get
        {
            lock (SessionLock)
            {
                return _transport.Cookies.GetCookies(BaseAddress)[DeviceCookieName]?.Value;
            }
        }
    }

    protected void ClearObservedDeviceCookie()
    {
        ApplyDeviceCookie(null);
        SaveDeviceCookie(null);
    }

    protected void RestoreDeviceCookieFromStore(string cookie) =>
        _transport.Cookies.Add(BaseAddress, new Cookie(DeviceCookieName, cookie));

    protected static bool IsValidDevice([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] SharedDeviceDto? device) =>
        device is { Id: var id, LocationId: var location, IdleMinutes: >= 1 and <= SharedDeviceInput.MaxIdleMinutes }
        && id != Guid.Empty && location != Guid.Empty;

    private static bool IsResponseFor(HttpResponseMessage response, Uri requestUri) =>
        response.RequestMessage?.RequestUri is not { } actual || actual == requestUri;

    private Cookie? ReadIssuedDeviceCookie(HttpResponseMessage response, Uri requestUri)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var headers))
        {
            return null;
        }

        var issued = new CookieContainer();
        try
        {
            foreach (var header in headers)
            {
                issued.SetCookies(requestUri, header);
            }
        }
        catch (CookieException)
        {
            return null;
        }

        return issued.GetCookies(BaseAddress)[DeviceCookieName] is { Value.Length: > 0 } cookie ? cookie : null;
    }

    private void ApplyDeviceCookie(Cookie? issued)
    {
        // Der Geräteausgang bleibt für diesen PC gültig, wenn die Person sich inzwischen abgemeldet hat.
        if (issued is not null)
        {
            _transport.Cookies.Add(BaseAddress, issued);
        }
        else if (_transport.Cookies.GetCookies(BaseAddress)[DeviceCookieName] is { } previous)
        {
            previous.Expired = true;
        }
    }

    private void SaveDeviceCookie(string? cookie)
    {
        ExceptionDispatchInfo? failure = null;
        try
        {
            if (cookie is null)
            {
                _deviceStore.Clear();
            }
            else
            {
                _deviceStore.Save(cookie);
            }
        }
        catch (Exception error) when (IsDeviceCookieStoreError(error))
        {
            failure = ExceptionDispatchInfo.Capture(error);
        }

        try
        {
            if (LoadDeviceCookieStrict() != cookie)
            {
                throw new IOException("Das Gerätekennzeichen konnte nicht auf dem Datenträger bestätigt werden.");
            }
        }
        catch (Exception readFailure) when (failure is not null && IsDeviceCookieStoreError(readFailure))
        {
            throw new IOException("Das Gerätekennzeichen konnte nicht gespeichert werden.",
                new AggregateException(failure.SourceException, readFailure));
        }

        if (failure is not null)
        {
            ReportDeviceStoreCleanup(failure.SourceException);
        }
    }

    private static bool IsDeviceCookieStoreError(Exception error) =>
        error is IOException or UnauthorizedAccessException or CryptographicException;
}
