using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using I18Next.Net.Backends;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Läuft für sich, nach allen parallelen Klassen: Vier Tests schalten kurz die gemeinsame Sprache der App auf die Prüfsprache um.
/// Parallel laufende Tests, die Meldungstexte vergleichen (Bondrucker), sahen sonst die Prüfsprache und wurden rot.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class LanguageAlone
{
    public const string Name = "LanguageAlone";
}

/// <summary>Mehrsprachigkeit nach ADR 0112: Katalog, erzeugte Wörterbücher, Übersetzer und Sprachwechsel zur Laufzeit.</summary>
[Collection(LanguageAlone.Name)]
public sealed partial class LocalizationTests
{
    private static readonly string Catalog = Path.Combine(ArchitectureScan.RepoRoot, "i18n", "de.json");
    private static readonly string Dictionaries = Path.Combine(ArchitectureScan.RepoRoot, "i18n", "de");

    [Fact]
    public void Erzeugte_Woerterbuecher_passen_zum_Katalog_und_jeder_Eintrag_hat_Text_Hinweis_Bereich_und_Pflicht()
    {
        using var catalog = JsonDocument.Parse(File.ReadAllText(Catalog));
        var expected = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in catalog.RootElement.EnumerateObject())
        {
            Assert.Equal(["area", "mandatory", "note", "text"], entry.Value.EnumerateObject().Select(f => f.Name).Order(StringComparer.Ordinal));
            Assert.Equal(JsonValueKind.String, entry.Value.GetProperty("note").ValueKind);
            Assert.Contains(entry.Value.GetProperty("mandatory").ValueKind, new[] { JsonValueKind.True, JsonValueKind.False });
            expected[entry.Name] = entry.Value.GetProperty("text").GetString()!;
        }

