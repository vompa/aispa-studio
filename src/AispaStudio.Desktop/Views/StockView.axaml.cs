using System.ComponentModel;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Lager in der Verwaltung (R05 Slice 101). Holt den Abschnitt „Verbrauch“ der Übersicht ins Bild, wenn das Modell es verlangt (Sprungziel <see cref="StockTab.Usage"/>, ADR 0098);
/// das Modell lebt länger als die Ansicht, ausgehängt hört sie nicht mehr zu. In „Einrichtung“ gibt sie der Seite die sichtbare Höhe, damit Liste und Formular getrennt rollen (T-212).
/// </summary>
public partial class StockView : UserControl
{
    /// <summary>
    /// So hoch bleibt ein Abschnitt der Einrichtung mindestens (Formular-Rollfläche dann rund 130). Reicht die sichtbare Höhe dafür nicht (Hilfe offen, große Schrift, Meldungen), rollt
    /// wieder die ganze Seite, damit „Speichern“ erreichbar bleibt.
    /// </summary>
    private const double MinimumBodyHeight = 260;

    /// <summary>Abstand zwischen den Blöcken der Seite (Brief 4.1); im kleinen Fenster halb so groß, damit mehr Zeilen der Liste zu sehen sind (T-304).</summary>
    private const double BlockGap = 16;

    private const double LowBlockGap = 8;

    /// <summary>Abstand zwischen den beiden Zeilen des Kopfes, wenn die Aktionen umbrechen (Brief 6, Kopf des Lagers).</summary>
    private const double HeaderLineGap = 12;

    public static readonly StyledProperty<bool> IsLowProperty = AvaloniaProperty.Register<StockView, bool>(nameof(IsLow));

    private StockViewModel? _model;

