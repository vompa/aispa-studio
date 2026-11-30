using System.Net.Http.Json;
using AispaStudio.Api.Data;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>No-Shows und Stornos im Management-Bericht je Person und je Behandlung; Absagen durch den Betrieb getrennt.</summary>
public sealed class ReportLossBreakdownTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string ReportPath(TestSpa spa) =>
        $"/api/reports/locations/{spa.Location.Id}/management?from={TestSpa.Monday:yyyy-MM-dd}&until={TestSpa.Monday:yyyy-MM-dd}";

    /// <summary>
    /// Anna: zwei No-Shows (Massage 79 €) und ein Storno des Gastes (Fußpflege 40 €); Ben: ein Storno des Gastes und eine Absage durch den Betrieb (beide Massage).
    /// </summary>
    private async Task<(TestSpa Spa, TreatmentDto Foot)> ScenarioAsync()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var foot = await spa.PostAsync<TreatmentDto>("/api/treatments",
            new TreatmentInput("Fußpflege", 30, 0, 0, 40m, [spa.Massage.Id], [spa.RoomA.Id, spa.RoomB.Id], []), Ct);
        foreach (var hour in new[] { 10, 12 })
        {
            await spa.SetStatusAsync((await spa.BookOkAsync(TestSpa.At(hour), Ct, spa.Anna.Id)).Id, AppointmentStatus.NoShow, Ct);
        }

        var footAppointment = (await spa.BookAsync(TestSpa.At(14), Ct, spa.Anna.Id, treatment: foot)).EnsureSuccessStatusCode();
        await CancelAsync(spa, (await TestSpa.ReadAsync<AppointmentDto>(footAppointment, Ct)).Id);
        await CancelAsync(spa, (await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Ben.Id)).Id);
        var byBusiness = await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Ben.Id);
        await CancelAsync(spa, byBusiness.Id);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Appointments.Where(a => a.Id == byBusiness.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.CancelledByBusiness, true), Ct);
        return (spa, foot);
    }

    private static Task<AppointmentDto> CancelAsync(TestSpa spa, Guid appointmentId) =>
        spa.PostAsync<AppointmentDto>($"/api/appointments/{appointmentId}/cancel", new CancelAppointmentRequest(null), Ct);

    [Fact]
    public async Task Ausfälle_stehen_je_Person_und_je_Behandlung_nach_Menge_geordnet()
    {
        var (spa, foot) = await ScenarioAsync();

        var report = await spa.GetAsync<ManagementReportDto>(ReportPath(spa), Ct);

        // Given Anna mit zwei No-Shows und einem Storno, Ben mit einem Storno und einer Absage durch den Betrieb
        Assert.Equal([(spa.Anna.Id, "Anna", 2, 1, 0, 198m), (spa.Ben.Id, "Ben", 0, 1, 1, 79m)],
            report.LossesByEmployee!.Select(l => (l.Id, l.Name, l.NoShows, l.Cancellations, l.CancelledByBusiness, l.LostRevenue)));
        Assert.Equal([(spa.MassageTreatment.Id, "Massage", 2, 1, 1, 237m), (foot.Id, "Fußpflege", 0, 1, 0, 40m)],
            report.LossesByTreatment!.Select(l => (l.Id, l.Name, l.NoShows, l.Cancellations, l.CancelledByBusiness, l.LostRevenue)));
    }

    [Fact]
    public async Task Absage_durch_den_Betrieb_zählt_nicht_als_Storno_des_Gastes_und_nicht_als_entgangener_Umsatz()
    {
        var (spa, _) = await ScenarioAsync();

        var report = await spa.GetAsync<ManagementReportDto>(ReportPath(spa), Ct);

        // Then steht die Absage getrennt, das Storno des Berichts zählt weiter alle Stornos, und ihr Preis fehlt in den Zeilen von Ben
        Assert.Equal(1, report.CancelledByBusiness);
        Assert.Equal(3, report.Cancellations);
        Assert.Equal(79m, Assert.Single(report.LossesByEmployee!, l => l.Id == spa.Ben.Id).LostRevenue);
    }

    [Fact]
    public async Task Die_Zeilen_ergeben_zusammen_die_Zahlen_des_Berichts()
    {
        var (spa, _) = await ScenarioAsync();

        var report = await spa.GetAsync<ManagementReportDto>(ReportPath(spa), Ct);

        foreach (var rows in new[] { report.LossesByEmployee!, report.LossesByTreatment! })
        {
            Assert.Equal(report.NoShows, rows.Sum(l => l.NoShows));
            Assert.Equal(report.Cancellations, rows.Sum(l => l.Cancellations + l.CancelledByBusiness));
            Assert.Equal(report.CancelledByBusiness, rows.Sum(l => l.CancelledByBusiness));
        }
    }

    [Fact]
    public async Task Ohne_Betragsrecht_fehlt_der_entgangene_Umsatz_aber_die_Anzahlen_bleiben()
    {
        var (spa, _) = await ScenarioAsync();
        var person = await spa.CreateEmployeeAsync("Mara", [spa.Massage.Id], spa.Location.Id, Ct);
        using var manager = await ChannelTests.StaffAppAsync(spa, StaffRole.Manager, person.Id, Ct);

        var report = await manager.GetFromJsonAsync<ManagementReportDto>(ReportPath(spa), TestSpa.Json, Ct);

        Assert.True(report!.AmountsHidden);
        Assert.All(report.LossesByEmployee!.Concat(report.LossesByTreatment!), l => Assert.Null(l.LostRevenue));
        Assert.Equal(2, report.LossesByEmployee!.Sum(l => l.NoShows));
    }
}
