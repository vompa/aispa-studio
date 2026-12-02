namespace AispaStudio.Api.Scheduling;

/// <summary>
/// Absagegründe, die AISPA Studio selbst an den Termin schreibt, ohne dass der Gast storniert hat. Die Berichte erkennen diese Absagen am Wortlaut, auch in älteren Daten;
/// deshalb ändert sich kein Text, ohne den bisherigen weiter zu erkennen.
/// </summary>
internal static class SystemCancelReasons
{
    public const string DepositUnpaid = "Freigegeben: Anzahlung nicht bezahlt";
    public const string CardMissing = "Freigegeben: keine Karte für die Ausfallgebühr hinterlegt";

    /// <summary>Beginn des Grunds einer bereinigten Treatwell-Dublette; danach folgt die Buchungsnummer.</summary>
    public const string TreatwellDuplicate = "Doppelt übernommene Treatwell-Buchung";
}
