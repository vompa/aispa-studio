using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-453: Aussteller fremder Gutscheine, eine eigene Seite der Kassa-Einstellungen.</summary>
public sealed partial class ViewTests
{
    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Fremde_Gutscheine_nennt_die_fehlende_Zahlungsart_und_legt_Sonstige_still(string theme)
    {
        var portal = new ThirdPartyVoucherIssuerDto(Guid.CreateVersion7(), "Auszeit-Portal Seerose", "Code im Portal als eingelöst markieren.", true, false, true, true, false);
        var other = new ThirdPartyVoucherIssuerDto(Guid.CreateVersion7(), "Sonstiger Aussteller", null, false, false, false, true, true);
        var issuers = new List<ThirdPartyVoucherIssuerDto> { portal, other };
        var api = SettingsApi()
            .On("GET /api/voucher-issuers", issuers)
            .OnJson($"PUT /api/voucher-issuers/{other.Id}", body =>
            {
                var input = JsonSerializer.Deserialize<ThirdPartyVoucherIssuerInput>(body!, ApiClient.Json)!;
                return issuers[1] = other with { IsActive = input.IsActive };
            });
        return Render(theme, "verwaltung-kassa-fremdgutscheine", async (window, main) =>
        {
            var settings = await OpenSettingsArea<PosSettingsViewModel>(window, main, "Kassa");
            await settings.ShowIssuersCommand.ExecuteAsync(null);
            await Pump();
            Assert.True(Shows(window, "Die Kassa nimmt Fremdgutscheine noch nicht als Zahlungsart an. Die Aussteller lassen sich schon anlegen."));
            Assert.True(Named<TextBox>(window, "IssuerNameField").IsEffectivelyEnabled);
            SaveShot(window, "verwaltung-kassa-fremdgutscheine-liste", theme);

            settings.Issuers.SelectedRow = settings.Issuers.Rows.Single(r => r.Id == other.Id);
            await Pump();
            Assert.False(Named<TextBox>(window, "IssuerNameField").IsEffectivelyEnabled);
            Named<CheckBox>(window, "IssuerActiveBox").IsChecked = false;
            // Die Verwaltung fragt beim Verlassen nur, wenn die Kassa-Maske die Änderung kennt.
            Assert.True(settings.HasUnsavedChanges);
            Assert.False(settings.HasSettingsChanges);
            Assert.True(await settings.SaveChangesAsync());
            await Pump();
            Assert.False(settings.HasUnsavedChanges);
            Assert.False(issuers[1].IsActive);

            // Ein Sprung auf ein Feld der Einstellungen (Suche) zeigt sie, auch wenn zuletzt die Aussteller offen waren.
            settings.Open(null, null, "discountLimit");
            Assert.True(settings.IsSettingsTab);
            await settings.ShowIssuersCommand.ExecuteAsync(null);
            // Ebenso ohne Feld, z. B. der Einrichtungsschritt „Kassa einrichten“.
            settings.Open(null, null, null);
            Assert.True(settings.IsSettingsTab);
            await settings.ShowIssuersCommand.ExecuteAsync(null);

            ChooseTextSize(main, TextSize.ExtraLarge);
            await Pump(Settling);
            SaveShot(window, "verwaltung-kassa-fremdgutscheine-sehr-gross", theme);
            return settings;
        }, api);
    }

    [Fact]
    public Task Verwaltung_Fremde_Gutscheine_Strg_S_speichert_auch_nach_einem_Seitenwechsel_nur_die_sichtbare_Seite()
    {
        var portal = new ThirdPartyVoucherIssuerDto(Guid.CreateVersion7(), "Auszeit-Portal", null, false, false, false, true, false);
        var api = SettingsApi()
            .On("GET /api/voucher-issuers", new List<ThirdPartyVoucherIssuerDto> { portal })
            .On($"PUT /api/voucher-issuers/{portal.Id}", portal with { ReceptionNote = "neu" });
        return Render("hell", "verwaltung-kassa-fremdgutscheine-strg-s", async (window, main) =>
        {
            var settings = await OpenSettingsArea<PosSettingsViewModel>(window, main, "Kassa");
            settings.DiscountLimit = 15m;
            await ClickScrolled(window, "VoucherIssuersButton");
            await Pump(Settling);
            settings.Issuers.ReceptionNote = "neu";

            // Der Fokus liegt auf „Zurück“, nicht im Formular.
            Assert.Same(Named<Button>(window, "PosSettingsBackButton"), Focused(window));
            PressSave(window);
            await Pump(Settling);
            Assert.Equal(1, CallsTo(api, $"PUT /api/voucher-issuers/{portal.Id}"));
            Assert.Equal(0, CallsTo(api, "PUT /api/pos/settings"));

            ClickCenter(window, Named<Button>(window, "PosSettingsBackButton"));
            await Pump(Settling);
            PressSave(window);
            await Pump(Settling);
            Assert.Equal(1, CallsTo(api, "PUT /api/pos/settings"));
            Assert.Equal(1, CallsTo(api, $"PUT /api/voucher-issuers/{portal.Id}"));
            return settings;
        }, api);
    }
}
