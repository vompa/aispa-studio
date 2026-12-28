using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Die Sprache einer Nachricht in der Rückfrage: das Kürzel für die Liste („EN“) und der Name für Screenreader und Hinweis („Englisch“); Deutsch ist die Grundsprache.</summary>
public static class ClosureLanguage
{
    public static string Code(string? language) => (string.IsNullOrWhiteSpace(language) ? "de" : language).ToUpperInvariant();

    public static string Name(string? language, ITranslator? translator = null) => language?.ToLowerInvariant() switch
    {
        null or "" or "de" => (translator ?? Translations.German).Translate(TextKeys.Keys.Closures.Language.German),
        { } code => GuestLanguageNames.Name(translator ?? Translations.German, code) ?? code.ToUpperInvariant(),
    };
}

/// <summary>Ein Termin in der Rückfrage „Termine absagen?“: mit Häkchen, Gast, Zeit und Behandlung, Weg und Sprache der Nachricht und Hinweis auf Geld, das zurückgeht oder zu erstatten ist.</summary>
public sealed partial class ClosureAppointmentRow : ObservableObject
{
    public ClosureAppointmentRow(ClosureAppointmentDto appointment, TimeZoneInfo zone, Action changed, string? currency = null, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        Appointment = appointment;
        _changed = changed;
        var start = TimeZoneInfo.ConvertTime(appointment.Start, zone);
        Guest = appointment.CustomerName;
        Detail = $"{DayLayout.ShortDay(DateOnly.FromDateTime(start.DateTime))} {start.ToString("HH:mm", CultureInfo.InvariantCulture)} · {appointment.TreatmentName}";
        ChannelText = ChannelName(appointment.Channel, texts);
        LanguageCode = ClosureLanguage.Code(appointment.Language);
        LanguageName = ClosureLanguage.Name(appointment.Language, texts);
        var deposit = appointment.DepositAmount is { } amount
            ? texts.Translate(TextKeys.Keys.Closures.Cancel.DepositRefunded, new { amount = Money.Format(amount, currency) })
            : texts.Translate(TextKeys.Keys.Closures.Cancel.DepositToRefund);
        Hint = (appointment.HasDeposit, appointment.PrepaidOnPlatform) switch
        {
            (true, true) => texts.Translate(TextKeys.Keys.Closures.Cancel.DepositAndTreatwell, new { deposit }),
            (true, false) => deposit,
            (false, true) => texts.Translate(TextKeys.Keys.Closures.Cancel.PaidAtTreatwell),
            _ => null,
        };
    }

    private readonly Action _changed;

    public ClosureAppointmentDto Appointment { get; }

    public string Guest { get; }

    /// <summary>„Mo 8.3. 09:30 · Massage“.</summary>
    public string Detail { get; }

    /// <summary>„Mail“, „SMS“ oder „kein Kontakt“.</summary>
    public string ChannelText { get; }

    /// <summary>Kürzel der Sprache der Nachricht, „DE“ oder „EN“ (Ä46).</summary>
    public string LanguageCode { get; }

    public string LanguageName { get; }

    public string? Hint { get; }

    public bool HasHint => Hint is not null;

    /// <summary>Alles in einer Zeile für Screenreader: Gast, Zeit, Weg der Nachricht, Hinweis. Die Sprache nennt es nur, wenn sie nicht Deutsch ist.</summary>
    public string Name => string.Join(", ", new[] { Guest, Detail, ChannelText, LanguageCode == "DE" ? null : LanguageName, Hint }.OfType<string>());

    /// <summary>Alle Termine sind zu Beginn gewählt (die Rückfrage sagt nichts ab, bevor jemand den roten Knopf drückt).</summary>
    [ObservableProperty]
    public partial bool IsChecked { get; set; } = true;

    partial void OnIsCheckedChanged(bool value) => _changed();

    public static string ChannelName(ClosureChannel channel, ITranslator? translator = null) => channel switch
    {
        ClosureChannel.Email => (translator ?? Translations.German).Translate(TextKeys.Keys.Closures.Cancel.Channel.Mail),
        ClosureChannel.Sms => "SMS",
        _ => (translator ?? Translations.German).Translate(TextKeys.Keys.Closures.Cancel.Channel.None),
    };
}