    public StockView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => IsLow = HeightClass.IsLow(e.NewSize.Height);
        StockHeader.SizeChanged += (_, e) => StockLead.MaxWidth = StockTools.MaxWidth = e.NewSize.Width;
        BookMovementButton.SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width > 0)
            {
                BookMovementGap.Width = e.NewSize.Width;
            }
        };
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is StockViewModel model)
            {
                StorageFileSaver.BindWindow(model, window);
                StorageFilePicker.BindWindow(model.FilePicker, model, window, picker => model.FilePicker = picker);
            }
        });
        StockScroll.SizeChanged += (_, _) => FitBody();
        StockTop.SizeChanged += (_, _) => FitBody();
        DataContextChanged += (_, _) =>
        {
            Detach();
            if (TopLevel.GetTopLevel(this) is not null)
            {
                Attach();
            }
        };
    }

    /// <summary>Kleines Fenster (T-304): flache Kennzahl-Leiste und das Menü „⋯“.</summary>
    public bool IsLow
    {
        get => GetValue(IsLowProperty);
        private set => SetValue(IsLowProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsLowProperty)
        {
            HeightClass.FlattenTiles(StockStats, IsLow);
            StockTop.Spacing = StockPage.RowSpacing = StockTabContent.Spacing = IsLow ? LowBlockGap : BlockGap;
            // Zweite Zeile des Kopfes: im kleinen Fenster rückt sie näher, damit zwei Zeilen der Liste zu sehen bleiben
            StockHeader.LineSpacing = IsLow ? LowBlockGap : HeaderLineGap;
            OverviewSection.Classes.Set("low", IsLow);
            StockCard.Classes.Set("low", IsLow);
            PlaceLabels();
            FitBody();
        }
    }

    /// <summary>In der Titelzeile der Karte (T-524) und im kleinen Fenster (T-304) steht die Beschriftung links neben ihrem Feld, sonst darüber.</summary>
    private void PlaceLabels()
    {
        var items = _model?.IsItemsView == true;
        // Nur die Liste „Material“ darf breiter sein als die übrige Seite; sie steht dann allein im Inhalt.
        if (this.TryFindResource(items ? "StockWideListMaxWidth" : "ListMaxWidth", out var width) && width is double max)
        {
            StockBodyGrid.ColumnDefinitions[0].MaxWidth = max;
        }

        PlaceLabelsBeside(IsLow || items, (StockViewGroup, StockViewLabel), (PlaceFilterGroup, PlaceFilterLabel));

        // Im kleinen Fenster (T-524) passt alles in eine zweite Zeile, wenn die Beschriftungen wegfallen; die Felder behalten ihren Namen für Screenreader.
        var below = IsLow && items;
        StockViewLabel.IsVisible = PlaceFilterLabel.IsVisible = !below;
        Grid.SetRow(StockViewTools, below ? 1 : 0);
        Grid.SetColumn(StockViewTools, below ? 0 : 1);
        Grid.SetColumnSpan(StockViewTools, below ? 4 : 1);
        StockViewRow.RowSpacing = below ? 4 : 0;
    }

    private static void PlaceLabelsBeside(bool beside, params (StackPanel Group, TextBlock Label)[] fields)
    {
        foreach (var (group, label) in fields)
        {
            group.Orientation = beside ? Orientation.Horizontal : Orientation.Vertical;
            group.Spacing = beside ? 12 : 4;
            label.VerticalAlignment = beside ? VerticalAlignment.Center : VerticalAlignment.Top;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Attach();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Detach();
        base.OnDetachedFromVisualTree(e);
    }

    private void Attach()
    {
        Detach();
        _model = DataContext as StockViewModel;
        if (_model is not null)
        {
            _model.PropertyChanged += OnModelChanged;
            _model.UsageRequested += ShowUsage;
            _model.ScanFocusRequested += FocusScanField;
            _model.Todo.ExpiringRequested += ShowExpiring;
            _model.Overview.DetailRequested += FocusDetail;
            _model.Overview.DetailClosed += OverviewSection.FocusSelectedRow;
            _model.Overview.RowReturnRequested += ReturnToRow;
            _model.Overview.RowSelected += OverviewSection.ShowSelectedRow;
            _model.Overview.RowsChanging += OverviewSection.RememberFocus;
            _model.Overview.RowsChanged += OverviewSection.RestoreFocus;
            PlaceLabels();
            FitBody();
            ShowUsage();
            ShowExpiring();
            OverviewSection.ShowSelectedRow();
            _model.IsShown = true;
        }
    }

    private void Detach()
    {
        if (_model is not null)
        {
            _model.PropertyChanged -= OnModelChanged;
            _model.UsageRequested -= ShowUsage;
            _model.ScanFocusRequested -= FocusScanField;
            _model.Todo.ExpiringRequested -= ShowExpiring;
            _model.Overview.DetailRequested -= FocusDetail;
            _model.Overview.DetailClosed -= OverviewSection.FocusSelectedRow;
            _model.Overview.RowReturnRequested -= ReturnToRow;
            _model.Overview.RowSelected -= OverviewSection.ShowSelectedRow;
            _model.Overview.RowsChanging -= OverviewSection.RememberFocus;
            _model.Overview.RowsChanged -= OverviewSection.RestoreFocus;
            _model.IsShown = false;
            _model = null;
        }
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StockViewModel.Tab))
        {
            PlaceLabels();
            FitBody();
        }
    }

    /// <summary>
    /// Ein ScrollViewer misst seinen Inhalt ohne Höhengrenze; erst eine feste Höhe gibt der Zeile unter dem Kopf den Rest. Dann rollt nur der Inhalt (T-524), in der Einrichtung Liste und Formular.
    /// Bleibt unter dem Kopf zu wenig Höhe, wächst die Seite mit dem Inhalt und rollt als Ganzes.
    /// </summary>
    private void FitBody()
    {
        var setup = _model?.IsSetup == true;
        var height = StockScroll.Bounds.Height - StockPage.Margin.Top - StockPage.Margin.Bottom;
        var needed = StockTop.Bounds.Height + StockPage.RowSpacing + MinimumBodyHeight;
        StockPage.Height = setup ? Math.Max(height, needed) : !IsLow && height >= needed ? height : double.NaN;
        StockBody.VerticalScrollBarVisibility = setup ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
    }

    private async void OnCopyCode(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string code } || _model is not { } model)
        {
            return;
        }

        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(code);
            model.ShowMessage(model.PartTranslator.Translate(TextKeys.Keys.Stock.Code.Copied));
        }
        else
        {
            model.ShowError(model.PartTranslator.Translate(TextKeys.Keys.Stock.OrderText.ClipboardMissing));
        }
    }

    /// <summary>
    /// Nach dem Buchen einer gescannten Bewegung steht der Cursor wieder im Suchfeld. Steht die Leiste statt der Seite (kleines Fenster), schließt sie dafür.
    /// </summary>
    private void FocusScanField() =>
        Dispatcher.UIThread.Post(() =>
        {
            if (!ScanField.IsEffectivelyVisible)
            {
                _model?.Booking.Close();
            }

            Dispatcher.UIThread.Post(() => ScanField.Focus(), DispatcherPriority.Background);
        }, DispatcherPriority.Background);

    /// <summary>
    /// Nach Doppelklick oder Enter bekommt „Buchen“ den Fokus, ohne das Recht dazu die erste Aktion der Detailleiste (5.12 Punkt 9), auch wenn die Leiste schon offen war.
    /// </summary>
    private void FocusDetail() =>
        Dispatcher.UIThread.Post(() =>
        {
            var actions = StockDetailPanel.Body?.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled).ToList() ?? [];
            if ((actions.FirstOrDefault(b => b.Name == "DetailBookButton") ?? actions.FirstOrDefault()) is { } target)
            {
                ToolTipBehavior.FocusWithoutTip(target);
            }
        }, DispatcherPriority.Background);

    /// <summary>Nach „Bewegung buchen“ oder „Material ändern“ aus der Detailleiste zurück auf die Zeile; steht der Fokus inzwischen sichtbar außerhalb der Leisten, bleibt er dort.</summary>
    private void ReturnToRow() =>
        Dispatcher.UIThread.Post(() =>
        {
            if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Control { IsEffectivelyVisible: true } focused and not Window
                && !StockBookingPanel.IsVisualAncestorOf(focused) && !StockItemPanel.IsVisualAncestorOf(focused))
            {
                return;
            }

            OverviewSection.FocusSelectedRow();
        }, DispatcherPriority.Background);

    /// <summary>Erst nach dem Layout: der Abschnitt ist bis zum Wechsel in die Übersicht nicht sichtbar und hat noch keinen Platz.</summary>
    private void ShowUsage()
    {
        if (_model?.TakeUsageRequest() == true)
        {
            Dispatcher.UIThread.Post(() => UsageArea.BringIntoView(), DispatcherPriority.Loaded);
        }
    }

    /// <summary>Ohne das Recht für den Reiter „Chargen“ holt kein Sprung die Liste herbei: der Punkt in „Was ist zu tun“ kommt ins Bild, sobald der Reiter sichtbar ist.</summary>
    private void ShowExpiring()
    {
        if (_model?.Todo.TakeExpiringRequest() == true)
        {
            Dispatcher.UIThread.Post(() => TodoArea.BringIntoView(), DispatcherPriority.Loaded);
        }
    }
}
