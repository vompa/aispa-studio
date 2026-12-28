using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>R05 Slice 96 (Ä191, ADR 0084, ADR 0010): Kassa-Einstellungen als native Maske; die Kassa-Logik bleibt in der API.</summary>
public sealed class PosSettingsTests
{
    private static StubApi Api() => new StubApi()
        .On("GET /api/pos/settings", new PosSettingsDto(10m, true, 2m))
        .OnJson("PUT /api/pos/settings", body =>
        {
            var input = JsonSerializer.Deserialize<PosSettingsInput>(body!, ApiClient.Json)!;
            return new PosSettingsDto(input.DiscountLimitPercent, true, input.CashDiscountPercent ?? 0, input.LockAfterCheckout ?? true);
        });

    private static async Task<PosSettingsViewModel> Loaded(StubApi api)
    {
        var settings = new PosSettingsViewModel(api.Client());
        await settings.LoadAsync();
        Assert.True(settings.IsLoaded);
        return settings;
    }

    [Fact]
    public async Task Given_10_und_2_Prozent_When_12_5_eingetragen_und_gespeichert_Then_PUT_mit_12_5_und_2()
    {
        var api = Api();
        var settings = await Loaded(api);
        Assert.Equal((10m, 2m), (settings.DiscountLimit, settings.CashDiscount));

        settings.DiscountLimit = 12.5m;
        Assert.True(settings.HasUnsavedChanges);
        Assert.True(await settings.SaveChangesAsync());

        var put = Assert.Single(api.Calls, c => c.Route == "PUT /api/pos/settings");
        Assert.Equal(new PosSettingsInput(12.5m, 2m, true), JsonSerializer.Deserialize<PosSettingsInput>(put.Body!, ApiClient.Json));
        Assert.False(settings.HasUnsavedChanges);
        Assert.Equal("Gespeichert", settings.Toast.Text);
    }

    [Fact]
    public async Task Given_unveraenderte_Einstellungen_When_gespeichert_Then_geht_nichts_an_die_API()
    {
        var api = Api();
        var settings = await Loaded(api);

        Assert.True(await settings.SaveChangesAsync());

        Assert.DoesNotContain(api.Calls, c => c.Route.StartsWith("PUT ", StringComparison.Ordinal));
        Assert.Equal("Gespeichert", settings.Toast.Text);
    }

    [Fact]
    public async Task Given_API_lehnt_ab_When_gespeichert_Then_Fehler_ueber_der_Leiste_und_ungespeichert()
    {
        var api = Api().On("PUT /api/pos/settings",
            new { title = "Eingaben prüfen", errors = new Dictionary<string, string[]> { ["CashDiscountPercent"] = ["Zwischen 0 und 100 Prozent."] } }, HttpStatusCode.BadRequest);
        var settings = await Loaded(api);

        settings.CashDiscount = 3m;
        Assert.False(await settings.SaveChangesAsync());

        Assert.Contains("Zwischen 0 und 100 Prozent.", settings.Error, StringComparison.Ordinal);
        Assert.True(settings.HasUnsavedChanges);
        Assert.Null(settings.Toast.Text);
    }

    [Fact]
    public async Task Given_leere_Rabattgrenze_When_gespeichert_Then_Fehler_am_Feld_und_kein_Aufruf()
    {
        var api = Api();
        var settings = await Loaded(api);

        settings.DiscountLimit = null;
        Assert.False(await settings.SaveChangesAsync());

        Assert.NotNull(settings.LimitError);
        Assert.Equal(PosSettingsViewModel.LimitField, settings.FocusTarget);
        Assert.DoesNotContain(api.Calls, c => c.Route.StartsWith("PUT ", StringComparison.Ordinal));
    }

    private const string GetIssuers = "GET /api/voucher-issuers";

    private static readonly ThirdPartyVoucherIssuerDto Portal = new(Guid.CreateVersion7(), "Auszeit-Portal", "alt", true, false, false, true, false);

    private static readonly ThirdPartyVoucherIssuerDto Other = new(Guid.CreateVersion7(), "Sonstiger Aussteller", null, false, false, false, true, true);

    private static StubApi IssuerApi(List<ThirdPartyVoucherIssuerDto> issuers) => Api()
        .OnJson(GetIssuers, _ => issuers.ToList())
        .OnJson($"PUT /api/voucher-issuers/{Portal.Id}", body =>
        {
            var input = JsonSerializer.Deserialize<ThirdPartyVoucherIssuerInput>(body!, ApiClient.Json)!;
            return issuers[0] = Portal with { Name = input.Name, ReceptionNote = input.ReceptionNote, IsActive = input.IsActive };
        });

    [Fact]
    public async Task Nach_dem_Speichern_bleibt_ein_neu_begonnener_Aussteller_stehen_und_der_Sonstige_am_Ende()
    {
        var api = IssuerApi([Portal, Other]);
        var settings = await Loaded(api);
        await settings.ShowIssuersCommand.ExecuteAsync(null);
        var issuers = settings.Issuers;
        var gate = new TaskCompletionSource();
        api.Hold(GetIssuers, gate.Task);
        issuers.IssuerName = "Zeitwert";

        var saving = issuers.SaveChangesAsync();
        while (settings.Toast.Text is null)
        {
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        await issuers.NewCommand.ExecuteAsync(null);
        issuers.IssuerName = "Stadtbon";
        gate.SetResult();
        Assert.True(await saving);

        Assert.True(issuers.IsNewIssuer);
        Assert.Equal("Stadtbon", issuers.IssuerName);
        Assert.Equal(["Zeitwert", "Sonstiger Aussteller"], issuers.Rows.Where(r => !r.IsNew).Select(r => r.Name));
    }

    [Fact]
    public async Task Jedes_Oeffnen_des_Reiters_laedt_neu_und_was_waehrenddessen_getippt_wird_bleibt()
    {
        List<ThirdPartyVoucherIssuerDto> stored = [Portal, Other];
        var api = IssuerApi(stored);
        var settings = await Loaded(api);
        await settings.ShowIssuersCommand.ExecuteAsync(null);
        var issuers = settings.Issuers;

        // Ein zweiter Arbeitsplatz legt still.
        stored[0] = Portal with { IsActive = false };
        settings.ShowSettingsCommand.Execute(null);
        await settings.ShowIssuersCommand.ExecuteAsync(null);
        Assert.False(issuers.IsActive);
        Assert.Equal(Portal.Id, issuers.SelectedRow?.Id);

        var gate = new TaskCompletionSource();
        api.Hold(GetIssuers, gate.Task);
        var opening = settings.ShowIssuersCommand.ExecuteAsync(null);
        issuers.ReceptionNote = "gerade getippt";
        gate.SetResult();
        await opening;

        Assert.Equal("gerade getippt", issuers.ReceptionNote);
        Assert.True(issuers.HasUnsavedChanges);
    }
}
