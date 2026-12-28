using System.Windows.Input;
using AispaStudio.Desktop.Localization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Gemeinsames PIN-Feld der Windows-App (Design-Brief 5.16), wie die PIN-Eingabe von Windows: ein Feld, nur Ziffern, Anzeige als Punkte, rechts ein Auge, das die
/// Ziffern zeigt, solange es gedrückt ist. Der Wert steht zweiseitig gebunden in <c>Text</c>; Beschriftung und Fehler trägt das <see cref="FormField"/> darum.
/// <list type="bullet">
/// <item>Mit bekannter <see cref="ExpectedLength"/> nimmt das Feld höchstens so viele Ziffern an und löst nach der letzten <see cref="SubmitCommand"/> aus; ohne nimmt es
/// bis zu acht an (PIN von früher). Enter löst den Befehl bei genau dieser Länge aus, ohne bekannte ab vier Ziffern.</item>
/// <item>Ohne <see cref="SubmitCommand"/> schickt das Feld nie ab.</item>
/// <item>Schreibgeschützt (Prüfung läuft, PIN gesperrt) behält es den Fokus und verwirft jede Eingabe, auch Einfügen und Bedienungshilfen.</item>
/// <item>Abgelehnte PIN: Das ViewModel setzt den gebundenen Wert auf „“ und den Fehler am <see cref="FormField"/>; das löst nichts aus, der Fokus bleibt im Feld, und weder
/// Esc noch Rückgängig holen die abgelehnte PIN zurück.</item>
/// </list>
/// </summary>
public sealed class PinField : TextBox
{
    private const int MinimumLength = 4;

    /// <summary>Längste PIN von früher; neue haben höchstens sechs Ziffern.</summary>
    private const int LongestLength = 8;

    private const char Dot = '•';

    /// <summary>Anzahl der Ziffern der erwarteten PIN; null, wenn sie nicht bekannt ist.</summary>
    public static readonly StyledProperty<int?> ExpectedLengthProperty = AvaloniaProperty.Register<PinField, int?>(nameof(ExpectedLength));

    /// <summary>Wird nach der letzten Ziffer bzw. mit Enter ausgelöst, wenn er ausführbar ist.</summary>
    public static readonly StyledProperty<ICommand?> SubmitCommandProperty = AvaloniaProperty.Register<PinField, ICommand?>(nameof(SubmitCommand));

    /// <summary>Feld an einer „Tür“ der App (Anmeldung, Sperre): große, mittige Punkte und ein größeres Auge. Die Freigaben in den Masken nehmen das kleine.</summary>
    public static readonly StyledProperty<bool> IsLargeProperty = AvaloniaProperty.Register<PinField, bool>(nameof(IsLarge));

