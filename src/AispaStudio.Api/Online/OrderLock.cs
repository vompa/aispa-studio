using System.Data;
using Npgsql;

namespace AispaStudio.Api.Online;

/// <summary>
/// Sperre je Online-Auftrag (Anzahlung, Gutscheinbestellung, Erstattung), über alle Server derselben Datenbank: Die erste Nachricht und das Nachholen
/// (<see cref="PaymentRecovery"/>) arbeiten denselben Auftrag nacheinander ab.
/// </summary>
internal interface IOrderLock
{
    /// <summary>Wartet, bis der Auftrag frei ist; das Warten begrenzt nur <paramref name="ct"/>. Wer die Sperre hält, liest den Auftrag danach neu.</summary>
    Task<IAsyncDisposable> AcquireAsync(Guid orderId, CancellationToken ct);
}

/// <summary>
/// Advisory-Sperre der Sitzung auf einer eigenen Verbindung: Die Kassa schließt unterdessen ihre eigenen Transaktionen ab. Stirbt der Prozess oder
/// bricht die Verbindung ab, gibt PostgreSQL die Sperre von selbst frei. Die Sperre wird vor jeder Sperre der Kassa genommen, nie danach.
/// </summary>
internal sealed class OrderLock(IConfiguration configuration) : IOrderLock
{
    /// <summary>
    /// Eigener, kleiner Verbindungsvorrat: Wer die Sperre hält, braucht für seine Arbeit weitere Verbindungen und darf sie nicht an wartende Sperren
    /// verlieren. Ist er voll, wartet der Lauf ohne Fehler, begrenzt nur durch sein Zeitlimit.
    /// </summary>
    private readonly string _connectionString = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("aispadb"))
    {
        ApplicationName = "aispa-order-lock",
        MaxPoolSize = 20,
        Timeout = 0,
    }.ConnectionString;

    public async Task<IAsyncDisposable> AcquireAsync(Guid orderId, CancellationToken ct)
    {
        var connection = new NpgsqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync(ct);
            await using var command = new NpgsqlCommand("SELECT pg_advisory_lock(hashtextextended(@key, 0))", connection);
            command.CommandTimeout = 0;
            command.Parameters.AddWithValue("key", $"online-order:{orderId}");
            await command.ExecuteNonQueryAsync(ct);
            return new Held(connection);
        }
        catch
        {
            // Der Abbruch kann kommen, wenn die Sperre gerade erteilt ist: ohne Freigabe bliebe sie an der Verbindung im Vorrat hängen.
            if (connection.State == ConnectionState.Open)
            {
                await new Held(connection).DisposeAsync();
            }
            else
            {
                await connection.DisposeAsync();
            }

            throw;
        }
    }

    /// <summary>Gibt die Sperre frei und die Verbindung an den Vorrat zurück.</summary>
    private sealed class Held(NpgsqlConnection connection) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = new NpgsqlCommand("SELECT pg_advisory_unlock_all()", connection);
                await command.ExecuteNonQueryAsync();
            }
            catch (NpgsqlException)
            {
                // Die Verbindung ist schon weg, und mit ihr die Sperre; die Arbeit darunter ist getan.
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }
}
