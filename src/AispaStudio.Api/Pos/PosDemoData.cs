using AispaStudio.Api.Data;
using AispaStudio.Api.Stock;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Pos;

/// <summary>Beispiel-Artikel und -Kassen für das Beispiel-Spa (nach <see cref="Scheduling.DemoData"/>), nur mit <c>Database:SeedDemoData</c>.</summary>
internal static class PosDemoData
{
    public const string SaunaDayPass = "Tageseintritt Sauna";

    /// <summary>
    /// Die Artikel, an denen Belege, Lager und Beispiel-Fälle hängen (Verlauf, Material, Verkäufe). Alle anderen Beispiel-Artikel (T-347: Kassa mit vielen Artikeln)
    /// haben weder Material noch Verkäufe, damit sich Belege und Lagerzahlen der übrigen Masken nicht verschieben.
    /// </summary>
    public static readonly string[] HistoryArticles =
        ["Massageöl Lavendel 100 ml", "Gesichtscreme Hydro 50 ml", "Körperpeeling Kokos 200 g", "Zirbenkissen", SaunaDayPass];

    /// <summary>54 Waren in acht Warengruppen wie im Entwurf der Kassa (T-347); Preise brutto.</summary>
    private static readonly (string Category, string Name, decimal Price)[] Catalog =
    [
        ("Gesicht", "Gesichtscreme Hydro 50 ml", 39.00m),
        ("Gesicht", "Gesichtscreme Hydro 15 ml", 14.9m),
        ("Gesicht", "Gesichtscreme Reichhaltig 50 ml", 44.00m),
        ("Gesicht", "Augencreme Straffend 15 ml", 36.00m),
        ("Gesicht", "Reinigungsmilch Mild 200 ml", 22.5m),
        ("Gesicht", "Reinigungsgel Minze 150 ml", 21.00m),
        ("Gesicht", "Tonic Rosenwasser 200 ml", 18.9m),
        ("Gesicht", "Serum Hyaluron 30 ml", 49.00m),
        ("Gesicht", "Serum Vitamin C 30 ml", 52.00m),
        ("Gesicht", "Gesichtsöl Wildrose 30 ml", 34.00m),
        ("Gesicht", "Maske Heilerde 75 ml", 19.5m),
        ("Gesicht", "Sonnencreme Gesicht LSF 50", 27.00m),
        ("Körper", "Körperpeeling Kokos 200 g", 29.5m),
        ("Körper", "Körperpeeling Meersalz 200 g", 28.00m),
        ("Körper", "Körperpeeling Kaffee 200 g", 28.00m),
        ("Körper", "Körperbutter Shea 150 ml", 24.5m),
        ("Körper", "Körperlotion Mandel 250 ml", 23.00m),
        ("Körper", "Körperlotion Aloe 250 ml", 23.00m),
        ("Körper", "Duschgel Zirbe 250 ml", 14.5m),
        ("Körper", "Duschgel Lavendel 250 ml", 14.5m),
        ("Körper", "Badesalz Lavendel 500 g", 16.9m),
        ("Körper", "Badesalz Alpenkräuter 500 g", 16.9m),
        ("Körper", "Sonnenmilch Körper LSF 30", 25.00m),
        ("Massageöle", "Massageöl Lavendel 100 ml", 24.9m),
        ("Massageöle", "Massageöl Arnika 100 ml", 24.9m),
        ("Massageöle", "Massageöl Mandel neutral 250 ml", 29.00m),
        ("Massageöle", "Massageöl Zirbe 100 ml", 26.5m),
        ("Massageöle", "Massageöl Orange 100 ml", 24.9m),
        ("Massageöle", "Massagekerze Vanille 120 g", 32.00m),
        ("Massageöle", "Muskelbalsam Latschenkiefer 75 ml", 17.5m),
        ("Hände und Füße", "Handcreme Kamille 75 ml", 12.9m),
        ("Hände und Füße", "Handcreme Zitrone 75 ml", 12.9m),
        ("Hände und Füße", "Nagelöl Mandel 10 ml", 11.5m),
        ("Hände und Füße", "Nagellack Klar 10 ml", 13.00m),
        ("Hände und Füße", "Fußbalsam Urea 100 ml", 15.9m),
        ("Hände und Füße", "Fußbad Rosmarin 300 g", 14.00m),
        ("Haare", "Shampoo Brennnessel 250 ml", 16.5m),
        ("Haare", "Haarkur Argan 150 ml", 21.00m),
        ("Haare", "Haaröl Argan 50 ml", 24.00m),
        ("Haare", "Holzbürste Buche", 29.00m),
        ("Düfte und Kerzen", "Raumspray Zirbe 100 ml", 18.5m),
        ("Düfte und Kerzen", "Ätherisches Öl Lavendel 10 ml", 9.9m),
        ("Düfte und Kerzen", "Ätherisches Öl Orange 10 ml", 8.9m),
        ("Düfte und Kerzen", "Duftkerze Sandelholz", 27.00m),
        ("Düfte und Kerzen", "Räuchermischung Alpen 50 g", 13.5m),
        ("Tee und Getränke", "Kräutertee Ruhe 100 g", 9.8m),
        ("Tee und Getränke", "Kräutertee Basen 100 g", 9.8m),
        ("Tee und Getränke", "Früchtetee Beere 100 g", 9.2m),
        ("Tee und Getränke", "Mineralwasser 0,5 l", 3.2m),
        ("Tee und Getränke", "Apfelsaft Gespritzt 0,5 l", 4.2m),
        ("Textil und Zubehör", "Zirbenkissen", 34.00m),
        ("Textil und Zubehör", "Bademantel Waffelpiqué M", 69.00m),
        ("Textil und Zubehör", "Badeschlappen Filz", 19.00m),
        ("Textil und Zubehör", "Saunatuch Leinen", 42.00m),
    ];

