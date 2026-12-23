using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Bereich „Team“: Aufbau in der AXAML, Verhalten im Modell. Die Ansicht rollt einen angesprungenen Abschnitt von „Rechte und Zuständigkeiten“
/// (<see cref="TeamViewModel.SectionRequested"/>, frühere Ansichten „Wer darf was?“ und „Zuständigkeiten“) an den Anfang des sichtbaren Bereichs und hält beim Öffnen
/// eines Tages der Zeiten die gewählte Zelle neben seiner Seitenleiste im Bild (T-212).
/// </summary>
public partial class TeamView : UserControl
{
    /// <summary>Der Block der Ansicht je früherer Ansicht.</summary>
    private static readonly Dictionary<string, string> SectionBlocks = new()
    {
        [TeamViewModel.PowersMode] = "PowersSection",
        [TeamViewModel.DutiesMode] = "DutiesSection",
    };

    private TeamViewModel? _team;

    public TeamView()
    {
        InitializeComponent();
        KeepOpenCellInSight(TimesDayPanel, TimesPlanHost);
        KeepOpenCellInSight(CardDayPanel, CardHost);
        DataContextChanged += (_, _) =>
        {
            if (_team is not null)
            {
                _team.SectionRequested -= ShowSection;
                _team.FiltersReset -= FocusSearch;
            }

            _team = DataContext as TeamViewModel;
            if (_team is null)
            {
                return;
            }

            _team.SectionRequested += ShowSection;
            _team.FiltersReset += FocusSearch;
            // Ein Sprung, der vor dem Anzeigen kam (Bereich lädt noch).
            if (_team.FocusedSection is { } section)
            {
                ShowSection(section);
            }
        };
    }

    /// <summary>Nach „Filter zurücksetzen“ steht der Fokus in der Suche: Der Knopf verschwindet, und die nächste Eingabe ist meist eine neue Suche.</summary>
    private void FocusSearch() => Dispatcher.UIThread.Post(() => TeamSearch.Focus(), DispatcherPriority.Background);

    /// <summary>
    /// Öffnet die Tagesleiste oder zeigt sie einen anderen Tag (neuer Titel), rollt die Zeiten daneben die gewählte Zelle ins Bild; nach dem Schließen und bei anderer
    /// Fensterbreite richtet sich der zusätzliche Rollweg neu aus.
    /// </summary>
    private void KeepOpenCellInSight(SidePanel panel, Control timesHost)
    {
        void Reveal() => Dispatcher.UIThread.Post(() => RevealOpenCell(panel, timesHost), DispatcherPriority.Background);
        panel.PropertyChanged += (_, e) =>
        {
            if (e.Property == SidePanel.IsOpenProperty || e.Property == SidePanel.TitleProperty || e.Property == IsVisibleProperty)
            {
                Reveal();
            }
        };
        SizeChanged += (_, e) =>
        {
            if (e.WidthChanged && panel.IsOpen)
            {
                Reveal();
            }
        };
    }

    private static void RevealOpenCell(SidePanel panel, Control timesHost)
    {
        // Nach dem Schließen auch in einer ausgeblendeten Ansicht zurücksetzen (etwa wenn „Verlauf“ den Tag aus einem anderen Bereich der Karte ersetzt).
        if (timesHost.GetVisualDescendants().OfType<TimesheetView>().FirstOrDefault() is not { } times || (panel.IsOpen && !times.IsEffectivelyVisible))
        {
            return;
        }

        // Die Lage nach dem Layout, nicht die gezeichnete: die Leiste fährt noch ein.
        var panelLeft = panel.IsEffectivelyVisible ? panel.GetVisualParent()?.TranslatePoint(panel.Bounds.TopLeft, times)?.X : null;
        times.RevealOpenCell(Math.Min(times.Bounds.Width, panelLeft ?? times.Bounds.Width));
    }

    private void ShowSection(string section)
    {
        if (!SectionBlocks.TryGetValue(section, out var name))
        {
            return;
        }

        // Erst nach dem Layout: die Ansicht wird mit dem Wechsel sichtbar. BringIntoView richtete einen hohen Abschnitt am unteren Rand aus (Avalonia 12), darum der Versatz direkt.
        Dispatcher.UIThread.Post(() =>
        {
            if (this.FindControl<Control>(name) is not { IsEffectivelyVisible: true } block || this.FindControl<ScrollViewer>("RightsScroll") is not { } scroll
                || scroll.Content is not Visual content || block.TranslatePoint(default, content) is not { } top)
            {
                return;
            }

            scroll.Offset = new Vector(scroll.Offset.X, top.Y);
        }, DispatcherPriority.Background);
    }
}
