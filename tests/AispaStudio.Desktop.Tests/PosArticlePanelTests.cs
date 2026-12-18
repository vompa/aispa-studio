using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.ViewModels.Pos;

namespace AispaStudio.Desktop.Tests;

/// <summary>Artikelspalte der Kassa (T-347): Modi nach Größe des Sortiments, Zeichen und Mengen je Artikel, Zurück-Stufen, Enter und Mengenknöpfe der Rechnung.</summary>
public sealed class PosArticlePanelTests
{
    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string[] Groups => ["Tee", "Öle", "Creme"];

    /// <summary>Artikel „Artikel 000“ …; jeder siebte ohne Warengruppe, die übrigen verteilt auf Tee, Öle und Creme.</summary>
    private static List<PosCatalogArticleDto> Catalog(int count) =>
    [
        .. Enumerable.Range(0, count).Select(i => new PosCatalogArticleDto(Guid.NewGuid(), $"Artikel {i:000}", 10m + i, TaxCategory.Normal,
            i % 7 == 6 ? null : Groups[i % 3], $"40123450{i:00000}", null, null)),
    ];

    private static PosArticlePanelViewModel Panel(IReadOnlyList<PosCatalogArticleDto> articles, List<Guid>? added = null)
    {
        var panel = new PosArticlePanelViewModel(id => { added?.Add(id); return Task.CompletedTask; }, price => price.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        panel.Load(articles, [.. articles.Take(8).Select(a => a.Id)]);
        return panel;
    }

    [Theory]
    [InlineData(6, PosArticleMode.Simple)]
    [InlineData(12, PosArticleMode.Simple)]
    [InlineData(13, PosArticleMode.Overview)]
    [InlineData(54, PosArticleMode.Overview)]
    public void Der_Modus_folgt_der_Zahl_der_Artikel_und_fuehrt_ueber_Gruppe_und_A_bis_Z(int count, PosArticleMode expected)
    {
        var catalog = Catalog(count);
        var panel = Panel(catalog);

        Assert.Equal(expected, panel.Mode);
        if (expected == PosArticleMode.Simple)
        {
            Assert.Equal(catalog.Select(a => a.Name).Order(), panel.ArticleRows.Select(r => r.Name));
            Assert.Empty(panel.GroupRows);
            return;
        }

        // Übersicht: höchstens acht häufig verkaufte, Gruppen alphabetisch mit Anzahl, „Ohne Warengruppe“ zuletzt
        Assert.Equal(8, panel.FrequentRows.Count);
        Assert.Equal(["Creme", "Öle", "Tee", UiText.T("pos.articlePanel.noGroup")], panel.GroupRows.Select(g => g.Title));
        Assert.Equal(catalog.Count(a => a.Category is null), panel.GroupRows[^1].Count);
        Assert.Equal(count, panel.GroupRows.Sum(g => g.Count));

        panel.OpenGroupCommand.Execute(panel.GroupRows[1]);
        Assert.Equal(PosArticleMode.Group, panel.Mode);
        Assert.Equal(catalog.Where(a => a.Category == "Öle").Select(a => a.Name).Order(), panel.ArticleRows.Select(r => r.Name));

        panel.ShowAllCommand.Execute(null);
        Assert.Equal(PosArticleMode.Alphabetical, panel.Mode);
        Assert.Equal(["A"], panel.LetterSections.Select(s => s.Letter));
        Assert.Equal(count, panel.LetterSections.Sum(s => s.Rows.Count));
    }

    [Fact]
    public void Given_Warengruppe_oder_A_bis_Z_offen_When_Bestand_neu_geladen_Then_bleibt_die_Ansicht()
    {
        var catalog = Catalog(54);
        var panel = Panel(catalog);
        panel.OpenGroupCommand.Execute(panel.GroupRows.Single(g => g.Key == "Tee"));

        panel.Load(catalog, [], keepView: true);
        Assert.Equal((PosArticleMode.Group, "Tee"), (panel.Mode, panel.ListTitle));

        panel.Load([.. catalog.Where(a => a.Category != "Tee")], [], keepView: true);
        Assert.Equal(PosArticleMode.Overview, panel.Mode);

        panel.ShowAllCommand.Execute(null);
        panel.Load(catalog, [], keepView: true);
        Assert.Equal(PosArticleMode.Alphabetical, panel.Mode);
    }

    [Fact]
    public async Task Zeichen_Mengen_Zurueck_und_Enter_der_Artikelspalte()
    {
        List<PosCatalogArticleDto> catalog =
        [
            new(Guid.NewGuid(), "Serum", 49m, TaxCategory.Normal, "Gesicht", "4012345000001", 0, 2),
            new(Guid.NewGuid(), "Tonic", 18m, TaxCategory.Normal, "Gesicht", "4012345000002", 2, 3),
            new(Guid.NewGuid(), "Maske", 19m, TaxCategory.Normal, "Gesicht", "4012345000003", 5, 3),
            new(Guid.NewGuid(), "Kerze", 27m, TaxCategory.Normal, null, null, null, null),
            new(Guid.NewGuid(), "Ölkerze", 9m, TaxCategory.Normal, null, null, null, null),
            .. Catalog(20),
        ];
        List<Guid> added = [];
        var panel = Panel(catalog, added);

        // Bestandszeichen nur bei Bestand 0 und bis zum Mindestbestand, „n ×“ aus den Zeilen der Rechnung
        panel.SetBillLines([new BillLineDto(Guid.NewGuid(), BillLineKind.Article, "Tonic", 3, 18m, 0, 54m, 0, TaxCategory.Normal, 20, Guid.Empty, null, ArticleId: catalog[1].Id)]);
        panel.OpenGroupCommand.Execute(panel.GroupRows.Single(g => g.Key == "Gesicht"));
        var rows = panel.ArticleRows.ToDictionary(r => r.Name);
        Assert.Equal(UiText.T("pos.articlePanel.stockZero"), rows["Serum"].StockText);
        Assert.Equal(UiText.T("pos.articlePanel.stockLow", new { count = 2 }), rows["Tonic"].StockText);
        Assert.Null(rows["Maske"].StockText);
        Assert.Equal(UiText.T("pos.articlePanel.onBill", new { count = 3 }), rows["Tonic"].BillQuantityText);
        Assert.Null(rows["Serum"].BillQuantityText);

        // Zurück: erst die Suche leeren, dann die Gruppe verlassen, dann nichts
        panel.SearchText = "ton";
        Assert.True(panel.GoBack());
        Assert.Equal("", panel.SearchText);
        Assert.Equal(PosArticleMode.Group, panel.Mode);
        Assert.True(panel.GoBack());
        Assert.Equal(PosArticleMode.Overview, panel.Mode);
        Assert.False(panel.GoBack());

        // Enter: genauer Barcode legt den Artikel auf die Rechnung, unbekannter Code und Text nicht
        panel.SearchText = "4012345000002";
        await panel.SubmitSearchCommand.ExecuteAsync(null);
        Assert.Equal([catalog[1].Id], added);
        Assert.Equal("", panel.SearchText);

        panel.SearchText = "9999999999999";
        await panel.SubmitSearchCommand.ExecuteAsync(null);
        Assert.Contains("9999999999999", panel.SearchError, StringComparison.Ordinal);
        Assert.Single(added);

        panel.SearchText = "Ton";
        await panel.SubmitSearchCommand.ExecuteAsync(null);
        Assert.Equal(UiText.T("pos.articlePanel.enterHint"), panel.StatusText);
        Assert.Null(panel.SearchError);
        Assert.Single(added);

        // Die Tastenhilfe steht nur im Reiter „Artikel“; die Warengruppe nennt dem Screenreader Titel und Anzahl
        panel.SearchText = "";
        Assert.True(panel.ShowKeyHelp);
        panel.SelectedTab = PosArticleTab.Vouchers;
        Assert.False(panel.ShowKeyHelp);
        panel.SelectedTab = PosArticleTab.Articles;
        Assert.All(panel.GroupRows, g => Assert.Equal($"{g.Title}, {g.Count} Artikel", g.AccessibleName));

        // A bis Z: ein Name mit Umlaut steht unter dem Grundbuchstaben
        panel.SearchText = "";
        panel.ShowAllCommand.Execute(null);
        Assert.Equal("O", panel.LetterSections.Single(s => s.Rows.Any(r => r.Name == "Ölkerze")).Letter);
    }

    private static BillDto ArticleBill(Guid articleId, int quantity) => new(SpaSample.BillId, SpaSample.Register.Id, null, null, BillStatus.Open,
        [new BillLineDto(SpaSample.ArticleLineId, BillLineKind.Article, "Massageöl Lavendel 100 ml", quantity, 24.90m, 0, 24.90m * quantity, 0, TaxCategory.Normal, 20,
            SpaSample.Revenue, null, ArticleId: articleId)], 24.90m * quantity, 0, 24.90m * quantity, []);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Gleicher_Artikel_kommt_auf_eine_Zeile_und_plus_minus_aendern_die_Menge_auch_im_Ersatzbeleg(bool offline)
    {
        var article = SpaSample.Articles[0];
        var quantity = 0;
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList())
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
            .OnJson("POST /api/pos/bills", _ => ArticleBill(article.Id, 0) with { Lines = [] })
            .OnJson($"POST /api/pos/bills/{SpaSample.BillId}/lines", _ => ArticleBill(article.Id, ++quantity))
            .OnJson($"PUT /api/pos/bills/{SpaSample.BillId}/lines/{SpaSample.ArticleLineId}/quantity",
                body => ArticleBill(article.Id, quantity = System.Text.Json.JsonElement.Parse(body!).GetProperty("quantity").GetInt32()));
        var cache = new OfflineCache(new MemoryOfflineStore(), new SampleTime()) { Tenant = TestData.Owner().Access!.TenantId };
        var api = stub.Client(cache);
        var pos = new PosViewModel(api, new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        if (offline)
        {
            stub.Down = true;
            await api.GetAsync<List<LocationDto>>("api/locations", Ct);
        }

        // Zweimal derselbe Artikel: eine Zeile mit Menge 2, genau sie ist die zuletzt geänderte, und der Bildschirmleser bekommt sie angesagt
        await pos.AddArticleCommand.ExecuteAsync(article);
        await pos.AddArticleCommand.ExecuteAsync(article);
        var line = Assert.Single(pos.Lines);
        Assert.Equal(2, line.Line.Quantity);
        Assert.True(line.IsLastChanged);
        Assert.Equal(UiText.T("pos.articlePanel.lineAnnouncement", new { name = article.Name, quantity = 2 }), pos.LineAnnouncement);

        // Plus und Minus; bei Menge 1 gibt es kein Minus, eine gesperrte Zeile rührt nichts an
        await pos.IncreaseCommand.ExecuteAsync(pos.Lines[0]);
        Assert.Equal(3, pos.Lines[0].Line.Quantity);
        await pos.DecreaseCommand.ExecuteAsync(pos.Lines[0]);
        await pos.DecreaseCommand.ExecuteAsync(pos.Lines[0]);
        Assert.Equal(1, pos.Lines[0].Line.Quantity);
        Assert.False(pos.Lines[0].CanDecrease);
        await pos.IncreaseCommand.ExecuteAsync(pos.Lines[0]);
        var locked = new BillLineItem("", "", "", "", pos.Lines[0].Line with { QuantityLocked = true, QuantityLockedReason = "gesperrt" });
        Assert.False(locked.CanIncrease);
        Assert.Equal("gesperrt", locked.QuantityTip);
        await pos.IncreaseCommand.ExecuteAsync(locked);
        Assert.Equal(2, Assert.Single(pos.Lines).Line.Quantity);
        Assert.Equal(offline, pos.IsSubstitute);

        // Online geht die Menge an den Server, ohne Verbindung steht sie im vorgemerkten Ersatzbeleg
        if (offline)
        {
            pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
            await pos.PayCommand.ExecuteAsync(null);
            Assert.Contains("\"quantity\":2", Assert.Single(cache.Pending).Body, StringComparison.Ordinal);
        }
        else
        {
            Assert.Equal("{\"quantity\":2}", stub.Calls.Last(c => c.Route.StartsWith("PUT", StringComparison.Ordinal)).Body);
        }
    }
}
