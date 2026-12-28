using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AispaStudio.Desktop.Views;

/// <summary>Hilfe im eigenen Fenster, z. B. vor der Anmeldung; immer dasselbe Fenster, das nach vorne kommt.</summary>
public sealed class HelpWindow : Window
{
    private static HelpWindow? Current;

    /// <summary>Eingabe in diesem Fenster: Es kann nach der Anmeldung offen bleiben, und das Hauptfenster sieht davon nichts.</summary>
    public static event Action? ActivityNoted;

    private readonly HelpViewModel _vm = new(translator: Translations.Current);

    private HelpWindow()
    {
        Bind(TitleProperty, new TExtension(TextKeys.Keys.Help.Window.Title).ProvideValue());
        Width = 960;
        Height = 680;
        var view = new HelpView { DataContext = _vm };
        view.FillWindow();
        Content = view;
        _vm.ActivityNoted += () => ActivityNoted?.Invoke();
        AddHandler(PointerPressedEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyDownEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerWheelChangedEvent, OnActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        Closed += (_, _) => Current = null;
    }

    private static void OnActivity(object? sender, RoutedEventArgs e) => ActivityNoted?.Invoke();

    public static void Show(string? topic, string? section)
    {
        Current ??= new HelpWindow();
        Current._vm.Show(topic, section);
        Current.Show();
        Current.Activate();
    }
}
