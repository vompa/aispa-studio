using AispaStudio.Desktop.Controls;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Tag-Picker (Design-Brief 5.26, T-488): gewählte Werte als Tags im Feld, Tippfeld dahinter, Liste der übrigen Werte darunter.</summary>
public sealed class TagPickerTests
{
    private static readonly string[] Languages = ["Isländisch", "Englisch", "Italienisch", "Französisch", "Slowakisch", "Slowenisch"];

    private sealed class Option(string label, bool isSelected = false) : ITagOption
    {
        public string Label { get; } = label;

        public bool IsSelected { get; set; } = isSelected;
    }

    private sealed record Stage(Window Window, TagPicker Picker, TextBox Input, IReadOnlyList<Option> Options)
    {
        /// <summary>Die Tags in ihrer Reihenfolge im Feld, gelesen an den Namen der Kreuze.</summary>
        public List<string> RemoveNames => [.. RemoveButtons.Select(b => AutomationProperties.GetName(b) ?? "")];

        public IEnumerable<Button> RemoveButtons => Picker.GetVisualDescendants().OfType<Button>();

        /// <summary>Die Einträge der Liste; sie liegt im Test in der Überlagerung des Hauptfensters und ist vom Feld aus nur über den logischen Baum zu erreichen.</summary>
        public List<string> Listed => [.. Popup.Child!.GetLogicalDescendants().OfType<HighlightedText>().Select(t => string.Concat(t.Segments!.Select(s => s.Text)))];

        /// <summary>Die Zeilen der Liste in ihrer Reihenfolge.</summary>
        public List<Border> Rows => [.. Popup.Child!.GetLogicalDescendants().OfType<Border>().Where(b => b.Classes.Contains(TagPicker.OptionClass))];

        /// <summary>Je Eintrag der hervorgehobene Teil.</summary>
        public List<string> Highlighted => [.. Popup.Child!.GetLogicalDescendants().OfType<HighlightedText>().Select(t => string.Concat(t.Segments!.Where(s => s.IsMatch).Select(s => s.Text)))];

        public Popup Popup => Picker.GetVisualDescendants().OfType<Popup>().Single();

        /// <summary>Der Fokusrahmen um das ganze Feld (Brief 4.5).</summary>
        public Border FocusRing => Picker.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_FocusRing");

        public Option this[string label] => Options.Single(o => o.Label == label);

        /// <summary>Lage des Feldes im Fenster.</summary>
        public Rect Field => InWindow(Picker);

        /// <summary>Lage der offenen Liste im Fenster, mit Rahmen.</summary>
        public Rect List => InWindow(Popup.Child!);

        private Rect InWindow(Visual visual) => new(visual.TranslatePoint(default, Window)!.Value, visual.Bounds.Size);

        public async Task Type(string text)
        {
            Window.KeyTextInput(text);
            await Pump();
        }

        public async Task Press(PhysicalKey key)
        {
            Window.KeyPressQwerty(key, RawInputModifiers.None);
            await Pump();
        }

