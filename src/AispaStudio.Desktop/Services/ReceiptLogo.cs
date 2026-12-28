namespace AispaStudio.Desktop.Services;

/// <summary>
/// Das Logo für die Bons, die diese App selbst baut (Probedruck, Ersatzbeleg; ADR 0120). Rastern und Papierbreite rechnet die API:
/// Sie liefert den fertigen ESC/POS-Block, die App setzt ihn unverändert vor ihre Bytes.
/// </summary>
public static class ReceiptLogo
{
    /// <summary>Wie lange der Abruf höchstens dauern darf; ein Logo ist nie ein Grund, einen Bon aufzuhalten.</summary>
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Der Block für den Standort, ohne Standort für den Betrieb; leer, wenn es kein Logo gibt, die App ohne Verbindung arbeitet oder der Abruf scheitert
    /// oder zu lange dauert. Ohne Verbindung wird gar nicht erst gewartet.
    /// </summary>
    public static async Task<byte[]> FetchAsync(IAispaApi api, Guid? locationId, int columns)
    {
        if (api.IsOffline)
        {
            return [];
        }

        var path = locationId is { } id ? $"api/locations/{id}/receipt-logo" : "api/tenant/receipt-logo";
        using var limit = new CancellationTokenSource(Timeout);
        try
        {
            var result = await api.GetBytesAsync($"{path}?width={columns}", limit.Token).ConfigureAwait(true);
            return result.Value ?? [];
        }
        catch (OperationCanceledException)
        {
            return [];
        }
    }
}
