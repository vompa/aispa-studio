using System.Data.Common;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.Services;

/// <summary>
/// Verbindung zur zentralen PostgreSQL für den Abgleich (ADR 0041, Schritt 4), im Format von Npgsql
/// (<c>Host=…;Database=…;Username=…;Password=…;SSL Mode=Require</c>). Die App prüft nur die Form; ob die Gegenstelle antwortet,
/// zeigt der erste Abgleich.
/// </summary>
public static class CentralConnection
{
    private static readonly string[] HostKeys = ["host", "server"];
    private static readonly string[] DatabaseKeys = ["database", "db"];
    private static readonly string[] UserKeys = ["username", "user id", "userid", "user name", "user"];

    /// <summary>Wirft mit verständlichem Grund, wenn Server, Datenbank oder Konto fehlen oder die Angabe auf diesen PC zeigt.</summary>
    public static void Validate(string connectionString, int localDatabasePort, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var parts = Parse(connectionString, texts);
        var host = Find(parts, HostKeys);
        if (host is null || Find(parts, DatabaseKeys) is null || Find(parts, UserKeys) is null)
        {
            throw new LocalServerException(texts.Translate(TextKeys.Keys.Sync.Central.Incomplete));
        }

        var port = Find(parts, ["port"]) ?? "5432";
        if (host is "127.0.0.1" or "localhost" or "::1" && port == localDatabasePort.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            throw new LocalServerException(texts.Translate(TextKeys.Keys.Sync.Central.OwnDatabase));
        }
    }

    /// <summary>„Server · Datenbank“ für die Anzeige, ohne Konto und Passwort.</summary>
    public static string Describe(string connectionString, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        try
        {
            var parts = Parse(connectionString, texts);
            return $"{Find(parts, HostKeys)} · {Find(parts, DatabaseKeys)}";
        }
        catch (LocalServerException)
        {
            return texts.Translate(TextKeys.Keys.Sync.Central.Configured);
        }
    }

    private static DbConnectionStringBuilder Parse(string connectionString, ITranslator texts)
    {
        try
        {
            return new DbConnectionStringBuilder { ConnectionString = connectionString };
        }
        catch (ArgumentException)
        {
            throw new LocalServerException(texts.Translate(TextKeys.Keys.Sync.Central.Unreadable));
        }
    }

    private static string? Find(DbConnectionStringBuilder parts, string[] keys) =>
        keys.Select(k => parts.TryGetValue(k, out var value) ? value?.ToString()?.Trim() : null).FirstOrDefault(v => !string.IsNullOrEmpty(v));
}
