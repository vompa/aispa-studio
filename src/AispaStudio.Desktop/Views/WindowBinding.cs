using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Views;

/// <summary>Ein Windows-Adapter, den <see cref="WindowBinding"/> selbst gesetzt hat; von außen gesetzte Adapter haben keinen Besitzer und bleiben.</summary>
internal interface IWindowDefault
{
    WindowOwner? Owner { get; }
}

/// <summary>Für wen und an welchem Fenster ein Adapter gesetzt wurde, und ob die Sitzung von damals noch läuft.</summary>
internal sealed class WindowOwner(object model, TopLevel window)
{
    private readonly MainViewModel? _main = window.DataContext as MainViewModel;
    private readonly ShellViewModel? _shell = (window.DataContext as MainViewModel)?.Content as ShellViewModel;

    public object Model { get; } = model;

    public TopLevel Window { get; } = window;

    // Navigation wechselt nur die Seite. Beim Abmelden oder Serverwechsel gibt Main die Shell frei.
    // Das Protokoll der Startseite hat keine Shell: es gilt, solange es offen ist.
    public bool IsCurrent => ReferenceEquals(Window.DataContext as MainViewModel, _main)
        && (_main is null || ReferenceEquals(_main.StartupLog, Model) || _shell is not null && ReferenceEquals(_main.Content, _shell));
}

/// <summary>
/// Die eine Regel für Datei-Dialoge, Zwischenablage und Links: Das ViewModel lebt länger als die Ansicht, deshalb hängt der Adapter am Fenster, nicht an der Ansicht (T-252).
/// </summary>
internal static class WindowBinding
{
    /// <summary>Ruft <paramref name="bind"/>, sobald die Ansicht in einem Fenster steht, und bei jedem neuen DataContext darin.</summary>
    public static void Follow(Control view, Action<TopLevel> bind)
    {
        void Run()
        {
            if (TopLevel.GetTopLevel(view) is { } window)
            {
                bind(window);
            }
        }

        view.AttachedToVisualTree += (_, _) => Run();
        view.DataContextChanged += (_, _) => Run();
    }

    /// <summary>Zeigt einen Dateidialog von Windows; solange er offen ist, sperrt die App nicht und meldet nicht ab.</summary>
    public static Task<T> WhileFileDialogOpenAsync<T>(this TopLevel? window, Func<Task<T>> dialog) =>
        window?.DataContext is MainViewModel main ? main.WhileFileDialogOpenAsync(dialog) : dialog();

    /// <summary>Setzt einen Adapter, wenn noch keiner da ist oder der selbst gesetzte an einem anderen Fenster hängt.</summary>
    public static void Bind<T>(T? current, object model, TopLevel window, Func<WindowOwner, T> create, Action<T> set)
        where T : class
    {
        if (current is null || current is IWindowDefault { Owner: { } owner } && owner.Model == model && owner.Window != window)
        {
            set(create(new WindowOwner(model, window)));
        }
    }
}
