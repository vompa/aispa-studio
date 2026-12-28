using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.ViewModels.Pos;

namespace AispaStudio.Desktop.Tests;

/// <summary>„Artikel anlegen“ an der Kassa (T-373): was gesendet wird, was nicht, und was eine Ablehnung des Servers zeigt.</summary>
public sealed class PosArticleFormTests
{
    private const string Post = "POST /api/pos/articles";

    private static readonly RevenueAccountDto Products = new(Guid.NewGuid(), "4100", "Erlöse Produkte", null);

    private static readonly ArticleDto Created = new(Guid.NewGuid(), "Badesalz Zirbe", 12.50m, TaxCategory.Reduced1, Products.Id, "Pflege");

    private static StubApi Api() => new StubApi()
        .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
        .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
        .On("GET /api/pos/articles", SpaSample.Articles)
        .On("GET /api/pos/revenue-accounts", new List<RevenueAccountDto> { new(Guid.NewGuid(), "4000", "Erlöse Behandlungen", null), Products });

    [Fact]
    public async Task Artikel_anlegen_bietet_nur_Steuersaetze_die_es_im_Land_der_Kasse_gibt()
    {
        var api = Api()
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register with { Country = FiscalCountry.DE } })
            .On("GET /api/pos/revenue-accounts", null, HttpStatusCode.InternalServerError);
        var (_, form) = await OpenAsync(api);

        Assert.Equal([TaxCategory.Normal, TaxCategory.Reduced1, TaxCategory.Zero], form.TaxChoices.Select(c => c.Value));
        Assert.True(form.HasLoadError);
        Assert.False(form.HasError);

        api.On("GET /api/pos/revenue-accounts", new List<RevenueAccountDto> { Products });
        await form.ReloadCommand.ExecuteAsync(null);
        Assert.False(form.HasLoadError);
        Assert.Equal(Products.Id, form.SelectedAccount?.Id);
    }

    [Fact]
    public async Task Artikel_anlegen_weicht_Reiterwechsel_und_Rechnung_mit_Empfaenger()
    {
        var (pos, _) = await OpenAsync(Api());
        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        Assert.False(pos.IsArticleFormOpen);

        await pos.ShowCheckoutCommand.ExecuteAsync(null);
        await pos.OpenArticleFormCommand.ExecuteAsync(null);
        await pos.StartInvoiceCommand.ExecuteAsync(new ReceiptViewModel(SpaSample.Receipt(), TimeZoneInfo.Utc, FiscalCountry.AT));
        Assert.True(pos.IsRecipientPanelOpen);
        Assert.False(pos.IsArticleFormOpen);

        await pos.OpenArticleFormCommand.ExecuteAsync(null);
        Assert.True(pos.IsArticleFormOpen);
        Assert.False(pos.IsRecipientPanelOpen);

        pos.MaySeeAmountReports = true;
        await pos.OpenPastClosingsCommand.ExecuteAsync(null);
        Assert.True(pos.IsPastClosingsOpen);
        Assert.False(pos.IsArticleFormOpen);
    }

    [Fact]
    public async Task Artikel_anlegen_fragt_vor_dem_Verwerfen_von_Eingaben()
    {
        var (pos, form) = await OpenAsync(Api());
        var dialogs = new FakeDialogs();
        pos.Dialogs = dialogs;
        form.ArticleName = "Badesalz";

        pos.IsArticleFormOpen = false;
        Assert.Same(form, pos.ArticleForm);
        pos.OpenVoucherSearchCommand.Execute(new PaymentEntry(PaymentMethod.Voucher, () => { }));
        Assert.Same(form, pos.ArticleForm);
        Assert.False(pos.IsVoucherSearchOpen);
        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        Assert.Same(form, pos.ArticleForm);
        Assert.True(pos.IsCheckout);
        Assert.Equal(3, dialogs.AssertRules().Asked.Count);

        dialogs.Answer(ConfirmChoice.Confirmed);
        pos.IsArticleFormOpen = false;
        Assert.Null(pos.ArticleForm);
    }

    [Fact]
    public async Task Artikel_bearbeiten_fuellt_dieselbe_Maske_behaelt_Steuersatz_und_Konto_und_sendet_die_Aenderung()
    {
        var shop = new RevenueAccountDto(Guid.NewGuid(), "4200", "Erlöse Shop", null);
        var stopped = new ArticleDto(Guid.NewGuid(), "Badesalz alt", 9.90m, TaxCategory.Special, shop.Id, null, IsActive: false);
        var put = $"PUT /api/pos/articles/{stopped.Id}";
        var api = Api()
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register with { Country = FiscalCountry.DE } })
            .On("GET /api/pos/revenue-accounts", new List<RevenueAccountDto> { Products, shop })
            .On("GET /api/pos/articles?includeInactive=true", new List<ArticleDto> { Created, stopped })
            .On(put, stopped with { IsActive = true });
        var pos = new PosViewModel(api.Client(), TimeProvider.System) { MayManageCatalog = true };
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.OpenArticleEditorCommand.ExecuteAsync(null);
        var form = pos.ArticleForm!;
        Assert.True(form.IsEditing);
        Assert.False(form.ShowFields);

        form.SelectedArticle = form.ArticleChoices.Single(c => c.Article.Id == stopped.Id);
        Assert.Equal(("Badesalz alt", "9,90", TaxCategory.Special, shop.Id, true, false),
            (form.ArticleName, form.Price, form.SelectedTax.Value, form.SelectedAccount?.Id, form.StopSelling, form.IsDirty));
        Assert.False(form.SaveCommand.CanExecute(null));

        form.Price = "11,50";
        form.StopSelling = false;
        Assert.True(form.SaveCommand.CanExecute(null));
        form.DiscardCommand.Execute(null);
        Assert.Equal(("9,90", true, false), (form.Price, form.StopSelling, form.IsDirty));
        Assert.False(form.SaveCommand.CanExecute(null));

        form.ArticleName = " Badesalz neu ";
        form.Price = "11,50";
        form.StopSelling = false;
        await form.SaveCommand.ExecuteAsync(null);

        var sent = Assert.Single(api.Calls, c => c.Route == put);
        Assert.Equal(new ArticleUpdateInput("Badesalz neu", 11.50m, TaxCategory.Special, true), JsonSerializer.Deserialize<ArticleUpdateInput>(sent.Body!, ApiClient.Json));
        Assert.False(pos.IsArticleFormOpen);
    }

    private static async Task<(PosViewModel Pos, PosArticleFormViewModel Form)> OpenAsync(StubApi api)
    {
        var pos = new PosViewModel(api.Client(), TimeProvider.System) { MayManageCatalog = true };
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.OpenArticleFormCommand.ExecuteAsync(null);
        return (pos, pos.ArticleForm!);
    }

    [Fact]
    public async Task Artikel_anlegen_sendet_die_Eingaben_und_der_Artikel_steht_in_der_Spalte()
    {
        var api = Api().On(Post, Created, HttpStatusCode.Created);
        var (pos, form) = await OpenAsync(api);
        Assert.DoesNotContain(pos.ArticlePanel.Find(Created.Name), hit => hit.Id == Created.Id);

        form.ArticleName = "  Badesalz Zirbe ";
        form.Price = "12,5";
        form.SelectedTax = form.TaxChoices.Single(c => c.Value == TaxCategory.Reduced1);
        form.Category = "Pflege";
        await form.SaveCommand.ExecuteAsync(null);

        var sent = Assert.Single(api.Calls, c => c.Route == Post);
        Assert.Equal(new ArticleInput("Badesalz Zirbe", 12.50m, TaxCategory.Reduced1, Products.Id, "Pflege"), JsonSerializer.Deserialize<ArticleInput>(sent.Body!, ApiClient.Json));
        Assert.False(pos.IsArticleFormOpen);
        Assert.Contains(pos.ArticlePanel.Find(Created.Name), hit => hit.Id == Created.Id);
    }

    [Theory]
    [InlineData("  ", "12,50", PosArticleFormViewModel.NameField)]
    [InlineData("Badesalz", "", PosArticleFormViewModel.PriceField)]
    [InlineData("Badesalz", "0,00", PosArticleFormViewModel.PriceField)]
    [InlineData("Badesalz", "12,345", PosArticleFormViewModel.PriceField)]
    public async Task Artikel_anlegen_mit_ungueltiger_Eingabe_sendet_nichts_und_fokussiert_das_Feld(string name, string price, string field)
    {
        var api = Api();
        var (pos, form) = await OpenAsync(api);
        form.FocusTarget = null;
        form.ArticleName = name;
        form.Price = price;

        await form.SaveCommand.ExecuteAsync(null);

        Assert.DoesNotContain(api.Calls, c => c.Route == Post);
        Assert.Equal(field, form.FocusTarget);
        Assert.NotNull(field == PosArticleFormViewModel.NameField ? form.NameError : form.PriceError);
        Assert.True(pos.IsArticleFormOpen);
    }

    [Fact]
    public async Task Artikel_anlegen_zeigt_eine_Ablehnung_des_Servers_und_behaelt_die_Eingaben()
    {
        const string Reason = "Unbekanntes Erlöskonto.";
        var api = Api().On(Post, new { detail = Reason }, HttpStatusCode.BadRequest);
        var (pos, form) = await OpenAsync(api);
        form.ArticleName = "Badesalz";
        form.Price = "9,90";

        await form.SaveCommand.ExecuteAsync(null);

        Assert.True(form.HasError);
        Assert.Contains(Reason, form.Error, StringComparison.Ordinal);
        Assert.True(pos.IsArticleFormOpen);
        Assert.Equal("Badesalz", form.ArticleName);
    }
}
