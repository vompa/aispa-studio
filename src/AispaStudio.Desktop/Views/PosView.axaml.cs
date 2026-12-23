using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.ViewModels.Pos;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.Views;

public partial class PosView : UserControl
{
    public PosView()
    {
        InitializeComponent();
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is PosViewModel model)
            {
                StorageFileSaver.BindWindow(model.Files, model, window, saver => model.Files = saver);
            }
        });
        // Per Tunnel: Suchfeld und Liste behandeln Pfeiltasten selbst und ließen sie sonst nicht durch.
        PosScanField.AddHandler(KeyDownEvent, OnSearchKeyDown, RoutingStrategies.Tunnel);
        TodayList.AddHandler(KeyDownEvent, OnTodayListKeyDown, RoutingStrategies.Tunnel);
        ArticleList.AddHandler(KeyDownEvent, OnArticleListKeyDown, RoutingStrategies.Tunnel);
        SalesBody.AddHandler(KeyDownEvent, OnSalesKeyDown, RoutingStrategies.Tunnel);
        DataContextChanged += (_, _) => Watch(_attached ? DataContext as PosViewModel : null);
    }

    private bool _attached;

    private PosViewModel? _pos;

    /// <summary>Beim Öffnen der Kassa liegt der Fokus im Suchfeld „Gast, Code oder Artikel“ (Slice 137): die Rezeption tippt oder scannt sofort.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        TopLevel.GetTopLevel(this)?.AddHandler(KeyDownEvent, OnSearchShortcut, RoutingStrategies.Tunnel);
        Watch(DataContext as PosViewModel);
        FocusSearch(DispatcherPriority.Input);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        TopLevel.GetTopLevel(this)?.RemoveHandler(KeyDownEvent, OnSearchShortcut);
        Watch(null);
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Hört nur, solange die Ansicht angehängt ist: die Kassa lebt in der Shell, die Ansicht entsteht bei jeder Navigation neu.</summary>
    private void Watch(PosViewModel? pos)
    {
        if (_pos is not null)
        {
            _pos.PropertyChanged -= OnPosChanged;
            _pos.DrawerInputsCleared -= OnDrawerInputsCleared;
        }

        _pos = pos;
        if (_pos is not null)
        {
            _pos.PropertyChanged += OnPosChanged;
            _pos.DrawerInputsCleared += OnDrawerInputsCleared;
        }
    }

    private void OnDrawerInputsCleared(object? sender, EventArgs e)
    {
        CountedCashBox.Reset();
        MovementAmountBox.Reset();
    }

    /// <summary>Zurück auf den Reiter „Kassieren“ (von „Belege“ oder „Kassenlade &amp; Abschluss“) liegt der Fokus wieder im Suchfeld (T-027).</summary>
    private void OnPosChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PosViewModel.IsCheckout) && _pos is { IsCheckout: true })
        {
            // Das Suchfeld wird erst über die Bindung sichtbar: nach dem Layout fokussieren.
            FocusSearch(DispatcherPriority.Background);
        }

        // Fehler nach einem Klick: das erste ungültige Feld bekommt den Fokus (masken.md R8, meldungen.md M2).
        if (e.PropertyName == nameof(PosViewModel.FocusTarget) && _pos is { FocusTarget: { } field } pos)
        {
            pos.FocusTarget = null;
            Dispatcher.UIThread.Post(() => (this.FindControl<Control>(field) ?? RecipientForm.FindControl<Control>(field))?.Focus(), DispatcherPriority.Loaded);
        }

        // Nach dem Bezahlen verschwindet der Knopf mit dem Fokus: die nächste Rechnung beginnt im Suchfeld; steht die Rechnung mit Empfänger bereit, bekommt „Rechnung drucken“ den Fokus.
        if (e.PropertyName == nameof(PosViewModel.ShowPayForm) && _pos is { IsCheckout: true, ShowPayForm: false, Receipt.HasInvoiceNotice: not true })
        {
            FocusSearch(DispatcherPriority.Background);
        }
    }

    /// <summary>Eine offene Rückfrage (z. B. der Betrag bei „Anzahlung kassieren“) behält den Fokus: das Suchfeld dahinter darf ihn nicht nachträglich an sich ziehen (T-298).</summary>
    private void FocusSearch(DispatcherPriority priority) => Dispatcher.UIThread.Post(() =>
    {
        if (IsDialogOpen())
        {
            return;
        }

        PosScanField.Focus();
    }, priority);

    private bool IsDialogOpen() =>
        TopLevel.GetTopLevel(this) is { } top && top.GetVisualDescendants().OfType<Border>().Any(b => b.Name == "DialogCard" && b.IsEffectivelyVisible);

    /// <summary>
    /// Strg+F in der Kassa (Kassieren) setzt den Fokus ins Suchfeld der Artikelspalte: die Spalte klappt bei Bedarf auf, der Reiter „Artikel“ ist gewählt. Die Taste kommt als Tunnel am Fenster
    /// an, wie bei der Aktivitätenliste; deren Handler hängt nur, solange ihre Seite angezeigt wird, und die Shell zeigt nur eine Seite.
    /// </summary>
    private void OnSearchShortcut(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e is not { Key: Key.F, KeyModifiers: KeyModifiers.Control } || !IsEffectivelyVisible || _pos is not { IsCheckout: true } pos || IsDialogOpen())
        {
            return;
        }

        pos.IsSalesColumnOpen = true;
        pos.ArticlePanel.SelectedTab = PosArticleTab.Articles;
        e.Handled = true;
        // Das Suchfeld wird erst über die Bindung sichtbar: nach dem Layout fokussieren.
        Dispatcher.UIThread.Post(() =>
        {
            SalesSearchBox.Focus(NavigationMethod.Tab);
            SalesSearchBox.SelectAll();
        }, DispatcherPriority.Background);
    }

    /// <summary>
    /// In der Artikelspalte: Pfeil nach unten vom Suchfeld in die erste Zeile, ↓ ↑ weiter durch Zeilen und Kacheln (nach der Lage), Pfeil nach oben von der ersten Zeile ins Suchfeld;
    /// Esc geht eine Stufe zurück (Suche leeren, Gruppe verlassen) und gibt die Taste erst weiter, wenn es keine Stufe mehr gibt. Enter fügt hinzu und lässt die Auswahl stehen (Knopf).
    /// </summary>
    private void OnSalesKeyDown(object? sender, KeyEventArgs e)
    {
        if (_pos is not { ArticlePanel: { IsArticlesTab: true } panel } || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Control;
        if (e.Key == Key.Escape)
        {
            if (panel.GoBack())
            {
                e.Handled = true;
                Dispatcher.UIThread.Post(() => SalesSearchBox.Focus(), DispatcherPriority.Background);
            }

            return;
        }

        if (e.Key is not (Key.Down or Key.Up or Key.Enter))
        {
            return;
        }

        var items = ArticleItems();
        if (e.Key == Key.Enter)
        {
            if (focused is Button { Command: IAsyncRelayCommand command } item && items.Contains(item))
            {
                e.Handled = true;
                AddKeepingFocus(item, command);
            }

            return;
        }

        if (focused is Button current && items.Contains(current))
        {
            var origin = PositionOf(current);
            var next = (e.Key == Key.Down
                ? items.Where(b => PositionOf(b).Y > origin.Y + 1).OrderBy(b => PositionOf(b).Y)
                : items.Where(b => PositionOf(b).Y < origin.Y - 1).OrderByDescending(b => PositionOf(b).Y))
                .ThenBy(b => Math.Abs(PositionOf(b).X - origin.X)).FirstOrDefault();
            if (next is not null)
            {
                next.Focus(NavigationMethod.Directional);
            }
            else if (e.Key == Key.Up)
            {
                SalesSearchBox.Focus();
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Down && SalesSearchBox.IsKeyboardFocusWithin && items.OrderBy(b => PositionOf(b).Y).ThenBy(b => PositionOf(b).X).FirstOrDefault() is { } first)
        {
            first.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Enter auf einem Artikel: Solange das Hinzufügen läuft, ist der Knopf gesperrt und verliert den Fokus (Handtest T-347). Danach bekommt er ihn zurück,
    /// wenn ihn inzwischen nichts anderes hat; so bleiben Auswahl und Esc in der Spalte.
    /// </summary>
    private async void AddKeepingFocus(Button item, IAsyncRelayCommand command)
    {
        if (!command.CanExecute(null))
        {
            return;
        }

        await command.ExecuteAsync(null).ConfigureAwait(true);
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is null && item.IsEffectivelyVisible)
        {
            item.Focus(NavigationMethod.Directional);
        }
    }

    private List<Button> ArticleItems() =>
        [.. ArticlePane.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("navitem") && b.IsEffectivelyVisible && b.IsEffectivelyEnabled && b.Focusable)];

    private Point PositionOf(Control control) => control.TranslatePoint(new Point(0, 0), ArticlePane) ?? default;

    /// <summary>
    /// Pfeil nach unten im Suchfeld wählt die erste Zeile der Liste und gibt ihr den Fokus; dort wählen die Pfeiltasten weiter. Passt keine Zeile, aber
    /// ein Artikel, geht der Fokus auf den ersten Artikel (T-027).
    /// </summary>
    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Down)
        {
            return;
        }

        if (TodayList.ItemCount > 0)
        {
            TodayList.SelectedIndex = 0;
            TodayList.ContainerFromIndex(0)?.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
        else if (FocusArticle(0))
        {
            e.Handled = true;
        }
    }

    /// <summary>In den Artikeln wählen die Pfeiltasten weiter; Esc und Pfeil nach oben auf dem ersten Artikel springen ins Suchfeld zurück. Enter löst der Knopf selbst aus.</summary>
    private void OnArticleListKeyDown(object? sender, KeyEventArgs e)
    {
        var index = (e.Source as Control)?.DataContext is ArticleDto article ? ArticleList.Items.IndexOf(article) : -1;
        if (e.Key == Key.Escape || (e.Key == Key.Up && index <= 0))
        {
            PosScanField.Focus();
            e.Handled = true;
        }
        else if (e.Key is Key.Down or Key.Up)
        {
            FocusArticle(index + (e.Key == Key.Down ? 1 : -1));
            e.Handled = true;
        }
    }

    private bool FocusArticle(int index) =>
        ArticleList.ContainerFromIndex(index)?.FindDescendantOfType<Button>() is { } button && button.Focus(NavigationMethod.Directional);

    /// <summary>In der Liste öffnet Enter die Rechnung der gewählten Zeile; Esc und Pfeil nach oben auf der ersten Zeile springen ins Suchfeld zurück.</summary>
    private void OnTodayListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && TodayList.SelectedItem is UnbilledItem item && DataContext is PosViewModel pos)
        {
            pos.AddUnbilledCommand.Execute(item);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape || (e.Key == Key.Up && TodayList.SelectedIndex <= 0))
        {
            PosScanField.Focus();
            e.Handled = true;
        }
    }

    /// <summary>Ein Klick auf eine Zeile setzt sie auf die Rechnung (wie bisher der Knopf je Zeile); ein Klick auf die Gruppenüberschrift darüber nicht.</summary>
    private void OnTodayListTapped(object? sender, TappedEventArgs e)
    {
        var title = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.GetVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(t => t.Name == "GroupTitleText" && t.IsEffectivelyVisible);
        if (title is not null && new Rect(title.Bounds.Size).Contains(e.GetPosition(title)))
        {
            return;
        }

        if ((e.Source as Control)?.DataContext is UnbilledItem item && DataContext is PosViewModel pos)
        {
            pos.AddUnbilledCommand.Execute(item);
        }
    }

    private async void OnVoucherCodeLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBox { DataContext: PaymentEntry entry } && DataContext is PosViewModel pos)
        {
            await pos.LookUpVoucherAsync(entry);
        }
    }

    /// <summary>Fokus in einem leeren Betragsfeld einer Zahlart: den offenen Rest eintragen und markieren (Ä312); ein Klick setzt die Marke erst nach dem Fokus, deshalb noch einmal danach.</summary>
    private void OnPaymentFieldGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (e.Source is not MoneyField { DataContext: PaymentEntry entry } field || DataContext is not PosViewModel pos)
        {
            return;
        }

        if (pos.PrefillRest(entry))
        {
            field.SelectAll();
            Dispatcher.UIThread.Post(field.SelectAll);
        }
    }

    private void OnDeposit(object? sender, RoutedEventArgs e) => SetWithdrawal(false);

    private void OnWithdrawal(object? sender, RoutedEventArgs e) => SetWithdrawal(true);

    private void SetWithdrawal(bool withdrawal)
    {
        if (DataContext is PosViewModel pos)
        {
            pos.MovementIsWithdrawal = withdrawal;
        }
    }
}
