using System.ComponentModel;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Der Rückfragedialog über dem Fenster (Design-Brief 5.27). Die Ansicht kümmert sich um den Fokus: beim Öffnen auf „Abbrechen“ (zerstörende Aktion) bzw. auf den primären Knopf,
/// Esc ist „Abbrechen“, und beim Schließen kehrt der Fokus zum Auslöser zurück. Wer sonst die Tastatur bedient, bleibt im Dialog (Tab läuft im Kreis).
/// </summary>
public partial class ConfirmDialogView : UserControl
{
    private ConfirmDialogHost? _host;
    private ConfirmDialogViewModel? _dialog;
    private IInputElement? _trigger;
    private Control? _lastFocused;
    private bool _usesKeyboard;

    public ConfirmDialogView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Subscribe();
        AddHandler(PointerPressedEvent, (_, _) => _usesKeyboard = false, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        AddHandler(GotFocusEvent, (_, e) => _lastFocused = e.Source as Control);
        SizeChanged += (_, _) => FitCard();
    }

    /// <summary>
    /// Eine Rückfrage mit Liste und Textfeld (Absage wegen einer Schließzeit) darf das Fenster nicht sprengen: die Karte wird höchstens so hoch wie das Fenster abzüglich 24 px Rand je Seite,
    /// der Inhalt scrollt in sich und die Knöpfe bleiben unten sichtbar. Kurze Rückfragen merken davon nichts.
    /// </summary>
    private void FitCard()
    {
        if (this.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "DialogCard") is { } card)
        {
            card.MaxHeight = Math.Max(240, Bounds.Height - 48);
        }
    }

    private void Subscribe()
    {
        if (_host is { } old)
        {
            old.PropertyChanged -= OnHostChanged;
        }

        _host = DataContext as ConfirmDialogHost;
        if (_host is { } host)
        {
            host.PropertyChanged += OnHostChanged;
        }
    }

    private void OnHostChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ConfirmDialogHost.Current))
        {
            return;
        }

        if (_dialog is not null)
        {
            _dialog.FocusRequested -= FocusField;
            _dialog.PropertyChanged -= OnDialogChanged;
        }

        _dialog = _host?.Current;
        if (_dialog is not null)
        {
            _dialog.FocusRequested += FocusField;
            _dialog.PropertyChanged += OnDialogChanged;
        }

        _lastFocused = null;

        if (_host?.Current is { } dialog)
        {
            // Der Auslöser ist der Knopf (oder das Feld), das gerade den Fokus hat.
            _trigger = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            Dispatcher.UIThread.Post(() =>
            {
                FitCard();
                FocusInitial(dialog);
            }, DispatcherPriority.Loaded);
        }
        else if (_trigger is { } trigger)
        {
            _trigger = null;
            Dispatcher.UIThread.Post(() =>
            {
                if (trigger is Visual { IsEffectivelyVisible: true } visual && TopLevel.GetTopLevel(visual) is not null)
                {
                    // Wer mit der Tastatur schließt, sieht den Fokusrahmen am Auslöser (T-406); nach einem Klick bleibt er weg.
                    if (_usesKeyboard && trigger is InputElement element)
                    {
                        ToolTipBehavior.FocusWithoutTip(element);
                    }
                    else
                    {
                        trigger.Focus();
                    }
                }
            }, DispatcherPriority.Loaded);
        }
    }

    /// <summary>
    /// Wartet der Dialog auf den Server, sperrt er den Knopf mit dem Fokus; der Fokus verlässt dann die Karte, und Esc käme hier nicht mehr an (T-252).
    /// Danach geht er auf dasselbe Element zurück, sonst auf „Abbrechen“, damit Enter nichts Neues auslöst.
    /// </summary>
    private void OnDialogChanged(object? sender, PropertyChangedEventArgs e) => Dispatcher.UIThread.Post(RestoreFocus, DispatcherPriority.Background);

    private void RestoreFocus()
    {
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (_host?.Current is null || _lastFocused is null || focused is Control { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } and not TopLevel)
        {
            return;
        }

        var target = _lastFocused is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } && this.IsVisualAncestorOf(_lastFocused)
            ? _lastFocused
            : this.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "CancelButton");
        target?.Focus(NavigationMethod.Tab);
    }

    /// <summary>Nach einem Fehler beim Bestätigen bekommt das erste ungültige Feld den Fokus; heißt ein Feld in mehreren Zeilen gleich, die Zeile mit der fehlenden Antwort (masken.md, R8).</summary>
    private void FocusField(string name) => Dispatcher.UIThread.Post(() =>
    {
        var candidates = this.GetVisualDescendants().OfType<Control>().Where(c => c.Name == name && c.IsEffectivelyVisible).ToList();
        (candidates.FirstOrDefault(c => c.DataContext is ScanQuestionRow { IsMissing: true }) ?? candidates.FirstOrDefault())?.Focus(NavigationMethod.Tab);
    });

    /// <summary>
    /// Mit Eingabefeld (z. B. Grund beim Storno) bekommt das Feld den Anfangsfokus (Fluent 2); Enter im Feld löst nichts aus. Ohne Feld: zerstörende Aktion (und eine Rückfrage mit <see cref="ConfirmRequest.FocusCancel"/>)
    /// auf „Abbrechen“, damit Enter sie nie auslöst; sonst auf den primären Knopf.
    /// </summary>
    private void FocusInitial(ConfirmDialogViewModel dialog)
    {
        if (dialog is DeviceRecoveryDialogViewModel)
        {
            FocusField("RecoveryDeviceName");
            return;
        }

        if (dialog is StockItemImportViewModel)
        {
            this.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "ItemImportChooseButton")?.Focus(NavigationMethod.Tab);
            return;
        }

        // „Per Mail senden“ ohne vorbelegte Adresse: der Fokus liegt im Feld „An“; mit Adresse auf „Senden“ (ADR 0092).
        if (dialog is SendDocumentDialogViewModel { HasAddress: false })
        {
            this.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(b => b.Name == "SendTo")?.Focus(NavigationMethod.Tab);
            return;
        }

        if (dialog.HasInput)
        {
            var input = this.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(b => b.Name == "DialogInput");
            input?.Focus(NavigationMethod.Tab);
            if (!dialog.IsDestructive)
            {
                // Ein vorgeschlagener Wert (Betrag) ist markiert: Tippen ersetzt ihn. Der Grund einer gefährlichen Rückfrage bleibt unmarkiert.
                input?.SelectAll();
            }

            return;
        }

        var name = dialog.IsDestructive || dialog.Request.FocusCancel || !dialog.HasConfirm ? "CancelButton" : "ConfirmButton";
        this.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == name)?.Focus(NavigationMethod.Tab);
    }

    /// <summary>
    /// Esc ist „Abbrechen“, außer der Dialog speichert gerade. Enter in einem einzeiligen Feld verbraucht die Ansicht: sonst stiege die Taste bis zum Fenster und löste einen Standardknopf (<c>IsDefault</c>) hinter dem Overlay aus.
    /// </summary>
    private void OnKey(object? sender, KeyEventArgs e)
    {
        _usesKeyboard = true;
        if (_host?.Current is not { } dialog)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (dialog.CancelCommand.CanExecute(null))
            {
                dialog.CancelCommand.Execute(null);
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.Source is TextBox { AcceptsReturn: false })
        {
            // Im Dialog „Per Mail senden“ sendet Enter aus einem einzeiligen Feld (Adresse, Betreff). Im Feld einer Rückfrage bestätigt Enter,
            // außer die Rückfrage ist gefährlich (masken.md R13); sonst löst Enter im Feld nichts aus.
            if (dialog is SendDocumentDialogViewModel send && send.SendCommand.CanExecute(null))
            {
                send.SendCommand.Execute(null);
            }
            else if (e.Source is TextBox { Name: "DialogInput" } && !dialog.IsDestructive && dialog.ConfirmCommand.CanExecute(null))
            {
                dialog.ConfirmCommand.Execute(null);
            }

            e.Handled = true;
        }
    }
}
