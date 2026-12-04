using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Texte zu Kalender-Abos (ADR 0075): Art, Stand des Abrufs, Zustand und die Ferien als „bis 2.11.“. Statisch, damit Titel, Hinweis, Tagesüberblick und Liste dieselben Worte nutzen.</summary>
public static class SubscriptionTexts
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-AT");

    public static string Kind(SubscriptionKind kind, ITranslator? translator = null) => (translator ?? Translations.German).Translate(kind switch
    {
        SubscriptionKind.PublicHoliday => TextKeys.Keys.Subscriptions.Kind.PublicHoliday,
        SubscriptionKind.SchoolHoliday => TextKeys.Keys.Subscriptions.Kind.SchoolHoliday,
        SubscriptionKind.Notice => TextKeys.Keys.Subscriptions.Kind.Notice,
        _ => TextKeys.Keys.Subscriptions.Kind.Other,
    });

    /// <summary>„Stand heute“, „Stand gestern“, „Stand vor 3 Tagen“ oder „Stand 12.10.2026“ nach Ortszeit; ohne Abruf „noch nicht abgerufen“.</summary>
    public static string Stand(DateTimeOffset? asOf, DateTimeOffset now, TimeZoneInfo zone, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        if (asOf is not { } at)
        {
            return texts.Translate(TextKeys.Keys.Subscriptions.Status.NeverStand);
        }

        var days = DateOnly.FromDateTime(DayLayout.Local(now, zone)).DayNumber - DateOnly.FromDateTime(DayLayout.Local(at, zone)).DayNumber;
        return days switch
        {
            <= 0 => texts.Translate(TextKeys.Keys.Subscriptions.Status.StandToday),
            1 => texts.Translate(TextKeys.Keys.Subscriptions.Status.StandYesterday),
            <= 14 => texts.Translate(TextKeys.Keys.Subscriptions.Status.StandDaysAgo, new { count = days }),
            _ => texts.Translate(TextKeys.Keys.Subscriptions.Status.StandDate, new { date = DayLayout.Local(at, zone).ToString("dd.MM.yyyy", German) }),
        };
    }

    public static string Days(int count, ITranslator? translator = null) => (translator ?? Translations.German).Translate(TextKeys.Keys.Subscriptions.Status.Days, new { count });

    /// <summary>Eine Zeile zum Zustand eines Abos: Stand und Umfang, bei einem Fehler, dass die Kopie gilt.</summary>
    public static string Status(CalendarSubscriptionDto sub, DateTimeOffset now, TimeZoneInfo zone, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var days = Days(sub.DayCount, texts);
        return sub switch
        {
            { Url: "" } => sub.DayCount > 0 ? texts.Translate(TextKeys.Keys.Subscriptions.Status.FileOnly, new { days }) : texts.Translate(TextKeys.Keys.Subscriptions.Status.FileOnlyEmpty),
            { IsActive: false } => sub.DayCount > 0 ? texts.Translate(TextKeys.Keys.Subscriptions.Status.OffWithCopy, new { days }) : texts.Translate(TextKeys.Keys.Subscriptions.Status.Off),
            { LastResult: SubscriptionFetchResult.Never } => texts.Translate(TextKeys.Keys.Subscriptions.Status.Never),
            { LastResult: SubscriptionFetchResult.Failed } => sub.DayCount > 0
                ? texts.Translate(TextKeys.Keys.Subscriptions.Status.FailedWithCopy, new { stand = Stand(sub.LastFetchAt, now, zone, texts) })
                : texts.Translate(TextKeys.Keys.Subscriptions.Status.FailedNoCopy),
            _ => $"{Stand(sub.LastFetchAt, now, zone, texts)} · {days}",
        };
    }

    /// <summary>„Herbstferien bis 2.11.“ für Ferien, die über den angezeigten Tag hinausgehen; Feiertage und eintägige Einträge nur mit dem Namen.</summary>
    public static string WithUntil(CalendarDayFact fact, DateOnly day, ITranslator? translator = null) =>
        fact.Until > day && fact.Kind != SubscriptionKind.PublicHoliday
            ? (translator ?? Translations.German).Translate(TextKeys.Keys.Subscriptions.Status.TitleUntil,
                new { title = fact.Title, until = fact.Until.ToString(fact.Until.Year == day.Year ? "d.M." : "d.M.yyyy", German) })
            : fact.Title;
}

