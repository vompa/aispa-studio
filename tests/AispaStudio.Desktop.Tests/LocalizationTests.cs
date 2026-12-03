using System.Text.Json;
using System.Text.RegularExpressions;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using I18Next.Net.Backends;

namespace AispaStudio.Desktop.Tests;

/// <summary>Mehrsprachigkeit nach ADR 0112: Katalog, erzeugte Wörterbücher, Übersetzer und Sprachwechsel zur Laufzeit.</summary>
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
}
