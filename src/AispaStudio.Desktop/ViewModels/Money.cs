using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Beträge wie an der Kassa üblich: „1.234,50 €“, in der Schweiz „CHF 1’234.50“; Eingaben mit Komma oder Punkt.
/// Die Währung kommt vom Standort bzw. vom Land der Kasse; jeder Aufrufer nennt sie, <c>null</c> heißt Euro.
/// </summary>
public static class Money
{
    // Feste Trennzeichen statt de-CH, weil Windows und ICU unterschiedliche Tausendertrennzeichen liefern.
    private static readonly NumberFormatInfo Swiss = new() { NumberDecimalSeparator = ".", NumberGroupSeparator = "’" };

    public const string Euro = "EUR";

    /// <summary>Zeichen in Beschriftungen: „€“, sonst das Kürzel; <c>null</c> (verschiedene Währungen) ergibt nichts.</summary>
    public static string Symbol(string? currency) => currency == Euro ? "€" : currency ?? "";

    public static string CurrencyOf(FiscalCountry country) => country == FiscalCountry.CH ? "CHF" : Euro;

    public static string Format(decimal amount, string? currency) => Write(amount, currency, "#,##0.00");

    /// <summary>Preis je Einheit: wie <see cref="Format"/>, mit bis zu vier Nachkommastellen („0,0039 €“, „CHF 7.50“).</summary>
    public static string UnitPrice(decimal price, string? currency) => Write(price, currency, "#,##0.00##");

    /// <summary>Ohne Nachkommastellen, z. B. geplanter Umsatz im Tagesüberblick.</summary>
    public static string Whole(decimal amount, string? currency) => Write(amount, currency, "#,##0");

    private static string Write(decimal amount, string? currency, string digits) => currency switch
    {
        null or Euro => $"{amount.ToString(digits, DisplayFormats.Current.Numbers)} €",
        "CHF" => $"CHF {amount.ToString(digits, Swiss)}",
        _ => $"{amount.ToString(digits, DisplayFormats.Current.Numbers)} {currency}",
    };

    /// <summary>
    /// Liest den Text eines Eingabefelds genau wie das Betragsfeld (<see cref="MoneyInputParser"/>), ohne Sonderweg: Leere Eingabe ist 0; Unlesbares,
    /// Negatives und Beträge mit mehr als zwei Nachkommastellen ergeben null, nie stilles Runden (Design-Brief 5.20, RKSV/TSE). Was das Feld ablehnt,
    /// ist auch hier null, sonst rechnete die Kassa mit einem anderen Betrag als dem angezeigten („12'50“ ist nicht 1250, „CHF 200.00“ ist nicht 200).
    /// Null ist nie 0: Ein Aufrufer, der mit dem Betrag rechnet oder ihn sendet, bricht bei null ab.
    /// </summary>
    public static decimal? ParseInput(string? text)
    {
        var result = MoneyInputParser.Parse(text);
        return result.IsEmpty ? 0 : result.Value;
    }

    public static string Input(decimal amount, string? currency = null) =>
        amount.ToString("0.00", currency == "CHF" ? CultureInfo.InvariantCulture : DisplayFormats.Current.Numbers);

    /// <summary>Name der Zahlart. Belege rufen ohne Übersetzer auf: sie folgen dem Land der Kasse, nicht der Sprache (ADR 0112, Punkt 9).</summary>
    public static string MethodText(PaymentMethod method, ITranslator? translator = null) => (translator ?? Translations.German).Translate(method switch
    {
        PaymentMethod.Cash => TextKeys.Keys.Register.PaymentMethod.Cash,
        PaymentMethod.Card => TextKeys.Keys.Register.PaymentMethod.Card,
        PaymentMethod.Voucher => TextKeys.Keys.Register.PaymentMethod.Voucher,
        PaymentMethod.InstantTransfer => TextKeys.Keys.Register.PaymentMethod.InstantTransfer,
        PaymentMethod.Treatwell => TextKeys.Keys.Register.PaymentMethod.Treatwell,
        _ => TextKeys.Keys.Register.PaymentMethod.DigitalEuro,
    });
}
