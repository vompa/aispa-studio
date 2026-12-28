namespace AispaStudio.Contracts;

/// <summary>Die Bestätigung eines Exports nach dem Speichern (T-403): Der Beleg kam mit der Datei im Kopf <see cref="ReceiptHeader"/>.</summary>
public sealed record ExportConfirmation(string Receipt)
{
    /// <summary>Kopf der Anfrage: Der Client bestätigt den Export selbst, sobald die Datei gespeichert ist. Ohne ihn steht der Export sofort im Protokoll.</summary>
    public const string RequestHeader = "X-Export-Confirm";

    /// <summary>Der einzige Wert von <see cref="RequestHeader"/>.</summary>
    public const string AfterSave = "after-save";

    /// <summary>Kopf der Antwort mit dem signierten Beleg für <c>POST /api/exports/confirm</c>.</summary>
    public const string ReceiptHeader = "X-Export-Receipt";
}