/// <summary>
/// Eine Zeile in der Liste unter dem Chip „Kalender“ (ADR 0075): ein Abo mit dem Schalter „Zeigen“ (für diesen Zugang, wirkt sofort), bei der Leitung zusätzlich
/// „Aktiv (für alle)“ und für jede Person „Falsch melden“. Die Schalter rufen den Server und stellen sich bei einem Fehler zurück.
/// </summary>
public sealed partial class SubscriptionRowViewModel : ObservableObject
{
    /// <summary>Hinweis bei Abos für gesetzliche Feiertage: Sie sind nur eine Information (Ä50: Feiertage ändern keine Buchung), ein- und ausschalten darf nur die Leitung.</summary>
    public const string HolidayNote = "Nur zur Information, ändert keine Buchung; aktiv/inaktiv nur Leitung";

    private readonly Func<SubscriptionRowViewModel, bool, Task<bool>> _setShow;
    private readonly Func<SubscriptionRowViewModel, bool, Task<bool>> _setActive;
    private readonly ITranslator _translator;
    private bool _applying;

    public SubscriptionRowViewModel(CalendarSubscriptionDto dto, string status, bool canManage, Func<SubscriptionRowViewModel, bool, Task<bool>> setShow,
        Func<SubscriptionRowViewModel, bool, Task<bool>> setActive, Func<SubscriptionRowViewModel, Task> report, ITranslator? translator = null)
    {
        _translator = translator ?? Translations.German;
        Dto = dto;
        Status = status;
        CanManage = canManage;
        _setShow = setShow;
        _setActive = setActive;
        _applying = true;
        Show = dto.ShowInCalendar;
        IsActive = dto.IsActive;
        _applying = false;
        ReportCommand = new AsyncRelayCommand(() => report(this));
    }

    public CalendarSubscriptionDto Dto { get; private set; }

    public Guid Id => Dto.Id;

    public string Name => Dto.Name;

    /// <summary>„Gesetzliche Feiertage · Stand gestern · 136 Tage“.</summary>
    public string KindAndStatus => $"{SubscriptionTexts.Kind(Dto.Kind, _translator)} · {Status}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KindAndStatus), nameof(HasError))]
    public partial string Status { get; private set; }

    public bool IsHoliday => Dto.Kind == SubscriptionKind.PublicHoliday;

    public bool HasError => Dto is { IsActive: true, LastResult: SubscriptionFetchResult.Failed };

    public string? ErrorText => Dto.LastError;

    /// <summary>Nur die Leitung schaltet ein oder aus, und nur Abos ihrer Standorte (ein Abo für alle verlangt alle Standorte).</summary>
    public bool CanManage { get; }

    /// <summary>Der Zugang sieht das Abo im Kalender; wirkt nur auf die Anzeige, nie auf Buchung, Öffnungszeiten oder Assistent.</summary>
    [ObservableProperty]
    public partial bool Show { get; set; }

    /// <summary>Für alle aktiv; ausgeschaltet gilt das Abo nirgends. Nur die Leitung ändert es.</summary>
    [ObservableProperty]
    public partial bool IsActive { get; set; }

    public string ShowName => _translator.Translate(TextKeys.Keys.Subscriptions.Toggle.ShowName, new { name = Name });

    public string ActiveName => _translator.Translate(TextKeys.Keys.Subscriptions.Toggle.ActiveName, new { name = Name });

    public IAsyncRelayCommand ReportCommand { get; }

    partial void OnShowChanged(bool value)
    {
        if (!_applying)
        {
            _ = ChangeAsync(value, _setShow, v => Show = v);
        }
    }

    partial void OnIsActiveChanged(bool value)
    {
        if (!_applying)
        {
            _ = ChangeAsync(value, _setActive, v => IsActive = v);
        }
    }

    /// <summary>Schickt die Änderung an den Server; bei einem Fehler springt der Schalter zurück (ohne einen zweiten Aufruf).</summary>
    private async Task ChangeAsync(bool value, Func<SubscriptionRowViewModel, bool, Task<bool>> send, Action<bool> set)
    {
        if (await send(this, value).ConfigureAwait(true))
        {
            return;
        }

        _applying = true;
        set(!value);
        _applying = false;
    }

    /// <summary>Übernimmt die Antwort des Servers, ohne die Schalter erneut auszulösen.</summary>
    public void Apply(CalendarSubscriptionDto dto, string status)
    {
        _applying = true;
        Dto = dto;
        Show = dto.ShowInCalendar;
        IsActive = dto.IsActive;
        Status = status;
        _applying = false;
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(ErrorText));
    }
}
