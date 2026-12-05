using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.Services;

/// <summary>
/// Zentrale Texte der KI-Kennzeichnung (Design-Brief 5.28, Fluent 2 „Responsible AI“, F30). Der Wortlaut steht im Katalog unter <c>ai.label</c>; die Eigenschaften hier sind der deutsche Wortlaut, Ansichten und ViewModels holen ihn in der gewählten Sprache.
/// Die Freigabe des Wortlauts liegt beim Auftraggeber. Die Texte sind sachlich: keine Ich-Form, keine Gefühle, kein „leider“, keine Wertung im Rückmeldungs-Tooltip.
/// </summary>
public static class AiLabels
{
    /// <summary>Text der Pille vor jeder KI-Ausgabe (Mini 12/500, <c>accent-soft</c>/<c>accent</c>).</summary>
    public static string Pill => Translations.German.Translate(TextKeys.Keys.Ai.Label.Pill);

    /// <summary>Name der Pille für den Screenreader und Tooltip.</summary>
    public static string PillName => Translations.German.Translate(TextKeys.Keys.Ai.Label.PillName);

    /// <summary>Zeile unter jeder KI-Ausgabe, die keinen eigenen Hinweis vom Server mitbringt.</summary>
    public static string Disclaimer => Translations.German.Translate(TextKeys.Keys.Ai.Label.Disclaimer);

    /// <summary>Kopf über dem Antwortentwurf im Posteingang, solange er nicht gesendet ist.</summary>
    public static string DraftNotice => Translations.German.Translate(TextKeys.Keys.Ai.Label.DraftNotice);

    /// <summary>Hinweis unter einem Nachrichtentext, den die KI umformuliert hat (Absage wegen einer Schließzeit, ADR 0073); die Nachricht trägt den Hinweis dann beim Senden.</summary>
    public static string RevisedNotice => Translations.German.Translate(TextKeys.Keys.Ai.Label.RevisedNotice);

    /// <summary>Aufklappbarer Abschnitt mit Quelle und Regel hinter einem Vorschlag; kurz, weil er in der Hinweiszeile steht (Auftraggeber, 29.10.2026).</summary>
    public static string WhyTitle => Translations.German.Translate(TextKeys.Keys.Ai.Label.WhyTitle);

    /// <summary>Überschrift des Abschnitts bei Antworten aus den Daten des Spas (ADR 0072).</summary>
    public static string WhyAnswerTitle => Translations.German.Translate(TextKeys.Keys.Ai.Label.WhyAnswerTitle);

    // Begründungen („Warum dieser Vorschlag?“): Quelle und Regel in zwei, drei Sätzen, nur was der Code tatsächlich so macht (Zahlen und Zeiten rechnet nie die KI, CLAUDE.md).

    public static string WhyAssistant => Translations.German.Translate(TextKeys.Keys.Ai.Label.WhyAssistant);

    public static string WhyRequest => Translations.German.Translate(TextKeys.Keys.Ai.Label.WhyRequest);

    public static string WhyInboxRead => Translations.German.Translate(TextKeys.Keys.Ai.Label.WhyInboxRead);

    public static string WhyInboxDraft => Translations.German.Translate(TextKeys.Keys.Ai.Label.WhyInboxDraft);

    public static string WhyManagementAnalysis => Translations.German.Translate(TextKeys.Keys.Ai.Label.WhyManagementAnalysis);

    public static string WhyWhatToDo => Translations.German.Translate(TextKeys.Keys.Ai.Label.WhyWhatToDo);

    /// <summary>
    /// Begründung einer Antwort aus den Daten des Spas (ADR 0072) mit der Quelle: was die KI getan hat (nur die Frage verstanden) und woher die Angaben stammen.
    /// Ohne Quelle (nichts gefunden, keine Berechtigung) entfällt der zweite Satz.
    /// </summary>
    public static string WhyBlock(string? source, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return string.IsNullOrWhiteSpace(source) ? texts.Translate(TextKeys.Keys.Ai.Label.WhyBlock) : texts.Translate(TextKeys.Keys.Ai.Label.WhyBlockWithSource, new { source });
    }

    /// <summary>Vor der ersten Frage: was der Assistent beantwortet und was nicht (Fluent: Erwartungen vor der Interaktion).</summary>
    public static string AssistantScope => Translations.German.Translate(TextKeys.Keys.Ai.Label.AssistantScope);

    /// <summary>Platzhalter im Fragefeld: Beispiele für Fragen, die der Assistent aus den Daten beantwortet.</summary>
    public static string QuestionPlaceholder => Translations.German.Translate(TextKeys.Keys.Ai.Label.QuestionPlaceholder);

    /// <summary>Wege ohne KI, wenn die KI ausfällt (Fluent: bei KI-Fehlern immer ein Weg ohne KI).</summary>
    public static string WayOutHelp => Translations.German.Translate(TextKeys.Keys.Ai.Label.WayOutHelp);

    public static string WayOutFreeTime => Translations.German.Translate(TextKeys.Keys.Ai.Label.WayOutFreeTime);


    public static string WayOutHelpTopic => Translations.German.Translate(TextKeys.Keys.Ai.Label.WayOutHelpTopic);
}
