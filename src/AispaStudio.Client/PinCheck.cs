namespace AispaStudio.Client;

/// <summary>Wie die Prüfung der eigenen PIN ausging.</summary>
public enum PinCheckOutcome
{
    Correct,

    /// <summary>Die PIN stimmt nicht.</summary>
    Rejected,

    /// <summary>Die Anmeldung gilt nicht mehr (abgelaufen oder Zugang gesperrt); keine PIN hilft weiter.</summary>
    SignedOut,

    /// <summary>Für das Konto gibt es keine PIN mehr.</summary>
    NoPin,

    /// <summary>Nicht geprüft: Die PIN ist nach zu vielen Fehlversuchen gesperrt.</summary>
    Locked,

    /// <summary>Nicht geprüft: keine Verbindung oder ein Fehler des Servers.</summary>
    NotChecked,
}

/// <summary>Ergebnis der Prüfung der eigenen PIN.</summary>
/// <param name="Error">Text für das PIN-Feld; <c>null</c> bei <see cref="PinCheckOutcome.Correct"/>.</param>
/// <param name="PinLength">Bei <see cref="PinCheckOutcome.Rejected"/> die Länge der PIN laut Server: Sie kann sich an einem anderen Gerät geändert haben.</param>
/// <param name="LockedMinutes">Bei <see cref="PinCheckOutcome.Locked"/> die restlichen Minuten der Sperre laut Server.</param>
public sealed record PinCheck(PinCheckOutcome Outcome, string? Error = null, int? PinLength = null, int? LockedMinutes = null);