        var generated = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.GetFiles(Dictionaries, "*.json"))
        {
            using var dictionary = JsonDocument.Parse(File.ReadAllText(file));
            Flatten(dictionary.RootElement, Path.GetFileNameWithoutExtension(file), generated);
        }

        Assert.Equal(expected.OrderBy(e => e.Key, StringComparer.Ordinal), generated.OrderBy(e => e.Key, StringComparer.Ordinal));
    }

    [Fact]
    public void Jeder_Schluessel_in_AXAML_steht_im_Katalog()
    {
        using var catalog = JsonDocument.Parse(File.ReadAllText(Catalog));
        var keys = catalog.RootElement.EnumerateObject().Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        var used = Directory.GetFiles(Path.Combine(ArchitectureScan.RepoRoot, "src", "AispaStudio.Desktop"), "*.axaml", SearchOption.AllDirectories)
            .SelectMany(file => LocKey().Matches(File.ReadAllText(file)).Select(m => (File: Path.GetFileName(file), Key: m.Groups[1].Value)))
            .ToList();

        Assert.Contains(used, u => u.File == "LoginView.axaml");
        Assert.DoesNotContain(used, u => !keys.Contains(u.Key));
    }

    [Fact]
    public void Uebersetzer_setzt_Platzhalter_und_Mehrzahl_ein_und_faellt_nie_auf_leer_oder_den_Schluessel_zurueck()
    {
        var backend = new InMemoryBackend();
        backend.AddTranslations("de", "test", new Dictionary<string, string>
        {
            ["visits_one"] = "{{count}} Besuch bei {{name}}",
            ["visits_other"] = "{{count}} Besuche bei {{name}}",
            ["empty"] = "",
        });
        var translator = new I18NextTranslator(backend);

        Assert.Equal("1 Besuch bei Müller & Co", translator.Translate("test.visits", new { count = 1, name = "Müller & Co" }));
        Assert.Equal("4 Besuche bei Eva", translator.Translate("test:visits", new { count = 4, name = "Eva" }));
        translator.ChangeLanguage("en");
        Assert.Equal("4 Besuche bei Eva", translator.Translate("test.visits", new { count = 4, name = "Eva" }));
        Assert.Equal(I18NextTranslator.MissingText, translator.Translate("test.empty"));
        Assert.Equal(I18NextTranslator.MissingText, translator.Translate("test.unknown"));
    }

    [Fact]
    public async Task ViewModel_Texte_mit_Platzhalter_folgen_dem_Sprachwechsel()
    {
        var translator = new I18NextTranslator();
        var login = new LoginViewModel(new StubApi().On("GET /api/system/modules", new SystemModules(true, false, false, false, false, false, false, false))
            .On("GET /api/auth/standalone/setup", new StandaloneSetupState(true)).Client(), _ => Task.CompletedTask, translator);
        await login.LoadAsync();
        Assert.Equal("Schritt 1 von 3", login.SetupStepText);
        var changed = new List<string?>();
        login.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        translator.ChangeLanguage(I18NextTranslator.PseudoLanguage);

        Assert.Contains(nameof(LoginViewModel.SetupStepText), changed);
        Assert.NotEqual("Schritt 1 von 3", login.SetupStepText);
        Assert.Contains("1", login.SetupStepText, StringComparison.Ordinal);
        Assert.Contains("3", login.SetupStepText, StringComparison.Ordinal);
    }

    [Fact]
    public void Texte_der_Einrichtung_folgen_dem_Sprachwechsel_und_bilden_die_Mehrzahl_ueber_count()
    {
        var translator = new I18NextTranslator();
        var wizard = new SetupWizardViewModel(new StubApi().Client(), new ToastState(TimeProvider.System), translator: translator);
        var before = wizard.StepText;
        var changed = new List<string?>();
        wizard.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.Equal("3 Behandlungen angelegt, 0 übersprungen.", translator.Translate(TextKeys.Keys.Setup.Treatments.Applied, new { count = 3, skipped = 0 }));
        translator.ChangeLanguage(I18NextTranslator.PseudoLanguage);

        Assert.Contains(nameof(SetupWizardViewModel.StepText), changed);
        Assert.NotEqual(before, wizard.StepText);
    }

    [Fact]
    public void Navigation_folgt_dem_Sprachwechsel_und_behaelt_ihre_Kennungen_fuer_Hilfe_und_KI()
    {
        var translator = new I18NextTranslator();
        using var shell = new ShellViewModel(new StubApi().Client(), TestData.Owner(), null, TimeProvider.System,
            new ThemeController(new MemorySettingsStore()), "", () => Task.CompletedTask, translator: translator);
        var devices = shell.Pages.Single(p => p.Key == "geraete");
        var german = Translations.German.Translate(TextKeys.Keys.Shell.Nav.Devices);
        Assert.Equal(german, devices.Title);
        var changed = new List<string?>();
        devices.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        translator.ChangeLanguage(I18NextTranslator.PseudoLanguage);

        Assert.Contains(nameof(NavItem.Title), changed);
        Assert.NotEqual(german, devices.Title);
        Assert.Equal(["kalender", "kunden", "verlauf", "anfragen", "kassa", "geraete", "verwaltung", "hilfe"], shell.Pages.Select(p => p.Key));
    }

    [Fact]
    public Task Anmeldemaske_folgt_dem_Wechsel_zur_Pseudosprache_in_Text_Tooltip_und_Name_fuer_Screenreader() => ViewTests.Session.Dispatch(() =>
    {
        var login = new LoginViewModel(new StubApi().Client(), _ => Task.CompletedTask);
        var view = new LoginView { DataContext = login };
        var named = new TextBlock();
        named.Bind(AutomationProperties.NameProperty, new TExtension("login.code.title").ProvideValue());
        var window = new Window { Content = new StackPanel { Children = { view, named } } };
        window.Show();
        var welcome = view.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "Willkommen");
        var owner = view.GetVisualDescendants().OfType<Button>().Single(b => ToolTip.GetTip(b) as string == "Alle Seiten samt Stammdaten");
        Assert.Equal("Diesen PC verbinden", AutomationProperties.GetName(named));
        try
        {
            Translations.Current.ChangeLanguage(I18NextTranslator.PseudoLanguage);

            Assert.NotEqual("Willkommen", welcome.Text);
            Assert.False(string.IsNullOrEmpty(welcome.Text));
            Assert.NotEqual("Alle Seiten samt Stammdaten", ToolTip.GetTip(owner) as string);
            Assert.NotEqual("Diesen PC verbinden", AutomationProperties.GetName(named));
        }
        finally
        {
            Translations.Current.ChangeLanguage(I18NextTranslator.DefaultLanguage);
            window.Close();
        }

        Assert.Equal("Willkommen", welcome.Text);
        return true;
    }, CancellationToken.None);

    // Alle Masken und Steuerelemente mit Katalogtexten (T-207): jede AXAML-Datei mit „{loc:T“, aufgelöst über ihren x:Class.
    public static TheoryData<Type> UmgestellteMasken() =>
        [.. LocalizedViewTypes().OrderBy(t => t.Name, StringComparer.Ordinal)];

    private static readonly string[] Languages = [I18NextTranslator.DefaultLanguage, I18NextTranslator.PseudoLanguage];

    private static readonly string[] MaskFolders = ["Views", "Controls"];

    private static IEnumerable<Type> LocalizedViewTypes()
    {
        var app = Path.Combine(ArchitectureScan.RepoRoot, "src", "AispaStudio.Desktop");
        foreach (var file in MaskFolders.SelectMany(folder => Directory.GetFiles(Path.Combine(app, folder), "*.axaml")))
        {
            var xaml = File.ReadAllText(file);
            var name = XClass().Match(xaml);
            if (xaml.Contains("{loc:T", StringComparison.Ordinal) && name.Success
                && typeof(StockView).Assembly.GetType(name.Groups[1].Value) is { } type && type.IsAssignableTo(typeof(Control)) && !type.IsAssignableTo(typeof(Window)) && type.GetConstructor(Type.EmptyTypes) is not null)
            {
                yield return type;
            }
        }
    }

    [Theory]
    [MemberData(nameof(UmgestellteMasken))]
    public Task Umgestellte_Maske_zeigt_in_der_Pseudosprache_keinen_festen_Text(Type view) => ViewTests.Session.Dispatch(() =>
    {
        var root = (Control)Activator.CreateInstance(view)!;
        var window = new Window { Content = root };
        window.Show();
        // Ohne DataContext: sichtbar sind genau die Texte, die in der Maske selbst stehen. Inhalte von Datenvorlagen entstehen nicht.
        var german = ShownTexts(root).ToList();
        try
        {
            Translations.Current.ChangeLanguage(I18NextTranslator.PseudoLanguage);

            var unchanged = german.Zip(ShownTexts(root)).Where(pair => pair.First.Text == pair.Second.Text).Select(pair => pair.First)
                .Where(shown => !IsKnownLeftover(shown.Text) && !UntranslatedLiterals.Contains(shown)).Select(shown => shown.Text).ToList();
            Assert.True(unchanged.Count == 0, $"Feste Texte in {view.Name}: {string.Join(" | ", unchanged)}");
        }
        finally
        {
            Translations.Current.ChangeLanguage(I18NextTranslator.DefaultLanguage);
            window.Close();
        }

        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Jede_Maske_mit_Katalogtexten_laedt_ohne_fehlenden_Text_und_ohne_Bindung_als_Text() => ViewTests.Session.Dispatch(() =>
    {
        var problems = new List<string>();
        var types = LocalizedViewTypes().ToList();
        try
        {
            foreach (var type in types)
            {
                var root = (Control)Activator.CreateInstance(type)!;
                var window = new Window { Content = root };
                window.Show();
                foreach (var language in Languages)
                {
                    Translations.Current.ChangeLanguage(language);
                    foreach (var control in root.GetLogicalDescendants().OfType<Control>().Prepend(root))
                    {
                        foreach (var (name, value) in PropertyValues(control).Where(pair => pair.Value is not null))
                        {
                            var text = value is string s ? s : value!.ToString();
                            if (text!.Contains(I18NextTranslator.MissingText, StringComparison.Ordinal) || value is Avalonia.Data.BindingBase)
                            {
                                problems.Add($"{type.Name}.{control.GetType().Name}.{name} ({language}): {text}");
                            }
                        }
                    }
                }

                window.Close();
            }
        }
        finally
        {
            Translations.Current.ChangeLanguage(I18NextTranslator.DefaultLanguage);
        }

        Assert.True(types.Count >= 90, $"Es gibt nur {types.Count} Masken mit Katalogtexten.");
        Assert.True(problems.Count == 0, string.Join('\n', problems));
        return true;
    }, CancellationToken.None);

    // Alle string- und object-Eigenschaften eines Steuerelements samt den angehängten Textwerten. Eine Bindung, die in einer
    // object-Eigenschaft ohne AvaloniaProperty landet, baut durch und zeigt zur Laufzeit nur den Typnamen (Probe T-206).
    private static IEnumerable<(string Name, object? Value)> PropertyValues(Control control)
    {
        foreach (var property in AvaloniaPropertyRegistry.Instance.GetRegistered(control.GetType()).Where(p => p.PropertyType == typeof(string) || p.PropertyType == typeof(object)))
        {
            yield return (property.Name, control.GetValue(property));
        }

        yield return ("ToolTip.Tip", ToolTip.GetTip(control));
        yield return ("AutomationProperties.Name", AutomationProperties.GetName(control));
        yield return ("AutomationProperties.HelpText", AutomationProperties.GetHelpText(control));
        yield return ("DisabledHint.Text", DisabledHint.GetText(control));
        yield return ("OverflowStrip.Header", OverflowStrip.GetHeader(control));
    }

    // Texte eigener Steuerelemente, die im C# unter Controls stehen und noch nicht aus dem Katalog kommen.
    private static readonly string[] ControlTexts =
        ["Hilfe", "Schließen", "Meldung schließen", "Weitere Aktionen", "Speichern", "Speichern (Strg+S)", "Verwerfen", "Verfügbar, sobald etwas geändert ist."];

    private static bool IsKnownLeftover(string text) =>
        ControlTexts.Contains(text) || text.StartsWith("Hilfe zu ", StringComparison.Ordinal);

    private const string ConnectionStringPattern = "Host=…;Database=…;Username=…;Password=…";

    // Wortlaut, der in jeder Sprache gleich bleibt, je Maske genau benannt: Marke, Eingabemuster und die Ereignisnamen des Zahlungsanbieters.
    private static readonly (string View, string Text)[] UntranslatedLiterals =
    [
        ("LoginView", "AISPA Studio"),
        ("BrandPanel", "AISPA Studio"),
        ("SetupDoneView", "AISPA Studio"),
        ("LoginView", "ABCD-EFGH"),
        ("StartupScreen", "AISPA Studio"),
        ("ShellView", "AISPA"),
        ("JoinView", ConnectionStringPattern),
        ("SyncView", ConnectionStringPattern),
        ("PaymentsView", "checkout.session.completed, checkout.session.expired, checkout.session.async_payment_succeeded, checkout.session.async_payment_failed"),
        // Pflichttext auf dem Beleg: Belege folgen nicht der Oberflächensprache (ADR 0112, Punkt 9). Nur die Überschrift der
        // Belegansicht, auch dort, wo eine Maske die Belegansicht einbettet.
        ("ReceiptPaper", ReceiptViewModel.PracticeLabel),
    ];

    [Fact]
    public Task Platzhalter_der_Felder_folgen_dem_Sprachwechsel_und_ein_von_aussen_gesetzter_bleibt() => ViewTests.Session.Dispatch(() =>
    {
        var money = new MoneyField { Example = 50m };
        var date = new DateField();
        var time = new TimeField();
        var own = new MoneyField { PlaceholderText = "Betrag" };
        Assert.Equal(
            ["z. B. 12,50", "z. B. 50,00", "z. B. 15.05.2027", "z. B. 09:30"],
            [new MoneyField().PlaceholderText, money.PlaceholderText, date.PlaceholderText, time.PlaceholderText]);
        try
        {
            Translations.Current.ChangeLanguage(I18NextTranslator.PseudoLanguage);

            var pseudo = Translations.Current.Translate(TextKeys.Keys.Input.Example, new { example = "50,00" });
            Assert.NotEqual("z. B. 50,00", pseudo);
            Assert.Equal(pseudo, money.PlaceholderText);
            Assert.NotEqual("z. B. 15.05.2027", date.PlaceholderText);
            Assert.NotEqual("z. B. 09:30", time.PlaceholderText);
            Assert.Equal("Betrag", own.PlaceholderText);
        }
        finally
        {
            Translations.Current.ChangeLanguage(I18NextTranslator.DefaultLanguage);
        }

        Assert.Equal(("z. B. 50,00", "Betrag"), (money.PlaceholderText, own.PlaceholderText));
        return true;
    }, CancellationToken.None);

    [Fact]
    public void Jeder_Aufruf_eines_Katalogtexts_uebergibt_alle_Werte_die_der_Text_nennt()
    {
        var catalog = JsonElement.Parse(File.ReadAllText(Path.Combine(ArchitectureScan.RepoRoot, "i18n", "de.json")));
        var holes = ArchitectureScan.TextHoles(catalog.EnumerateObject()
            .Where(entry => entry.Value.ValueKind == JsonValueKind.Object && entry.Value.TryGetProperty("text", out _))
            .Select(entry => (entry.Name, entry.Value.GetProperty("text").GetString()!)));
        var files = ArchitectureScan.DesktopSourceFiles().ToList();

        Assert.NotEmpty(files);
        Assert.Equal("", string.Join("\n", files.SelectMany(f => ArchitectureScan.MissingTextValues(Path.GetRelativePath(ArchitectureScan.RepoRoot, f), File.ReadAllText(f), holes))));
        // Die Prüfung kann rot werden: falsch benannter Wert, fehlende Werte; der richtige Aufruf ist kein Verstoß.
        Assert.Single(ArchitectureScan.MissingTextValues("x.cs", "Error = T(TextKeys.Keys.Pos.View.CountedCashError, new { exampel = Money.Input(120.5m) });", holes));
        Assert.Single(ArchitectureScan.MissingTextValues("x.cs", "Error = T(TextKeys.Keys.Pos.View.CountedCashError);", holes));
        Assert.Single(ArchitectureScan.MissingTextValues("x.cs", "Error = T(TextKeys.Keys.Stock.Count.Error5, new { example = StockFormat.Plain(2.5m) });", holes));
        Assert.Empty(ArchitectureScan.MissingTextValues("x.cs", "Error = T(TextKeys.Keys.Stock.Count.Error5, new { name = invalid.Name, example = StockFormat.Plain(2.5m) });", holes));
    }

    [Fact]
    public Task Auf_dem_Beleg_bleiben_Uebungshinweis_und_UID_Zeile_auch_in_anderer_Oberflaechensprache_deutsch() => ViewTests.Session.Dispatch(() =>
    {
        var translator = new I18NextTranslator();
        translator.ChangeLanguage(I18NextTranslator.PseudoLanguage);
        try
        {
            Translations.Current.ChangeLanguage(I18NextTranslator.PseudoLanguage);

            var paper = new ReceiptViewModel(SpaSample.Receipt() with { IsPractice = true, Company = new LocationCompany(null, "ATU99999999", null, null) },
                TimeZoneInfo.Utc, FiscalCountry.AT, translator: translator);

            Assert.Equal("ÜBUNGSKASSA – kein gültiger Beleg", ReceiptViewModel.PracticeLabel);
            Assert.Equal(["UID ATU99999999"], paper.CompanyLines);
        }
        finally
        {
            Translations.Current.ChangeLanguage(I18NextTranslator.DefaultLanguage);
        }

        return true;
    }, CancellationToken.None);

    // Die Kennzeichen stehen am Termin in einem Kreis (1 Zeichen) oder einer schmalen Pille; längere Übersetzungen verdrängen den Namen.
    [Fact]
    public void Kurze_Kennzeichen_am_Termin_halten_in_jeder_Sprache_ihre_Hoechstlaenge()
    {
        var files = Directory.GetDirectories(Path.Combine(ArchitectureScan.RepoRoot, "i18n")).Select(language => Path.Combine(language, "calendar.json"))
            .Where(File.Exists).ToList();

        Assert.Contains(Path.Combine(Dictionaries, "calendar.json"), files);
        foreach (var file in files)
        {
            using var dictionary = JsonDocument.Parse(File.ReadAllText(file));
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            Flatten(dictionary.RootElement, "calendar", texts);
            int Length(string key) => new StringInfo(texts[key]).LengthInTextElements;

            Assert.InRange(Length(TextKeys.Keys.Calendar.DayLayout.Symbol.DoNotBook.Replace(':', '.')), 1, 4);
            Assert.InRange(Length(TextKeys.Keys.Calendar.DayLayout.Symbol.Fixed.Replace(':', '.')), 1, 4);
            // Wie GuestFlag.IsWide: nur ein einzelnes char bleibt im Kreis.
            Assert.Equal(1, texts[TextKeys.Keys.Calendar.DayLayout.Symbol.InformManagement.Replace(':', '.')].Length);
        }
    }

    // Dieselben Eigenschaften wie in der Sperre (ArchitectureScan.Texts.cs), in fester Reihenfolge über den logischen Baum.
    // Owner ist die Maske, für die eine Ausnahme gilt: Texte der eingebetteten Belegansicht gehören ihr, nicht der äußeren Maske.
    private static IEnumerable<(string Owner, string Text)> ShownTexts(Control root)
    {
        string[] names = ["Text", "Content", "Header", "Title", "PlaceholderText", "Watermark", "Label", "Description", "Message", "Hint", "Subtitle", "ActionText", "Help", "DeactivateText", "DeleteText", "CloseTip", "AddText"];
        foreach (var control in root.GetLogicalDescendants().OfType<Control>().Prepend(root))
        {
            var values = names.Select(name => control.GetType().GetProperties().FirstOrDefault(p => p.Name == name)?.GetValue(control))
                .Append(ToolTip.GetTip(control)).Append(AutomationProperties.GetName(control)).Append(AutomationProperties.GetHelpText(control)).Append(DisabledHint.GetText(control)).Append(OverflowStrip.GetHeader(control));
            foreach (var text in values.OfType<string>().Where(v => ThreeLetters().IsMatch(v)))
            {
                yield return (control.FindLogicalAncestorOfType<ReceiptPaper>(includeSelf: true) is null ? root.GetType().Name : nameof(ReceiptPaper), text);
            }
        }
    }

    private static void Flatten(JsonElement node, string prefix, Dictionary<string, string> into)
    {
        foreach (var child in node.EnumerateObject())
        {
            var key = $"{prefix}.{child.Name}";
            if (child.Value.ValueKind == JsonValueKind.Object)
            {
                Flatten(child.Value, key, into);
            }
            else
            {
                into[key] = child.Value.GetString()!;
            }
        }
    }

    [GeneratedRegex(@"\{loc:T\s+([^}\s]+)\s*\}")]
    private static partial Regex LocKey();

    [GeneratedRegex(@"x:Class=""([^""]+)""")]
    private static partial Regex XClass();

    [GeneratedRegex(@"\p{L}{3}")]
    private static partial Regex ThreeLetters();
}
