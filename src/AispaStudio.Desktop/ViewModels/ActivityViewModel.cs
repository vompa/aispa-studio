using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Was die Verweise in einer Zeile auslösen: „+ n weitere“ Behandlungen öffnet das Panel, „zu Beleg …“ den Originalbeleg; <c>CanOpenReceipt</c> ist das Kassenrecht.</summary>
public sealed record ActivityRowActions(Action<ActivityRow> ShowDetails, Func<ActivityRow, Task> OpenOriginalReceipt, Func<bool> CanOpenReceipt);

/// <summary>Eine Zeile der Verlaufsliste: ein Tageskopf oder ein Eintrag. Nur Einträge lassen sich wählen.</summary>
public abstract class ActivityListItem : ObservableObject
{
    public virtual bool CanSelect => false;

    /// <summary>Name der Zeile für den Screenreader.</summary>
    public abstract string AccessibleName { get; }
}

/// <summary>Kopf eines Tages in der Liste, „Heute, Montag, 9. November“; rechts die Summe der Zahlungen und Stornos des Tages, wenn der Server sie nennt.</summary>
public sealed class ActivityDayHeader(DateOnly day, string title, string? sum = null) : ActivityListItem
{
    public DateOnly Day { get; } = day;

    public string Title { get; } = title;

    /// <summary>„Zahlungen 1.250,00 € · Stornos -85,00 €“, bei einem gesetzten Filter mit „(gefiltert)“; leer ohne Zahlungen.</summary>
    public string Sum { get; } = sum ?? "";

    public bool HasSum => Sum.Length > 0;

    public override string AccessibleName => HasSum ? $"{Title}, {Sum}" : Title;
}

