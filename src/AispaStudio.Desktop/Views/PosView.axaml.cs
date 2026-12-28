using System.ComponentModel;
using System.Text;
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
        TodayColumn.AddHandler(KeyDownEvent, OnLeftZoneKeyDown, RoutingStrategies.Tunnel);
        PosScanField.AddHandler(KeyDownEvent, OnSearchKeyDown, RoutingStrategies.Tunnel);
        // Nach einem Mausklick auf „Liste zeigen“ geht der Fokus ins Suchfeld, damit der nächste Scan ankommt; mit der Tastatur bleibt er auf dem Umschalter (T-506).
        DayListToggle.AddHandler(PointerReleasedEvent, (_, _) => FocusSearch(DispatcherPriority.Background), RoutingStrategies.Bubble, handledEventsToo: true);
        TodayList.AddHandler(KeyDownEvent, OnTodayListKeyDown, RoutingStrategies.Tunnel);
        ArticleList.AddHandler(KeyDownEvent, OnArticleListKeyDown, RoutingStrategies.Tunnel);
        SalesBody.AddHandler(KeyDownEvent, OnSalesKeyDown, RoutingStrategies.Tunnel);
        PageGrid.LayoutUpdated += (_, _) => FitPageHeight();
        DataContextChanged += (_, _) => Watch(_attached ? DataContext as PosViewModel : null);
    }

    /// <summary>Mindesthöhe der Zonen von „Kassieren“ (Design-Brief 7): Suchfeld mit Zeile, darunter die Rechnung mit Kopf, zwei Zeilen und Summe.</summary>
    private const double MinZoneHeight = 420;

    /// <summary>
    /// So viel vom Beleg bleibt nach dem Bezahlen mindestens sichtbar (Kopf „Bezahlt“ und der Anfang des Papiers), wenn der Knopfblock fest am Fuß der Belegkarte steht (T-506, K6).
    /// </summary>
    private const double MinReceiptHeight = 200;

    /// <summary>
    /// „Kassieren“ füllt die Seite; bekommen die Zonen unter Kopf und Hinweisbändern ihre Mindesthöhe nicht, wird die Seite höher als das Fenster und rollt als Ganzes (T-506).
    /// Die Höhe steht fest am Raster, damit die Zeile der Zonen auch in der rollenden Seite eine bestimmte Höhe hat; die Höhen der übrigen Zeilen hängen davon nicht ab.
    /// </summary>
    private void FitPageHeight()
    {
        if (!PageScroll.Classes.Contains("checkout"))
        {
            PageGrid.ClearValue(HeightProperty);
            return;
        }

        var rows = PageGrid.RowDefinitions;
        var height = Math.Max(
            PageScroll.Bounds.Height - PageGrid.Margin.Top - PageGrid.Margin.Bottom,
            rows[0].ActualHeight + rows[1].ActualHeight + rows[3].ActualHeight + Math.Max(MinZoneHeight, ReceiptZoneHeight()));
        if (double.IsNaN(PageGrid.Height) || Math.Abs(PageGrid.Height - height) > 0.5)
        {
            PageGrid.Height = height;
        }
    }

    /// <summary>
    /// Höhe, die die linke Zone mit dem Beleg braucht: Suchfeld mit Zeile, Rand der Belegkarte, der feste Knopfblock und darüber <see cref="MinReceiptHeight"/> vom Beleg
    /// (bei einem kürzeren Beleg dessen ganze Höhe). Alle Maße hängen nur von der Breite ab, nicht von der Höhe der Zone; die Rechnung kann sich also nicht aufschaukeln.
    /// Ohne sichtbaren Beleg 0.
    /// </summary>
    private double ReceiptZoneHeight()
    {
        if (!ReceiptActions.IsEffectivelyVisible)
        {
            return 0;
        }

        var card = ReceiptCard.Padding.Top + ReceiptCard.Padding.Bottom + ReceiptCard.BorderThickness.Top + ReceiptCard.BorderThickness.Bottom;
        return TodayColumn.Bounds.Height + BillColumn.Margin.Top + card + Math.Min(MinReceiptHeight, ReceiptScroll.Extent.Height) + ReceiptGrid.RowSpacing + ReceiptActions.Bounds.Height;
    }

    private bool _attached;

    private PosViewModel? _pos;

    /// <summary>Enter auf einem Artikel der Spalte läuft noch (<see cref="AddKeepingFocus"/>): Der Fokus gehört danach wieder dem Artikel, nicht dem Suchfeld.</summary>
    private bool _addingFromSalesColumn;

    /// <summary>Beim Öffnen der Kassa liegt der Fokus im Suchfeld „Gast, Code oder Artikel“ (Slice 137): die Rezeption tippt oder scannt sofort.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        TopLevel.GetTopLevel(this)?.AddHandler(KeyDownEvent, OnSearchShortcut, RoutingStrategies.Tunnel);
        TopLevel.GetTopLevel(this)?.AddHandler(TextInputEvent, OnTypedOutsideField, RoutingStrategies.Tunnel);
        TopLevel.GetTopLevel(this)?.AddHandler(KeyDownEvent, OnEnterAtQuestion, RoutingStrategies.Tunnel);
        Watch(DataContext as PosViewModel);
        FocusSearch(DispatcherPriority.Input);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        TopLevel.GetTopLevel(this)?.RemoveHandler(KeyDownEvent, OnSearchShortcut);
        TopLevel.GetTopLevel(this)?.RemoveHandler(TextInputEvent, OnTypedOutsideField);
        TopLevel.GetTopLevel(this)?.RemoveHandler(KeyDownEvent, OnEnterAtQuestion);
        WatchQuestions(null);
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
            _pos.TypedTextRestored -= OnTypedTextRestored;
            _pos.ExportClosed -= OnExportClosed;
        }

        _pos = pos;
        if (_pos is not null)
        {
            _pos.PropertyChanged += OnPosChanged;
            _pos.DrawerInputsCleared += OnDrawerInputsCleared;
            _pos.TypedTextRestored += OnTypedTextRestored;
            _pos.ExportClosed += OnExportClosed;
        }
    }

    /// <summary>Der zurückgestellte Suchtext steht vor dem, was inzwischen getippt wurde: weiter geht es am Ende.</summary>
    private void OnTypedTextRestored(object? sender, EventArgs e)
    {
        PosScanField.CaretIndex = PosScanField.Text?.Length ?? 0;
        SalesSearchBox.CaretIndex = SalesSearchBox.Text?.Length ?? 0;
    }

    /// <summary>Das Export-Fenster wird aus dem Menü geöffnet, der Eintrag ist danach weg: Der Fokus geht auf „Ausgabe“ (T-529).</summary>
    private void OnExportClosed(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() => PosOutputButton.Focus(NavigationMethod.Tab), DispatcherPriority.Background);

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

        // Schließt die aufgeklappte Liste, während der Fokus in ihr steht (ein Eintrag kam auf die Rechnung), geht er ins Suchfeld statt verloren (T-506).
        if (e.PropertyName == nameof(PosViewModel.IsDayListOpen) && _pos is { IsDayListOpen: false, HasBillZone: true } && TodayScroll.IsKeyboardFocusWithin)
        {
            FocusSearch(DispatcherPriority.Background);
        }

        // Bei jeder Änderung der Rechnung gemeldet: Hat danach nichts den Fokus (die gewählte Zeile gibt es nicht mehr, „+“ oder die angeklickte Kachel war kurz gesperrt), geht er ins
        // Suchfeld, damit der nächste Scan ankommt. Nicht, solange Enter auf einem Artikel der Spalte läuft: Dort bekommt der Artikel den Fokus zurück.
        if (e.PropertyName == nameof(PosViewModel.ShowDayList) && _pos is { IsCheckout: true, ShowDayList: false } && !_addingFromSalesColumn)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_addingFromSalesColumn && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not Visual { IsEffectivelyVisible: true } && !IsDialogOpen())
                {
                    PosScanField.Focus();
                }
            }, DispatcherPriority.Background);
        }

        // Die Rabattkarte steht unter den Zeilen im rollenden Bereich: beim Öffnen und mit der Freigabe rollt sie ins Bild (T-506).
        if (e.PropertyName is nameof(PosViewModel.IsDiscounting) or nameof(PosViewModel.NeedsApproval) && _pos is { IsDiscounting: true })
        {
            Dispatcher.UIThread.Post(() => DiscountCard.BringIntoView(), DispatcherPriority.Loaded);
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

    /// <summary>
    /// Ein Handscanner tippt dorthin, wo der Fokus steht. Steht er auf einem Knopf der Kassa (etwa auf der Kachel nach Enter), auf einer Zeile der Liste (dorthin gibt ihn die Rückfrage zurück, T-527) oder nirgends, gingen die Zeichen verloren und das Enter
    /// des Scanners löste Knopf oder Zeile noch einmal aus. Der Text kommt deshalb ins Suchfeld (T-507).
    /// </summary>
    private void OnTypedOutsideField(object? sender, TextInputEventArgs e)
    {
        if (!e.Handled && !string.IsNullOrWhiteSpace(e.Text) && AtQuestionWithoutInput())
        {
            e.Handled = true;
            // Ab dem ersten festgehaltenen Zeichen: Danach zählt, wann die Rückfrage schließt.
            WatchQuestions(_pos?.Dialogs as ConfirmDialogHost);
            _typedAtQuestion = true;
            // Aus dem Export-Fenster kommt nichts auf eine Rechnung: Der Scan verfällt (T-529).
            if (_pos?.Dialogs is not ConfirmDialogHost { Current: PosExportDialogViewModel })
            {
                _questionText.Append(e.Text);
            }

            return;
        }

        if (e.Handled || string.IsNullOrWhiteSpace(e.Text) || !IsEffectivelyVisible || _pos is not { IsCheckout: true } || IsDialogOpen())
        {
            return;
        }

        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (focused is not null && !(focused is Button or ListBox or ListBoxItem && this.IsVisualAncestorOf((Visual)focused)))
        {
            return;
        }

        e.Handled = true;
        PosScanField.Focus();
        PosScanField.Text += e.Text;
        PosScanField.CaretIndex = PosScanField.Text.Length;
    }

    private ConfirmDialogHost? _questions;

    private void WatchQuestions(ConfirmDialogHost? host)
    {
        if (_questions is not null)
        {
            _questions.PropertyChanged -= OnQuestionChanged;
        }

        _questions = host;
        if (host is not null)
        {
            host.PropertyChanged += OnQuestionChanged;
        }
    }

    private void OnQuestionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ConfirmDialogHost.Current))
        {
            return;
        }

        _typedAtQuestion = false;
        if (_questions?.Current is null)
        {
            // Erst reiht die Antwort ihren Schritt ein (Einchecken, Verwerfen), dann kommen die Scans dahinter.
            Dispatcher.UIThread.Post(SubmitScansFromQuestion, DispatcherPriority.Background);
        }
    }

    private readonly StringBuilder _questionText = new();

    private readonly List<string> _questionCodes = [];

    /// <summary>Seit dem Öffnen der Rückfrage wurde getippt: Dann bestätigt kein Enter mehr, es kommt vom Scanner.</summary>
    private bool _typedAtQuestion;

    /// <summary>Gilt in jedem Reiter; steht der Fokus in einem Textfeld des Dialogs, wird dort getippt.</summary>
    private bool AtQuestionWithoutInput() =>
        IsEffectivelyVisible && _pos is { Dialogs: ConfirmDialogHost { Current.HasInput: false } }
        && !(TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox field && !this.IsVisualAncestorOf(field));

    private void OnEnterAtQuestion(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || !_typedAtQuestion || !AtQuestionWithoutInput())
        {
            return;
        }

        e.Handled = true;
        if (_questionText.Length > 0)
        {
            _questionCodes.Add(_questionText.ToString());
            _questionText.Clear();
        }
    }

    /// <summary>Gescannte Codes kommen der Reihe nach auf die Rechnung; was ohne Enter blieb, steht im Suchfeld.</summary>
    private void SubmitScansFromQuestion()
    {
        if (_pos is not { Dialogs: ConfirmDialogHost { HasDialog: false } } pos)
        {
            return;
        }

        // Gebucht wird nur beim Kassieren; in den anderen Reitern verfällt der Scan.
        if (!pos.IsCheckout)
        {
            _questionCodes.Clear();
            _questionText.Clear();
            return;
        }

        foreach (var code in _questionCodes)
        {
            _ = pos.ScanCodeAsync(code);
        }

        _questionCodes.Clear();
        if (_questionText.Length > 0)
        {
            pos.ScanText += _questionText.ToString();
            _questionText.Clear();
            PosScanField.CaretIndex = pos.ScanText.Length;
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
    /// In der Artikelspalte: Pfeil nach unten vom Suchfeld in die erste Zeile, ↓ ↑ weiter durch Zeilen und Kacheln (nach der Lage), ← → zur Kachel davor und danach (T-506),
    /// Pfeil nach oben von der ersten Zeile ins Suchfeld;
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

        if (e.Key is not (Key.Down or Key.Up or Key.Left or Key.Right or Key.Enter))
        {
            return;
        }

        var items = ArticleItems();
        if (e.Key is Key.Left or Key.Right)
        {
            // Nur im Kachelraster; in Listenzeilen und im Suchfeld behalten die Tasten ihre Wirkung. Am Rand bleibt der Fokus stehen, die Taste gehört dem Raster.
            var tiles = items.Where(b => b.Classes.Contains("tile")).ToList();
            var index = focused is Button tile ? tiles.IndexOf(tile) : -1;
            if (index >= 0)
            {
                e.Handled = true;
                var target = index + (e.Key == Key.Left ? -1 : 1);
                if (target >= 0 && target < tiles.Count)
                {
                    tiles[target].Focus(NavigationMethod.Directional);
                }
            }

            return;
        }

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

        _addingFromSalesColumn = true;
        try
        {
            await command.ExecuteAsync(null).ConfigureAwait(true);
        }
        finally
        {
            _addingFromSalesColumn = false;
        }

        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is null && item.IsEffectivelyVisible)
        {
            item.Focus(NavigationMethod.Directional);
        }
    }

    /// <summary>Der Name einer Kachel steht in einer Zeile; ist er gekürzt, zeigt der Tooltip der Kachel ihn ganz, sonst hat sie keinen.</summary>
    private void OnTileNameSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (sender is TextBlock name && name.FindAncestorOfType<Button>() is { DataContext: PosArticleRow row } tile)
        {
            ToolTip.SetTip(tile, name.TextLayout.TextLines.Any(line => line.HasCollapsed) ? row.Name : null);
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

        // Mit offener Rechnung oder Beleg ist die Liste eine Zeile: gibt es etwas zu wählen, klappt sie auf, und der Fokus geht nach dem Layout in den ersten Eintrag (T-506).
        if (_pos is { ShowDayList: false } pos)
        {
            if (TodayList.ItemCount > 0 || ArticleList.ItemCount > 0 || pos.ShownOpenBills.Count > 0)
            {
                pos.IsDayListOpen = true;
                e.Handled = true;
                Dispatcher.UIThread.Post(() => FocusFirstListEntry(), DispatcherPriority.Background);
            }

            return;
        }

        if (FocusFirstListEntry())
        {
            e.Handled = true;
        }
    }

    /// <summary>Wählt die erste Zeile der Liste und gibt ihr den Fokus; passt keine Zeile, bekommt ihn der erste Artikeltreffer, sonst die erste geparkte Rechnung.</summary>
    private bool FocusFirstListEntry()
    {
        if (TodayList.ItemCount > 0)
        {
            TodayList.SelectedIndex = 0;
            TodayList.ContainerFromIndex(0)?.Focus(NavigationMethod.Directional);
            return true;
        }

        if (FocusArticle(0))
        {
            return true;
        }

        var parked = ParkedList.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsEffectivelyVisible);
        return parked?.Focus(NavigationMethod.Directional) == true;
    }

    /// <summary>Esc in der linken Zone schließt die über der Rechnung aufgeklappte Liste; der Fokus geht ins Suchfeld zurück (T-506).</summary>
    private void OnLeftZoneKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && _pos is { HasBillZone: true, IsDayListOpen: true } pos)
        {
            pos.IsDayListOpen = false;
            PosScanField.Focus();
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
