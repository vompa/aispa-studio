using System.ComponentModel;
using AispaStudio.Contracts;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AispaStudio.Desktop.Services;

/// <summary>Wählt die Schriftgröße („Wie Windows“ oder eine feste Stufe) und schreibt die Werte in die Anwendungsressourcen.</summary>
public interface ITypeScaleController : INotifyPropertyChanged
{
    /// <summary>Die eigene Wahl; <c>null</c> heißt „Wie Windows“.</summary>
    TextSize? Choice { get; }

    /// <summary>Die wirksame Stufe: die Wahl oder die Stufe der Windows-Textgröße.</summary>
    TextSize Effective { get; }

    /// <summary>Die Stufe der Windows-Textgröße, die bei „Wie Windows“ gälte; unabhängig von der Wahl.</summary>
    TextSize SystemSize { get; }

    void Choose(TextSize? choice);

    void Apply();
}

/// <summary>
/// Hält die Wahl der angemeldeten Person; die Shell speichert sie je Person auf dem Server, <c>MainViewModel</c> stellt sie bei Anmeldung und Abmeldung ein.
/// „Wie Windows“ liest die Textgröße des Systems bei <see cref="Choose"/> und <see cref="Apply"/> einmal und merkt sie: <see cref="Effective"/> und die Ressourcen
/// bleiben so zusammen auf einer Stufe. Die App folgt der Windows-Einstellung nicht live, sondern bei Anmeldung, Abmeldung und jeder Wahl.
/// </summary>
public sealed partial class TypeScaleController(ISystemTextScale system) : ObservableObject, ITypeScaleController
{
    private TextSize _windows = TypeScale.ForFactor(system.Factor);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Effective))]
    public partial TextSize? Choice { get; private set; }

    public TextSize Effective => Choice ?? _windows;

    public TextSize SystemSize => _windows;

    public void Choose(TextSize? choice)
    {
        _windows = TypeScale.ForFactor(system.Factor);
        Choice = choice;
        WriteResources();
    }

    public void Apply()
    {
        _windows = TypeScale.ForFactor(system.Factor);
        WriteResources();
    }

    private void WriteResources()
    {
        // Ressourcen der Anwendung gehören ihrem Oberflächen-Thread. Die laufende App ruft nur von dort auf; in Tests läuft die Oberflächen-Sitzung
        // auf einem eigenen Thread, und ein Schreiben von außen wirft oder verändert deren Schrift (T-202).
        if (Application.Current is { } app && app.CheckAccess())
        {
            foreach (var (key, value) in TypeScale.For(Effective))
            {
                app.Resources[key] = value;
            }
        }
    }
}
