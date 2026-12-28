using AispaStudio.Desktop.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Datumsfeld (Design-Brief 5.17): <c>TT.MM.JJJJ</c>, in der Reihenfolge der Region. Liest tolerant (<c>21102026</c>, <c>211026</c>, <c>21.10.26</c>, <c>21.10.</c> im laufenden Jahr, <c>1.2.26</c>,
/// siehe <see cref="DateInputParser"/>), ein Datum, das es nicht gibt, ist ein Fehler am Feld. ↑/↓ ändern um einen Tag, Umschalt+↑/↓ um eine Woche,
/// Bild auf/ab um einen Monat, Strg+Bild auf/ab um ein Jahr; ohne Wert setzt ↑ den heutigen Tag. Das Rad wirkt nur bei Fokus.
/// Das Kalender-Popover aus dem Brief gibt es noch nicht (kein bestehender Datumswähler in der App); das Feld bleibt ein Textfeld mit Leser.
/// </summary>
public sealed class DateField : ParsedField
{
    public static readonly StyledProperty<DateOnly?> ValueProperty =
        AvaloniaProperty.Register<DateField, DateOnly?>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<DateOnly?> MinimumProperty = AvaloniaProperty.Register<DateField, DateOnly?>(nameof(Minimum));

    public static readonly StyledProperty<DateOnly?> MaximumProperty = AvaloniaProperty.Register<DateField, DateOnly?>(nameof(Maximum));

    /// <summary>Ohne Jahr ist ein Datum nur erlaubt, wenn das Feld es zulässt; ein Geburtstag verlangt das Jahr.</summary>
    public static readonly StyledProperty<bool> RequireYearProperty = AvaloniaProperty.Register<DateField, bool>(nameof(RequireYear));

    /// <summary>Geburtstag: ein zweistelliges Jahr und das Datum selbst liegen nie in der Zukunft.</summary>
    public static readonly StyledProperty<bool> NotInFutureProperty = AvaloniaProperty.Register<DateField, bool>(nameof(NotInFuture));

    /// <summary>Der Tag im Platzhalter („z. B. 15.05.2027“); geschrieben wird er im Feldformat.</summary>
    public static readonly StyledProperty<DateOnly> ExampleProperty =
        AvaloniaProperty.Register<DateField, DateOnly>(nameof(Example), new DateOnly(2027, 5, 15));

    private const double DefaultWidth = 140;

    private bool _readingValue;

    static DateField()
    {
        ValueProperty.Changed.AddClassHandler<DateField>((field, e) => field.OnValueChanged(e.NewValue as DateOnly?));
        MinimumProperty.Changed.AddClassHandler<DateField>((field, _) => field.Revalidate());
        MaximumProperty.Changed.AddClassHandler<DateField>((field, _) => field.Revalidate());
        ExampleProperty.Changed.AddClassHandler<DateField>((field, _) => field.ShowExample());
    }

    public DateField()
    {
        MaxLength = DateInputParser.MaxLength;
        // Eigenes Einfügen: Aus „05. 03. 2026“ würde sonst „05. 03. 20“ und damit still der 05.03.2020.
        PastingFromClipboard += (_, e) => PasteCleaned(e, DateInputParser.WithoutSpacesAroundSeparators, text => DateInputParser.IsWholeDate(text, Today));
        this.Bind(WidthProperty, this.GetResourceObservable("DateFieldWidth", value => value is double width ? width : DefaultWidth));
        HorizontalAlignment = HorizontalAlignment.Left;
        ShowExample();
    }

    public DateOnly? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public DateOnly? Minimum
    {
        get => GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public DateOnly? Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public bool RequireYear
    {
        get => GetValue(RequireYearProperty);
        set => SetValue(RequireYearProperty, value);
    }

    public bool NotInFuture
    {
        get => GetValue(NotInFutureProperty);
        set => SetValue(NotInFutureProperty, value);
    }

    public DateOnly Example
    {
        get => GetValue(ExampleProperty);
        set => SetValue(ExampleProperty, value);
    }

    /// <summary>Der heutige Tag; nur für Tests und Bilder fest vorgegeben.</summary>
    public DateOnly? TodayOverride { get; set; }

    protected override string AllowedCharacters => DateInputParser.AllowedCharacters;

    protected override string MissingMessage => DateInputParser.MissingError(Translations.Current);

    private DateOnly Today => TodayOverride ?? DateOnly.FromDateTime(DateTime.Now);

    private DateRules Rules => new(Minimum, Maximum, RequireYear, NotInFuture);

    protected override FieldReading Read(string raw)
    {
        var result = DateInputParser.Parse(raw, Today, Rules, Translations.Current);
        if (result.IsEmpty)
        {
            return FieldReading.Empty;
        }

        return result.Value is { } date ? FieldReading.Ok(DateInputParser.Format(date)) : FieldReading.Fail(result.Error!);
    }

    protected override void ValueRead(FieldReading reading)
    {
        _readingValue = true;
        try
        {
            Value = reading.IsEmpty || reading.Display is null ? null : DateInputParser.TryParse(reading.Display, Today);
        }
        finally
        {
            _readingValue = false;
        }
    }

    protected override bool HandleStepKey(KeyEventArgs e)
    {
        var shift = e.KeyModifiers == KeyModifiers.Shift;
        var control = e.KeyModifiers == KeyModifiers.Control;
        if (!shift && !control && e.KeyModifiers != KeyModifiers.None)
        {
            return false;
        }

        switch (e.Key)
        {
            case Key.Up when !control:
                Change(days: shift ? 7 : 1);
                return true;
            case Key.Down when !control:
                Change(days: shift ? -7 : -1);
                return true;
            case Key.PageUp when !shift:
                Change(months: control ? 12 : 1);
                return true;
            case Key.PageDown when !shift:
                Change(months: control ? -12 : -1);
                return true;
            default:
                return false;
        }
    }

    protected override void Nudge(int direction, KeyModifiers modifiers) =>
        Change(days: direction * (modifiers.HasFlag(KeyModifiers.Shift) ? 7 : 1));

    private void Change(int days = 0, int months = 0)
    {
        var current = DateInputParser.TryParse(Text, Today, Rules) ?? Value;
        SetAndCommit(DateInputParser.Format(DateInputParser.Step(current, Today, days, months, rules: Rules)));
    }

    private void ShowExample() => ShowExample(() => DateInputParser.Format(Example));

    private void OnValueChanged(DateOnly? value)
    {
        if (!_readingValue)
        {
            CommittedText = value is { } date ? DateInputParser.Format(date) : "";
        }
    }
}
