using System.Net.Mail;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Rückfrage „… per Mail senden?“ (ADR 0092, Design-Brief 5.27): Adresse vorbelegt aus der Kundenkarte bzw. den Lieferantendaten, Betreff und Text vorbelegt von der API;
/// „Senden“ geht erst mit gültiger Adresse und Betreff. Enter in einem einzeiligen Feld sendet, Esc schließt.
/// </summary>
public sealed partial class SendDocumentDialogViewModel : ConfirmDialogViewModel
{
    /// <summary>Namen der Felder (<c>x:Name</c>): das erste ungültige Feld bekommt nach „Senden“ den Fokus.</summary>
    public const string ToField = "SendTo";

    public const string SubjectField = "SendSubject";

    private readonly ITranslator _translator;

    public SendDocumentDialogViewModel(string documentTitle, DocumentMailDraft draft, Action<ConfirmResult> answer, ITranslator? translator = null)
        : base(Question(documentTitle, translator ?? Translations.German), answer)
    {
        _translator = translator ?? Translations.German;
        To = draft.To ?? "";
        Subject = draft.Subject;
        Text = draft.Text;
    }

    private static ConfirmRequest Question(string documentTitle, ITranslator translator) => new(
        translator.Translate(TextKeys.Keys.Document.Send.Title, new { title = documentTitle }),
        translator.Translate(TextKeys.Keys.Document.Send.Message),
        translator.Translate(TextKeys.Keys.Document.Send.Confirm), IsDestructive: false);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAddress))]
    public partial string To { get; set; }

    [ObservableProperty]
    public partial string Subject { get; set; }

    [ObservableProperty]
    public partial string Text { get; set; }

    /// <summary>Eine Adresse ist vorbelegt: der Anfangsfokus liegt dann auf „Senden“, sonst im Feld „An“.</summary>
    public bool HasAddress => To.Trim().Length > 0;

    /// <summary>Fehler am Feld (meldungen.md): beim Tippen, sobald etwas drinsteht, das keine Adresse ist; ein leeres Feld meldet erst „Senden“.</summary>
    [ObservableProperty]
    public partial string? ToError { get; private set; }

    [ObservableProperty]
    public partial string? SubjectError { get; private set; }

    partial void OnToChanged(string value) => ToError = value.Trim().Length == 0 || IsAddress(value) ? null : _translator.Translate(TextKeys.Keys.Document.Send.InvalidAddress);

    partial void OnSubjectChanged(string value) => SubjectError = null;

    /// <summary>„Senden“ ist aktiv und prüft Adresse und Betreff; nichts geht hinaus, solange ein Feld einen Fehler zeigt.</summary>
    [RelayCommand]
    private void Send()
    {
        ToError = IsAddress(To) ? null : To.Trim().Length == 0 ? _translator.Translate(TextKeys.Keys.Document.Send.MissingAddress) : _translator.Translate(TextKeys.Keys.Document.Send.InvalidAddress);
        SubjectError = Subject.Trim().Length == 0 ? _translator.Translate(TextKeys.Keys.Document.Send.MissingSubject) : null;
        if (ToError is not null || SubjectError is not null)
        {
            RequestFocus(ToError is not null ? ToField : SubjectField);
            return;
        }

        Answer(new ConfirmResult(ConfirmChoice.Confirmed));
    }

    internal static bool IsAddress(string value) => MailAddress.TryCreate(value.Trim(), out var address) && address.Address == value.Trim();
}
