namespace AispaStudio.Api.Scheduling;

/// <summary>
/// Angaben zur Verarbeitung in der Datenschutz-Auskunft, je Land des Unternehmenssitzes (ADR 0113): Österreich und Deutschland nach Art. 15 Abs. 1 DSGVO,
/// die Schweiz nach Art. 25 Abs. 2 DSG. Feste, typisierte Texte mit den Fundstellen aus dem ADR; sie würdigen keinen Einzelfall, und keine KI schreibt sie zur Laufzeit.
/// Ein unbekanntes Land bekommt die Fassung für Österreich.
/// </summary>
internal static class DisclosureNotice
{
    private const string Switzerland = "CH";
    private const string Germany = "DE";

    /// <summary>Die Rechtsgrundlage der Auskunft für den Einleitungssatz.</summary>
    public static string Basis(string? country) => IsSwiss(country) ? "Art. 25 DSG" : "Art. 15 DSGVO";

    public static List<(string Key, string Value)> Rows(string? country, string spaName) =>
    [
        ("Verantwortlich", $"{spaName}; die Anschrift steht im Kopf dieses Dokuments."),
        ("Zwecke", "Termine buchen und Behandlungen durchführen; abrechnen und Bücher führen; Nachrichten zu Ihren Terminen senden; "
            + "Werbung nur mit Ihrer Einwilligung; Gesundheitsangaben nur, um Sie sicher zu behandeln."),
        ("Daten", "Die Arten der Daten und die Daten selbst stehen in den Abschnitten dieses Dokuments."),
        ("Empfänger", "Dienstleister, die für uns arbeiten: Betrieb und Speicherung der Software; Zahlungsdienst bei Kartenzahlung und Zahlung im Internet; "
            + "Versand von Mail und SMS; ein KI-Dienst für die Terminannahme, wenn wir ihn nutzen. Dazu Steuerberatung und Behörden, soweit ein Gesetz es verlangt. "
            + "Die einzelnen Empfänger nennen wir Ihnen auf Anfrage."),
        ("Speicherdauer", Retention(country)),
        ("Herkunft", "Von Ihnen selbst; bei einer Buchung über ein Portal vom Portal; aus Nachrichten, die Sie uns geschickt haben."),
        ("Automatische Entscheidungen", IsSwiss(country)
            ? "Keine automatisierte Einzelentscheidung."
            : "Keine automatisierte Entscheidung nach Art. 22 DSGVO, auch kein Profiling."),
        ("Ihre Rechte", Rights(country)),
        ("Beschwerde", Complaint(country)),
    ];

    private static bool IsSwiss(string? country) => string.Equals(country, Switzerland, StringComparison.OrdinalIgnoreCase);

    private static string Retention(string? country)
    {
        var books = country?.ToUpperInvariant() switch
        {
            Switzerland => "Geschäftsbücher und Buchungsbelege bewahren wir zehn Jahre auf (Art. 958f OR).",
            Germany => "Buchungsbelege bewahren wir acht Jahre auf, Bücher und Aufzeichnungen zehn Jahre, Geschäftsbriefe sechs Jahre (§ 147 AO).",
            _ => "Bücher, Aufzeichnungen und Belege bewahren wir sieben Jahre auf (§ 132 BAO).",
        };
        return books + " Die übrigen Daten bleiben, solange Sie bei uns Gast sind und solange Ansprüche offen sein können. Danach anonymisieren wir sie. "
            + "Den Inhalt abgeschlossener Nachrichten, die keinem Gast zugeordnet sind, löschen wir nach zwölf Monaten.";
    }

    private static string Rights(string? country) => IsSwiss(country)
        ? "Sie können verlangen, dass wir Ihre Daten berichtigen oder löschen. Sie können die Daten, die Sie uns gegeben haben, "
            + "in einem gängigen elektronischen Format verlangen (Art. 28 DSG). Eine Einwilligung können Sie jederzeit widerrufen."
        : "Sie können verlangen, dass wir Ihre Daten berichtigen, löschen oder ihre Verarbeitung einschränken, und Sie können der Verarbeitung widersprechen. "
            + "Die Daten, die Sie uns gegeben haben, bekommen Sie auf Wunsch in einem maschinenlesbaren Format (Art. 20 DSGVO). Eine Einwilligung können Sie jederzeit widerrufen.";

    private static string Complaint(string? country) => country?.ToUpperInvariant() switch
    {
        Switzerland => "Sie können beim Eidgenössischen Datenschutz- und Öffentlichkeitsbeauftragten (EDÖB) Anzeige erstatten (Art. 49 DSG).",
        Germany => "Sie können sich bei einer Datenschutz-Aufsichtsbehörde beschweren, zum Beispiel bei der Behörde des Bundeslands, in dem Sie wohnen (Art. 77 DSGVO).",
        _ => "Sie können sich bei der österreichischen Datenschutzbehörde beschweren (Art. 77 DSGVO, § 24 DSG).",
    };
}