    /// <summary>Artikel im Mandanten, der gerade gesetzt ist.</summary>
    public static async Task AddArticlesAsync(AispaDbContext db, CancellationToken ct)
    {
        // Steuersätze der Beispiele mit der Steuerberatung bestätigen; Bäder/Saunen sind in Österreich ermäßigt (13 %).
        db.Articles.Add(new Article { Name = SaunaDayPass, Price = 32.00m, TaxCategory = TaxCategory.Reduced2, RevenueAccountId = PosModel.Treatments.Id });
        db.Articles.AddRange(Catalog.Select(a => new Article
        {
            Name = a.Name,
            Price = a.Price,
            Category = a.Category,
            TaxCategory = TaxCategory.Normal,
            RevenueAccountId = PosModel.Products.Id,
        }));
        await db.SaveChangesAsync(ct);

        // Eintritte in die Sauna rechnet die Kassa mit dem Tageseintritt ab; der Ruheraum bleibt ohne Artikel (kostenlos zum Termin).
        var dayPass = await db.Articles.Where(a => a.Name == SaunaDayPass).Select(a => a.Id).FirstAsync(ct);
        await db.Rooms.Where(r => r.IsArea && r.Name == "Finnische Sauna").ExecuteUpdateAsync(s => s.SetProperty(r => r.AdmissionArticleId, dayPass), ct);
        await AddRecommendationsAsync(db, ct);
    }

