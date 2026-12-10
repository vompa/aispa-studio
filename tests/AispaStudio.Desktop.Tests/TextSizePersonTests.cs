using System.ComponentModel;
using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>P5 (T-155): die Schriftgröße gilt je Person, wandert mit der Anmeldung und fällt beim Abmelden auf „Wie Windows“ zurück.</summary>
public sealed class TextSizePersonTests
{
    private const string SaveRoute = "PUT /api/auth/me/text-size";

    private sealed class FixedTextScale(double factor) : ISystemTextScale
    {
        public double Factor => factor;
    }

    private static StubApi Api(CurrentUser user, HttpStatusCode save = HttpStatusCode.NoContent) => new StubApi()
        .On("GET /api/system/status", new SystemStatus("1", "Test", DateTimeOffset.UtcNow))
        .On("GET /api/auth/me", user)
        .On("GET /api/locations", new List<LocationDto>())
        .On(SaveRoute, null, save);

    [Fact]
    public async Task Anmeldung_stellt_die_gespeicherte_Stufe_ein_und_Abmelden_stellt_Wie_Windows_wieder_her()
    {
        var typeScale = new TypeScaleController(new FixedTextScale(1.0));
        var main = new MainViewModel(Api(TestData.Reception() with { TextSize = TextSize.ExtraLarge }).Client(), typeScale: typeScale);

        await main.StartAsync();

        Assert.IsType<ShellViewModel>(main.Content);
        Assert.Equal(TextSize.ExtraLarge, typeScale.Choice);
        Assert.Equal(TextSize.ExtraLarge, typeScale.Effective);

        await main.SignOutCommand.ExecuteAsync(null);

        Assert.Null(typeScale.Choice);
        Assert.Equal(TextSize.Normal, typeScale.Effective);
    }

    [Fact]
    public async Task Ohne_gespeicherte_Wahl_gilt_die_Textgroesse_von_Windows_und_im_Standard_Testaufbau_Normal()
    {
        var withSystemScale = new TypeScaleController(new FixedTextScale(1.5));
        var main = new MainViewModel(Api(TestData.Reception()).Client(), typeScale: withSystemScale);
        await main.StartAsync();
        Assert.Equal(TextSize.ExtraLarge, withSystemScale.Effective);

        var standard = new MainViewModel(Api(TestData.Reception()).Client());
        await standard.StartAsync();
        var shell = Assert.IsType<ShellViewModel>(standard.Content);
        Assert.Equal(1.0, shell.Help.ZoomFactor);
    }

    [Fact]
    public async Task Die_Wahl_im_Menue_ruft_den_Speicher_Endpunkt_und_bei_einem_Fehler_bleibt_die_Stufe_mit_Meldung()
    {
        var api = Api(TestData.Reception(), HttpStatusCode.InternalServerError);
        var typeScale = new TypeScaleController(new FixedTextScale(1.0));
        var main = new MainViewModel(api.Client(), typeScale: typeScale);
        await main.StartAsync();
        var shell = Assert.IsType<ShellViewModel>(main.Content);

        await shell.SetTextSizeCommand.ExecuteAsync(new TextSizeOption(TextSize.Large, "Groß", false));

        var body = Assert.Single(api.Calls, c => c.Route == SaveRoute).Body;
        Assert.Equal("Large", JsonDocument.Parse(body!).RootElement.GetProperty("textSize").GetString());
        Assert.Equal(TextSize.Large, typeScale.Choice);
        Assert.Equal(Translations.German.Translate(TextKeys.Keys.Shell.TextSize.NotSaved), shell.Toast);
    }

    [Fact]
    public async Task Erfolgreiches_Speichern_raeumt_die_Meldung_Nicht_gespeichert_wieder_ab()
    {
        var api = Api(TestData.Reception(), HttpStatusCode.InternalServerError);
        var main = new MainViewModel(api.Client(), typeScale: new TypeScaleController(new FixedTextScale(1.0)));
        await main.StartAsync();
        var shell = Assert.IsType<ShellViewModel>(main.Content);
        await shell.SetTextSizeCommand.ExecuteAsync(new TextSizeOption(TextSize.Large, "Groß", false));
        Assert.Equal(Translations.German.Translate(TextKeys.Keys.Shell.TextSize.NotSaved), shell.Toast);

        api.On(SaveRoute, null, HttpStatusCode.NoContent);
        await shell.SetTextSizeCommand.ExecuteAsync(new TextSizeOption(TextSize.Large, "Groß", false));

        Assert.Null(shell.Toast);
    }

    [Fact]
    public async Task Eintrag_Wie_Windows_nennt_auch_bei_eigener_Wahl_die_Stufe_von_Windows()
    {
        var typeScale = new TypeScaleController(new FixedTextScale(1.0));
        var main = new MainViewModel(Api(TestData.Reception()).Client(), typeScale: typeScale);
        await main.StartAsync();
        var shell = Assert.IsType<ShellViewModel>(main.Content);

        await shell.SetTextSizeCommand.ExecuteAsync(new TextSizeOption(TextSize.ExtraLarge, "Sehr groß", false));

        Assert.Equal("Wie Windows (derzeit Normal)", shell.TextSizeOptions[0].Text);
        Assert.Equal("Sehr groß", shell.TextSizeText);
    }

    [Fact]
    public async Task Gespeicherte_Wahl_steht_danach_auch_im_Offline_Stand_der_Anmeldung()
    {
        var cache = new OfflineCache(new MemoryOfflineStore());
        var api = Api(TestData.Reception());
        var main = new MainViewModel(api.Client(cache), typeScale: new TypeScaleController(new FixedTextScale(1.0)));
        await main.StartAsync();
        var shell = Assert.IsType<ShellViewModel>(main.Content);
        // So antwortet der Server nach dem Speichern.
        api.On("GET /api/auth/me", TestData.Reception() with { TextSize = TextSize.ExtraLarge });

        await shell.SetTextSizeCommand.ExecuteAsync(new TextSizeOption(TextSize.ExtraLarge, "Sehr groß", false));

        Assert.Equal(TextSize.ExtraLarge, cache.Read<CurrentUser>("api/auth/me")?.Value?.TextSize);
    }

    [Fact]
    public async Task Abgemeldete_Arbeitsflaechen_bleiben_nicht_am_Regler_der_Schriftstufe_haengen()
    {
        var typeScale = new CountingTypeScale();
        var main = new MainViewModel(Api(TestData.Reception()).Client(), typeScale: typeScale);

        for (var round = 0; round < 2; round++)
        {
            await main.StartAsync();
            Assert.IsType<ShellViewModel>(main.Content);
            await main.SignOutCommand.ExecuteAsync(null);
        }

        Assert.Equal(0, typeScale.Subscribers);
    }

    private sealed class CountingTypeScale : ITypeScaleController
    {
        private readonly TypeScaleController _inner = new(new FixedTextScale(1.0));

        public int Subscribers { get; private set; }

        public event PropertyChangedEventHandler? PropertyChanged
        {
            add { Subscribers++; _inner.PropertyChanged += value; }
            remove { Subscribers--; _inner.PropertyChanged -= value; }
        }

        public TextSize? Choice => _inner.Choice;

        public TextSize Effective => _inner.Effective;

        public TextSize SystemSize => _inner.SystemSize;

        public void Choose(TextSize? choice) => _inner.Choose(choice);

        public void Apply() => _inner.Apply();
    }
}
