using System.ComponentModel;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Reiter „Management“; das Verhalten steht im Modell. Die Ansicht kümmert sich um zwei Sprünge: Ein Kennzahl-Chip der KI-Auswertung markiert die Kachel mit dieser Beschriftung
/// (Klasse <c>marked</c>) im nun sichtbaren Reiter und rollt sie ins Bild (T-104); ein Klick auf eine Auffälligkeit wechselt den Reiter (Modell), rollt an den Anfang und setzt den Fokus
/// auf die erste Überschrift des Reiters, damit Screenreader und Tastatur dort weitermachen.
/// </summary>
public partial class ManagementReportView : UserControl
{
    /// <summary>Unter dieser Breite steht der Kopf in zwei Zeilen, und der Verlauf liegt im Überblick unter den Kennzahlen.</summary>
    public const double NarrowBelow = 1150;

    public static readonly StyledProperty<bool> IsNarrowProperty = AvaloniaProperty.Register<ManagementReportView, bool>(nameof(IsNarrow));

    private ManagementReportViewModel? _model;

    public ManagementReportView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => IsNarrow = e.NewSize.Width < NarrowBelow;
        AddHandler(Button.ClickEvent, OnClick, RoutingStrategies.Bubble, handledEventsToo: true);
        DataContextChanged += (_, _) =>
        {
            if (_model is not null)
            {
                _model.PropertyChanged -= OnModelChanged;
            }

            _model = DataContext as ManagementReportViewModel;
            if (_model is not null)
            {
                _model.PropertyChanged += OnModelChanged;
            }
        };
    }

    public bool IsNarrow
    {
        get => GetValue(IsNarrowProperty);
        private set => SetValue(IsNarrowProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsNarrowProperty)
        {
            ManagementHeader.Classes.Set("narrow", IsNarrow);
            ManagementLeadTiles.Classes.Set("compact", IsNarrow);
        }
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ManagementReportViewModel.MarkedKpi))
        {
            Dispatcher.UIThread.Post(ShowMarkedTile, DispatcherPriority.Background);
        }
    }

    private void OnClick(object? sender, RoutedEventArgs e)
    {
        // Der Befehl der Zeile läuft nach diesem Ereignis; erst danach steht der neue Reiter im Baum.
        if (e.Source is Button { Name: "ManagementVoucherToggle" } toggle)
        {
            // Die Tabelle schrumpft beim Zuklappen, der Rollbereich klemmt den Versatz: den Knopf wieder ins Bild holen; beim Aufklappen bleibt die Ansicht stehen.
            Dispatcher.UIThread.Post(() =>
            {
                if (_model?.VoucherShowAll == false)
                {
                    toggle.BringIntoView();
                }
            }, DispatcherPriority.Loaded);
        }

        if (e.Source is Button { Name: "InsightLink", CommandParameter: InsightRow insight })
        {
            Dispatcher.UIThread.Post(() => ShowSectionStart(insight.Key), DispatcherPriority.Background);
        }
    }

    /// <summary>Die Tabelle, zu der eine Auffälligkeit gehört; ohne Eintrag öffnet der Reiter an seinem Anfang.</summary>
    private static string? TableOf(string key) => key.StartsWith("treatmentMargin:", StringComparison.Ordinal) ? "ManagementTreatments"
        : key.StartsWith("employeeUtilization:", StringComparison.Ordinal) ? "ManagementEmployees"
        : null;

    private void ShowSectionStart(string insightKey)
    {
        UpdateLayout();
        var scroll = this.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault();
        var table = TableOf(insightKey) is { } name ? this.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == name && c.IsEffectivelyVisible) : null;
        var scope = table ?? ManagementContent;
        if (table is not null && scroll is not null && table.TranslatePoint(default, scroll) is { } at)
        {
            scroll.Offset = new Vector(0, Math.Max(0, scroll.Offset.Y + at.Y - 16));
        }
        else
        {
            scroll?.ScrollToHome();
        }

        var heading = scope.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.IsEffectivelyVisible && t.Classes.Contains("h2"));
        if (heading is null)
        {
            return;
        }

        // Ein Text nimmt den Fokus nur an, wenn er ihn ausdrücklich darf; in der Tab-Reihenfolge steht er nicht und trägt keinen Ring.
        heading.Focusable = true;
        heading.IsTabStop = false;
        heading.FocusAdorner = null;
        heading.Focus();
    }

    private void ShowMarkedTile()
    {
        UpdateLayout();
        var marked = _model?.MarkedKpi;
        StatTile? target = null;
        foreach (var tile in this.GetVisualDescendants().OfType<StatTile>())
        {
            var isMarked = marked is not null && tile.Label == marked;
            tile.Classes.Set("marked", isMarked);
            target = isMarked && tile.IsEffectivelyVisible ? tile : target;
        }

        target?.BringIntoView();
    }
}