/// <summary>Ein Wartelisten-Eintrag in der Rückfrage (Ä48): sein Wunschzeitraum fällt in die Schließzeit; er bekommt eine kurze Nachricht in seiner Sprache und bleibt auf der Liste.</summary>
public sealed partial class ClosureWaitlistRow : ObservableObject
{
    public ClosureWaitlistRow(ClosureWaitlistDto entry, Action changed, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        Entry = entry;
        _changed = changed;
        Guest = entry.CustomerName;
        Detail = texts.Translate(entry.From == entry.Until ? TextKeys.Keys.Closures.Cancel.WishDay : TextKeys.Keys.Closures.Cancel.WishRange,
            new { from = DayLayout.ShortDay(entry.From), until = DayLayout.ShortDay(entry.Until), treatment = entry.TreatmentName });
        ChannelText = ClosureAppointmentRow.ChannelName(entry.Channel, texts);
        LanguageCode = ClosureLanguage.Code(entry.Language);
        LanguageName = ClosureLanguage.Name(entry.Language, texts);
    }

    private readonly Action _changed;

    public ClosureWaitlistDto Entry { get; }

    public string Guest { get; }

    /// <summary>„Wunsch Mo 8.3. bis Do 11.3. · Massage“.</summary>
    public string Detail { get; }

    public string ChannelText { get; }

    public string LanguageCode { get; }

    public string LanguageName { get; }

    public string Name => $"{Guest}, {Detail}, {ChannelText}{(LanguageCode == "DE" ? "" : $", {LanguageName}")}";

    [ObservableProperty]
    public partial bool IsChecked { get; set; } = true;

    partial void OnIsCheckedChanged(bool value) => _changed();
}

/// <summary>
/// Die Rückfrage „Termine absagen?“ zu einer Schließzeit (ADR 0073): die offenen Termine mit Häkchen (alle oder einzelne), die Einträge der Warteliste im Zeitraum als eigener Abschnitt,
/// Betreff und Text der Nachricht (deutsche Vorlage je Art, bearbeitbar; Gäste mit einer anderen Sprache bekommen die Standardvorlage ihrer Sprache), auf Wunsch der Link zum Neubuchen und
/// vor dem Senden die Zahl der Nachrichten, je Sprache und die Anzahlungen, die über die Kassa zurückgehen. Ein Rückfragedialog nach Design-Brief 5.27 (zerstörende Aktion: „Abbrechen“
/// hat den Fokus), nur breiter und mit Liste. Nichts wird abgesagt oder gesendet, bevor der rote Knopf gedrückt ist; die KI formuliert höchstens auf Knopfdruck um und der
/// Text trägt dann beim Senden den Hinweis darauf. Wer fragt, liest nach der Antwort die Auswahl und die Texte aus diesem Objekt.
/// </summary>
public sealed partial class CancelClosureDialogViewModel : ConfirmDialogViewModel
{
    /// <summary>Höchstlängen wie am Server (<c>ClosureModel</c>).</summary>
    public const int MaxText = 2000;

    public const int MaxSubject = 200;

    /// <summary>Namen der Felder (<c>x:Name</c>): das erste ungültige Feld bekommt nach „Absagen“ den Fokus.</summary>
    public const string SubjectField = "ClosureSubject";

    public const string TextField = "ClosureText";

    private readonly Func<ReplyRevisionKind, string, Task<(string? Text, string? Problem)>> _revise;
    private readonly string? _currency;
    private readonly ITranslator _translator;
    private bool _updating;