/// <summary>
/// Ein Eintrag des Verlaufs mit dem, was die Zeile zeigt: Uhrzeit, Symbol, Art als Wort, Kernangabe (Gast, Behandlung, Terminbeginn, Person bzw. Beleg),
/// die handelnde Person in der zweiten Zeile mit Kanal und dem Übrigen gedämpft dahinter, Betrag und Pillen. Reine Anzeige: alles stammt aus dem Eintrag des Servers;
/// der Satz des Servers bleibt der Name für den Screenreader.
/// </summary>
public sealed partial class ActivityRow(ActivityEntry entry, string time, string? start = null, string? currency = null, ActivityRowActions? actions = null, string? location = null,
    ITranslator? translator = null) : ActivityListItem
{
    private const int MaxPairs = 2;

    private const string ReasonLabel = "Grund";

    private const string StartLabel = "Beginn";

    private const string Separator = " · ";

    private readonly ITranslator _translator = translator ?? Translations.German;

    private readonly RowText _text = RowText.Of(entry, start, currency, translator ?? Translations.German);

    public ActivityEntry Entry { get; } = entry;

    public string Time { get; } = time;

    public string Text => Entry.Text;

    /// <summary>Die Art als Wort, vorn in Halbfett („Zahlung“, „Verschoben“, „Ausfallgebühr“ beim Beleg der Gebühr).</summary>
    public string KindText { get; } = TitleOf(entry, translator);

    /// <summary>Die Kernangabe nach dem Wort; fehlen die Teile der Art, steht der Satz des Servers da (mit dem Gast davor).</summary>
    public string Core => _text.Core;

    /// <summary>Erste Zeile vor den Verweisen: Trennzeichen, Gast, Behandlung bzw. Beleg; vor „+ n weitere“ und „zu Beleg …“ steht ein Trenner oder Leerzeichen.</summary>
    public string CoreHead => Separator + string.Join(Separator, _text.CoreBefore) + (_text.MoreTreatments > 0 ? " " : _text.OriginalText.Length > 0 && _text.CoreBefore.Count > 0 ? Separator : "");

    /// <summary>Erste Zeile nach den Verweisen (Terminbeginn), mit Trenner davor; leer, wenn nichts folgt.</summary>
    public string CoreAfter => _text.CoreAfter.Count > 0 ? Separator + string.Join(Separator, _text.CoreAfter) : "";

    /// <summary>Behandlungen über die erste hinaus; der Server liefert nur die Zahl.</summary>
    public int MoreTreatments => _text.MoreTreatments;

    public bool HasMoreTreatments => MoreTreatments > 0;

    public string MoreTreatmentsLabel => _translator.Translate(TextKeys.Keys.Activity.Row.MoreTreatments, new { total = MoreTreatments });

    public string MoreTreatmentsName => _translator.Translate(TextKeys.Keys.Activity.Row.ShowTreatments, new { total = MoreTreatments + 1 });

    /// <summary>„zu Beleg 410“ an einem Storno-Beleg; ein Verweis, wenn die Person die Kassa öffnen darf, sonst Text.</summary>
    public string OriginalText => _text.OriginalText;

    public bool IsOriginalLink => OriginalText.Length > 0 && Entry.OriginalReceiptId is not null && actions?.CanOpenReceipt() == true;

    public string OriginalLinkName => _translator.Translate(TextKeys.Keys.Activity.Row.OriginalLink, new { number = _text.OriginalNumber });

    /// <summary>Der Text hinter dem Storno-Beleg, solange er kein Verweis ist.</summary>
    public string OriginalPlain => IsOriginalLink ? "" : OriginalText;

    /// <summary>Zweite Zeile, vorn in normaler Schrift: die handelnde Person (leer, wenn die erste Zeile sie schon nennt).</summary>
    public string Actor => _text.Actor;

    /// <summary>Zweite Zeile, gedämpft hinter der Person: Kanal, „alt → neu“-Paare, Grund, nicht erstattete Anzahlung, Zahlart und Beleg.</summary>
    public string MetaTail => _text.Actor.Length > 0 && _text.Tail.Length > 0 ? Separator + _text.Tail : _text.Tail;

    public string Meta => Actor + MetaTail;

    /// <summary>Der Standort in der zweiten Zeile, gedämpft hinter dem Übrigen; nur bei „Alle Standorte“ und nur, wenn der Eintrag einen Standort hat.</summary>
    public string LocationTail => string.IsNullOrWhiteSpace(location) ? "" : (HasMeta ? Separator : "") + location;

    /// <summary>
    /// Ohne Knopf „+ n weitere“ hängt der Trenner zum Standort am Ende des vorigen Teils, damit eine umbrochene Zeile nie mit „·“ beginnt; mit Knopf folgt der Standort
    /// im selben Block wie der Rest nach dem Knopf (<see cref="LocationAfter"/>).
    /// </summary>
    public string MetaHeadGlue => !HasHiddenChanges && HasMeta && !string.IsNullOrWhiteSpace(location) ? Separator : "";

    /// <summary>Der Standort als eigener Teil der zweiten Zeile: ohne Knopf ohne Trenner (der steht in <see cref="MetaHeadGlue"/>), mit Knopf mit Trenner hinter dem Knopf.</summary>
    public string LocationAfter => HasHiddenChanges ? LocationTail : string.IsNullOrWhiteSpace(location) ? "" : location;

    public bool HasSecondLine => HasMeta || LocationTail.Length > 0;

    public bool HasMeta => Meta.Length > 0;

    /// <summary>Gesamtzahl der Änderungen „alt → neu“; zugeklappt stehen die ersten zwei da.</summary>
    public int ChangeCount => _text.Changes.Count;

    public bool HasHiddenChanges => _text.HiddenChanges > 0;

    /// <summary>Die Zeile ist aufgeklappt und zeigt alle Änderungen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MetaHead), nameof(ChangesLabel), nameof(ChangesName))]
    public partial bool IsExpanded { get; set; }

    /// <summary>Die Zeile gehört zum Termin der gewählten Zeile (dezent hervorgehoben, auch für den Screenreader).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial bool IsRelated { get; set; }

    /// <summary>Zweite Zeile bis vor den Knopf: Person, Kanal und die gezeigten Änderungen; ohne Knopf auch der Rest (Grund, Zahlart, Beleg).</summary>
    public string MetaHead
    {
        get
        {
            var parts = _text.Head.Concat(IsExpanded ? _text.Changes : _text.Changes.Take(MaxPairs)).ToList();
            if (!HasHiddenChanges)
            {
                parts.AddRange(_text.Rest);
            }

            var text = string.Join(Separator, parts);
            var lead = Actor.Length > 0 && text.Length > 0 ? Separator + text : text;
            return HasHiddenChanges && (Actor.Length > 0 || lead.Length > 0) ? lead + Separator : lead;
        }
    }

    /// <summary>Zweite Zeile nach dem Knopf: Grund, nicht erstattete Anzahlung, Zahlart und Beleg.</summary>
    public string MetaAfter => HasHiddenChanges && _text.Rest.Count > 0 ? Separator + string.Join(Separator, _text.Rest) : "";

    public string ChangesLabel => IsExpanded
        ? _translator.Translate(TextKeys.Keys.Activity.Row.ShowLess)
        : _translator.Translate(TextKeys.Keys.Activity.Row.MoreChanges, new { total = _text.HiddenChanges });

    public string ChangesName => IsExpanded
        ? _translator.Translate(TextKeys.Keys.Activity.Row.ShowLess)
        : _translator.Translate(TextKeys.Keys.Activity.Row.ShowChanges, new { total = ChangeCount });

    [RelayCommand]
    private void ToggleChanges() => IsExpanded = !IsExpanded;

    [RelayCommand]
    private void ShowDetails() => actions?.ShowDetails(this);

    [RelayCommand]
    private async Task OpenOriginalAsync()
    {
        if (actions is { } a && IsOriginalLink)
        {
            await a.OpenOriginalReceipt(this).ConfigureAwait(true);
        }
    }

    /// <summary>Betrag mit Euro nachgestellt und geschütztem Leerzeichen; ein Storno ist negativ. Leer ohne Betrag.</summary>
    public string AmountText { get; } = entry.Amount is { } amount ? Eur(amount, currency) : "";

    public bool IsNegativeAmount => Entry.Amount < 0;

    public static string TitleOf(ActivityKind kind, ITranslator? translator = null) => (translator ?? Translations.German).Translate(kind switch
    {
        ActivityKind.Booked => TextKeys.Keys.Activity.Kind.Booked,
        ActivityKind.Moved => TextKeys.Keys.Activity.Kind.Moved,
        ActivityKind.Cancelled => TextKeys.Keys.Activity.Kind.Cancelled,
        ActivityKind.Restored => TextKeys.Keys.Activity.Kind.Restored,
        ActivityKind.StatusChanged => TextKeys.Keys.Activity.Kind.Status,
        ActivityKind.AppointmentChanged => TextKeys.Keys.Activity.Kind.AppointmentChanged,
        ActivityKind.Paid => TextKeys.Keys.Activity.Kind.Paid,
        ActivityKind.Deposit => TextKeys.Keys.Activity.Kind.Deposit,
        ActivityKind.ReceiptVoided => TextKeys.Keys.Activity.Kind.ReceiptVoided,
        ActivityKind.CustomerCreated => TextKeys.Keys.Activity.Kind.CustomerCreated,
        ActivityKind.CustomerChanged => TextKeys.Keys.Activity.Kind.CustomerChanged,
        ActivityKind.TreatmentChanged => TextKeys.Keys.Activity.Kind.TreatmentChanged,
        ActivityKind.RosterChanged => TextKeys.Keys.Activity.Kind.RosterChanged,
        ActivityKind.AccessChanged => TextKeys.Keys.Activity.Kind.AccessChanged,
        ActivityKind.Request => TextKeys.Keys.Activity.Kind.Request,
        ActivityKind.Exported => TextKeys.Keys.Activity.Kind.Exported,
        ActivityKind.Imported => TextKeys.Keys.Activity.Kind.Imported,
        _ => TextKeys.Keys.Activity.Kind.CompanyChanged,
    });

    /// <summary>Die Art des Eintrags als Wort: der Beleg einer Ausfallgebühr heißt „Ausfallgebühr“ statt „Zahlung“.</summary>
    public static string TitleOf(ActivityEntry entry, ITranslator? translator = null) => entry is { Kind: ActivityKind.Paid, IsNoShowFee: true }
        ? (translator ?? Translations.German).Translate(TextKeys.Keys.Activity.Kind.NoShowFee)
        : TitleOf(entry.Kind, translator);

    /// <summary>Tag und Uhrzeit des Terminbeginns in Ortszeit, „Mo 30.11., 15:00“.</summary>
    public static string StartText(DateTime local, ITranslator? translator = null) => $"{WeekdayNames.Short(local.DayOfWeek, translator ?? Translations.German)} {DisplayFormats.Current.PaddedDayMonth(local)}, {local:HH:mm}";

    /// <summary>Der Name des Kanals, wie ihn der Filter „Kanal“ und die zweite Zeile zeigen.</summary>
    public static string ChannelName(ActivityChannel channel, ITranslator? translator = null) => (translator ?? Translations.German).Translate(channel switch
    {
        ActivityChannel.Online => TextKeys.Keys.Activity.Channel.Online,
        ActivityChannel.Assistant => TextKeys.Keys.Activity.Channel.Assistant,
        ActivityChannel.Background => TextKeys.Keys.Activity.Channel.Background,
        _ => TextKeys.Keys.Activity.Channel.Reception,
    });

    internal static string Eur(decimal amount, string? currency) => Money.Format(amount, currency).Replace(' ', ' ');

    private static string Shown(string? text) => string.IsNullOrWhiteSpace(text) ? "–" : text;

    // Der Server nennt Räume mit vollem Namen („Raum Zeder“); beginnt ein Wert schon mit dem Feldnamen, steht dieser nicht noch einmal davor.
    private static string ChangeText(ActivityValue value)
    {
        var pair = $"{Shown(value.Old)} → {Shown(value.New)}";
        var repeatsLabel = new[] { value.Old, value.New }.Any(text => text?.StartsWith(value.Label, StringComparison.OrdinalIgnoreCase) == true);
        return repeatsLabel ? pair : $"{value.Label} {pair}";
    }

    /// <summary>Der Satz mit dem, was geändert wurde, davor: „Massage · Geändert von …“ (Behandlung), „Lena Huber · Urlaub am …“ (Dienstplan, Zugang); sonst der Satz allein.</summary>
    internal static string WithSubject(ActivityEntry entry)
    {
        var subject = entry.Kind switch
        {
            ActivityKind.TreatmentChanged => entry.TreatmentName,
            ActivityKind.RosterChanged or ActivityKind.AccessChanged => entry.EmployeeName,
            _ => null,
        };
        return Filled(subject) is { } name ? $"{name}{Separator}{entry.Text}" : entry.Text;
    }

    private static string? Filled(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    /// <summary>
    /// Was die Zeile an Text trägt: erste Zeile als Teile vor, zwischen und nach den zwei Verweisen („+ n weitere“ Behandlungen, „zu Beleg …“), zweite Zeile als Person,
    /// Kopf (Kanal), alle Änderungen „alt → neu“ und den Rest (Grund, Anzahlung, Zahlart, Beleg).
    /// </summary>
    private sealed record RowText(IReadOnlyList<string> CoreBefore, int MoreTreatments, string OriginalText, string? OriginalNumber, IReadOnlyList<string> CoreAfter, string Actor,
        IReadOnlyList<string> Head, IReadOnlyList<string> Changes, IReadOnlyList<string> Rest, ITranslator Translator)
    {
        /// <summary>Die erste Zeile als ein Text, wie sie ohne Verweise stünde.</summary>
        public string Core
        {
            get
            {
                var parts = CoreBefore.ToList();
                if (MoreTreatments > 0)
                {
                    parts[^1] = $"{parts[^1]} {Translator.Translate(TextKeys.Keys.Activity.Row.MoreTreatments, new { total = MoreTreatments })}";
                }

                if (OriginalText.Length > 0)
                {
                    parts.Add(OriginalText);
                }

                parts.AddRange(CoreAfter);
                return string.Join(Separator, parts);
            }
        }

        public int HiddenChanges => Math.Max(0, Changes.Count - MaxPairs);

        /// <summary>Die zweite Zeile ohne die Person, zugeklappt: Kopf, die ersten Änderungen, „+ n weitere“, Rest.</summary>
        public string Tail => string.Join(Separator, Head.Concat(Changes.Take(MaxPairs))
            .Concat(HiddenChanges > 0 ? [Translator.Translate(TextKeys.Keys.Activity.Row.MoreChanges, new { total = HiddenChanges })] : []).Concat(Rest));

        public static RowText Of(ActivityEntry entry, string? start, string? currency, ITranslator translator)
        {
            var moved = entry.Kind == ActivityKind.Moved ? MovedStart(entry, translator) : null;
            var (before, more, originalNumber, after, fromText) = CoreOf(entry, moved ?? start, translator);
            var original = originalNumber is null ? "" : translator.Translate(TextKeys.Keys.Activity.Row.OriginalReceipt, new { number = originalNumber });
            var core = string.Join(Separator, before.Concat(original.Length > 0 ? [original] : []).Concat(after));
            var actor = Filled(entry.Actor) is { } name && !(fromText && Mentions(core, entry.ActorInText ?? name)) ? name : "";
            var (head, changes, rest) = TailOf(entry, moved is not null, currency, translator);
            return new(before, more, original, originalNumber, after, actor, head, changes, rest, translator);
        }

        private static (List<string> Before, int More, string? OriginalNumber, List<string> After, bool FromText) CoreOf(ActivityEntry entry, string? start, ITranslator translator)
        {
            var customer = entry.CustomerName;
            List<string> before;
            var more = 0;
            string? originalNumber = null;
            List<string> after = [];
            switch (entry.Kind)
            {
                case ActivityKind.Booked or ActivityKind.Moved or ActivityKind.Cancelled or ActivityKind.Restored or ActivityKind.StatusChanged or ActivityKind.AppointmentChanged:
                    before = Known(customer, entry.TreatmentName, start, Filled(entry.EmployeeName) is { } employee ? translator.Translate(TextKeys.Keys.Activity.Row.WithEmployee, new { employee }) : null);
                    break;
                case ActivityKind.Paid or ActivityKind.Deposit:
                    before = Known(customer, entry.TreatmentName);
                    more = Filled(entry.TreatmentName) is not null && entry.MoreTreatments is > 0 ? entry.MoreTreatments.Value : 0;
                    after = Known(start);
                    break;
                case ActivityKind.ReceiptVoided:
                    before = Known(customer, Receipt(entry.ReceiptNumber, translator));
                    originalNumber = Filled(entry.OriginalReceiptNumber);
                    break;
                default:
                    before = [];
                    break;
            }

            if (before.Count > 0 || originalNumber is not null)
            {
                return (before, more, originalNumber, after, false);
            }

            return ([!string.IsNullOrWhiteSpace(customer) && !Mentions(entry.Text, customer) ? $"{customer}{Separator}{entry.Text}" : WithSubject(entry)], 0, null, [], true);
        }

        private static List<string> Known(params string?[] parts) => [.. parts.OfType<string>().Where(p => !string.IsNullOrWhiteSpace(p))];

        private static string Receipt(string? number, ITranslator translator) => Filled(number) is { } n ? translator.Translate(TextKeys.Keys.Activity.Row.Receipt, new { number = n }) : "";

        private static (List<string> Head, List<string> Changes, List<string> Trailing) TailOf(ActivityEntry entry, bool startInCore, string? currency, ITranslator translator)
        {
            List<string> head = [];
            List<string> rest = [];

            // Die Pillen rechts nennen Online, Terminannahme und Automatisch schon; nur die Rezeption hat keine Pille.
            if (entry.Channel == ActivityChannel.Reception)
            {
                head.Add(ChannelName(entry.Channel, translator));
            }

            var changes = entry.Values.Where(v => v.Label != ReasonLabel && !(entry.Kind == ActivityKind.Cancelled && v.Label == "Status") && !(startInCore && v.Label == StartLabel)
                && !(string.IsNullOrWhiteSpace(v.Old) && string.IsNullOrWhiteSpace(v.New))).Select(ChangeText).ToList();

            var reason = entry.Values.FirstOrDefault(v => v.Label == ReasonLabel) is { } r ? r.New ?? r.Old : null;
            if (entry.Kind == ActivityKind.Cancelled && !string.IsNullOrWhiteSpace(reason))
            {
                rest.Add(translator.Translate(TextKeys.Keys.Activity.Row.Reason, new { reason }));
            }

            // Die Ausfallgebühr ist belastet (Kartengarantie, mit eigenem Beleg), nicht bloß fällig; sie steht als Text da, nie in der Betragsspalte, die nur gebuchtes Geld zeigt.
            if (entry.Amount is null && entry.FeeAmount is > 0)
            {
                rest.Add(translator.Translate(TextKeys.Keys.Activity.Row.FeeCharged, new { amount = Eur(entry.FeeAmount.Value, currency) }));
            }

            if (entry.UnrefundedDeposit is > 0)
            {
                rest.Add(translator.Translate(TextKeys.Keys.Activity.Row.DepositNotRefunded, new { amount = Eur(entry.UnrefundedDeposit.Value, currency) }));
            }

            if (entry.Kind is ActivityKind.Paid or ActivityKind.Deposit or ActivityKind.ReceiptVoided)
            {
                rest.Add(Filled(entry.PaymentMethod) ?? "");
                rest.Add(entry.Kind == ActivityKind.ReceiptVoided ? "" : Receipt(entry.ReceiptNumber, translator));
            }

            return (head, changes, [.. rest.Where(p => p.Length > 0)]);
        }

        /// <summary>Alt → neu des Termins aus dem Wert „Beginn“, „Di 14:00 → Mi 10:30“; am selben Tag steht der Tag nur vorn. <c>null</c>, wenn der Wert fehlt.</summary>
        private static string? MovedStart(ActivityEntry entry, ITranslator translator)
        {
            if (entry.Values.FirstOrDefault(v => v.Label == StartLabel) is not { } value || (string.IsNullOrWhiteSpace(value.Old) && string.IsNullOrWhiteSpace(value.New)))
            {
                return null;
            }

            if (!TryParse(value.Old, out var from) || !TryParse(value.New, out var to))
            {
                return $"{Shown(value.Old)} → {Shown(value.New)}";
            }

            if (from.Date == to.Date)
            {
                return $"{DayTime(from, translator)} → {to:HH:mm}";
            }

            // Liegen die Tage eine Woche und mehr auseinander, sagt „Di → Di“ nichts; dann stehen die Daten da.
            return Math.Abs((to.Date - from.Date).Days) >= 7 ? $"{StartText(from, translator)} → {StartText(to, translator)}" : $"{DayTime(from, translator)} → {DayTime(to, translator)}";
        }

        private static string DayTime(DateTime value, ITranslator translator) => $"{WeekdayNames.Short(value.DayOfWeek, translator)} {value:HH:mm}";

        /// <summary>Der Server schreibt den Beginn in Ortszeit als „19.10.2026 14:00“.</summary>
        private static bool TryParse(string? text, out DateTime value) =>
            DateTime.TryParseExact(text, "d.M.yyyy HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }

    /// <summary>Der Satz nennt den Wert schon (ganzes Wort, ohne Rücksicht auf Groß- und Kleinschreibung): „Lena“ in „Storniert von Lena: Gast krank“.</summary>
    public static bool Mentions(string text, string value)
    {
        var from = 0;
        while (value.Length > 0 && text.IndexOf(value, from, StringComparison.OrdinalIgnoreCase) is var at and >= 0)
        {
            var end = at + value.Length;
            if ((at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end])))
            {
                return true;
            }

            from = at + 1;
        }

        return false;
    }

    public override bool CanSelect => true;

    public override string AccessibleName => IsRelated ? _translator.Translate(TextKeys.Keys.Activity.Row.Related, new { text = Entry.Text }) : Entry.Text;

    public bool IsLate => Entry.LateCancellation == true;

    public bool IsOnline => Entry.Channel == ActivityChannel.Online;

    public bool IsAssistant => Entry.Channel == ActivityChannel.Assistant;

    public bool IsBackground => Entry.Channel == ActivityChannel.Background;

    public bool IsWarn => Entry.Kind is ActivityKind.Cancelled;

    public bool IsOk => Entry.Kind is ActivityKind.Paid or ActivityKind.Deposit;

    public bool IsAccent => Entry.Kind is ActivityKind.Booked or ActivityKind.CustomerCreated;

    public string Icon => IconOf(Entry.Kind);

    /// <summary>
    /// Das Symbol der Art, die einzige Stelle für die Zeile und die Liste „Alle Arten“; die Farbe der Zeile kommt aus der Bedeutung (Storno warn, Zahlung ok, Neu Akzent, sonst neutral).
    /// Zahlung, Anzahlung und stornierter Beleg haben je ein eigenes Symbol: Kassa, Karte, Beleg.
    /// </summary>
    public static string IconOf(ActivityKind kind) => kind switch
    {
        ActivityKind.Booked => Icons.CalendarPlus,
        ActivityKind.Moved => Icons.Move,
        ActivityKind.Cancelled => Icons.Close,
        ActivityKind.Restored => Icons.Undo,
        ActivityKind.StatusChanged => Icons.CheckCircle,
        ActivityKind.AppointmentChanged => Icons.Pencil,
        ActivityKind.Paid => Icons.Register,
        ActivityKind.Deposit => Icons.Card,
        ActivityKind.ReceiptVoided => Icons.Receipt,
        ActivityKind.CustomerCreated => Icons.User,
        ActivityKind.CustomerChanged => Icons.Pencil,
        ActivityKind.TreatmentChanged => Icons.Sliders,
        ActivityKind.RosterChanged => Icons.Calendar,
        ActivityKind.AccessChanged => Icons.Lock,
        ActivityKind.Request => Icons.Mail,
        ActivityKind.Exported => Icons.Download,
        ActivityKind.Imported => Icons.Upload,
        _ => Icons.Info,
    };
}

/// <summary>Art der Seite: eine Gruppe von Arten, die zusammen an- und abgewählt werden. Schnell-Arten stehen als Chip in der Leiste, alle in der Liste „Alle Arten“.</summary>
public sealed partial class ActivityKindChip(string label, string tip, IReadOnlyList<ActivityKind> kinds, Action changed, bool quick = false, ITranslator? translator = null) : ObservableObject
{
    public string Label { get; } = label;

    public string Tip { get; } = tip;

    /// <summary>Das Symbol der Art (bei mehreren Arten die erste) aus derselben Zuordnung wie in der Zeile.</summary>
    public string Icon { get; } = ActivityRow.IconOf(kinds[0]);

    public IReadOnlyList<ActivityKind> Kinds { get; } = kinds;

    /// <summary>Steht als Chip in der Leiste, nicht nur in der Liste „Alle Arten“.</summary>
    public bool IsQuick { get; } = quick;

    [ObservableProperty]
    public partial bool IsOn { get; set; }

    /// <summary>Treffer dieser Art unter den übrigen Filtern (vom Server mit der ersten Seite); <c>null</c>, solange keine Zahl da ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText), nameof(HasCount), nameof(IsEmpty), nameof(AccessibleLabel))]
    public partial int? Count { get; set; }

    public string CountText => Count is { } count ? count.ToString("#,##0", GermanNumbers.Format) : "";

    public bool HasCount => Count is not null;

    /// <summary>Keine Treffer: die Zahl steht gedämpft da, der Chip bleibt sichtbar.</summary>
    public bool IsEmpty => Count == 0;

    public string AccessibleLabel => Count is { } count ? (translator ?? Translations.German).Translate(TextKeys.Keys.Activity.KindChip.Hits, new { label = Label, count }) : Label;

    partial void OnIsOnChanged(bool value) => changed();

    [RelayCommand]
    private void Toggle() => IsOn = !IsOn;
}

/// <summary>Eine Überschrift der Liste „Alle Arten“ mit ihren Arten (Termine, Geld, Kunden, Betrieb).</summary>
public sealed record ActivityKindGroup(string Title, IReadOnlyList<ActivityKindChip> Kinds);

/// <summary>Der Filter „Termin“: nur Einträge zu diesem Termin; <c>Label</c> steht im Chip, das Datum vorn, damit ein gekürzter Name es nicht verdeckt („Termin: Mo 19.10., 09:00 · Brigitte Müller“).</summary>
/// <param name="Id">Der Termin.</param>
/// <param name="Label">Name und Tooltip des Chips.</param>
/// <param name="Text">Was der Chip zeigt: ohne das Wort „Termin“ (das Kalendersymbol steht davor), damit das Datum bei 1100 Breite sichtbar bleibt.</param>
public sealed record ActivityAppointmentFilter(Guid Id, string Label, string Text);

/// <summary>Zeitraum-Chip „Heute“ bis „Zeitraum“.</summary>
public enum ActivityPeriod
{
    Today,
    Yesterday,
    Week,
    Month,
    Custom,

    /// <summary>Kein Zeitraum gewählt: der Filter „Termintag“ gilt (Sprung aus dem Kalender), unabhängig davon, wann die Einträge entstanden.</summary>
    None,
}

/// <summary>Eine Person im Auswahlfeld „Person“; <c>UserId</c> ist leer bei „Alle Personen“.</summary>
public sealed record ActivityPersonOption(string? UserId, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Ein Kanal im Auswahlfeld „Kanal“; <c>null</c> bei „Alle Kanäle“.</summary>
public sealed record ActivityChannelOption(ActivityChannel? Channel, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// Seite „Verlauf“: was im Betrieb passiert ist, neueste zuerst, nach Tagen gruppiert. Filtern, Suchen und Seitenweise rechnet der Server
/// (<c>GET api/locations/{id}/history</c>); die Seite zeigt nur an. Welche Arten es gibt, folgt den Rechten der Sitzung wie auf dem Server.
/// </summary>
public sealed partial class ActivityViewModel : LocalizedViewModel
{
    /// <summary>Wartezeit nach dem letzten Tastendruck, bevor die Suche den Server fragt.</summary>
    public static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(300);

    private readonly IWorkstationApi _api;
    private readonly CurrentUser _user;
    private readonly TimeProvider _time;
    private int _version;
    private long? _nextBefore;
    private bool _suspended;
    private int _searchVersion;
    private ActivityRowActions? _rowActions;

    /// <summary>Die eine Bestätigung der App (Toast der Shell), z. B. nach „Termin wiederherstellen“.</summary>
    public ToastState Toast { get; }

    public ActivityViewModel(IWorkstationApi api, CurrentUser user, TimeProvider time, ToastState? toast = null, ITranslator? translator = null)
        : base(translator, nameof(ReceiptButtonText), nameof(AppointmentTip), nameof(TreatmentHint), nameof(TeamHint),
            nameof(RestoreHint), nameof(AllKindsLabel), nameof(EmptyText), nameof(AppointmentFilterName), nameof(AppointmentFilterText), nameof(CountText))
    {
        _api = api;
        _user = user;
        _time = time;
        Toast = toast ?? new ToastState(time);
        KindGroups = BuildGroups();
        KindChips = [.. KindGroups.SelectMany(g => g.Kinds)];
        QuickChips = [.. KindChips.Where(c => c.IsQuick)];
        Channels = [new(null, T(TextKeys.Keys.Activity.Filter.AllChannels)), .. new[] { ActivityChannel.Reception, ActivityChannel.Online, ActivityChannel.Assistant, ActivityChannel.Background }
            .Select(c => new ActivityChannelOption(c, ActivityRow.ChannelName(c, Translator)))];
        Channel = Channels[0];
        People.Add(new ActivityPersonOption(null, T(TextKeys.Keys.Activity.Filter.AllPeople)));
        People.Add(new ActivityPersonOption(user.Id, T(TextKeys.Keys.Activity.Filter.Me, new { name = user.DisplayName })));
        Person = People[0];
    }

    private ActivityRowActions RowActions => _rowActions ??= new(ShowRowDetails, row => OpenOriginalReceiptAsync(row.Entry), () => CanOpenReceipt);

    /// <summary>Der Standort, dessen Verlauf gezeigt wird: der im Kalender gewählte (setzt die Shell).</summary>
    public Func<LocationDto?>? LocationSource { get; set; }

    /// <summary>Die Liste mit Tagesköpfen und Einträgen, neueste zuerst.</summary>
    public ObservableCollection<ActivityListItem> Rows { get; } = [];

    /// <summary>Je Kombination von Kennzeichen (kurzfristig, Kanal) eine geladene Zeile; die Ansicht misst daran die Breite der Spalte, gleich welche Zeilen im Bild sind.</summary>
    public IReadOnlyList<ActivityRow> PillSizes => [.. Rows.OfType<ActivityRow>().DistinctBy(r => (r.IsLate, r.Entry.Channel))];

    /// <summary>Alle Arten, die der Zugang sehen darf, in der Reihenfolge der Liste „Alle Arten“.</summary>
    public IReadOnlyList<ActivityKindChip> KindChips { get; }

    /// <summary>Die Schnell-Arten, die als Chip in der Leiste stehen.</summary>
    public IReadOnlyList<ActivityKindChip> QuickChips { get; }

    /// <summary>Die Liste „Alle Arten“ nach Überschriften; Überschriften ohne Arten entfallen.</summary>
    public IReadOnlyList<ActivityKindGroup> KindGroups { get; }

    /// <summary>Gewählte Arten, die nicht als Chip sichtbar sind.</summary>
    public int HiddenKindCount => KindChips.Count(c => c.IsOn && !c.IsQuick);

    public string AllKindsLabel => HiddenKindCount > 0 ? T(TextKeys.Keys.Activity.View.AllKindsLabel, new { hiddenKindCount = HiddenKindCount }) : T(TextKeys.Keys.Activity.View.AllKindsLabel2);

    public bool HasHiddenKinds => HiddenKindCount > 0;

    public IReadOnlyList<ActivityChannelOption> Channels { get; }

    /// <summary>„Alle Personen“ und die Personen, die im Zeitraum etwas getan haben (aus der Antwort des Servers, für jede Rolle).</summary>
    public ObservableCollection<ActivityPersonOption> People { get; } = [];

    /// <summary>Platz der ersten Person aus der Antwort: vor ihr stehen „Alle Personen“ und „Ich (Name)“.</summary>
    private const int FirstOtherPerson = 2;

    /// <summary>Das Feld „Person“ steht, sobald es außer „Ich“ noch jemanden gibt.</summary>
    public bool HasPersonChoice => People.Count > FirstOtherPerson;

    [ObservableProperty]
    public partial string Query { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomPeriod))]
    public partial ActivityPeriod Period { get; set; } = ActivityPeriod.Today;

    [ObservableProperty]
    public partial DateOnly? CustomFrom { get; set; }

    [ObservableProperty]
    public partial DateOnly? CustomUntil { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilter))]
    public partial ActivityPersonOption Person { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilter))]
    public partial ActivityChannelOption Channel { get; set; }

    /// <summary>Nur Einträge zu einem Termin („Alles zu diesem Termin“ im Panel); <c>null</c>, wenn der Filter aus ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilter), nameof(HasAppointmentFilter), nameof(AppointmentFilterName), nameof(AppointmentFilterText))]
    public partial ActivityAppointmentFilter? AppointmentFilter { get; private set; }

    /// <summary>Der Filter „Termintag“: nur Einträge zu Terminen, die an diesem Tag beginnen; der Chip des Termin-Filters zeigt ihn.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilter), nameof(HasAppointmentFilter), nameof(AppointmentFilterName), nameof(AppointmentFilterText))]
    public partial DateOnly? AppointmentDay { get; private set; }

    [ObservableProperty]
    public partial ActivityRow? Selected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLoading), nameof(ShowEmpty), nameof(ShowMore))]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(ShowEmpty))]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMore))]
    public partial bool HasMore { get; private set; }

    /// <summary>Wird einmal ausgelöst, wenn ein Eintrag mit Enter oder Doppelklick geöffnet wird; die Ansicht setzt hier den Fokus ins Seitenpanel.</summary>
    public event Action<ActivityEntry>? EntryOpened;

    public bool IsCustomPeriod => Period == ActivityPeriod.Custom;

    public bool HasAppointmentFilter => AppointmentFilter is not null || AppointmentDay is not null;

    /// <summary>Text des Chips; leer ohne Filter, damit die Bindung nie auf einen leeren Pfad zeigt.</summary>
    public string AppointmentFilterText => AppointmentFilter?.Text ?? (AppointmentDay is { } day ? DayFilterText(day) : "");

    public string AppointmentFilterName => AppointmentFilter is { } filter ? T(TextKeys.Keys.Activity.Filter.Remove, new { filter = filter.Label })
        : AppointmentDay is { } day ? T(TextKeys.Keys.Activity.Filter.Remove, new { filter = DayFilterText(day) }) : "";

    private string DayFilterText(DateOnly day) => T(TextKeys.Keys.Activity.Filter.AppointmentDay, new { day = $"{day.ToString("ddd", DisplayFormats.Names)} {DisplayFormats.Current.PaddedDayMonth(day)}" });

    public bool HasError => Error is not null;

    public bool ShowLoading => IsLoading && Rows.Count == 0;

    public bool ShowMore => HasMore && !IsLoading;

    /// <summary>Ein Filter außer Zeitraum und Standort ist gesetzt: Art, Person, Kanal, Termin, Uhrzeit oder Suchtext.</summary>
    public bool HasFilter => NarrowsList || AppointmentDay is not null;

    /// <summary>Filter, die Einträge weglassen. Der Termintag gehört nicht dazu: Er ersetzt den Zeitraum und ist der Rahmen, in dem gezählt wird.</summary>
    private bool NarrowsList => KindChips.Any(c => c.IsOn) || Person.UserId is not null || Channel.Channel is not null || AppointmentFilter is not null || HasTimeFilter || Query.Trim().Length > 0;

    private (int Matching, int All, bool Filtered)? _count;

    /// <summary>Zählzeile über der Liste (Design-Brief 5.6): alle Einträge im Zeitraum, mit Suche oder Filter „12 von 340 Einträgen“; <c>null</c>, solange der Server nichts nennt.</summary>
    public string? CountText => _count is { } count
        ? ListCountText(TextKeys.Keys.Activity.View.Count, TextKeys.Keys.Activity.View.CountFiltered, count.Matching, count.All, count.Filtered)
        : null;

    public bool HasCount => _count is not null;

    public bool ShowEmpty => !IsLoading && Error is null && _loaded && Rows.Count == 0;

    public string EmptyText => HasFilter ? T(TextKeys.Keys.Activity.View.EmptyText) : Period == ActivityPeriod.Today ? T(TextKeys.Keys.Activity.View.EmptyText2) : T(TextKeys.Keys.Activity.View.EmptyText3);

    /// <summary>Heute ist nichts passiert und kein Filter ist gesetzt: die Maske bietet „Letzte 7 Tage anzeigen“ an.</summary>
    public bool ShowWeekOffer => !HasFilter && Period == ActivityPeriod.Today;

    private bool _loaded;
    private bool _keepFiltersOnce;

    partial void OnQueryChanged(string value)
    {
        RaiseFilterState();
        if (!_suspended)
        {
            _ = SearchLaterAsync();
        }
    }

    partial void OnPeriodChanged(ActivityPeriod value)
    {
        // Ein gewählter Zeitraum ersetzt den Termintag; beides zugleich zeigte einen Zeitraum, der nicht gilt.
        if (!_suspended && value != ActivityPeriod.None && AppointmentDay is not null)
        {
            _suspended = true;
            AppointmentDay = null;
            _suspended = false;
        }

        FilterChanged();
    }

    partial void OnCustomFromChanged(DateOnly? value) => FilterChanged(customOnly: true);

    partial void OnCustomUntilChanged(DateOnly? value) => FilterChanged(customOnly: true);

    partial void OnPersonChanged(ActivityPersonOption value) => FilterChanged();

    partial void OnTimeFromChanged(TimeOnly? value) => FilterChanged();

    partial void OnTimeUntilChanged(TimeOnly? value) => FilterChanged();

    partial void OnLocationChoiceChanged(ActivityLocationOption? value)
    {
        OnPropertyChanged(nameof(IsAllLocations));
        FilterChanged();
    }

    partial void OnChannelChanged(ActivityChannelOption value) => FilterChanged();

    partial void OnAppointmentFilterChanged(ActivityAppointmentFilter? value) => FilterChanged();

    partial void OnAppointmentDayChanged(DateOnly? value) => FilterChanged();

    partial void OnSelectedChanged(ActivityRow? value)
    {
        OnPropertyChanged(nameof(SelectedItem));
        MarkRelated(value);
        // Ist das Panel schon offen, folgt es der Auswahl (Pfeiltasten, Klick); geöffnet wird es erst mit Enter oder Doppelklick.
        if (value is not null && HasPanel)
        {
            ShowPanel(value.Entry);
        }
    }

    /// <summary>Die Auswahl der Liste; Tagesköpfe lassen sich nicht wählen.</summary>
    public ActivityListItem? SelectedItem
    {
        get => Selected;
        set
        {
            if (value is ActivityRow row)
            {
                Selected = row;
            }
            else if (value is null)
            {
                Selected = null;
            }
        }
    }

    /// <summary>Hebt die geladenen Zeilen desselben Termins hervor (die gewählte Zeile zeigt schon die Auswahl).</summary>
    private void MarkRelated(ActivityRow? selected)
    {
        var appointment = selected?.Entry.AppointmentId;
        foreach (var row in Rows.OfType<ActivityRow>())
        {
            row.IsRelated = appointment is not null && !ReferenceEquals(row, selected) && row.Entry.AppointmentId == appointment;
        }
    }

    private void FilterChanged(bool customOnly = false)
    {
        RaiseFilterState();
        if (_suspended || (customOnly && Period != ActivityPeriod.Custom))
        {
            return;
        }

        _searchVersion++;
        if (_loaded)
        {
            _ = ReloadAsync();
        }
    }

    private void RaiseFilterState()
    {
        OnPropertyChanged(nameof(HasFilter));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(ShowWeekOffer));
        OnPropertyChanged(nameof(HiddenKindCount));
        OnPropertyChanged(nameof(AllKindsLabel));
        OnPropertyChanged(nameof(HasHiddenKinds));
        OnPropertyChanged(nameof(HasTimeFilter));
        OnPropertyChanged(nameof(TimeFilterText));
    }

    private IReadOnlyList<ActivityKindGroup> BuildGroups()
    {
        ActivityKindChip Kind(string label, string tip, bool quick, params ActivityKind[] kinds) => new(label, tip, kinds, OnKindChipChanged, quick, Translator);
        var book = _user.Rights.Contains(AccessRight.Book);
        var lead = _user.Access?.Role is StaffRole.Owner or StaffRole.GeneralManager;
        List<ActivityKindChip> appointments =
        [
            Kind(T(TextKeys.Keys.Activity.Chip.Bookings), T(TextKeys.Keys.Activity.View.KindTip), true, ActivityKind.Booked),
            Kind(T(TextKeys.Keys.Activity.Chip.Moved), T(TextKeys.Keys.Activity.View.KindTip2), true, ActivityKind.Moved),
            Kind(T(TextKeys.Keys.Activity.Chip.Cancellations), T(TextKeys.Keys.Activity.View.KindTip3), true, ActivityKind.Cancelled, ActivityKind.Restored),
            Kind(T(TextKeys.Keys.Activity.Kind.Status), T(TextKeys.Keys.Activity.View.KindTip4), false, ActivityKind.StatusChanged, ActivityKind.AppointmentChanged),
        ];
        List<ActivityKindChip> money = [];
        if (book)
        {
            appointments.Add(Kind(T(TextKeys.Keys.Activity.Chip.Requests), T(TextKeys.Keys.Activity.View.KindTip5), false, ActivityKind.Request));
            money.Add(Kind(T(TextKeys.Keys.Activity.Chip.Payments), T(TextKeys.Keys.Activity.View.KindTip6), true, ActivityKind.Paid, ActivityKind.Deposit, ActivityKind.ReceiptVoided));
        }

        List<ActivityKindChip> customers =
        [
            Kind(T(TextKeys.Keys.Activity.View.KindLabel), T(TextKeys.Keys.Activity.View.KindTip7), false, ActivityKind.CustomerCreated),
            Kind(T(TextKeys.Keys.Activity.Chip.CustomerData), T(TextKeys.Keys.Activity.View.KindTip8), false, ActivityKind.CustomerChanged),
        ];
        List<ActivityKindChip> operation = [Kind(T(TextKeys.Keys.Activity.Chip.Treatments), T(TextKeys.Keys.Activity.View.KindTip9), false, ActivityKind.TreatmentChanged)];
        if (lead)
        {
            operation.Add(Kind(T(TextKeys.Keys.Activity.Chip.Roster), T(TextKeys.Keys.Activity.View.KindTip10), false, ActivityKind.RosterChanged));
            operation.Add(Kind(T(TextKeys.Keys.Activity.View.KindLabel2), T(TextKeys.Keys.Activity.View.KindTip11), false, ActivityKind.AccessChanged, ActivityKind.CompanyChanged));
            operation.Add(Kind(T(TextKeys.Keys.Activity.Chip.Files), T(TextKeys.Keys.Activity.Chip.FilesTip), false, ActivityKind.Exported, ActivityKind.Imported));
        }

        ActivityKindGroup[] groups =
        [
            new(T(TextKeys.Keys.Activity.Group.Appointments), appointments), new(T(TextKeys.Keys.Activity.Group.Money), money),
            new(T(TextKeys.Keys.Activity.Group.Customers), customers), new(T(TextKeys.Keys.Activity.Group.Operation), operation),
        ];
        return [.. groups.Where(g => g.Kinds.Count > 0)];
    }

    private void OnKindChipChanged() => FilterChanged();

    /// <summary>Wartet nach dem letzten Tastendruck <see cref="SearchDelay"/>, dann folgt genau eine Anfrage.</summary>
    private async Task SearchLaterAsync()
    {
        var version = ++_searchVersion;
        await Task.Delay(SearchDelay, _time).ConfigureAwait(true);
        if (version == _searchVersion && _loaded)
        {
            await ReloadAsync().ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void SetPeriod(ActivityPeriod period)
    {
        if (period == ActivityPeriod.Custom && CustomFrom is null)
        {
            _suspended = true;
            CustomFrom = CustomUntil = Today();
            _suspended = false;
        }

        Period = period;
    }

    /// <summary>
    /// „Filter zurücksetzen“: Suche, Arten, Person und Kanal leer, der Zeitraum bleibt; dann genau ein Neuladen. Der Befehl darf auch laufen, solange ein Laden aussteht
    /// (eine ältere Antwort verwirft <see cref="ReloadAsync"/> über die Versionsnummer).
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    public async Task ResetAsync()
    {
        ClearFilters(resetPeriod: false);
        if (_loaded)
        {
            await ReloadAsync().ConfigureAwait(true);
        }
    }

    private void ClearFilters(bool resetPeriod)
    {
        _searchVersion++;
        _suspended = true;
        Query = "";
        Person = People[0];
        Channel = Channels[0];
        AppointmentFilter = null;
        AppointmentDay = null;
        TimeFrom = TimeUntil = null;
        foreach (var chip in KindChips)
        {
            chip.IsOn = false;
        }

        if (resetPeriod || Period == ActivityPeriod.None)
        {
            Period = ActivityPeriod.Today;
        }

        _suspended = false;
        RaiseFilterState();
    }

    /// <summary>Esc im Suchfeld: Suchtext leeren (die Anfrage folgt nach der Wartezeit).</summary>
    public void ClearSearch() => Query = "";

    /// <summary>Enter oder Doppelklick auf einen Eintrag: meldet ihn dem Seitenpanel.</summary>
    [RelayCommand]
    public void OpenSelected()
    {
        if (Selected is { } row)
        {
            ShowPanel(row.Entry);
            EntryOpened?.Invoke(row.Entry);
        }
    }

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_time.GetUtcNow(), Zone()).DateTime);

    private TimeZoneInfo Zone() => CurrentLocation() is { } location ? TimeZoneInfo.FindSystemTimeZoneById(location.TimeZone) : _time.LocalTimeZone;

    /// <summary>Von und bis als Tage der Ortszeit des Standorts, beide inklusive.</summary>
    private (DateOnly From, DateOnly Until) Range()
    {
        var today = Today();
        return Period switch
        {
            ActivityPeriod.Yesterday => (today.AddDays(-1), today.AddDays(-1)),
            ActivityPeriod.Week => (today.AddDays(-6), today),
            ActivityPeriod.Month => (today.AddDays(-29), today),
            ActivityPeriod.Custom => (CustomFrom ?? today, CustomUntil ?? today),
            _ => (today, today),
        };
    }
}
