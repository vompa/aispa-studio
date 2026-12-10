using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Retention;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Gast ohne Namen (T-259, T-260): Seine Termine zählen nicht als Besuche der buchenden Person, der Umsatz bleibt, keine Wiederbuchungs-Mail, online „Für Gast n“.</summary>
public sealed partial class GuestVisitCountTests(ApiFixture fixture)
{
    private const int Days = 28;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [GeneratedRegex("#/einwilligung/(?<token>[A-Za-z0-9_-]+)")]
    private static partial Regex TokenPattern();

    /// <summary>Zwei Termine für Gast 1 und Gast 2, gebucht von der buchenden Person, hintereinander.</summary>
    private static async Task<GroupBookingResult> GuestsGroupAsync(TestSpa spa, CustomerDto booker, DateTimeOffset start, Guid? treatment = null)
    {
        var massage = treatment ?? spa.MassageTreatment.Id;
        var response = await spa.Client.PostAsJsonAsync("/api/appointment-groups", new GroupBookingRequest(spa.Location.Id, start,
            [new GroupBookingItem(massage, booker.Id, 0, PlaceholderGuest: 1), new GroupBookingItem(massage, booker.Id, 1, PlaceholderGuest: 2)], 30), TestSpa.Json, Ct);
        Assert.Equal(global::System.Net.HttpStatusCode.Created, response.StatusCode);
        return await TestSpa.ReadAsync<GroupBookingResult>(response, Ct);
    }

    [Fact]
    public async Task Termin_Panel_zaehlt_Besuche_letzten_Besuch_No_Shows_und_naechsten_Termin_ohne_Gast_Termine()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var own = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(own.Id, AppointmentStatus.Completed, Ct);
        var past = await GuestsGroupAsync(spa, spa.Customer, TestSpa.At(14, date: TestSpa.Monday.AddDays(7)));
        await spa.SetStatusAsync(past.Appointments[0].Id, AppointmentStatus.Completed, Ct);
        await spa.SetStatusAsync(past.Appointments[1].Id, AppointmentStatus.NoShow, Ct);
        await GuestsGroupAsync(spa, spa.Customer, TestSpa.At(14, date: TestSpa.Monday.AddDays(14)));

        var summary = await spa.GetAsync<CustomerSummary>($"/api/customers/{spa.Customer.Id}/summary", Ct);

