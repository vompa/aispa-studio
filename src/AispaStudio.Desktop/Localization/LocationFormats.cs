using System.Globalization;

namespace AispaStudio.Desktop.Localization;

/// <summary>
/// Schreibweise nach dem Standort für alles, was ein Beleg ist oder ihm folgt: Belegansicht, Ersatzbeleg, Tagesabschluss und die Vorschauen von
/// Lohn und Buchhaltung. Hängt weder an <see cref="DisplayFormats"/> noch an der Kultur des Threads (ADR 0112, Nachtrag vom 27.12.2026).
/// </summary>
public static class LocationFormats
{
    private const string Euro = "EUR";

    private const string DatePattern = "dd.MM.yyyy";

    // Feste Trennzeichen statt de-AT und de-CH, weil Windows und ICU unterschiedliche Tausendertrennzeichen liefern.
    private static readonly NumberFormatInfo German = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = ".", NegativeSign = "-" };

    private static readonly NumberFormatInfo Swiss = new() { NumberDecimalSeparator = ".", NumberGroupSeparator = "’", NegativeSign = "-" };

    /// <summary>Betrag in der Währung des Standorts: „1.234,50 €“, in der Schweiz „CHF 1’234.50“; ohne Angabe gilt Euro.</summary>
    public static string Money(decimal amount, string? currency) => currency switch
    {
        null or Euro => amount.ToString("#,##0.00 €", German),
        "CHF" => $"CHF {amount.ToString("#,##0.00", Swiss)}",
        _ => $"{amount.ToString("#,##0.00", German)} {currency}",
    };

    /// <summary>Zahl ohne Währung, etwa ein Steuersatz oder eine Menge; in jedem Land mit Komma.</summary>
    public static string Number(decimal value, string format) => value.ToString(format, German);

    public static string Date(DateOnly date) => date.ToString(DatePattern, CultureInfo.InvariantCulture);

    public static string Date(DateTime local) => local.ToString(DatePattern, CultureInfo.InvariantCulture);

    public static string Time(DateTime local) => local.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Datum und Uhrzeit mit einem Leerzeichen dazwischen: „16.11.2026 10:42“.</summary>
    public static string DateTime(DateTime local) => $"{Date(local)} {Time(local)}";

    /// <summary>Datum und Uhrzeit mit Sekunden, wie auf dem Bon des Ersatzbelegs: „16.11.2026 10:42:07“.</summary>
    public static string Timestamp(DateTime local) => local.ToString($"{DatePattern} HH:mm:ss", CultureInfo.InvariantCulture);
}
