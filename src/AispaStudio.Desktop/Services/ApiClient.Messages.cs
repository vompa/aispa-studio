using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.Services;

/// <summary>Die Meldungen des gemeinsamen Zugangs aus dem Textkatalog, erst beim Anzeigen übersetzt.</summary>
public sealed partial class ApiClient
{
    protected override string Unreachable => _translator.Translate(TextKeys.Keys.App.Client.Unreachable);

    protected override string NoAnswerMessage => _translator.Translate(TextKeys.Keys.Startup.Status.NoAnswer);

    protected override string UnconfirmedSignIn => _translator.Translate(TextKeys.Keys.App.Client.UnconfirmedSignIn);

    protected override string SignInCodeRejectedMessage => _translator.Translate(TextKeys.Keys.App.Client.SignInCodeRejected);

    protected override string PasswordRejectedMessage => _translator.Translate(TextKeys.Keys.App.Client.PasswordRejected);

    protected override string PinRejectedMessage => _translator.Translate(TextKeys.Keys.App.Client.PinRejected);

    protected override string SignInEndedMessage => _translator.Translate(TextKeys.Keys.App.Client.SignInEnded);

    protected override string ServerContextClosedMessage => _translator.Translate(TextKeys.Keys.App.Client.ServerContextClosed);

    protected override string UnconfirmedDevice => _translator.Translate(TextKeys.Keys.App.Client.UnconfirmedDevice);

    protected override string NotSignedInMessage => _translator.Translate(TextKeys.Keys.App.Client.NotSignedIn);

    protected override string ForbiddenMessage => _translator.Translate(TextKeys.Keys.App.Client.Forbidden);

    protected override string NotFoundMessage => _translator.Translate(TextKeys.Keys.App.Client.NotFound);

    protected override string UnnamedErrorMessage => _translator.Translate(TextKeys.Keys.App.Client.UnnamedError);

    protected override string StatusErrorMessage(int status) => _translator.Translate(TextKeys.Keys.App.Client.StatusError, new { status });
}
