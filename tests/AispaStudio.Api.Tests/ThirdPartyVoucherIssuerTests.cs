using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AispaStudio.Api.Tests;

/// <summary>Aussteller fremder Gutscheine: Rechte, Mandantentrennung, Namen und der feste „Sonstige Aussteller“ (T-453).</summary>
public sealed class ThirdPartyVoucherIssuerTests(ApiFixture fixture)
{
    private const string Path = "/api/voucher-issuers";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Nur_wer_Firmeneinstellungen_pflegt_sieht_die_Aussteller_und_nur_die_des_eigenen_Spas()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var created = await spa.PostAsync<ThirdPartyVoucherIssuerDto>(Path, new ThirdPartyVoucherIssuerInput("Stadtbonus", "Nummer prüfen.", true), Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);

        var read = await reception.GetAsync(Path, Ct);
        var write = await reception.PostAsJsonAsync(Path, new ThirdPartyVoucherIssuerInput("Fremd"), TestSpa.Json, Ct);
        var foreign = await other.Client.PutAsJsonAsync($"{Path}/{created.Id}", new ThirdPartyVoucherIssuerInput("Gekapert"), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.DoesNotContain(await other.GetAsync<List<ThirdPartyVoucherIssuerDto>>(Path, Ct), i => i.Id == created.Id);
    }

    [Fact]
    public async Task Ein_Name_gilt_unter_den_aktiven_nur_einmal_und_wird_durch_Stilllegen_frei()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var first = await spa.PostAsync<ThirdPartyVoucherIssuerDto>(Path, new ThirdPartyVoucherIssuerInput("Stadtbonus"), Ct);

        var twice = await spa.Client.PostAsJsonAsync(Path, new ThirdPartyVoucherIssuerInput("  stadtBONUS "), TestSpa.Json, Ct);
        await spa.PutAsync<ThirdPartyVoucherIssuerDto>($"{Path}/{first.Id}", new ThirdPartyVoucherIssuerInput("Stadtbonus", IsActive: false), Ct);
        await spa.PostAsync<ThirdPartyVoucherIssuerDto>(Path, new ThirdPartyVoucherIssuerInput("Stadtbonus"), Ct);
        var revived = await spa.Client.PutAsJsonAsync($"{Path}/{first.Id}", new ThirdPartyVoucherIssuerInput("Stadtbonus"), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, revived.StatusCode);
    }

    [Fact]
    public async Task Jedes_Spa_hat_den_Sonstigen_Aussteller_er_laesst_sich_abschalten_aber_nicht_umbenennen_oder_loeschen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var fixedIssuer = Assert.Single(await spa.GetAsync<List<ThirdPartyVoucherIssuerDto>>(Path, Ct), i => i.IsOther);
        // Feste Id: Einzelplatz und zentrale Datenbank legen dieselbe Zeile an, der Abgleich führt sie zusammen.
        Assert.Equal(spa.TenantId, fixedIssuer.Id);

        var renamed = await spa.Client.PutAsJsonAsync($"{Path}/{fixedIssuer.Id}", new ThirdPartyVoucherIssuerInput("Anders"), TestSpa.Json, Ct);
        var deleted = await spa.Client.DeleteAsync($"{Path}/{fixedIssuer.Id}", Ct);
        var off = await spa.PutAsync<ThirdPartyVoucherIssuerDto>($"{Path}/{fixedIssuer.Id}", new ThirdPartyVoucherIssuerInput(fixedIssuer.Name, IsActive: false), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, renamed.StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, deleted.StatusCode);
        Assert.False(off.IsActive);
        Assert.True(off.IsOther);
    }

    [Fact]
    public async Task Die_Datenbank_laesst_denselben_Namen_auch_in_anderer_Schreibweise_nicht_zweimal_zu()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PostAsync<ThirdPartyVoucherIssuerDto>(Path, new ThirdPartyVoucherIssuerInput("Kartenwelt"), Ct);
        using var scope = fixture.Factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();

        // Am Dienst vorbei, wie bei zwei gleichzeitigen Anlagen.
        db.ThirdPartyVoucherIssuers.Add(new ThirdPartyVoucherIssuer { Name = "KARTENWELT" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Ein_nach_Verbindungsfehler_wiederholtes_Anlegen_behaelt_den_Sonstigen_Aussteller()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var tenant = new Tenant { Name = "Wiederholt", Country = "AT", CreatedAt = DateTimeOffset.UtcNow };
        var attempts = 0;

        // Wie Registrierung und Einrichtung: dieselbe Spa-Instanz, neue Transaktion.
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            attempts++;
            await using var transaction = await db.Database.BeginTransactionAsync(Ct);
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync(Ct);
            if (attempts == 1)
            {
                throw new NpgsqlException("Verbindung weg", new IOException("weg"));
            }

            await transaction.CommitAsync(Ct);
        });

        Assert.Equal(2, attempts);
        Assert.Equal(1, await db.ThirdPartyVoucherIssuers.IgnoreQueryFilters().AsNoTracking().CountAsync(i => i.Id == tenant.Id, Ct));
    }
}