    public CancelClosureDialogViewModel(ClosureCancellationPreview preview, TimeZoneInfo zone, Action<ConfirmResult> answer,
        Func<ReplyRevisionKind, string, Task<(string? Text, string? Problem)>> revise, string? currency = null, ITranslator? translator = null)
        : base(Question(translator ?? Translations.German), answer)
    {
        _translator = translator ?? Translations.German;
        _revise = revise;
        _currency = currency;
        Rows = [.. preview.Appointments.Select(a => new ClosureAppointmentRow(a, zone, OnSelectionChanged, currency, _translator))];
        WaitlistRows = [.. (preview.Waitlist ?? []).Select(w => new ClosureWaitlistRow(w, OnSelectionChanged, _translator))];
        Subject = preview.SuggestedSubject;
        Text = preview.SuggestedText;
        AiAvailable = preview.AiAvailable;
        Refresh();
    }

    public IReadOnlyList<ClosureAppointmentRow> Rows { get; }

    /// <summary>Die Einträge der Warteliste, deren Wunschzeitraum in die Schließzeit fällt (Ä48).</summary>
    public IReadOnlyList<ClosureWaitlistRow> WaitlistRows { get; }

    public bool HasRows => Rows.Count > 0;

    public bool HasWaitlist => WaitlistRows.Count > 0;

    public bool IsEmpty => Rows.Count == 0 && WaitlistRows.Count == 0;

    public string EmptyText => _translator.Translate(TextKeys.Keys.Closures.Cancel.Empty);

    public string ListLabel => _translator.Translate(TextKeys.Keys.Closures.Cancel.ListLabel, new { count = Rows.Count });

    public string WaitlistLabel => _translator.Translate(TextKeys.Keys.Closures.Cancel.WaitlistLabel, new { total = WaitlistRows.Count });

    /// <summary>Was die Nachricht an die Warteliste tut, in einem Satz unter der Überschrift.</summary>
    public string WaitlistHint => _translator.Translate(TextKeys.Keys.Closures.Cancel.WaitlistHint);

    /// <summary>Die KI kann umformulieren (Schlüssel eingerichtet).</summary>
    public bool AiAvailable { get; }

    [ObservableProperty]
    public partial string Subject { get; set; } = "";

    [ObservableProperty]
    public partial string Text { get; set; } = "";

    /// <summary>Umbuchung anbieten: die Nachricht endet mit dem Link in den Kundenbereich.</summary>
    [ObservableProperty]
    public partial bool OfferRebooking { get; set; }

