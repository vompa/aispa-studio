using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Monat der Auswahl im Lohn („Oktober 2026“).</summary>
public sealed record PayrollMonth(int Year, int Month)
{
    private static readonly string[] NameKeys =
    [
        TextKeys.Keys.Payroll.Month.January,
        TextKeys.Keys.Payroll.Month.February,
        TextKeys.Keys.Payroll.Month.March,
        TextKeys.Keys.Payroll.Month.April,
        TextKeys.Keys.Payroll.Month.May,
        TextKeys.Keys.Payroll.Month.June,
        TextKeys.Keys.Payroll.Month.July,
        TextKeys.Keys.Payroll.Month.August,
        TextKeys.Keys.Payroll.Month.September,
        TextKeys.Keys.Payroll.Month.October,
        TextKeys.Keys.Payroll.Month.November,
        TextKeys.Keys.Payroll.Month.December,
    ];

    /// <summary>„Oktober 2026“.</summary>
    public string Label { get; init; } = LabelOf(Year, Month, Translations.German);

    private static string LabelOf(int year, int month, ITranslator texts) => $"{texts.Translate(NameKeys[month - 1])} {year}";

    /// <summary>Schreibweise in Dateinamen: „2026-10“.</summary>
    public string Key => $"{Year:0000}-{Month:00}";

    public override string ToString() => Label;

    /// <summary>Die letzten <paramref name="count"/> Monate bis einschließlich des Monats von <paramref name="today"/>, der neueste zuerst.</summary>
    public static IReadOnlyList<PayrollMonth> Last(DateOnly today, int count = 24, ITranslator? translator = null) =>
        [.. Enumerable.Range(0, count).Select(i => today.AddMonths(-i))
            .Select(d => new PayrollMonth(d.Year, d.Month) { Label = LabelOf(d.Year, d.Month, translator ?? Translations.German) })];

    /// <summary>Der Vormonat: der Monat, den die Lohnverrechnung meist abrechnet.</summary>
    public static PayrollMonth Previous(DateOnly today, ITranslator? translator = null) => Last(today, 2, translator)[1];
}

/// <summary>Eine Zeile der Vorschau: Person, Personalnummer, Position, Menge und Lohnart, fertig als Text (die Zahlen rechnet die API).</summary>
public sealed record PayrollRow(string Person, string PersonnelNumber, string Item, string Quantity, string WageType)
{
    private static string ItemLabel(PayrollItem item, ITranslator texts) => item switch
    {
        PayrollItem.Hours => texts.Translate(TextKeys.Keys.Payroll.Item.Hours),
        PayrollItem.SundayHours => texts.Translate(TextKeys.Keys.Payroll.Item.SundayHours),
        PayrollItem.HolidayHours => texts.Translate(TextKeys.Keys.Payroll.Item.HolidayHours),
        PayrollItem.NightHours => texts.Translate(TextKeys.Keys.Payroll.Item.NightHours),
        PayrollItem.VacationDays => texts.Translate(TextKeys.Keys.Payroll.Item.VacationDays),
        PayrollItem.SickDays => texts.Translate(TextKeys.Keys.Payroll.Item.SickDays),
        PayrollItem.TrainingDays => texts.Translate(TextKeys.Keys.Payroll.Item.TrainingDays),
        _ => item.ToString(),
    };

    public static PayrollRow From(PayrollLine line, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var row = new PayrollRow(
            line.DisplayName,
            line.PersonnelNumber ?? "",
            ItemLabel(line.Item, texts),
            $"{line.Quantity.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')} {line.Unit}",
            line.WageType ?? "");
        return row with { AutomationName = Describe(row.Person, row.Item, row.Quantity, row.WageType, texts) };
    }

    /// <summary>Für den Screenreader: eine Zeile als Satz.</summary>
    public string AutomationName { get; init; } = Describe(Person, Item, Quantity, WageType, Translations.German);

    private static string Describe(string person, string item, string quantity, string wageType, ITranslator texts) => wageType.Length > 0
        ? texts.Translate(TextKeys.Keys.Payroll.Row.WithWageType, new { person, item, quantity, wageType })
        : texts.Translate(TextKeys.Keys.Payroll.Row.WithoutWageType, new { person, item, quantity });
}

/// <summary>Prüfung vor dem Export, wie <c>web/src/payroll/exportCheck.ts</c>: ohne übergebbare Zeile gäbe es eine leere Datei, dann steht ein Text mit dem Weg statt der Datei.</summary>
public static class PayrollExportCheck
{
    /// <summary>Der Text, warum nichts exportiert wird, oder <c>null</c>, wenn mindestens eine Zeile Personalnummer und Lohnart hat.</summary>
    public static string? Blocker(PayrollPreviewDto preview, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        if (preview.Lines.Count == 0)
        {
            return texts.Translate(TextKeys.Keys.Payroll.Export.NoLines);
        }

        if (preview.Lines.Any(l => !string.IsNullOrEmpty(l.PersonnelNumber) && !string.IsNullOrEmpty(l.WageType)))
        {
            return null;
        }

        var withoutNumber = string.Join(", ", preview.Lines.Where(l => string.IsNullOrEmpty(l.PersonnelNumber)).Select(l => l.DisplayName).Distinct());
        var reasons = new List<string>();
        if (withoutNumber.Length > 0)
        {
            reasons.Add(texts.Translate(TextKeys.Keys.Payroll.Export.MissingNumber, new { names = withoutNumber }));
        }

        if (preview.Lines.Any(l => string.IsNullOrEmpty(l.WageType)))
        {
            reasons.Add(texts.Translate(TextKeys.Keys.Payroll.Export.MissingWageTypes));
        }

        return texts.Translate(TextKeys.Keys.Payroll.Export.Blocked, new { reasons = string.Join(' ', reasons) });
    }
}
