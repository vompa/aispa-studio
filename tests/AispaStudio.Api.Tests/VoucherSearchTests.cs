using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Gutschein suchen an der Kassa (T-284): nach Code-Teil, Käufer, Empfänger und Restwert. Die Treffer zeigen den Code nur maskiert, den vollen Code liefert erst das Übernehmen.
/// Recht wie das Einlösen (Buchen), ein fremder Mandant sieht nichts.
/// </summary>
public sealed class VoucherSearchTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Url(string? q, Guid? customerId = null) =>
        $"/api/pos/vouchers/search?q={Uri.EscapeDataString(q ?? "")}" + (customerId is { } id ? $"&customerId={id}" : "");

    private static async Task<CashRegisterDto> RegisterAsync(TestSpa spa) =>
        await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"S-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
                "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    private static async Task<VoucherDto> SellAsync(TestSpa spa, CashRegisterDto register, decimal value, Guid? buyer)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, buyer, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, value, 0, null, null, null, VoucherKind.MultiPurpose, null), Ct);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, bill.Open, null, null)]), Ct);
        return Assert.Single(receipt.IssuedVouchers);
    }

    private static async Task InTenantAsync(TestSpa spa, Func<IServiceProvider, Task> work)
    {
        await using var scope = spa.Fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        await work(scope.ServiceProvider);
    }

    /// <summary>Online-Bestellung direkt in der Datenbank: Empfänger zu einem Gutschein, am angegebenen Standort.</summary>
    private static Task OrderAsync(TestSpa spa, Guid locationId, Guid voucherId, string recipient) => InTenantAsync(spa, async services =>
    {
        var online = services.GetRequiredService<OnlineDbContext>();
        online.VoucherOrders.Add(new VoucherOrder
        {
            TokenHash = RandomNumberGenerator.GetBytes(32),
            LocationId = locationId,
            CustomerId = spa.Customer.Id,
            VoucherId = voucherId,
            Amount = 50m,
            Currency = "EUR",
            BuyerEmail = "kauf@example.at",
            RecipientName = recipient,
            Language = "de",
            CreatedAt = DateTimeOffset.UtcNow,
            PrivacyAcceptedAt = DateTimeOffset.UtcNow,
            PrivacyNoticeVersion = "1",
            Provider = "Test",
        });
        await online.SaveChangesAsync(Ct);
    });

    private static Task<VoucherSearchResult> SearchAsync(TestSpa spa, string? q, Guid? customerId = null) =>
        spa.GetAsync<VoucherSearchResult>(Url(q, customerId), Ct);

    [Fact]
    public async Task Die_Rezeption_sucht_und_uebernimmt_Therapeut_und_Backoffice_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var voucher = await SellAsync(spa, await RegisterAsync(spa), 50m, spa.Customer.Id);

        foreach (var (role, expected) in new[]
        {
            (StaffRole.Reception, HttpStatusCode.OK),
            (StaffRole.Therapist, HttpStatusCode.Forbidden),
            (StaffRole.Backoffice, HttpStatusCode.Forbidden),
        })
        {
            using var client = await TestUsers.ClientAsync(fixture, Ct, role, [spa.Location.Id]);
            Assert.Equal(expected, (await client.GetAsync(Url(spa.Customer.LastName), Ct)).StatusCode);
            Assert.Equal(expected, (await client.PostAsync($"/api/pos/vouchers/{voucher.Id}/pick", null, Ct)).StatusCode);
        }
    }

    [Fact]
    public async Task Die_Suche_findet_Code_Teil_Kaeufer_und_Restwert_maskiert_den_Code_und_kennzeichnet_Abgelaufene()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var voucher = await SellAsync(spa, register, 37.40m, spa.Customer.Id);
        var expired = await SellAsync(spa, register, 21.30m, null);
        var used = await SellAsync(spa, register, 37.40m, null);
        var large = await SellAsync(spa, register, 1000m, null);
        await InTenantAsync(spa, async services =>
        {
            var vouchers = services.GetRequiredService<AispaDbContext>().Vouchers;
            await vouchers.Where(v => v.Id == expired.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.ValidUntil, new DateOnly(2020, 1, 1)), Ct);
            await vouchers.Where(v => v.Id == used.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.Status, VoucherStatus.Redeemed).SetProperty(v => v.Balance, 0m), Ct);
        });
        var plain = voucher.Code.Replace("-", "", StringComparison.Ordinal);

        // Code-Teil über den Bindestrich hinweg, klein geschrieben und mit Leerzeichen.
        var response = await spa.Client.GetAsync(Url($"{plain[2..5]} {plain[5..9]}".ToLowerInvariant()), Ct);
        var body = await response.Content.ReadAsStringAsync(Ct);
        var byCode = Assert.Single((await response.Content.ReadFromJsonAsync<VoucherSearchResult>(TestSpa.Json, Ct))!.Hits);
        var byBuyer = await SearchAsync(spa, spa.Customer.LastName[..12].ToUpperInvariant());
        var byAmount = await SearchAsync(spa, "37,40");
        var old = Assert.Single((await SearchAsync(spa, "21,30")).Hits);

        Assert.Equal(voucher.Id, byCode.Id);
        Assert.Equal($"••••{voucher.Code[^4..]}", byCode.CodeMasked);
        Assert.DoesNotContain(voucher.Code, body, StringComparison.Ordinal);
        Assert.DoesNotContain(plain, body, StringComparison.Ordinal);
        Assert.Equal((37.40m, "EUR", false, false), (byCode.Balance, byCode.Currency, byCode.Expired, byCode.BelongsToCustomer));
        Assert.Equal($"{spa.Customer.FirstName} {spa.Customer.LastName}", byCode.BuyerName);
        Assert.Equal(voucher.Id, Assert.Single(byBuyer.Hits).Id);
        Assert.Equal((voucher.Id, 1), (Assert.Single(byAmount.Hits).Id, byAmount.Total));
        Assert.True(old.Expired);
        // Punkt als Tausendertrennzeichen („1.000“) und als Dezimalpunkt („37.40“).
        foreach (var (q, id) in new[] { ("1.000", large.Id), ("1.000,00", large.Id), ("37.40", voucher.Id) })
        {
            Assert.Equal(id, Assert.Single((await SearchAsync(spa, q)).Hits).Id);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await spa.Client.GetAsync(Url(" ab "), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await spa.Client.GetAsync("/api/pos/vouchers/search", Ct)).StatusCode);
    }

    [Fact]
    public async Task Eine_Zahl_mit_zwei_Ziffern_sucht_nur_den_Restwert_Nachname_Vorname_trifft_und_das_Kaufdatum_steht_dabei()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var voucher = await SellAsync(spa, register, 80m, spa.Customer.Id);
        var other = await SellAsync(spa, register, 50m, null);
        // Der Empfänger enthält „80“: bei zwei Zeichen zählt er nicht.
        await OrderAsync(spa, spa.Location.Id, other.Id, "Zimmer 80");
        // Verkauf kurz vor Mitternacht UTC: am Standort ist schon der nächste Tag.
        await InTenantAsync(spa, async services =>
        {
            var db = services.GetRequiredService<AispaDbContext>();
            var receiptId = await db.Vouchers.Where(v => v.Id == voucher.Id).Select(v => v.SoldOnReceiptId).SingleAsync(Ct);
            await db.Receipts.Where(r => r.Id == receiptId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.IssuedAt, new DateTimeOffset(2026, 3, 10, 23, 30, 0, TimeSpan.Zero)), Ct);
        });

        var byAmount = Assert.Single((await SearchAsync(spa, "80")).Hits);
        // Mit Gast sucht die Zahl bei allen, nicht nur in seinen Gutscheinen.
        var withGuest = await SearchAsync(spa, "50", spa.Customer.Id);
        var reversed = await SearchAsync(spa, $"{spa.Customer.LastName} {spa.Customer.FirstName}");

        Assert.Equal((voucher.Id, new DateOnly(2026, 3, 11)), (byAmount.Id, byAmount.SoldOn));
        Assert.Equal(other.Id, Assert.Single(withGuest.Hits).Id);
        Assert.Equal(voucher.Id, Assert.Single(reversed.Hits).Id);
    }

    [Fact]
    public async Task Die_Suche_findet_den_Empfaenger_und_nichts_aus_einem_fremden_Spa()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var voucher = await SellAsync(spa, register, 50m, null);
        var second = await SellAsync(spa, register, 50m, null);
        var foreign = await SellAsync(other, await RegisterAsync(other), 61.70m, other.Customer.Id);
        var recipient = $"Empfang{Guid.NewGuid():N}";
        var elsewhere = $"Fremd{Guid.NewGuid():N}";
        await OrderAsync(spa, spa.Location.Id, voucher.Id, recipient);
        // Bestellungen haben keinen Mandantenfilter: eine am fremden Standort darf auch den eigenen Gutschein nicht finden.
        await OrderAsync(spa, other.Location.Id, second.Id, elsewhere);
        await OrderAsync(other, other.Location.Id, foreign.Id, recipient);

        var found = await SearchAsync(spa, recipient[..20].ToLowerInvariant());

        Assert.Equal((voucher.Id, recipient, 1), (Assert.Single(found.Hits).Id, found.Hits[0].RecipientName, found.Total));
        foreach (var q in new[] { elsewhere, "61,70", other.Customer.LastName, foreign.Code })
        {
            var result = await SearchAsync(spa, q);
            Assert.Empty(result.Hits);
            Assert.Equal(0, result.Total);
        }

        Assert.Empty((await SearchAsync(spa, null, other.Customer.Id)).Hits);
    }

    [Fact]
    public async Task Bei_mehr_als_25_Treffern_zaehlt_Total_alle_und_die_Gutscheine_des_Gasts_stehen_zuerst()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var own = await SellAsync(spa, register, 33.30m, spa.Customer.Id);
        var template = await SellAsync(spa, register, 33.30m, null);
        await InTenantAsync(spa, async services =>
        {
            var db = services.GetRequiredService<AispaDbContext>();
            var sold = await db.Vouchers.AsNoTracking().SingleAsync(v => v.Id == template.Id, Ct);
            // Alle neuer als der Gutschein des Gasts: ohne Vorrang stünde er hinter Platz 25.
            db.Vouchers.AddRange(Enumerable.Range(1, 28).Select(i => new Voucher
            {
                Code = $"T284-{Guid.NewGuid():N}"[..19].ToUpperInvariant(),
                Kind = VoucherKind.MultiPurpose,
                InitialValue = 33.30m,
                Balance = 33.30m,
                SoldOnReceiptId = sold.SoldOnReceiptId,
                CreatedAt = sold.CreatedAt.AddMinutes(i),
            }));
            await db.SaveChangesAsync(Ct);
        });

        var all = await SearchAsync(spa, "33,30");
        var guestFirst = await SearchAsync(spa, "33,30", spa.Customer.Id);
        var guestOnly = await SearchAsync(spa, null, spa.Customer.Id);

        Assert.Equal((25, 30), (all.Hits.Count, all.Total));
        Assert.DoesNotContain(all.Hits, h => h.Id == own.Id);
        Assert.Equal((25, 30), (guestFirst.Hits.Count, guestFirst.Total));
        Assert.Equal((own.Id, true), (guestFirst.Hits[0].Id, guestFirst.Hits[0].BelongsToCustomer));
        Assert.Equal(1, guestFirst.Hits.Count(h => h.BelongsToCustomer));
        Assert.Equal((own.Id, 1), (Assert.Single(guestOnly.Hits).Id, guestOnly.Total));
    }

    [Fact]
    public async Task Uebernehmen_liefert_den_vollen_Code_ein_fremder_oder_aufgebrauchter_Gutschein_ist_nicht_gefunden()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var voucher = await SellAsync(spa, await RegisterAsync(spa), 50m, null);
        var url = $"/api/pos/vouchers/{voucher.Id}/pick";

        var picked = await TestSpa.ReadAsync<VoucherDto>(await spa.Client.PostAsync(url, null, Ct), Ct);

        Assert.Equal(voucher.Code, picked.Code);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PostAsync(url, null, Ct)).StatusCode);
        await InTenantAsync(spa, async services =>
        {
            var db = services.GetRequiredService<AispaDbContext>();
            // Das Übernehmen ist kein Versand: die Gutscheinliste zeigt den Gutschein weiter als „noch nicht versendet“.
            Assert.False(await db.SentDocuments.AnyAsync(d => d.TargetId == voucher.Id, Ct));
            await db.Vouchers.Where(v => v.Id == voucher.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.Status, VoucherStatus.Redeemed), Ct);
        });
        Assert.Equal(HttpStatusCode.NotFound, (await spa.Client.PostAsync(url, null, Ct)).StatusCode);
    }
}
