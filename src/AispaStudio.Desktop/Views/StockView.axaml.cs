using System.ComponentModel;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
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
    private const double MinimumSetupHeight = 260;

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
        StockScroll.SizeChanged += (_, _) => FitSetup();
        StockTop.SizeChanged += (_, _) => FitSetup();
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
            PlaceLabelsBeside(IsLow, (StockViewGroup, StockViewLabel), (PlaceFilterGroup, PlaceFilterLabel));
        }
    }

    /// <summary>Im kleinen Fenster steht die Beschriftung links neben ihrem Feld statt darüber; das spart eine Zeile, damit zwei Zeilen der Liste zu sehen sind (T-304).</summary>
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
            _model.Todo.ExpiringRequested += ShowExpiring;
            _model.Overview.DetailRequested += FocusDetail;
            _model.Overview.DetailClosed += OverviewSection.FocusSelectedRow;
            _model.Overview.RowReturnRequested += ReturnToRow;
            _model.Overview.RowSelected += OverviewSection.ShowSelectedRow;
            _model.Overview.RowsChanging += OverviewSection.RememberFocus;
            _model.Overview.RowsChanged += OverviewSection.RestoreFocus;
            FitSetup();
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
        if (e.PropertyName == nameof(StockViewModel.IsSetup))
        {
            FitSetup();
        }
    }

    /// <summary>Ein ScrollViewer misst seinen Inhalt ohne Höhengrenze; erst eine feste Höhe gibt der Zeile unter dem Kopf den Rest. Außerhalb der Einrichtung wächst die Seite mit dem Inhalt.</summary>
    private void FitSetup() =>
        StockPage.Height = _model?.IsSetup == true
            ? Math.Max(StockScroll.Bounds.Height - StockPage.Margin.Top - StockPage.Margin.Bottom, StockTop.Bounds.Height + StockPage.RowSpacing + MinimumSetupHeight)
            : double.NaN;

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