    /// <summary>Erfundene Aussteller fremder Gutscheine; „Sonstiger Aussteller“ hat jedes Spa schon.</summary>
    public static async Task AddVoucherIssuersAsync(AispaDbContext db, CancellationToken ct)
    {
        db.ThirdPartyVoucherIssuers.AddRange(
            new ThirdPartyVoucherIssuer { Name = "Stadtgutschein Musterstadt", ReceptionNote = "Gutschein einbehalten und auf der Rückseite abzeichnen.", NumberRequired = true },
            new ThirdPartyVoucherIssuer { Name = "Erholungskarte Alpenblick", ReceptionNote = "Betrag vor dem Kassieren im Portal des Ausstellers abbuchen.", NumberRequired = true, BalanceStaysWithIssuer = true },
            new ThirdPartyVoucherIssuer { Name = "Auszeit-Portal Seerose", ReceptionNote = "Code im Portal als eingelöst markieren.", NumberRequired = true, IsServiceVoucher = true });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>„Passt dazu“ (Slice 115): Massagen mit Öl empfehlen das Massageöl, Gesichtsbehandlungen die Gesichtscreme.</summary>
    private static async Task AddRecommendationsAsync(AispaDbContext db, CancellationToken ct)
    {
        (string Article, string[] Treatments)[] pairs =
        [
            ("Massageöl Lavendel 100 ml", ["Lava-Hot-Stone-Massage (60 Min.)", "Lava-Hot-Stone-Massage (90 Min.)", "Klassische Massage"]),
            ("Gesichtscreme Hydro 50 ml", ["Gesichtsbehandlung Klassik", "Hydrafacial"]),
        ];
        foreach (var (article, treatments) in pairs)
        {
            var articleId = await db.Articles.Where(a => a.Name == article).Select(a => a.Id).FirstAsync(ct);
            var treatmentIds = await db.Treatments.Where(t => treatments.Contains(t.Name)).Select(t => t.Id).ToListAsync(ct);
            db.TreatmentRecommendedArticles.AddRange(treatmentIds.Select(id => new TreatmentRecommendedArticle { TreatmentId = id, ArticleId = articleId }));
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Eine Kasse je Standort; der Startbeleg trägt die Zeit von <paramref name="pos"/>.</summary>
    public static async Task<Dictionary<Guid, Guid>> CreateRegistersAsync(PosService pos, AispaDbContext db, CancellationToken ct)
    {
        var registers = new Dictionary<Guid, Guid>();
        // Erfundene Firmendaten für Beleg, Rechnung, Sofortüberweisung und Impressum; die Standorte übernehmen sie (ADR 0052).
        await db.Tenants.Where(t => t.Id == db.CurrentTenantId).ExecuteUpdateAsync(s => s
            .SetProperty(t => t.LegalName, "AISPA Day Spa GmbH")
            .SetProperty(t => t.Street, "Kärntner Straße 1")
            .SetProperty(t => t.PostalCode, "1010")
            .SetProperty(t => t.City, "Wien")
            .SetProperty(t => t.Phone, "+43 1 000 00 00")
            .SetProperty(t => t.Email, "office@aispa.test")
            .SetProperty(t => t.Website, "https://aispa.test")
            .SetProperty(t => t.PrivacyUrl, "https://aispa.test/datenschutz")
            .SetProperty(t => t.VatId, "ATU00000000")
            .SetProperty(t => t.CompanyRegisterNumber, "FN 000000a")
            .SetProperty(t => t.CompanyRegisterCourt, "Handelsgericht Wien")
            .SetProperty(t => t.AccountHolder, "AISPA Day Spa GmbH")
            .SetProperty(t => t.Iban, "AT611904300234573201")
            .SetProperty(t => t.Bic, "BKAUATWW")
            .SetProperty(t => t.BusinessPurpose, "Betrieb von Day-Spas mit Massagen, Kosmetik und Saunabereich")
            .SetProperty(t => t.SupervisoryAuthority, "Magistratisches Bezirksamt für den 1. Bezirk")
            .SetProperty(t => t.ChamberAndRules, "Mitglied der Wirtschaftskammer Wien; Gewerbeordnung, abrufbar unter www.ris.bka.gv.at"), ct);
        var locations = await db.Locations.AsNoTracking().OrderBy(l => l.Name).ToListAsync(ct);
        var n = 0;
        foreach (var location in locations)
        {
            n++;
            var code = location.Name.Split(' ')[0].ToUpperInvariant().Replace("Ö", "OE", StringComparison.Ordinal) + "-1";
            var created = await pos.CreateRegisterAsync(new CashRegisterInput(location.Id, code, FiscalCountry.AT,
                $"AISPA Day Spa {location.Name}\nBeispielgasse {n}, Österreich\nUID ATU00000000",
                "AISPA Day Spa GmbH", "AT611904300234573201", null), ct);
            registers[location.Id] = created.Value?.Id ?? throw new InvalidOperationException(created.Error?.Message);
        }

        return registers;
    }
}
