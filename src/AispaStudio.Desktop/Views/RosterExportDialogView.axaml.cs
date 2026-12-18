using System.ComponentModel;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Der Dialog „Dienstplan exportieren“ (Brief 5.27a). Die Ansicht setzt nur den Fokus: beim Öffnen auf die gewählte Art, bei der Rückfrage vor dem Senden auf „Senden“ und danach zurück auf
/// „Per E-Mail senden“. Esc bei offener Rückfrage schließt nur sie (der Rahmen des Dialogs schließt dann nicht, siehe <c>CanCancel</c> im Modell).
/// </summary>
public partial class RosterExportDialogView : UserControl
{
    /// <summary>Darunter stehen die Arten ohne Beschreibung (Mindestfenster 1100 × 680).</summary>
    private const double LowHeight = 700;

    private RosterExportDialogViewModel? _dialog;

    public RosterExportDialogView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        DataContextChanged += (_, _) => Follow();
        DialogCard.SizeChanged += (_, e) => DialogCard.Classes.Set("low", e.NewSize.Height < LowHeight);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Dispatcher.UIThread.Post(FocusSelectedKind, DispatcherPriority.Background);
    }

    private void Follow()
    {
        if (_dialog is not null)
        {
            _dialog.PropertyChanged -= OnDialogChanged;
        }

        _dialog = DataContext as RosterExportDialogViewModel;
        if (_dialog is not null)
        {
            _dialog.PropertyChanged += OnDialogChanged;
        }
    }

    private void OnDialogChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(RosterExportDialogViewModel.IsConfirmingSend))
        {
            return;
        }

        var target = _dialog?.IsConfirmingSend == true ? ConfirmSendButton : SendPlansButton;
        Dispatcher.UIThread.Post(() => target.Focus(NavigationMethod.Tab), DispatcherPriority.Background);
    }

    /// <summary>Der Fokus liegt beim Öffnen auf der gewählten Art; gibt es keine Auswahl, auf dem Kreuz.</summary>
    private void FocusSelectedKind()
    {
        var kind = this.GetVisualDescendants().OfType<RadioButton>().FirstOrDefault(r => r.Name == "ExportKind" && r.IsChecked == true && r.IsEffectivelyVisible);
        if (kind is not null)
        {
            kind.Focus(NavigationMethod.Tab);
            return;
        }

        CancelButton.Focus(NavigationMethod.Tab);
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _dialog is { IsConfirmingSend: true } dialog && dialog.CancelSendCommand.CanExecute(null))
        {
            dialog.CancelSendCommand.Execute(null);
            e.Handled = true;
        }
    }
}