    private readonly Button _eye = new()
    {
        Content = new Icon { Data = Icons.Eye, Width = 16, Height = 16 },
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 2, 0),
    };

    public PinField()
    {
        Classes.Add("num");
        PasswordChar = Dot;
        MaxLength = LongestLength;
        // Esc und Rückgängig holten sonst eine abgelehnte, schon geleerte PIN zurück; Esc behandelt das Feld selbst.
        FieldBehaviors.SetIsActive(this, false);
        IsUndoEnabled = false;
        PastingFromClipboard += OnPasting;

        _eye.Classes.Add("ghost");
        _eye.Classes.Add("icon");
        _eye.Classes.Add("pineye");
        _eye.Bind(ToolTip.TipProperty, new TExtension(TextKeys.Keys.Controls.PinField.Reveal).ProvideValue());
        _eye.Bind(AutomationProperties.NameProperty, new TExtension(TextKeys.Keys.Controls.PinField.RevealName).ProvideValue());
        _eye.Bind(AutomationProperties.HelpTextProperty, new TExtension(TextKeys.Keys.Controls.PinField.Reveal).ProvideValue());
        _eye.PropertyChanged += (_, e) =>
        {
            if (e.Property == Button.IsPressedProperty)
            {
                RevealPassword = _eye.IsPressed;
            }
        };
        // Der Klick nimmt dem Feld den Fokus; nach dem Loslassen tippt man dort weiter.
        _eye.AddHandler(PointerReleasedEvent, (_, _) => Focus(NavigationMethod.Pointer), RoutingStrategies.Bubble, handledEventsToo: true);
        InnerRightContent = _eye;
    }

    protected override Type StyleKeyOverride => typeof(TextBox);

    public int? ExpectedLength
    {
        get => GetValue(ExpectedLengthProperty);
        set => SetValue(ExpectedLengthProperty, value);
    }

    public ICommand? SubmitCommand
    {
        get => GetValue(SubmitCommandProperty);
        set => SetValue(SubmitCommandProperty, value);
    }

    public bool IsLarge
    {
        get => GetValue(IsLargeProperty);
        set => SetValue(IsLargeProperty, value);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ExpectedLengthProperty)
        {
            MaxLength = ExpectedLength ?? LongestLength;
        }
        else if (change.Property == IsLargeProperty)
        {
            Classes.Set("large", IsLarge);
            _eye.Classes.Set("large", IsLarge);
        }
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        // Tab und Fokus per Code markieren (eine PIN wird ersetzt, nicht bearbeitet); ein Klick setzt nur die Marke.
        if (e.NavigationMethod != NavigationMethod.Pointer)
        {
            SelectAll();
        }
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        e.Text = DigitsOf(e.Text);
        if (e.Text.Length == 0)
        {
            e.Handled = true;
            return;
        }

        var before = Text;
        base.OnTextInput(e);
        SubmitWhenComplete(before);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter or Key.Escape when IsReadOnly && e.KeyModifiers == KeyModifiers.None:
                // Während der Prüfung und der Sperrzeit ändert und schickt keine Taste etwas; Enter erreicht auch keinen Standardknopf.
                e.Handled = true;
                return;
            case Key.Enter when e.KeyModifiers == KeyModifiers.None && SubmitCommand is not null && Text?.Length >= MinimumLength:
                // Verbraucht die Taste immer, sonst löste der Standardknopf der Maske die Aktion aus. Eine zu kurze PIN geht nicht ab: Der Server zählte sie als Fehlversuch.
                e.Handled = true;
                if (Text.Length == (ExpectedLength ?? Text.Length))
                {
                    Submit();
                }

                return;
            case Key.Escape when e.KeyModifiers == KeyModifiers.None && !string.IsNullOrEmpty(Text):
                e.Handled = true;
                Clear();
                return;
            default:
                base.OnKeyDown(e);
                return;
        }
    }

    /// <summary>Eigenes Einfügen: Das von Avalonia kürzt auf die Höchstlänge, bevor die Trennzeichen wegfallen, und geht am Filter vorbei.</summary>
    private async void OnPasting(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (e is not PastingFromClipboardEventArgs { Clipboard: { } clipboard })
        {
            return;
        }

        string digits;
        try
        {
            digits = DigitsOf(await clipboard.TryGetTextAsync());
        }
        catch (TimeoutException)
        {
            // Ein anderes Programm hält die Zwischenablage; dann wird nichts eingefügt.
            return;
        }

        if (digits.Length == 0 || IsReadOnly)
        {
            return;
        }

        var before = Text;
        SelectedText = digits;
        SubmitWhenComplete(before);
    }

    /// <summary>Nur eine Eingabe, die den Text ändert, schickt ab: Weitere Ziffern im vollen Feld zählten sonst als neuer Fehlversuch.</summary>
    private void SubmitWhenComplete(string? before)
    {
        if (Text != before && Text?.Length == ExpectedLength)
        {
            Submit();
        }
    }

    private void Submit()
    {
        if (SubmitCommand is { } command && command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    private static string DigitsOf(string? text) => new([.. (text ?? "").Where(char.IsAsciiDigit)]);

    /// <summary>Der Screenreader bekommt nur Punkte, auch solange das Auge die Ziffern zeigt (der Peer des <c>TextBox</c> nennt sie dann).</summary>
    private sealed class Peer : ControlAutomationPeer, IValueProvider
    {
        private readonly PinField _field;

        public Peer(PinField field)
            : base(field)
        {
            _field = field;
            field.PropertyChanged += (_, e) =>
            {
                if (e.Property == TextProperty)
                {
                    RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, Dots(e.OldValue as string), Dots(e.NewValue as string));
                }
            };
        }

        public bool IsReadOnly => _field.IsReadOnly;

        public string? Value => Dots(_field.Text);

        public void SetValue(string? value)
        {
            if (_field.IsReadOnly)
            {
                return;
            }

            var digits = DigitsOf(value);
            _field.SetCurrentValue(TextProperty, digits[..Math.Min(digits.Length, _field.MaxLength)]);
        }

        /// <summary>Der gesetzte Name, sonst die Beschriftung des <see cref="FormField"/>, sonst „PIN“.</summary>
        protected override string? GetNameCore() =>
            base.GetNameCore() is { Length: > 0 } name ? name
            : (AutomationProperties.GetLabeledBy(_field) as TextBlock)?.Text is { Length: > 0 } label ? label
            : Translations.Current.Translate(TextKeys.Keys.Controls.PinField.Name);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Edit;

        private static string Dots(string? text) => new(Dot, text?.Length ?? 0);
    }
}
