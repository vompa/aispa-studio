namespace AispaStudio.Desktop.Localization;

/// <summary>
/// Texte der Oberfläche in der gewählten Sprache (ADR 0112). Verwender hängen nur an dieser Schnittstelle, nicht an I18Next.Net.
/// Schlüssel stehen als Konstanten in <see cref="TextKeys.Keys"/> (<c>login:setup.title</c>); die Schreibweise des Katalogs
/// (<c>login.setup.title</c>) geht ebenso.
/// </summary>
public interface ITranslator
{
    /// <summary>Die gewählte Sprache, z. B. <c>de</c>.</summary>
    string Language { get; }

    /// <summary>Meldet den Wechsel der Sprache; Texte, die schon angezeigt werden, holen sich danach den neuen Wortlaut.</summary>
    event EventHandler? LanguageChanged;

    /// <summary>
    /// Der Text zum Schlüssel mit eingesetzten Werten (<c>{{name}}</c>, Mehrzahl über <c>count</c>). Fehlt er in der gewählten Sprache,
    /// gilt der deutsche Text; nie ein leerer Text und nie der Schlüssel.
    /// </summary>
    string Translate(string key, object? values = null);

    /// <summary>Wechselt die Sprache zur Laufzeit, ohne Neustart.</summary>
    void ChangeLanguage(string language);
}
