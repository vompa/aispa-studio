using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AispaStudio.Api.Data;

/// <summary>
/// Npgsql schreibt in <c>timestamptz</c> nur Werte mit Versatz 0. Clients schicken Zeiten aber mit dem
/// Versatz ihrer Zone (gültig laut Vertrag); ohne Umrechnung endet jedes Speichern mit einem Fehler 500.
/// Gilt auch für Vergleichswerte in Abfragen; gelesene Werte bleiben unverändert.
/// </summary>
internal sealed class UtcDateTimeOffsetConverter()
    : ValueConverter<DateTimeOffset, DateTimeOffset>(value => value.ToUniversalTime(), value => value);
