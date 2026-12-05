using System.Net;
using System.Net.Http.Json;
using AispaStudio.Api.Data;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Buchungsvorlieben einer Kundin: Therapeut:in (bevorzugt oder fest), Tage und Zeiten, Vorschlag aus der Historie.</summary>
public sealed class CustomerBookingPreferencesTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Vorlieben_speichern_pruefen_und_loeschen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var path = $"/api/customers/{spa.Customer.Id}/booking-preferences";
        Assert.Null((await spa.GetAsync<CustomerDto>($"/api/customers/{spa.Customer.Id}", Ct)).Booking);

        var saved = await spa.PutAsync<CustomerDto>(path,
            new CustomerBookingPreferences(spa.Anna.Id, true, [DayOfWeek.Thursday, DayOfWeek.Tuesday, DayOfWeek.Thursday], new(14, 0), new(18, 0)), Ct);
        Assert.Equal(spa.Anna.Id, saved.Booking!.EmployeeId);
        Assert.True(saved.Booking.EmployeeFixed);
        Assert.Equal([DayOfWeek.Tuesday, DayOfWeek.Thursday], saved.Booking.Weekdays);
        Assert.Equal(new TimeOnly(14, 0), saved.Booking.From);

        foreach (var wrong in new[]
        {
            new CustomerBookingPreferences(null, true),
            new CustomerBookingPreferences(Guid.NewGuid()),
            new CustomerBookingPreferences(From: new(18, 0), Until: new(14, 0)),
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await spa.Client.PutAsJsonAsync(path, wrong, TestSpa.Json, Ct)).StatusCode);
        }

        Assert.Null((await spa.PutAsync<CustomerDto>(path, new CustomerBookingPreferences(), Ct)).Booking);
    }

    [Fact]
    public async Task Vorschlag_aus_der_Historie_und_Kalender_zeigt_Vorlieben()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var suggestionPath = $"/api/customers/{spa.Customer.Id}/booking-preferences/suggestion";
        Assert.Null((await spa.GetAsync<CustomerPreferenceSuggestion>(suggestionPath, Ct)).Text);

        foreach (var (weeksAgo, employee) in new[] { (1, spa.Anna), (2, spa.Anna), (3, spa.Ben), (4, spa.Anna) })
        {
            var past = await spa.BookOkAsync(TestSpa.At(14, date: TestSpa.Monday.AddDays(-7 * weeksAgo)), Ct, employee.Id);
            await spa.SetStatusAsync(past.Id, AppointmentStatus.Completed, Ct);
        }

        var suggestion = await spa.GetAsync<CustomerPreferenceSuggestion>(suggestionPath, Ct);
        Assert.Equal(4, suggestion.Visits);
        Assert.Equal(spa.Anna.Id, suggestion.EmployeeId);
        Assert.Equal(3, suggestion.WithEmployee);
        Assert.Equal(DayOfWeek.Monday, suggestion.Weekday);
        Assert.Equal(new TimeOnly(12, 0), suggestion.From);
        Assert.Equal("3 von 4 Besuchen bei Anna · meist Montag · meist nachmittags", suggestion.Text);

        await spa.PutAsync<CustomerDto>($"/api/customers/{spa.Customer.Id}/booking-preferences", new CustomerBookingPreferences(spa.Anna.Id, true), Ct);
        await spa.PutAsync<CustomerPreferences>($"/api/reports/customers/{spa.Customer.Id}/preferences",
            new CustomerPreferences("kräftig", "Lavendel", null, null, true, null, null, null), Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);

        var day = await spa.GetAsync<CalendarDay>($"/api/locations/{spa.Location.Id}/calendar?date={TestSpa.Monday:yyyy-MM-dd}", Ct);
        var guest = Assert.Single(day.Guests!);
        Assert.Equal(spa.Anna.Id, guest.Booking!.EmployeeId);
        Assert.True(guest.Booking.EmployeeFixed);
        Assert.Equal("Druck: kräftig · Duft: Lavendel · wenig Gespräch", guest.Likes);
    }

    [Fact]
    public async Task Vorschlag_nennt_keine_ausgeschiedene_Person()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        foreach (var weeksAgo in new[] { 1, 2, 3 })
        {
            var past = await spa.BookOkAsync(TestSpa.At(14, date: TestSpa.Monday.AddDays(-7 * weeksAgo)), Ct, spa.Anna.Id);
            await spa.SetStatusAsync(past.Id, AppointmentStatus.Completed, Ct);
        }

        // Direkt gesetzt: die API nimmt eine Person nur ohne spätere Termine heraus, und die Testwoche liegt in der Zukunft.
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            await db.Employees.Where(e => e.Id == spa.Anna.Id).ExecuteUpdateAsync(u => u.SetProperty(e => e.IsActive, false), Ct);
        }

        var suggestion = await spa.GetAsync<CustomerPreferenceSuggestion>($"/api/customers/{spa.Customer.Id}/booking-preferences/suggestion", Ct);
        Assert.Null(suggestion.EmployeeId);
        Assert.Null(suggestion.EmployeeName);
        Assert.Equal(0, suggestion.WithEmployee);
        Assert.Equal("meist Montag · meist nachmittags", suggestion.Text);
    }
}
