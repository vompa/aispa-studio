using System.Globalization;

namespace AispaStudio.Contracts;

/// <summary>
/// Zeilen des Rechnungsempfängers auf Beleg, Bon, PDF und in der App – eine Stelle für alle Ausgaben.
/// Der Nachweis der UID-Prüfung steht nur bei Status gültig darauf.
/// </summary>
public static class RecipientText
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-AT");

    /// <summary>Name, Anschrift und UID-Nummer.</summary>
    public static IReadOnlyList<string> AddressLines(InvoiceRecipient recipient)
    {
        var lines = new List<string> { recipient.Name };
        lines.AddRange(recipient.Address.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        if (recipient.VatId is { } vatId)
        {
            lines.Add($"UID {vatId}");
        }

        return lines;
    }

    /// <summary>„UID geprüft am 19.10.2026 (VIES): gültig“ und, wenn vorhanden, „Abfragenummer: …“ (Ortszeit des Standorts); sonst leer.</summary>
    public static IReadOnlyList<string> ProofLines(RecipientVatCheck? check, TimeZoneInfo zone)
    {
        if (check is not { Status: VatIdCheckStatus.Valid, CheckedAt: { } at })
        {
            return [];
        }

        var lines = new List<string> { $"UID geprüft am {TimeZoneInfo.ConvertTime(at, zone).ToString("dd.MM.yyyy", German)} (VIES): gültig" };
        if (!string.IsNullOrWhiteSpace(check.ConsultationNumber))
        {
            lines.Add($"Abfragenummer: {check.ConsultationNumber}");
        }

        return lines;
    }

    /// <summary>Alle Zeilen für die Ausgabe: Anschrift, darunter der Nachweis.</summary>
    public static IReadOnlyList<string> Lines(ReceiptDto receipt, TimeZoneInfo zone) =>
        receipt.Recipient is { } recipient ? [.. AddressLines(recipient), .. ProofLines(receipt.RecipientVatCheck, zone)] : [];

    /// <summary>Hinweis für die App-Ansicht (nicht auf den Ausdruck): der Empfänger hat eine UID, aber kein gültiger Nachweis liegt vor.</summary>
    public static bool VatIdUnverified(ReceiptDto receipt) =>
        receipt.Recipient is { VatId: not null } && ProofLines(receipt.RecipientVatCheck, TimeZoneInfo.Utc).Count == 0;
}
