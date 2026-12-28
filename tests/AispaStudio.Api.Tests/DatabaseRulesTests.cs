using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Regeln der Datenbank, die Entity Framework nicht aus dem Modell erzeugt (<see cref="DatabaseRules"/>): Beim Neuerzeugen der ersten Migration gehen sie leicht verloren.</summary>
public sealed class DatabaseRulesTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Eine_neue_Datenbank_sperrt_Doppelbuchungen_je_Platz_und_erst_am_Ende_der_Transaktion()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();

        var rule = await db.Database.SqlQueryRaw<string>("""
            SELECT pg_get_constraintdef(oid) AS "Value" FROM pg_constraint WHERE conname = 'EX_ResourceBookings_NoOverlap'
            """).SingleAsync(Ct);

        Assert.Equal("""EXCLUDE USING gist ("ResourceId" WITH =, "Slot" WITH =, tstzrange("From", "Until") WITH &&) DEFERRABLE INITIALLY DEFERRED""", rule);
    }

    [Fact]
    public async Task Ein_neuer_geaenderter_oder_geloeschter_Beleg_setzt_den_Pruefstand_seiner_Kassa_zurueck_und_nur_ihren()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, other) = (await RegisterAsync(spa), await RegisterAsync(spa));
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        async Task CheckedAsync() => await db.Database.ExecuteSqlAsync($"""
            INSERT INTO aispa_maintenance.fiscal_history_checkpoint (tenant_id, register_id, through_nr) VALUES ({spa.TenantId}, {register.Id}, 1000), ({spa.TenantId}, {other.Id}, 1000)
            ON CONFLICT (tenant_id, register_id) DO UPDATE SET through_nr = 1000
            """, Ct);
        async Task<long> ThroughAsync(CashRegisterDto of) => await db.Database.SqlQuery<long>($"""
            SELECT through_nr AS "Value" FROM aispa_maintenance.fiscal_history_checkpoint WHERE tenant_id = {spa.TenantId} AND register_id = {of.Id}
            """).SingleAsync(Ct);

        await CheckedAsync();
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines", new BillLineInput(BillLineKind.Voucher, null, null, 1, 50m, 0, null, null, null, VoucherKind.MultiPurpose, null), Ct);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, bill.Open, null, null)]), Ct);
        // Zurückgesetzt; danach prüft die Kassa beim Beleg gleich wieder ein Stück weiter.
        Assert.True(await ThroughAsync(register) < 1000);
        Assert.Equal(1000, await ThroughAsync(other));

        await CheckedAsync();
        await db.Database.ExecuteSqlAsync($"""UPDATE aispa."Receipts" SET "Number" = "Number" WHERE "Id" = {receipt.Id}""", Ct);
        Assert.Equal((0, 1000), (await ThroughAsync(register), await ThroughAsync(other)));

        // Einfügen und Löschen an der Kassa vorbei; der Beleg oben prüft das Einfügen nicht, weil die Kassa danach selbst wieder zählt.
        var copy = Guid.NewGuid();
        await CheckedAsync();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO aispa."Receipts" SELECT (jsonb_populate_record(r, jsonb_build_object('Id', {copy}, 'Number', 999))).* FROM aispa."Receipts" r WHERE "Id" = {receipt.Id}
            """, Ct);
        Assert.Equal((0, 1000), (await ThroughAsync(register), await ThroughAsync(other)));

        await CheckedAsync();
        await db.Database.ExecuteSqlAsync($"""DELETE FROM aispa."Receipts" WHERE "Id" = {copy}""", Ct);
        Assert.Equal((0, 1000), (await ThroughAsync(register), await ThroughAsync(other)));
    }

    [Fact]
    public async Task Die_erste_Migration_laesst_sich_ganz_zurueckrollen_und_neu_anlegen()
    {
        await using var db = new AispaDbContextDesignTimeFactory().CreateDbContext([]);
        db.Database.SetConnectionString(await fixture.CreateDatabaseAsync(Ct));
        var migrator = db.GetInfrastructure().GetRequiredService<IMigrator>();

        await migrator.MigrateAsync(null, Ct);
        await migrator.MigrateAsync(Migration.InitialDatabase, Ct);
        var left = await db.Database.SqlQueryRaw<int>("""
            SELECT count(*)::int AS "Value" FROM pg_class WHERE relkind = 'r' AND relnamespace::regnamespace::text IN ('aispa', 'aispa_maintenance', 'health', 'hr')
            """).SingleAsync(Ct);
        await migrator.MigrateAsync(null, Ct);

        Assert.Equal(0, left);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(Ct));
    }

    [Fact]
    public async Task Eine_aeltere_Kassa_behaelt_ihre_Kassen_ID_beim_Aktualisieren()
    {
        await using var db = new AispaDbContextDesignTimeFactory().CreateDbContext([]);
        db.Database.SetConnectionString(await fixture.CreateDatabaseAsync(Ct));
        var migrator = db.GetInfrastructure().GetRequiredService<IMigrator>();
        await migrator.MigrateAsync("20261228095927_TenantPrivacyUrl", Ct);
        await db.Database.ExecuteSqlRawAsync("""
            SET LOCAL session_replication_role = replica;
            INSERT INTO aispa."CashRegisters" ("Id", "LocationId", "Code", "Country", "IsPractice", "ReceiptHeader", "IsActive", "CreatedAt",
                "LastReceiptNumber", "TurnoverCounter", "TenantId")
            VALUES (gen_random_uuid(), gen_random_uuid(), 'WIEN-1', 'AT', true, '', true, now(), 7, 0, gen_random_uuid());
            """, Ct);

        await migrator.MigrateAsync(null, Ct);

        Assert.Equal("WIEN-1", await db.Database.SqlQueryRaw<string>("""SELECT "FiscalId" AS "Value" FROM aispa."CashRegisters" """).SingleAsync(Ct));
        Assert.Equal("WIEN-1", RegisterCodes.DocumentPrefix("WIEN-1", "WIEN-1"));

        // Eine neue Kassa hat eine eigene Kassen-ID: Zurückrollen würde sie verlieren und bleibt deshalb aus.
        await db.Database.ExecuteSqlRawAsync("""UPDATE aispa."CashRegisters" SET "FiscalId" = 'WIEN-1-0199' """, Ct);
        var failure = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => migrator.MigrateAsync("20261228095927_TenantPrivacyUrl", Ct));
        Assert.Contains("Zurückrollen nicht möglich", failure.MessageText, StringComparison.Ordinal);
    }

    private static Task<CashRegisterDto> RegisterAsync(TestSpa spa) => spa.PostAsync<CashRegisterDto>("/api/pos/registers",
        new CashRegisterInput(spa.Location.Id, $"R-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678", "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
}
