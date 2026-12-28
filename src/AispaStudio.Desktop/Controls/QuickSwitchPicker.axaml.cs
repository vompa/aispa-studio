using System.Collections;
using System.Globalization;
using System.Windows.Input;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Personenwahl an Anmeldung und Sperre (Design-Brief 5.37): Kacheln in zwei Spalten. Das Control lädt nicht selbst und weiß nicht, was die Wahl auslöst; Personen,
/// Zustand der Liste (lädt, leer, Fehler) und Befehle kommen von außen.
/// Die Kacheln sind eine Gruppe mit einem Tab-Stopp: Pfeile, Pos1, Ende und ein Anfangsbuchstabe bewegen nur den Fokus (kein Umlauf), Enter, Leertaste oder Klick wählen.
/// Eine Markierung bleibt nicht stehen: Nach der Wahl folgt der Schritt „PIN“.
/// </summary>
public partial class QuickSwitchPicker : UserControl
{
    public static readonly StyledProperty<IEnumerable?> PeopleProperty = AvaloniaProperty.Register<QuickSwitchPicker, IEnumerable?>(nameof(People));

    public static readonly StyledProperty<ICommand?> ChooseCommandProperty = AvaloniaProperty.Register<QuickSwitchPicker, ICommand?>(nameof(ChooseCommand));

    public static readonly StyledProperty<string?> EmptyTextProperty = AvaloniaProperty.Register<QuickSwitchPicker, string?>(nameof(EmptyText));

    public static readonly StyledProperty<bool> IsLoadingProperty = AvaloniaProperty.Register<QuickSwitchPicker, bool>(nameof(IsLoading));

    public static readonly StyledProperty<bool> IsLoadingShownProperty = AvaloniaProperty.Register<QuickSwitchPicker, bool>(nameof(IsLoadingShown));

    public static readonly StyledProperty<string?> LoadErrorProperty = AvaloniaProperty.Register<QuickSwitchPicker, string?>(nameof(LoadError));

    public static readonly StyledProperty<ICommand?> RetryCommandProperty = AvaloniaProperty.Register<QuickSwitchPicker, ICommand?>(nameof(RetryCommand));

    public QuickSwitchPicker()
    {
        InitializeComponent();
        PeopleList.AddHandler(KeyDownEvent, OnListKey, RoutingStrategies.Tunnel);
        PeopleList.SelectionChanged += OnListSelectionChanged;
        PeopleList.PropertyChanged += (_, e) =>
        {
            if (e.Property == ItemsControl.ItemCountProperty)
            {
                ShowState();
            }
        };
        ShowState();
    }

    public IEnumerable? People
    {
        get => GetValue(PeopleProperty);
        set => SetValue(PeopleProperty, value);
    }

    /// <summary>Bekommt die gewählte <see cref="QuickSwitchChoice"/>.</summary>
    public ICommand? ChooseCommand
    {
        get => GetValue(ChooseCommandProperty);
        set => SetValue(ChooseCommandProperty, value);
    }

