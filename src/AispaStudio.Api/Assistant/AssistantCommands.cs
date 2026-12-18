using System.Text.RegularExpressions;

namespace AispaStudio.Api.Assistant;

/// <summary>Ein Auftrag an den Assistenten (Ä319): er öffnet die passende Maske vorausgefüllt, gespeichert wird erst per Knopf der Person.</summary>
public enum AssistantCommand
{
    Book,
    Move,
    Cancel,
    SendQuestionnaire,
    Offer,
    OpenBill,
}

/// <summary>Was die Aufträge aus dem Satz selbst lesen; welcher Auftrag gemeint ist, sagt die KI.</summary>
internal static partial class AssistantCommands
{
    /// <summary>
    /// Der Gast des Auftrags: was nach Befehl, Füllwörtern, Zeitangaben und den Wörtern aus Behandlungs- und Personennamen (<paramref name="known"/>) übrig bleibt;
    /// <c>null</c>, wenn nichts übrig bleibt. Die Anrede („Frau“, „Herr“) bleibt stehen, die Gastsuche nutzt sie.
    /// </summary>
    public static string? GuestName(string question, IEnumerable<string> known)
    {
        var skip = new HashSet<string>(StopWords, StringComparer.Ordinal);
        foreach (var name in known)
        {
            skip.UnionWith(Word().Matches(name.ToLowerInvariant()).Select(m => m.Value));
        }

        var words = Word().Matches(question).Select(m => m.Value).Where(w => !skip.Contains(w.ToLowerInvariant())).ToList();
        return words.Count == 0 ? null : string.Join(' ', words);
    }

    private static readonly string[] StopWords =
    [
        "buche", "buch", "buchen", "verschiebe", "verschieb", "verschieben", "sag", "sage", "ab", "absagen", "storniere", "stornier", "stornieren", "schick", "schicke",
        "sende", "send", "senden", "biete", "biet", "bieten", "an", "anbieten", "offene", "offenen", "offener", "rechnung", "rechnungen", "termin", "termine", "bogen",
        "anamnese", "anamnesebogen", "fragebogen", "den", "die", "das", "der", "dem", "des", "von", "vom", "für", "mit", "bei", "auf", "um", "am", "im", "in", "zu", "zum",
        "zur", "nach", "ein", "eine", "einen", "bitte", "noch", "mal", "neuen", "neu", "uhr", "heute", "morgen", "übermorgen", "nächste", "nächsten", "nächster",
        "kommende", "kommenden", "woche", "montag", "dienstag", "mittwoch", "donnerstag", "freitag", "samstag", "sonntag", "vormittag", "vormittags", "nachmittag",
        "nachmittags", "abend", "abends", "früh", "mittag", "mittags", "jänner", "januar", "februar", "märz", "april", "mai", "juni", "juli", "august", "september",
        "oktober", "november", "dezember", "gast", "kunde", "kundin", "warteliste", "platz", "frei", "freien", "freie", "zeit", "ihr", "ihm", "ihn", "sie", "er",
        "es", "und", "oder", "jetzt", "gleich", "sofort", "statt", "wieder",
    ];

    [GeneratedRegex(@"[\p{L}][\p{L}'-]+")]
    private static partial Regex Word();
}
