using System.Net.Sockets;
using Microsoft.Extensions.Options;
using Npgsql;

namespace AispaStudio.Api.Sync;

/// <summary>Fragt vor dem Anlegen die zentrale Datenbank, ob eine andere Stelle das Erlöskonto schon hat; der Abgleich lehnte es sonst für immer ab.</summary>
internal interface ICentralCodes
{
    /// <summary>Falsch auch ohne zentrale Datenbank oder ohne Verbindung: Der Einzelplatz arbeitet dann weiter wie bisher.</summary>
    Task<bool> IsAccountTakenAsync(string code, Guid tenantId, CancellationToken ct);
}

internal sealed partial class CentralCodes(IOptions<SyncOptions> options, ILogger<CentralCodes> log) : ICentralCodes
{
    /// <summary>Kurz, weil jemand auf „Anlegen“ gedrückt hat und wartet.</summary>
    private const int TimeoutSeconds = 5;

    public async Task<bool> IsAccountTakenAsync(string code, Guid tenantId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.Value.CentralConnectionString))
        {
            return false;
        }

        try
        {
            var settings = new NpgsqlConnectionStringBuilder(options.Value.CentralConnectionString) { Timeout = TimeoutSeconds, CommandTimeout = TimeoutSeconds };
            await using var connection = new NpgsqlConnection(settings.ConnectionString);
            await connection.OpenAsync(ct);
            await using var command = new NpgsqlCommand("""SELECT EXISTS (SELECT 1 FROM aispa."RevenueAccounts" WHERE "Code" = @code AND "TenantId" = @tenant)""", connection);
            command.Parameters.AddWithValue("code", code);
            command.Parameters.AddWithValue("tenant", tenantId);
            return (bool)(await command.ExecuteScalarAsync(ct))!;
        }
        catch (Exception ex) when (ex is NpgsqlException or SocketException or TimeoutException or ArgumentException)
        {
            NotChecked(log, ex);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Zentrale Datenbank nicht abgefragt; das Erlöskonto ist nur an dieser Stelle geprüft.")]
    private static partial void NotChecked(ILogger logger, Exception ex);
}