    /// <summary>Steht an Stelle der Kacheln, wenn <see cref="People"/> leer ist.</summary>
    public string? EmptyText
    {
        get => GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    /// <summary>Die Personen sind noch unterwegs; geht dem leeren Zustand vor.</summary>
    public bool IsLoading
    {
        get => GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    /// <summary>Das Laden dauert spürbar: Erst jetzt steht es da, vorher bleibt die Stelle leer.</summary>
    public bool IsLoadingShown
    {
        get => GetValue(IsLoadingShownProperty);
        set => SetValue(IsLoadingShownProperty, value);
    }

    /// <summary>Warum die Personen fehlen; geht dem leeren Zustand vor und bietet <see cref="RetryCommand"/> an.</summary>
    public string? LoadError
    {
        get => GetValue(LoadErrorProperty);
        set => SetValue(LoadErrorProperty, value);
    }

    public ICommand? RetryCommand
    {
        get => GetValue(RetryCommandProperty);
        set => SetValue(RetryCommandProperty, value);
    }

    /// <summary>Fokus auf <paramref name="start"/>, sonst auf die erste Person, die nicht gesperrt ist; <c>false</c>, wenn keine zu sehen ist.</summary>
    public bool FocusPeople(QuickSwitchChoice? start = null)
    {
        var people = PeopleList.Items.OfType<QuickSwitchChoice>().ToList();
        var index = start is null ? -1 : people.IndexOf(start);
        return FocusPerson(index >= 0 ? index : Math.Max(0, people.FindIndex(p => !p.IsLocked)), NavigationMethod.Unspecified);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsLoadingProperty || change.Property == IsLoadingShownProperty || change.Property == LoadErrorProperty)
        {
            ShowState();
        }
    }

    private void ShowState()
    {
        var failed = !IsLoading && LoadError is not null;
        var ready = !IsLoading && !failed;
        // Der Bereich steht schon da, bevor der Text kommt: Nur so sagt ein Screenreader ihn an.
        LoadingArea.IsVisible = IsLoading;
        LoadingText.Text = IsLoadingShown ? Translations.Current.Translate(TextKeys.Keys.Controls.QuickSwitchPicker.Loading) : null;
        LoadErrorBar.IsVisible = failed;
        EmptyNote.IsVisible = ready && PeopleList.ItemCount == 0;
        PeopleList.IsVisible = ready && PeopleList.ItemCount > 0;
    }

    /// <summary>Klick und Sprachausgabe wählen über die Liste. Die Markierung geht gleich wieder weg, damit dieselbe Person sich nach dem Weg zurück noch einmal wählen lässt.</summary>
    private void OnListSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (PeopleList.SelectedItem is QuickSwitchChoice person)
        {
            Dispatcher.UIThread.Post(() => PeopleList.SelectedItem = null);
            Choose(person);
        }
    }

    private void Choose(QuickSwitchChoice person)
    {
        if (ChooseCommand is { } command && command.CanExecute(person))
        {
            command.Execute(person);
        }
    }

    private void OnListKey(object? sender, KeyEventArgs e)
    {
        var index = PeopleList.IndexFromContainer((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) ?? new Control());
        if (index < 0 || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift))
        {
            return;
        }

        var columns = (PeopleList.ItemsPanelRoot as TileGrid)?.Columns ?? 1;
        int? target = e.Key switch
        {
            Key.Left => index - 1,
            Key.Right => index + 1,
            Key.Up => index - columns,
            Key.Down => index + columns,
            Key.Home => 0,
            Key.End => PeopleList.ItemCount - 1,
            _ => InitialOf(e) is { } initial ? NextWithInitial(index, initial) : null,
        };
        if (target is { } next)
        {
            // Am Rand bleibt der Fokus stehen; die Taste gehört der Gruppe.
            e.Handled = true;
            FocusPerson(next, NavigationMethod.Directional);
        }
        else if (e.Key is Key.Enter or Key.Space && PeopleList.Items[index] is QuickSwitchChoice person)
        {
            e.Handled = true;
            Choose(person);
        }
    }

    /// <summary>Der Buchstabe einer Taste nach der Tastaturbelegung (auch Umlaute), sonst null.</summary>
    internal static string? InitialOf(KeyEventArgs e) =>
        e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift && e.KeySymbol is { Length: 1 } symbol && char.IsLetter(symbol[0]) ? symbol : null;

    /// <summary>Die nächste Person mit diesem Anfang, nach der letzten wieder die erste; ohne Treffer bleibt der Fokus stehen.</summary>
    private int NextWithInitial(int from, string initial)
    {
        for (var step = 1; step <= PeopleList.ItemCount; step++)
        {
            var index = (from + step) % PeopleList.ItemCount;
            if (PeopleList.Items[index] is QuickSwitchChoice person
                && CultureInfo.CurrentCulture.CompareInfo.IsPrefix(person.Name, initial, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace))
            {
                return index;
            }
        }

        return from;
    }

    private bool FocusPerson(int index, NavigationMethod method) => PeopleList.ContainerFromIndex(index)?.Focus(method) == true;
}
