using System.ComponentModel;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace AispaStudio.Desktop.Views;

/// <summary>Schritt „PIN“ an Anmeldung und Sperre (Design-Brief 5.37). Die Ansicht kümmert sich nur um den Fokus, auch nach dem Zuklappen von „PIN vergessen?“.</summary>
public partial class PinEntryView : UserControl
{
    private PinEntryViewModel? _entry;

    public PinEntryView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Watch(DataContext as PinEntryViewModel);
    }

    public void FocusPin() => PinBox.Focus();

    /// <summary>Tippt nach der ersten Ziffer vom Sperrbild weiter: Die Marke steht am Ende, nichts ist markiert.</summary>
    public void ContinueTyping()
    {
        PinBox.Focus(NavigationMethod.Pointer);
        PinBox.CaretIndex = PinBox.Text?.Length ?? 0;
    }

    private void Watch(PinEntryViewModel? entry)
    {
        _entry?.FocusRequested -= PostFocus;
        _entry?.PropertyChanged -= OnEntryChanged;
        _entry = entry;
        _entry?.FocusRequested += PostFocus;
        _entry?.PropertyChanged += OnEntryChanged;
    }

    /// <summary>Klappt der Hinweis „PIN vergessen?“ zu, während der Fokus darin steht, kehrt er auf den Link zurück; sonst stünde er nirgends.</summary>
    private void OnEntryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PinEntryViewModel.ShowsForgotHint) || _entry is not { ShowsForgotHint: false })
        {
            return;
        }

        // Je nach Reihenfolge der Bindungen ist der Hinweis schon verborgen und der Fokus damit schon weg.
        if (PinForgotHint.IsKeyboardFocusWithin || TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is null)
        {
            PinForgot.Focus();
        }
    }

    // Erst nach den Bindungen ist der Schritt sichtbar; ein verborgenes Feld nimmt keinen Fokus an.
    private void PostFocus() => Dispatcher.UIThread.Post(FocusPin, DispatcherPriority.Loaded);
}
