namespace AispaStudio.Client;

/// <summary>
/// Meldungen, die der Zugang selbst in <see cref="ApiResult{T}.Error"/> schreibt. Die Bibliothek kennt keinen Textkatalog (ADR 0112);
/// ein abgeleiteter Client übersetzt sie.
/// </summary>
public partial class HttpApiClient
{
    /// <summary>Lesbarer Fehler mit Weg, ohne Systemtext (meldungen.md M5).</summary>
    protected virtual string Unreachable => "Keine Verbindung. Verbindung prüfen und erneut versuchen.";

    protected virtual string NoAnswerMessage => "AISPA Studio antwortet nicht.";

    protected virtual string UnconfirmedSignIn => "Der Server hat die Anmeldung nicht bestätigt.";

    protected virtual string SignInCodeRejectedMessage => "Der Code stimmt nicht, ist abgelaufen oder wurde schon verwendet.";

    protected virtual string PasswordRejectedMessage => "Benutzername oder Passwort stimmt nicht.";

    protected virtual string PinRejectedMessage => "PIN falsch. Nach fünf Fehlversuchen ist sie 15 Minuten gesperrt.";

    protected virtual string SignInEndedMessage => "Die Anmeldung wurde beendet.";

    protected virtual string ServerContextClosedMessage => "Die Serververbindung wurde beendet.";

    protected virtual string UnconfirmedDevice => "Der Server hat die Änderung des Empfangsgeräts nicht eindeutig bestätigt.";

    protected virtual string NotSignedInMessage => "Nicht mehr angemeldet.";

    protected virtual string ForbiddenMessage => "Dafür fehlt die Berechtigung.";

    protected virtual string NotFoundMessage => "Nicht gefunden.";

    protected virtual string UnnamedErrorMessage => "Fehler";

    protected virtual string StatusErrorMessage(int status) => $"Fehler {status}.";
}
