using System.Windows.Input;
using Avalonia;
using Avalonia.Controls.Primitives;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Karte in einem eigenen Fenster über der App, deren Zustand das ViewModel hält (Tagesplan, Suchtreffer, Listen der Kassa). Gebunden wird <see cref="IsShown"/>, nie
/// <c>IsOpen</c>: So kann die Sperre der App (Design-Brief 5.37) die Karte zuhalten, ohne den Zustand zu ändern, und danach steht sie wieder da, wenn er noch offen ist.
/// </summary>
public sealed class CardPopup : Popup
{
    /// <summary>Die Karte soll zu sehen sein.</summary>
    public static readonly StyledProperty<bool> IsShownProperty = AvaloniaProperty.Register<CardPopup, bool>(nameof(IsShown));

    /// <summary>Schließt die Karte im ViewModel; damit schließt Esc sie (<c>MainWindow</c>). Ohne Befehl regelt die Ansicht Esc selbst (Suchtreffer).</summary>
    public static readonly StyledProperty<ICommand?> CloseCommandProperty = AvaloniaProperty.Register<CardPopup, ICommand?>(nameof(CloseCommand));

    private bool _isHeld;

    public bool IsShown
    {
        get => GetValue(IsShownProperty);
        set => SetValue(IsShownProperty, value);
    }

    public ICommand? CloseCommand
    {
        get => GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    /// <summary>Hält die Karte geschlossen, bis <see cref="Release"/> sie freigibt.</summary>
    public void Hold()
    {
        _isHeld = true;
        Apply();
    }

    public void Release()
    {
        _isHeld = false;
        Apply();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsShownProperty)
        {
            Apply();
        }
    }

    private void Apply() => SetCurrentValue(IsOpenProperty, IsShown && !_isHeld);
}