        /// <summary>Echter Mausklick in die Mitte des Elements.</summary>
        public async Task Click(Visual target, MouseButton button = MouseButton.Left)
        {
            var at = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), Window)!.Value;
            Window.MouseDown(at, button);
            Window.MouseUp(at, button);
            await Pump();
            await Pump();
        }
    }

    private static async Task Pump()
    {
        for (var i = 0; i < 5; i++)
        {
            await Task.Delay(1);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    /// <summary>Feld mit sechs Sprachen in einem Fenster, der Fokus steht im Tippfeld. „Isländisch“ steht vorn und enthält „sl“ nur in der Wortmitte.</summary>
    private static Task<Stage> ShowAsync(params string[] selected) => ShowAtAsync(24, selected);

    /// <summary>Wie <see cref="ShowAsync"/>, das Feld beginnt <paramref name="top"/> unter dem oberen Rand des 560 hohen Fensters.</summary>
    private static Task<Stage> ShowAtAsync(double top, params string[] selected) =>
        ShowInAsync(picker => new StackPanel { Margin = new Thickness(24, top, 24, 0), Width = 320, Children = { picker } }, selected);

    /// <summary>Wie <see cref="ShowAsync"/>, den Inhalt des Fensters um das Feld baut <paramref name="content"/>.</summary>
    private static async Task<Stage> ShowInAsync(Func<TagPicker, Control> content, params string[] selected)
    {
        Option[] options = [.. Languages.Select(l => new Option(l, selected.Contains(l)))];
        var picker = new TagPicker { Options = options, RemoveNameFormat = "{0} entfernen", NoMatchFormat = "Keine Sprache mit „{0}“." };
        var window = new Window { Width = 400, Height = 560, Content = content(picker) };
        window.Show();
        await Pump();
        var input = picker.GetVisualDescendants().OfType<TextBox>().Single();
        input.Focus(NavigationMethod.Tab);
        await Pump();
        return new Stage(window, picker, input, options);
    }

    private static Task<bool> OnUi(Func<Task> body) => ViewTests.Session.Dispatch(async () =>
    {
        await body();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Tippen_filtert_mit_dem_Wortanfang_zuerst_und_Enter_waehlt_den_ersten_Treffer_die_Liste_bleibt_offen() => OnUi(async () =>
    {
        var stage = await ShowAsync("Englisch");

        await stage.Type("sl");

        Assert.True(stage.Picker.IsDropDownOpen);
        Assert.Equal(["Slowakisch", "Slowenisch", "Isländisch"], stage.Listed);

        await stage.Press(PhysicalKey.Enter);

        Assert.True(stage["Slowakisch"].IsSelected);
        Assert.False(stage["Slowenisch"].IsSelected);
        Assert.Equal(["Englisch entfernen", "Slowakisch entfernen"], stage.RemoveNames);
        Assert.Equal("", stage.Input.Text ?? "");
        Assert.True(stage.Picker.IsDropDownOpen);
        Assert.True(stage.Popup.IsOpen);
        stage.Window.Close();
    });

    [Fact]
    public Task Ruecktaste_im_leeren_Tippfeld_entfernt_das_zuletzt_gewaehlte_Tag() => OnUi(async () =>
    {
        // „Englisch“ steht in der Liste der Werte vor „Italienisch“, wird aber später gewählt.
        var stage = await ShowAsync("Italienisch");
        await stage.Type("eng");
        await stage.Press(PhysicalKey.Enter);
        Assert.Equal(["Italienisch entfernen", "Englisch entfernen"], stage.RemoveNames);

        await stage.Press(PhysicalKey.Backspace);

        Assert.False(stage["Englisch"].IsSelected);
        Assert.True(stage["Italienisch"].IsSelected);
        Assert.Equal(["Italienisch entfernen"], stage.RemoveNames);

        // Mit Text im Tippfeld löscht die Rücktaste ein Zeichen, kein Tag.
        await stage.Type("fr");
        await stage.Press(PhysicalKey.Backspace);

        Assert.Equal("f", stage.Input.Text);
        Assert.True(stage["Italienisch"].IsSelected);
        stage.Window.Close();
    });

    [Fact]
    public Task Esc_schliesst_nur_die_Liste_und_leert_die_Eingabe_das_zweite_Esc_gehoert_der_Maske() => OnUi(async () =>
    {
        var stage = await ShowAsync("Englisch");
        var escapesForTheMask = 0;
        stage.Window.AddHandler(InputElement.KeyDownEvent, (_, e) => escapesForTheMask += e is { Key: Key.Escape, Handled: false } ? 1 : 0, RoutingStrategies.Bubble, handledEventsToo: true);

        // Offene Liste ohne Eingabe: Eine Maske, die Esc vor dem Feld abfängt, fragt das Feld und lässt ihm die Taste.
        await stage.Press(PhysicalKey.ArrowDown);
        Assert.True(stage.Picker.IsDropDownOpen);
        Assert.True(FieldBehaviors.HasPendingChange(stage.Input));

        await stage.Type("sl");
        await stage.Press(PhysicalKey.Escape);

        Assert.False(stage.Picker.IsDropDownOpen);
        Assert.False(stage.Popup.IsOpen);
        Assert.Equal("", stage.Input.Text ?? "");
        Assert.Equal(["Englisch entfernen"], stage.RemoveNames);
        Assert.Equal(0, escapesForTheMask);
        Assert.False(FieldBehaviors.HasPendingChange(stage.Input));

        await stage.Press(PhysicalKey.Escape);

        Assert.Equal(1, escapesForTheMask);
        stage.Window.Close();
    });

    [Fact]
    public Task Kreuz_am_Tag_entfernt_den_Wert_und_traegt_dessen_Namen() => OnUi(async () =>
    {
        var stage = await ShowAsync("Englisch", "Italienisch");
        Assert.Equal(["Englisch entfernen", "Italienisch entfernen"], stage.RemoveNames);

        var cross = stage.RemoveButtons.First();
        // Klickfläche 24 × 24 (Zielgröße), das Tag bleibt 24 hoch.
        Assert.Equal(new Size(24, 24), cross.Bounds.Size);
        Assert.Equal(24, cross.FindAncestorOfType<Border>()!.Bounds.Height);
        await stage.Click(cross);

        Assert.False(stage["Englisch"].IsSelected);
        Assert.True(stage["Italienisch"].IsSelected);
        Assert.Equal(["Italienisch entfernen"], stage.RemoveNames);
        // Ein Tab-Halt für das ganze Feld: Das Kreuz ist mit Tab nicht erreichbar.
        Assert.All(stage.RemoveButtons, b => Assert.False(b.IsTabStop));

        // Schriftstufe „Sehr groß“ (Mindesthöhe 42): Der Pfeil steht auf Höhe der Tag-Zeile, nicht darüber.
        stage.Window.Resources["ControlMinHeight"] = 42d;
        await Pump();
        double MiddleOf(Visual part) => part.TranslatePoint(new Point(0, part.Bounds.Height / 2), stage.Window)!.Value.Y;
        Assert.Equal(42, stage.Field.Height);
        Assert.Equal(MiddleOf(stage.RemoveButtons.Single()), MiddleOf(stage.Picker.GetVisualDescendants().OfType<PathIcon>().Single()), 0.5);

        // Deaktiviert: Deckkraft 0,5 einmal am ganzen Feld, Tippfeld und Kreuz legen keine zweite darüber.
        stage.Picker.IsEnabled = false;
        await Pump();
        Assert.Equal(0.5, stage.Picker.Opacity);
        Assert.All(stage.Input.GetSelfAndVisualAncestors().TakeWhile(v => v != stage.Picker), v => Assert.Equal(1, v.Opacity));
        Assert.All(stage.RemoveButtons.Single().GetVisualDescendants().Prepend(stage.RemoveButtons.Single()), v => Assert.Equal(1, v.Opacity));
        stage.Window.Close();
    });

    [Fact]
    public Task Gewaehlte_Werte_fehlen_in_der_Liste_und_stehen_nach_dem_Entfernen_wieder_darin() => OnUi(async () =>
    {
        var stage = await ShowAsync("Englisch", "Slowenisch");

        await stage.Press(PhysicalKey.ArrowDown);

        Assert.Equal(["Isländisch", "Italienisch", "Französisch", "Slowakisch"], stage.Listed);
        // Die Einträge stehen in fg wie die der Aufklappliste, nicht in der Farbe der Fluent-Vorlage.
        Assert.True(stage.Window.TryFindResource("FgBrush", stage.Window.ActualThemeVariant, out var fg));
        var entry = stage.Popup.Child!.GetLogicalDescendants().OfType<HighlightedText>().First();
        Assert.Equal(((ISolidColorBrush)fg!).Color, ((ISolidColorBrush)entry.Foreground!).Color);

        // Ohne Eingabe ist nichts markiert: Der erste Pfeil nach unten hat geöffnet, der zweite markiert den ersten Eintrag.
        await stage.Press(PhysicalKey.ArrowDown);
        await stage.Press(PhysicalKey.Enter);

        Assert.True(stage["Isländisch"].IsSelected);
        Assert.Equal(["Italienisch", "Französisch", "Slowakisch"], stage.Listed);

        await stage.Press(PhysicalKey.Backspace);

        Assert.Equal(["Isländisch", "Italienisch", "Französisch", "Slowakisch"], stage.Listed);
        stage.Window.Close();
    });

    [Fact]
    public Task Wenig_Platz_unter_dem_Feld_die_Liste_oeffnet_nach_unten_und_endet_8_vor_dem_Fensterrand_solange_vier_Eintraege_passen() => OnUi(async () =>
    {
        // Feld von 340 bis 374: Darunter bleiben bis zum Rand 186, sechs Einträge brauchen 212, vier brauchen 144.
        var stage = await ShowAtAsync(340);

        await stage.Press(PhysicalKey.ArrowDown);

        Assert.True(stage.Popup.IsOpen);
        Assert.Equal(stage.Field.Bottom + 4, stage.List.Top, 0.5);
        Assert.Equal(stage.Window.ClientSize.Height - 8, stage.List.Bottom, 0.5);
        // Alle sechs stehen in der Liste, die übrigen erreicht die Rollleiste.
        Assert.Equal(Languages, stage.Listed);
        stage.Window.Close();
    });

    [Fact]
    public Task Passen_unter_dem_Feld_keine_vier_Eintraege_klappt_die_Liste_mit_4_Abstand_nach_oben() => OnUi(async () =>
    {
        // Feld von 440 bis 474: Darunter bleiben bis zum Rand 86, vier Einträge brauchen 144.
        var stage = await ShowAtAsync(440);

        await stage.Press(PhysicalKey.ArrowDown);

        Assert.True(stage.Popup.IsOpen);
        Assert.Equal(stage.Field.Top - 4, stage.List.Bottom, 0.5);
        // Oben ist Platz für alle sechs Einträge (212).
        Assert.Equal(212, stage.List.Height, 0.5);
        stage.Window.Close();
    });

    [Fact]
    public Task Rechtsklick_ins_Tippfeld_laesst_die_Eingabe_stehen_und_Einfuegen_per_Maus_wirkt() => OnUi(async () =>
    {
        var stage = await ShowAsync("Englisch");
        await stage.Type("fra");
        await stage.Window.Clipboard!.SetTextAsync("nz");

        await stage.Click(stage.Input, MouseButton.Right);

        Assert.True(stage.Input.ContextFlyout!.IsOpen);
        Assert.Equal("fra", stage.Input.Text);
        Assert.True(stage.Picker.IsDropDownOpen);

        // Ohne Auswahl sind Ausschneiden und Kopieren aus; der letzte Eintrag ist „Einfügen“.
        var paste = stage.Window.GetVisualDescendants().OfType<MenuItem>().Last(m => m.IsEffectivelyEnabled);
        await stage.Click(paste);

        Assert.Equal(5, stage.Input.Text!.Length);
        Assert.Contains("nz", stage.Input.Text);
        Assert.True(stage.Picker.IsDropDownOpen);
        stage.Window.Close();
    });

    [Fact]
    public Task Zerlegter_Umlaut_und_unsichtbare_Zeichen_in_der_Eingabe_filtern_ohne_Fehler() => OnUi(async () =>
    {
        var stage = await ShowAsync();

        // a + U+0308 statt ä: Die Fundstelle „länd“ ist ein Zeichen kürzer als die Eingabe.
        stage.Input.Text = "la\u0308nd";
        await Pump();

        Assert.Equal(["Isländisch"], stage.Listed);
        Assert.Equal(["länd"], stage.Highlighted);

        // Weiches Trennzeichen und Leerzeichen ohne Breite zählen beim Vergleich nicht.
        stage.Input.Text = "isch\u00AD";
        await Pump();

        Assert.Equal(Languages, stage.Listed);

        stage.Input.Text = "nisch\u200B";
        await Pump();

        Assert.Equal(["Italienisch", "Slowenisch"], stage.Listed);
        stage.Window.Close();
    });

    [Fact]
    public Task Offene_Liste_folgt_der_Fenstergroesse_und_schliesst_wenn_die_Seite_rollt() => OnUi(async () =>
    {
        // Feld von 300 bis 334 in einem Rollbereich: Bei 560 Fensterhöhe passt die Liste nach unten.
        ScrollViewer? page = null;
        var stage = await ShowInAsync(picker => page = new ScrollViewer { Content = new StackPanel { Width = 320, Children = { new Border { Height = 300 }, picker, new Border { Height = 900 } } } });
        await stage.Press(PhysicalKey.ArrowDown);
        Assert.Equal(stage.Field.Bottom + 4, stage.List.Top, 0.5);

        // Bei 420 bleiben unter dem Feld 64, vier Einträge brauchen 144: Die Liste klappt nach oben.
        stage.Window.Height = 420;
        await Pump();
        await Pump();

        Assert.True(stage.Popup.IsOpen);
        Assert.Equal(stage.Field.Top - 4, stage.List.Bottom, 0.5);
        Assert.Equal(212, stage.List.Height, 0.5);

        page!.Offset = new Vector(0, 100);
        await Pump();
        await Pump();

        Assert.False(stage.Picker.IsDropDownOpen);
        Assert.False(stage.Popup.IsOpen);
        stage.Window.Close();
    });

    [Fact]
    public Task Mausklick_auf_ein_Kreuz_laesst_Eingabe_und_Liste_stehen_der_Fokus_liegt_ohne_Ring_im_Tippfeld() => OnUi(async () =>
    {
        var stage = await ShowAsync("Englisch", "Italienisch");
        await stage.Type("fra");
        Assert.True(stage.FocusRing.IsVisible);

        await stage.Click(stage.RemoveButtons.First());

        Assert.Equal(["Italienisch entfernen"], stage.RemoveNames);
        Assert.Equal("fra", stage.Input.Text);
        Assert.True(stage.Picker.IsDropDownOpen);
        Assert.True(stage.Popup.IsOpen);
        Assert.True(stage.Input.IsFocused);
        Assert.False(stage.FocusRing.IsVisible);

        // Per Tastatur entfernt (← auf das Tag, Entf) steht der Ring wieder.
        stage.Input.Clear();
        await stage.Press(PhysicalKey.ArrowLeft);
        await stage.Press(PhysicalKey.Delete);

        Assert.Empty(stage.RemoveNames);
        Assert.True(stage.Input.IsFocused);
        Assert.True(stage.FocusRing.IsVisible);
        stage.Window.Close();
    });

    [Fact]
    public Task Bedienungshilfe_das_Feld_meldet_auf_und_zu_die_Zeilen_sind_Listeneintraege_und_der_markierte_ist_gewaehlt() => OnUi(async () =>
    {
        var stage = await ShowAsync();
        AutomationProperties.SetHelpText(stage.Picker, "Mehrere Sprachen wählbar.");
        await Pump();

        Assert.Equal("Mehrere Sprachen wählbar.", ControlAutomationPeer.CreatePeerForElement(stage.Input).GetHelpText());
        var field = ControlAutomationPeer.CreatePeerForElement(stage.Picker).GetProvider<IExpandCollapseProvider>();
        Assert.NotNull(field);
        Assert.Equal(ExpandCollapseState.Collapsed, field.ExpandCollapseState);

        // Der erste Pfeil öffnet, der zweite markiert den ersten Eintrag.
        await stage.Press(PhysicalKey.ArrowDown);
        await stage.Press(PhysicalKey.ArrowDown);

        Assert.Equal(ExpandCollapseState.Expanded, field.ExpandCollapseState);
        var rows = stage.Rows.Select(ControlAutomationPeer.CreatePeerForElement).ToList();
        Assert.All(rows, row => Assert.Equal(AutomationControlType.ListItem, row.GetAutomationControlType()));
        Assert.All(rows, row => Assert.True(row.IsControlElement()));
        Assert.Equal("Isländisch", rows[0].GetName());
        Assert.Equal([true, false, false, false, false, false], rows.Select(row => row.GetProvider<ISelectionItemProvider>()?.IsSelected == true));
        stage.Window.Close();
    });
}
