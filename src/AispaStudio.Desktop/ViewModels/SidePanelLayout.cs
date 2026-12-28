using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Breite aller rechten Seitenleisten (Design-Brief 5.12): ein Zustand für alle, je Arbeitsplatz gemerkt.</summary>
public sealed class SidePanelLayout : ObservableObject
{
    public const double MinimumWidth = 360;

    /// <summary>So breit bleiben Kopf und Inhalt höchstens, wenn die Leiste die ganze Fläche nimmt (breit ohne Platz daneben oder sie ersetzt die Seite), damit Beschriftung und Wert beieinander stehen.</summary>
    public const double ContentWidth = 640;

    /// <summary>Breite der breiten Leiste bei Schrift „Normal“; gezogene Breite und Mindestbreite der Leiste gehen vor, wenn sie größer sind.</summary>
    private const double WideBaseWidth = 720;

    /// <summary>
    /// So viel braucht eine Seite bei Schrift „Normal“ neben der breiten Leiste mindestens, sonst nimmt sie die ganze Fläche: 780 lässt in der Kassa „Bezahlen“ und in den
    /// Erinnerungen den Text ganz in der Karte. Der Kalender gibt an seiner Trennlinie weniger an (<see cref="Controls.SidePanelGrip.MinBesideWidth"/>).
    /// </summary>
    public const double BesideBaseWidth = 780;

    /// <summary>
    /// So viel bleibt einer Seite bei Schrift „Normal“ neben der von Hand gezogenen Leiste mindestens, sonst liegt die Leiste über ihr: etwa so viel wie im kleinsten Fenster (1100)
    /// neben der normalen Leiste.
    /// </summary>
    public const double BesideDraggedWidth = 640;

    private readonly ISettingsStore _store;
    private double _width;
    private bool _isWide;
    private double _factor = 1;

    public SidePanelLayout(ISettingsStore store)
    {
        _store = store;
        var settings = store.Load();
        _width = Math.Max(MinimumWidth, settings.SidePanelWidth ?? MinimumWidth);
        _isWide = settings.SidePanelWide;
    }

    /// <summary>Die an der Trennlinie eingestellte Breite, mindestens <see cref="MinimumWidth"/>.</summary>
    public double Width
    {
        get => _width;
        set => SetProperty(ref _width, Math.Max(MinimumWidth, Math.Round(value)));
    }

    /// <summary>Breit: die offene Leiste steht mit <see cref="WideWidth"/> neben dem Inhalt, wenn ihm <see cref="MinBesideWidth"/> bleibt, sonst nimmt sie den ganzen Bereich; <see cref="Width"/> bleibt stehen.</summary>
    public bool IsWide
    {
        get => _isWide;
        set => SetProperty(ref _isWide, value);
    }

    /// <summary>Faktor der Schriftstufe (<see cref="TypeScale.LayoutFactor"/>), den der Kalender meldet; ohne Regler 1. Wird nicht gemerkt.</summary>
    public double Factor
    {
        get => _factor;
        set => SetProperty(ref _factor, value);
    }

    /// <summary>Breite der breiten Leiste neben dem Inhalt, mindestens <see cref="Width"/>.</summary>
    public double WideWidth => Math.Max(Math.Round(WideBaseWidth * Factor), Width);

    /// <summary>Mindestbreite des Inhalts neben der breiten Leiste mit der Schriftstufe, aus der Breite bei Schrift „Normal“.</summary>
    public double MinBesideWidth(double baseWidth) => Math.Round(baseWidth * Factor);

    public void Save() => _store.Save(_store.Load() with { SidePanelWidth = Width, SidePanelWide = IsWide });
}
