using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-336 L2 (ADR 0120): das Feld „Logo“ mit Vorschau in Firmendaten und Standort; die App zeigt die Variante „color“ der API und rechnet nichts.</summary>
public sealed class LogoFieldTests
{
    /// <summary>Ein gültiges PNG (1 × 1 Punkt), das Avalonia dekodiert.</summary>
    internal static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private const string TenantLogo = "/api/tenant/logo";

    /// <summary>Die Vorschau ist ein Avalonia-Bild und braucht die Oberfläche (wie die übrigen Tests mit Bildern).</summary>
    private static Task<bool> OnUi(Func<Task> body) => ViewTests.Session.Dispatch(async () =>
    {
        await body();
        return true;
    }, CancellationToken.None);

    private static BusinessLogoDto Dto(Guid? locationId = null, bool inherited = false) => new(locationId, "image/png", 1, 1, "abc123", DateTimeOffset.UtcNow, inherited);

    private static StubApi WithLogo() => new StubApi().On($"GET {TenantLogo}", Dto()).OnBytes($"GET {TenantLogo}/color", Png);

    private static StubApi WithoutLogo() => new StubApi().On($"GET {TenantLogo}", null, HttpStatusCode.NotFound);

    private static PickedBytes Picked(string name = "logo.png", long? size = null) => new(name, size ?? Png.Length, size is > LogoFieldViewModel.MaxBytes ? [] : Png);

    [Fact]
    public Task Given_ein_Logo_des_Betriebs_When_das_Feld_geladen_wird_Then_zeigt_die_Vorschau_die_Variante_Farbe() => OnUi(async () =>
    {
        var api = WithLogo();
        var logo = new LogoFieldViewModel(api.Client(), null, canChange: true);

        await logo.LoadAsync();

        Assert.True(logo.HasLogo);
        Assert.NotNull(logo.Preview);
        Assert.False(logo.IsInherited);
        Assert.Equal("", logo.StatusText);
        Assert.Contains(api.Calls, c => c.Route == $"GET {TenantLogo}/color");
        Assert.True(logo.CanRemove);
    });

    [Fact]
    public Task Given_zu_grosse_und_dann_abgelehnte_Datei_When_Logo_waehlen_Then_stehen_die_Meldungen_am_Feld_und_das_Logo_bleibt() => OnUi(async () =>
    {
        var api = WithLogo().On($"PUT {TenantLogo}", new { errors = new Dictionary<string, string[]> { ["file"] = ["Die Datei ist kein gültiges PNG- oder JPEG-Bild."] } }, HttpStatusCode.BadRequest);
        var files = new FakeFilePicker { Picked = Picked(size: 3 * 1024 * 1024) };
        var logo = new LogoFieldViewModel(api.Client(), null, canChange: true) { Files = files };
        await logo.LoadAsync();

        await logo.ChooseCommand.ExecuteAsync(null);

        Assert.Equal("Die Datei ist zu groß. Das Logo darf höchstens 2 MB haben.", logo.Error);
        Assert.DoesNotContain(api.Calls, c => c.Route == $"PUT {TenantLogo}");
        Assert.Equal(["*.png", "*.jpg", "*.jpeg"], files.Asked.Single().Patterns);
        Assert.Equal(LogoFieldViewModel.MaxBytes, files.Asked.Single().MaxBytes);

        files.Picked = Picked();
        await logo.ChooseCommand.ExecuteAsync(null);

        Assert.Equal("Die Datei ist kein gültiges PNG- oder JPEG-Bild.", logo.Error);
        Assert.True(logo.HasError);
        Assert.True(logo.HasLogo);
        Assert.NotNull(logo.Preview);
    });

    [Fact]
    public Task Given_kein_Logo_When_die_API_die_Datei_annimmt_Then_geht_sie_als_Formular_hin_und_die_Vorschau_erscheint() => OnUi(async () =>
    {
        var api = WithoutLogo();
        api.OnJson($"PUT {TenantLogo}", _ =>
        {
            api.On($"GET {TenantLogo}", Dto()).OnBytes($"GET {TenantLogo}/color", Png);
            return Dto();
        });
        var toast = new ToastState(TimeProvider.System);
        var logo = new LogoFieldViewModel(api.Client(), null, canChange: true, toast) { Files = new FakeFilePicker { Picked = Picked("Firmenlogo.JPG") } };
        await logo.LoadAsync();
        Assert.False(logo.HasLogo);
        Assert.Equal("Kein Logo hinterlegt.", logo.StatusText);

        await logo.ChooseCommand.ExecuteAsync(null);

        var body = api.Calls.Single(c => c.Route == $"PUT {TenantLogo}").Body!;
        Assert.Contains("name=file", body, StringComparison.Ordinal);
        Assert.Contains("filename=logo.jpg", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Firmenlogo", body, StringComparison.Ordinal);
        Assert.True(logo.HasLogo);
        Assert.NotNull(logo.Preview);
        Assert.Equal("Gespeichert", toast.Text);
    });

    [Fact]
    public Task Given_ein_Logo_When_Entfernen_erst_abgebrochen_dann_bestaetigt_wird_Then_loescht_nur_die_Bestaetigung() => OnUi(async () =>
    {
        var api = WithLogo().On($"DELETE {TenantLogo}", null, HttpStatusCode.NoContent);
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Confirmed);
        var logo = new LogoFieldViewModel(api.Client(), null, canChange: true) { Dialogs = dialogs };
        await logo.LoadAsync();

        await logo.RemoveCommand.ExecuteAsync(null);
        Assert.DoesNotContain(api.Calls, c => c.Route == $"DELETE {TenantLogo}");
        Assert.True(logo.HasLogo);

        api.On($"GET {TenantLogo}", null, HttpStatusCode.NotFound);
        await logo.RemoveCommand.ExecuteAsync(null);

        Assert.Single(api.Calls, c => c.Route == $"DELETE {TenantLogo}");
        Assert.False(logo.HasLogo);
        Assert.Null(logo.Preview);
        dialogs.AssertRules();
    });

    [Fact]
    public Task Given_ein_Standort_ohne_eigenes_Logo_When_die_Maske_laedt_Then_steht_Logo_des_Betriebs_da_und_Entfernen_ist_ausgeblendet() => OnUi(async () =>
    {
        var path = $"/api/locations/{TestData.LocationId}/effective-logo";
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", new LocationResources(TestData.Location, [], [], [], [], []))
            .On("GET /api/holidays/regions", new List<HolidayRegionDto>())
            .On("GET /api/pos/articles", new List<ArticleDto>())
            .On($"GET /api/locations/{TestData.LocationId}/online-rules", new LocationOnlineRules(true, 120, 60, 24, 15, null, true))
            .On($"GET {path}", Dto(null, inherited: true))
            .OnBytes($"GET {path}/color", Png);
        var locations = new LocationsViewModel(api.Client(), TestData.Owner());
        await locations.EnsureLoadedAsync();
        var logo = locations.Logo!;

        await logo.LoadAsync();

        Assert.True(logo.IsInherited);
        Assert.Equal("Es gilt das Logo des Betriebs.", logo.StatusText);
        Assert.NotNull(logo.Preview);
        Assert.False(logo.ShowRemove);
        Assert.False(logo.RemoveCommand.CanExecute(null));
        Assert.True(logo.ChooseCommand.CanExecute(null));
    });
}