    /// <summary>Die KI hat den Text umformuliert; die Nachricht trägt beim Senden den Hinweis darauf (KI-Pille am Feld).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextHint))]
    public partial bool AiWritten { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextHint), nameof(HasTextError))]
    public partial string? TextError { get; private set; }

    /// <summary>Fehler am Betreff (masken.md, R8); verschwindet mit der nächsten Eingabe.</summary>
    [ObservableProperty]
    public partial string? SubjectError { get; private set; }

    public bool HasTextError => TextError is not null;

    [ObservableProperty]
    public partial bool IsRevising { get; private set; }

    /// <summary>Alle Termine ausgewählt (Kontrollkästchen „Alle auswählen“).</summary>
    public bool AllChecked
    {
        get => Rows.Count > 0 && Rows.All(r => r.IsChecked);
        set
        {
            _updating = true;
            foreach (var row in Rows)
            {
                row.IsChecked = value;
            }

            _updating = false;
            Refresh();
        }
    }

    /// <summary>Alle Einträge der Warteliste ausgewählt.</summary>
    public bool AllWaitlistChecked
    {
        get => WaitlistRows.Count > 0 && WaitlistRows.All(r => r.IsChecked);
        set
        {
            _updating = true;
            foreach (var row in WaitlistRows)
            {
                row.IsChecked = value;
            }

            _updating = false;
            Refresh();
        }
    }

    /// <summary>Die gewählten Termine.</summary>
    public IReadOnlyList<ClosureAppointmentRow> Selected => [.. Rows.Where(r => r.IsChecked)];

    /// <summary>Die gewählten Einträge der Warteliste.</summary>
    public IReadOnlyList<ClosureWaitlistRow> SelectedWaitlist => [.. WaitlistRows.Where(r => r.IsChecked)];

    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>„Nachrichten nach Sprache: 2 Deutsch, 1 Englisch.“; leer ohne Nachricht.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLanguageSummary))]
    public partial string LanguageSummary { get; private set; } = "";

    public bool HasLanguageSummary => LanguageSummary.Length > 0;

    /// <summary>„Eine Anzahlung (30,00 €) geht über die Kassa zurück (Storno-Beleg, auf dem Zahlungsweg der Einzahlung).“; leer ohne Anzahlung.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRefundSummary))]
    public partial string RefundSummary { get; private set; } = "";

    public bool HasRefundSummary => RefundSummary.Length > 0;

    [ObservableProperty]
    public partial string SendText { get; private set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    public partial bool CanSend { get; private set; }

    /// <summary>Hinweis unter dem Textfeld: wie die Platzhalter wirken, welche Sprache der Text hat oder dass die KI umformuliert hat; ein Fehler ersetzt ihn.</summary>
    public string TextHint => TextError
        ?? (AiWritten
            ? _translator.Translate(TextKeys.Keys.Ai.Label.RevisedNotice)
            : _translator.Translate(TextKeys.Keys.Closures.Cancel.TextHint));

    partial void OnTextChanged(string value)
    {
        TextError = null;
        Refresh();
    }

    partial void OnSubjectChanged(string value)
    {
        SubjectError = null;
        Refresh();
    }

    private void OnSelectionChanged()
    {
        if (!_updating)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        var chosen = Selected;
        var waiting = SelectedWaitlist;
        var channels = chosen.Select(r => r.Appointment.Channel).Concat(waiting.Select(r => r.Entry.Channel)).ToList();
        Summary = chosen.Count == 0 && waiting.Count == 0 && !IsEmpty ? _translator.Translate(TextKeys.Keys.Closures.Cancel.NoneChosen) : Summarize(channels, _translator);
        LanguageSummary = SummarizeLanguages(chosen.Where(r => r.Appointment.Channel != ClosureChannel.None).Select(r => r.Appointment.Language)
            .Concat(waiting.Where(r => r.Entry.Channel != ClosureChannel.None).Select(r => r.Entry.Language)), _translator);
        RefundSummary = SummarizeRefunds(chosen.Select(r => r.Appointment.DepositAmount), _currency, _translator);
        // Die Zahl im Knopf ist die Zahl der Nachrichten aus der Zusammenfassung (wer keinen Kontakt hat, zählt nicht).
        var messages = channels.Count(c => c != ClosureChannel.None);
        SendText = (chosen.Count, waiting.Count, messages) switch
        {
            (0, > 0, _) => _translator.Translate(TextKeys.Keys.Closures.Cancel.NotifyEntries, new { count = messages > 0 ? messages : waiting.Count }),
            ( > 0, > 0, > 0) => _translator.Translate(TextKeys.Keys.Closures.Cancel.CancelAndNotify, new { count = messages }),
            _ => _translator.Translate(TextKeys.Keys.Closures.Cancel.CancelAppointments, new { count = chosen.Count }),
        };
        CanSend = chosen.Count > 0 || waiting.Count > 0;
        OnPropertyChanged(nameof(AllChecked));
        OnPropertyChanged(nameof(AllWaitlistChecked));
    }

    private static ConfirmRequest Question(ITranslator translator) => new(translator.Translate(TextKeys.Keys.Closures.Cancel.Title),
        translator.Translate(TextKeys.Keys.Closures.Cancel.Message), translator.Translate(TextKeys.Keys.Closures.Cancel.Confirm));

    /// <summary>„2 Nachrichten werden gesendet (1 Mail, 1 SMS). 1 Gast hat keinen Kontakt und wird nicht benachrichtigt.“</summary>
    public static string Summarize(IEnumerable<ClosureChannel> channels, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var list = channels.ToList();
        var mail = list.Count(c => c == ClosureChannel.Email);
        var sms = list.Count(c => c == ClosureChannel.Sms);
        var none = list.Count - mail - sms;
        var total = mail + sms;
        var ways = string.Join(", ", new[]
        {
            mail > 0 ? texts.Translate(TextKeys.Keys.Closures.Cancel.Summary.Mail, new { mail }) : null,
            sms > 0 ? texts.Translate(TextKeys.Keys.Closures.Cancel.Summary.Sms, new { sms }) : null,
        }.OfType<string>());
        var text = total == 0 ? texts.Translate(TextKeys.Keys.Closures.Cancel.Summary.NoMessage) : texts.Translate(TextKeys.Keys.Closures.Cancel.Summary.Messages, new { count = total, ways });
        return none == 0 ? text : $"{text} {texts.Translate(TextKeys.Keys.Closures.Cancel.Summary.NoContact, new { count = none })}";
    }

    /// <summary>„Nachrichten nach Sprache: 2 Deutsch, 1 Englisch.“ in der Reihenfolge Deutsch, Englisch, Französisch, Italienisch; leer, wenn es keine Nachricht gibt.</summary>
    public static string SummarizeLanguages(IEnumerable<string?> languages, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var counts = languages.GroupBy(l => ClosureLanguage.Code(l)).ToDictionary(g => g.Key, g => g.Count());
        string[] order = ["DE", "EN", "FR", "IT"];
        var parts = order.Concat(counts.Keys.Except(order).Order(StringComparer.Ordinal)).Where(counts.ContainsKey)
            .Select(code => $"{counts[code]} {ClosureLanguage.Name(code, texts)}");
        return counts.Count == 0 ? "" : texts.Translate(TextKeys.Keys.Closures.Cancel.Summary.Languages, new { languages = string.Join(", ", parts) });
    }

    /// <summary>„Eine Anzahlung (30,00 €) geht über die Kassa zurück (Storno-Beleg, auf dem Zahlungsweg der Einzahlung).“ Leer ohne Anzahlung.</summary>
    public static string SummarizeRefunds(IEnumerable<decimal?> amounts, string? currency, ITranslator? translator = null)
    {
        var refunds = amounts.OfType<decimal>().ToList();
        return refunds.Count == 0
            ? ""
            : (translator ?? Translations.German).Translate(TextKeys.Keys.Closures.Cancel.Summary.Refunds, new { count = refunds.Count, amount = Money.Format(refunds.Sum(), currency) });
    }

    /// <summary>„Absagen“: antwortet mit „bestätigt“; die Auswahl und die Texte liest der Fragende aus diesem Objekt.</summary>
    [RelayCommand(CanExecute = nameof(CanSend))]
    private void Send()
    {
        // Der Text gehört zu den Terminen: nur Einträge der Warteliste brauchen keinen.
        if (Selected.Count > 0)
        {
            SubjectError = Subject.Trim().Length == 0 ? _translator.Translate(TextKeys.Keys.Closures.Cancel.SubjectMissing)
                : Subject.Trim().Length > MaxSubject ? _translator.Translate(TextKeys.Keys.Closures.Cancel.SubjectTooLong, new { max = MaxSubject }) : null;
            TextError = Text.Trim().Length == 0 ? _translator.Translate(TextKeys.Keys.Closures.Cancel.TextMissing)
                : Text.Trim().Length > MaxText ? _translator.Translate(TextKeys.Keys.Closures.Cancel.TextTooLong, new { max = MaxText }) : null;
            if (SubjectError is not null || TextError is not null)
            {
                RequestFocus(SubjectError is not null ? SubjectField : TextField);
                return;
            }
        }

        Answer(new ConfirmResult(ConfirmChoice.Confirmed));
    }

    /// <summary>Lässt die KI den Text auf Knopfdruck umformulieren; verwirft der Server die Fassung, bleibt der Text, wie er war, und der Grund steht am Feld.</summary>
    [RelayCommand]
    private async Task ReviseAsync(string kind)
    {
        if (IsRevising || !Enum.TryParse<ReplyRevisionKind>(kind, out var revision))
        {
            return;
        }

        IsRevising = true;
        TextError = null;
        var (text, problem) = await _revise(revision, Text).ConfigureAwait(true);
        IsRevising = false;
        if (text is null)
        {
            TextError = problem ?? _translator.Translate(TextKeys.Keys.Closures.Cancel.ReviseFailed);
            return;
        }

        Text = text;
        AiWritten = true;
    }
}