        Assert.Equal((1, 0, null), (summary.Visits, summary.NoShows, summary.Next));
        Assert.Equal(TestSpa.Monday, summary.LastVisit);
        var insights = await spa.GetAsync<CustomerInsights>($"/api/customers/{spa.Customer.Id}/insights", Ct);
        Assert.Equal(1, insights.Visits);
        Assert.Empty(insights.NoShows);
    }

    [Fact]
    public async Task Umsatz_der_buchenden_Person_bleibt_auch_fuer_Termine_der_Gaeste()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
                "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        var group = await GuestsGroupAsync(spa, spa.Customer, TestSpa.At(10));
        var guestVisit = group.Appointments[0];
        await spa.SetStatusAsync(guestVisit.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, spa.Customer.Id, [guestVisit.Id]), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, guestVisit.Price, null, null)]), Ct);
        await spa.SetStatusAsync(guestVisit.Id, AppointmentStatus.Completed, Ct);

        var insights = await spa.GetAsync<CustomerInsights>($"/api/customers/{spa.Customer.Id}/insights", Ct);

        Assert.Equal(0, insights.Visits);
        Assert.Equal(guestVisit.Price, Assert.Single(insights.Revenue!).Total);
        Assert.Equal(guestVisit.Price, insights.Employees.Sum(e => e.Revenue));
        Assert.All(insights.Employees, e => Assert.Equal(0, e.Visits));
    }

    [Fact]
    public async Task Sterne_nach_Umsatz_bleiben_auch_wenn_der_Umsatz_nur_von_Terminen_der_Gaeste_kommt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var dear = await spa.PostAsync<TreatmentDto>("/api/treatments",
            new TreatmentInput("Teure Kur", 50, 5, 10, 1200m, [spa.Massage.Id], [spa.RoomA.Id, spa.RoomB.Id], []), Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
                "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        var visit = (await GuestsGroupAsync(spa, spa.Customer, TestSpa.At(10), dear.Id)).Appointments[0];
        await spa.SetStatusAsync(visit.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, spa.Customer.Id, [visit.Id]), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, visit.Price, null, null)]), Ct);
        await spa.SetStatusAsync(visit.Id, AppointmentStatus.Completed, Ct);

        var insights = await spa.GetAsync<CustomerInsights>($"/api/customers/{spa.Customer.Id}/insights", Ct);

        Assert.Equal((0, 2), (insights.Visits, insights.Stars));
    }

    [Fact]
    public async Task Folgetermin_Quote_im_Bericht_zaehlt_Gast_Termine_nicht_als_Besuch_der_buchenden_Person()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var own = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(own.Id, AppointmentStatus.Completed, Ct);
        await GuestsGroupAsync(spa, spa.Customer, TestSpa.At(10, date: TestSpa.Monday.AddDays(7)));

        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(new FixedTime(TestSpa.At(23)))));
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var report = (await scope.ServiceProvider.GetRequiredService<AispaStudio.Api.Reporting.ManagementReports>()
            .ManagementAsync(spa.Location.Id, TestSpa.Monday, TestSpa.Monday, true, Ct, guests: true))!;

        Assert.Equal(0m, report.Kpis.Single(k => k.Key == "rebookingRate").Value);
        Assert.Equal(spa.Customer.Id, Assert.Single(report.GuestsWithoutFollowUp!).CustomerId);
    }

    [Fact]
    public async Task Wiederbuchungs_Mail_gibt_es_nur_nach_eigenen_Terminen_nicht_nach_denen_der_Gaeste()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<RebookSettingsDto>("/api/retention/settings", new RebookSettingsDto(true, [new RebookIntervalDto(spa.MassageTreatment.Id, Days)]), Ct);
        var booker = await ConsentedGuestAsync(spa, "Nora");
        var regular = await ConsentedGuestAsync(spa, "Rita");
        var group = await GuestsGroupAsync(spa, booker, TestSpa.At(14));
        await Task.WhenAll(group.Appointments.Select(a => spa.SetStatusAsync(a.Id, AppointmentStatus.Completed, Ct)));
        var own = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id, customer: regular.Id);
        var last = await spa.SetStatusAsync(own.Id, AppointmentStatus.Completed, Ct);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var planned = await scope.ServiceProvider.GetRequiredService<RebookPlanner>().PlanAsync(last.End.AddDays(Days + 1), Ct);
        var reminders = await scope.ServiceProvider.GetRequiredService<AispaDbContext>().RebookReminders.AsNoTracking().Select(r => r.CustomerId).ToListAsync(Ct);

        Assert.Equal(1, planned);
        Assert.Equal([regular.Id], reminders);
    }

    [Fact]
    public async Task Meine_Termine_kennzeichnet_den_Termin_eines_Gastes_ohne_Namen_mit_der_Nummer()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var group = await GuestsGroupAsync(spa, spa.Customer, TestSpa.At(10, date: TestSpa.Monday.AddDays(7)));
        var own = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var appointments = await db.Appointments.AsNoTracking().Include(a => a.Treatment).Where(a => a.CustomerId == spa.Customer.Id).ToListAsync(Ct);
        var online = await scope.ServiceProvider.GetRequiredService<OnlinePortal>().ToOnlineAsync(appointments, Ct);

        Assert.Equal([1, 2, null], group.Appointments.Select(a => online.Single(o => o.Id == a.Id).PlaceholderGuest).Append(online.Single(o => o.Id == own.Id).PlaceholderGuest));
        Assert.All(group.Appointments, a => Assert.False(online.Single(o => o.Id == a.Id).CanMove));
    }

    private async Task<CustomerDto> ConsentedGuestAsync(TestSpa spa, string firstName)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var guest = await spa.PostAsync<CustomerDto>("/api/customers",
            new CustomerInput(firstName, $"Gast{suffix}", $"{firstName.ToLowerInvariant()}-{suffix}@example.at", null, null, null), Ct);
        await spa.PostAsync<MarketingConsentDto>($"/api/customers/{guest.Id}/marketing-consent", new MarketingConsentRequest(null), Ct);
        var mail = await fixture.Mailbox.WaitForAsync(guest.Email!, m => m.Subject.StartsWith("Bitte bestätigen", StringComparison.Ordinal), Ct);
        var token = TokenPattern().Match(mail.Text).Groups["token"].Value;
        using var online = fixture.CreateClient();
        Assert.True((await online.PostAsync($"/api/online/consent/{token}/confirm", null, Ct)).IsSuccessStatusCode);
        return guest;
    }
}
