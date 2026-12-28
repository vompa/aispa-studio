using System.Net.Mail;

namespace AispaStudio.Contracts;

/// <summary>Die eine Regel für E-Mail-Adressen von Gästen, gemeinsam für Server und Windows-App.</summary>
public static class EmailAddresses
{
    private const int MaxLength = 254;

    /// <summary>
    /// Genau eine Adresse mit Text vor und nach dem „@“, höchstens 254 Zeichen, ohne Anzeigenamen; Leerzeichen am Rand zählen nicht.
    /// Eine Endung wie „.at“ ist nicht verlangt, Umlaute sind erlaubt: abgelehnt wird nur, was keine Adresse sein kann.
    /// </summary>
    public static bool IsValid(string? email) =>
        email?.Trim() is { Length: > 0 and <= MaxLength } address && MailAddress.TryCreate(address, out var parsed) && parsed.Address == address;
}
