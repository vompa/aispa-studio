using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Views;

/// <summary>Fehlerleisten einer WhatsApp-Verbindung auf der Karte und in der Seitenleiste (T-463).</summary>
public partial class WhatsAppProblemsView : UserControl
{
    public static readonly StyledProperty<string?> ActionTextProperty = AvaloniaProperty.Register<WhatsAppProblemsView, string?>(nameof(ActionText));

    public WhatsAppProblemsView() => InitializeComponent();

    /// <summary>Beschriftung der Aktion an den Fehlern; ohne sie haben die Leisten keine.</summary>
    public string? ActionText
    {
        get => GetValue(ActionTextProperty);
        set => SetValue(ActionTextProperty, value);
    }
}
