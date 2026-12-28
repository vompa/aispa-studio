using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Reporting;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Gästelisten und Vorschau im Management-Bericht: verlorene Gäste, Gäste ohne Folgetermin, älteste offene Anfrage und Raumauslastung der nächsten Tage.</summary>
public sealed class ReportGuestListTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Die Testtermine liegen am Montag zwischen 9 und 17 Uhr; mit dieser Uhr sind sie alle vorbei, egal wann der Test läuft.</summary>
    private static DateTimeOffset AfterAppointments => TestSpa.At(23);

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>Bericht für den Testmontag mit fester Uhr, aufgerufen wie die App (<paramref name="guests"/>: mit Recht auf Gästenamen).</summary>
    private async Task<ManagementReportDto> ReportAsync(TestSpa spa, bool guests)
    {
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(new FixedTime(AfterAppointments))));
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return (await scope.ServiceProvider.GetRequiredService<ManagementReports>()
            .ManagementAsync(spa.Location.Id, TestSpa.Monday, TestSpa.Monday, true, Ct, guests: guests))!;
    }

    private static Task<AppointmentDto> CancelAsync(TestSpa spa, Guid appointmentId) =>
        spa.PostAsync<AppointmentDto>($"/api/appointments/{appointmentId}/cancel", new CancelAppointmentRequest(null), Ct);

    /// <summary>Eva (Standardgast) war um 10 Uhr da; Udo war um 12 Uhr da und hat eine Woche später den nächsten Termin.</summary>
    private async Task<TestSpa> VisitsScenarioAsync()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var udo = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Udo", $"Bald{Guid.NewGuid():N}", null, null, null, null), Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Ben.Id, customer: udo.Id);
        await spa.BookOkAsync(TestSpa.At(10, date: TestSpa.Monday.AddDays(7)), Ct, spa.Anna.Id, customer: udo.Id);
        return spa;
    }

    [Fact]
    public async Task Verlorene_Gäste_nennen_No_Show_und_Gast_Storno_aber_nicht_die_Absage_durch_den_Betrieb_neueste_zuerst()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.SetStatusAsync((await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id)).Id, AppointmentStatus.NoShow, Ct);
        await CancelAsync(spa, (await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Anna.Id)).Id);
        var byBusiness = await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Anna.Id);
        await CancelAsync(spa, byBusiness.Id);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Appointments.Where(a => a.Id == byBusiness.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.CancelledByBusiness, true), Ct);
        }

        var report = await ReportAsync(spa, guests: true);

        // Given ein No-Show um 10 Uhr, ein Storno des Gastes um 12 Uhr und eine Absage durch den Betrieb um 14 Uhr
        // Then stehen die ersten beiden da, das Storno zuerst, und die Absage fehlt
        Assert.Equal([(spa.Customer.Id, TestSpa.Monday, "Massage", false), (spa.Customer.Id, TestSpa.Monday, "Massage", true)],
            report.LostGuests!.Select(g => (g.CustomerId, g.Date, g.Treatment, g.NoShow)));
    }

    [Fact]
    public async Task Gast_ohne_Folgetermin_steht_in_der_Liste_Gast_mit_künftigem_Termin_nicht()
    {
        var spa = await VisitsScenarioAsync();

        var report = await ReportAsync(spa, guests: true);

        // Given Eva war da ohne neuen Termin, Udo war da und hat einen Termin vor sich
        // Then steht nur Eva in der Liste, und die Anzahl zählt sie
        Assert.False(report.GuestNamesHidden);
        var eva = Assert.Single(report.GuestsWithoutFollowUp!);
        Assert.Equal((spa.Customer.Id, TestSpa.Monday, "Massage"), (eva.CustomerId, eva.LastVisit, eva.Treatment));
        Assert.Equal(1, report.GuestsWithoutFollowUpCount);
    }

    [Fact]
    public async Task Ohne_Recht_auf_Gästenamen_fehlen_beide_Listen_aber_die_Anzahl_bleibt()
    {
        var spa = await VisitsScenarioAsync();

        var report = await ReportAsync(spa, guests: false);

        Assert.True(report.GuestNamesHidden);
        Assert.Null(report.LostGuests);
        Assert.Null(report.GuestsWithoutFollowUp);
        Assert.Equal(1, report.GuestsWithoutFollowUpCount);
    }

    [Fact]
    public async Task Älteste_offene_Anfrage_ist_ihr_Alter_in_ganzen_Tagen_ohne_Anfrage_fehlt_sie()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var empty = await ReportAsync(await TestSpa.CreateAsync(fixture, Ct), guests: true);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            foreach (var received in new[] { AfterAppointments.AddDays(-3).AddHours(-1), AfterAppointments.AddHours(-2) })
            {
                db.InboundMails.Add(new InboundMail
                {
                    MessageId = $"m-{Guid.NewGuid():N}",
                    From = "neu@example.at",
                    To = "spa@example.at",
                    Subject = "Frage",
                    Body = "Bitte melden",
                    ReceivedAt = received,
                    Status = InboundMailStatus.NeedsReview,
                    LocationId = spa.Location.Id,
                });
            }

            await db.SaveChangesAsync(Ct);
        }

        var report = await ReportAsync(spa, guests: true);

        Assert.Equal(3, report.OldestOpenRequestDays);
        Assert.Null(empty.OldestOpenRequestDays);
    }

    [Fact]
    public async Task Raumauslastung_der_nächsten_Tage_hat_vierzehn_Einträge_und_zeigt_den_Tag_mit_Termin()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);

        var report = await ReportAsync(spa, guests: true);

        // Given eine Massage am Montag (65 Minuten mit Vor- und Nachbereitung), der Sonntag ist geschlossen
        // Then stehen vierzehn Tage ab heute da; der Montag ist belegt, der Sonntag 0
        var days = report.RoomLoadAhead!;
        Assert.Equal(14, days.Count);
        Assert.Equal(TestSpa.Monday, days[0].Date);
        Assert.True(days[0].Utilization > 0);
        Assert.Equal(1, days[0].Appointments);
        Assert.Equal(0, days.Single(d => d.Date == TestSpa.Monday.AddDays(6)).Utilization);
    }
}
