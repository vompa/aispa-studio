using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;

namespace AispaStudio.Desktop.Views;

/// <summary>Bestätigung und Warnung der Shell als Meldung unten (Design-Brief 5.10); steht in der Shell und bei offenem Dialog im Fenster darüber (T-405).</summary>
public sealed partial class ToastBar : UserControl
{
    /// <summary>Die Shell (zweiter Wert), solange ein Dialog offen ist (erster Wert); sonst <c>null</c>.</summary>
    public static readonly IMultiValueConverter ShellBehindDialog =
        new FuncMultiValueConverter<object?, ShellViewModel?>(values => values.ToList() is [true, ShellViewModel shell] ? shell : null);

    private ToastState? _held;

    public ToastBar() => InitializeComponent();

    // Der Mauszeiger über dem Toast hält seine Frist an (meldungen.md M1).
    private void OnToastEntered(object? sender, PointerEventArgs e)
    {
        _held = (DataContext as ShellViewModel)?.Confirmation;
        _held?.Hold(true);
    }

    private void OnToastExited(object? sender, PointerEventArgs e) => Release();

    // Schließt der Dialog unter dem Zeiger, kommt kein PointerExited mehr; ohne die Freigabe liefe kein Toast mehr ab.
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Release();
        base.OnDetachedFromVisualTree(e);
    }

    private void Release()
    {
        _held?.Hold(false);
        _held = null;
    }
}
