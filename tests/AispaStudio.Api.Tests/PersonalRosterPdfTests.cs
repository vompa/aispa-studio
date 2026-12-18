using System.Net;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Persönlicher Dienstplan und „Dienste am Tag“ als PDF sowie die Öffnung je Tag im Wochenplan. Nur der veröffentlichte Stand, nie ein Grund einer Abwesenheit;
/// die Rezeption sieht den eigenen Plan und „Dienste am Tag“, aber keinen fremden Plan. Erwartete Texte stehen von Hand in den Tests.
/// </summary>
public sealed class PersonalRosterPdfTests(ApiFixture fixture)
{
    private static readonly DateOnly Monday = TestSpa.Monday;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string PersonUrl(Guid employeeId, int weeks = 1) => $"/api/employees/{employeeId}/roster/pdf?from=2027-03-03&weeks={weeks}";

    private static string AllUrl(Guid locationId) => $"/api/locations/{locationId}/roster/personal/pdf?from=2027-03-03&weeks=1";

    private static string DayUrl(Guid locationId, string date = "2027-03-01") => $"/api/locations/{locationId}/roster/day/pdf?date={date}";

    private static Task<RosterDayResult> PlanAsync(TestSpa spa, Guid employeeId, DateOnly date, bool draft = false, params RosterEntry[] entries) =>
        spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{employeeId}/{date:yyyy-MM-dd}", new RosterDayInput(entries, null, draft), Ct);

    private static async Task<byte[]> PdfAsync(HttpClient client, string url, string? keep = null)
    {
        var pdf = await client.GetByteArrayAsync(url, Ct);
        return keep is null ? pdf : PdfText.Keep(pdf, keep);
    }

    [Fact]
    public async Task Die_Rezeption_sieht_den_eigenen_Plan_und_die_Dienste_am_Tag_aber_keinen_fremden_Plan()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id], spa.Anna.Id);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);

        var own = await reception.GetAsync(PersonUrl(spa.Anna.Id), Ct);
        var foreign = await reception.GetAsync(PersonUrl(spa.Ben.Id), Ct);
        var all = await reception.GetAsync(AllUrl(spa.Location.Id), Ct);
        var day = await reception.GetAsync(DayUrl(spa.Location.Id), Ct);
        var byManager = await manager.GetAsync(PersonUrl(spa.Ben.Id), Ct);
        var allByManager = await manager.GetAsync(AllUrl(spa.Location.Id), Ct);

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, all.StatusCode);
        Assert.Equal(HttpStatusCode.OK, day.StatusCode);
        Assert.Equal(HttpStatusCode.OK, byManager.StatusCode);
        Assert.Equal(HttpStatusCode.OK, allByManager.StatusCode);
    }

    [Fact]
    public async Task Weder_ein_Entwurf_noch_der_Grund_einer_Abwesenheit_steht_in_einem_der_drei_PDFs()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await PlanAsync(spa, spa.Ben.Id, Monday, false, new RosterEntry(RosterKind.Vacation, null, null, null));
        await PlanAsync(spa, spa.Anna.Id, Monday.AddDays(2), true, new RosterEntry(RosterKind.Work, spa.Location.Id, new TimeOnly(7, 15), new TimeOnly(8, 45)));
        await PlanAsync(spa, spa.Anna.Id, Monday.AddDays(3), true, new RosterEntry(RosterKind.Sick, null, null, null));

        var person = await PdfAsync(spa.Client, PersonUrl(spa.Ben.Id), "dienstplan-person");
        var all = await PdfAsync(spa.Client, AllUrl(spa.Location.Id), "dienstplan-alle-personen");
        var dayOfDraft = await PdfAsync(spa.Client, DayUrl(spa.Location.Id, "2027-03-03"), "dienste-am-tag-entwurf");
        var day = await PdfAsync(spa.Client, DayUrl(spa.Location.Id), "dienste-am-tag");

        foreach (var pdf in new[] { person, all, dayOfDraft, day })
        {
            var text = PdfText.Text(pdf);
            Assert.DoesNotContain("07:15", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Urlaub", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Krank", text, StringComparison.Ordinal);
        }

        Assert.Contains("Dienstplan Ben", PdfText.Text(person), StringComparison.Ordinal);
        Assert.Contains("abwesend", PdfText.Text(person), StringComparison.Ordinal);
        Assert.Equal(2, PdfText.Pages(all).Count);
        Assert.Contains("Abwesend: Ben", PdfText.Text(day), StringComparison.Ordinal);
        Assert.Contains("09:00–17:00", PdfText.Text(day), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_geteilter_Dienst_zeigt_beide_Zeiten_und_ein_Dienst_anderswo_steht_nicht_im_Tagesplan_vier_Wochen_haben_eine_Seite()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var graz = await spa.CreateLocationAsync("Graz", [DayOfWeek.Monday], Ct);
        await PlanAsync(spa, spa.Anna.Id, Monday, false,
            new RosterEntry(RosterKind.Work, spa.Location.Id, new TimeOnly(9, 0), new TimeOnly(12, 0)),
            new RosterEntry(RosterKind.Work, spa.Location.Id, new TimeOnly(14, 0), new TimeOnly(18, 0)));
        await PlanAsync(spa, spa.Ben.Id, Monday, false, new RosterEntry(RosterKind.Work, graz.Id, new TimeOnly(10, 0), new TimeOnly(12, 0)));

        var annaFourWeeks = await PdfAsync(spa.Client, PersonUrl(spa.Anna.Id, 4), "dienstplan-vier-wochen");
        var ben = await PdfAsync(spa.Client, PersonUrl(spa.Ben.Id));
        var day = await PdfAsync(spa.Client, DayUrl(spa.Location.Id), "dienste-am-tag-geteilt");

        Assert.Single(PdfText.Pages(annaFourWeeks));
        Assert.Contains("09:00–12:00", PdfText.Text(annaFourWeeks), StringComparison.Ordinal);
        Assert.Contains("14:00–18:00", PdfText.Text(annaFourWeeks), StringComparison.Ordinal);
        Assert.Contains("KW 9", PdfText.Text(annaFourWeeks), StringComparison.Ordinal);
        Assert.Contains("Graz", PdfText.Text(ben), StringComparison.Ordinal);
        Assert.Contains("09:00–12:00", PdfText.Text(day), StringComparison.Ordinal);
        Assert.Contains("14:00–18:00", PdfText.Text(day), StringComparison.Ordinal);
        Assert.DoesNotContain("10:00–12:00", PdfText.Text(day), StringComparison.Ordinal);
        Assert.DoesNotContain("Graz", PdfText.Text(day), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Oeffnung_je_Tag_steht_auch_ohne_Dienste_und_mit_Person_und_eine_Schliesszeit_ergibt_keinen_Eintrag()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var wednesday = Monday.AddDays(2);
        _ = await ClosureTests.CreateAsync(spa, ClosureTests.Input(wednesday));
        var path = $"/api/locations/{spa.Location.Id}/roster?from={Monday.AddDays(1):yyyy-MM-dd}&days=6";

        var week = await spa.GetAsync<RosterWeek>(path, Ct);
        var person = await spa.GetAsync<RosterWeek>($"{path}&employeeId={spa.Anna.Id}", Ct);

        Assert.Empty(week.HourlyStaffing!);
        foreach (var openings in new[] { week.Openings!, person.Openings! })
        {
            Assert.Equal([Monday.AddDays(1), Monday.AddDays(3), Monday.AddDays(4), Monday.AddDays(5)], openings.Select(o => o.Date));
            Assert.All(openings, o =>
            {
                Assert.Equal(new TimeOnly(9, 0), o.Start);
                Assert.Equal(new TimeOnly(20, 0), o.End);
            });
        }
    }

    [Fact]
    public async Task Dienste_am_Tag_ohne_Oeffnung_aber_mit_Dienst_zeigen_den_Dienst_und_Abwesende_mit_gleichem_Namen_werden_nicht_verschluckt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var sunday = Monday.AddDays(6);
        var namesake = await spa.CreateEmployeeAsync("Anna", [spa.Massage.Id], spa.Location.Id, Ct);
        await PlanAsync(spa, spa.Anna.Id, sunday, false, new RosterEntry(RosterKind.Work, spa.Location.Id, new TimeOnly(10, 0), new TimeOnly(14, 0)));
        await PlanAsync(spa, namesake.Id, sunday, false, new RosterEntry(RosterKind.Vacation, null, null, null));

        var text = PdfText.Text(await PdfAsync(spa.Client, DayUrl(spa.Location.Id, $"{sunday:yyyy-MM-dd}")));

        Assert.Contains("10:00–14:00", text, StringComparison.Ordinal);
        Assert.DoesNotContain("geschlossen", text, StringComparison.Ordinal);
        Assert.Contains("Abwesend: Anna", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Der_Plan_einer_Person_gehoert_nur_der_Leitung_eines_Standorts_der_Person_und_ihr_selbst()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        // Gwen arbeitet an keinem Standort und ist nirgends eingeteilt: die Standortprüfung des Zugriffs lässt sie durch, ein Plan für sie gehört niemandem außer ihr.
        var gwen = await spa.PostAsync<EmployeeDto>("/api/employees", new EmployeeInput("Gwen", "#2f6f5e", [spa.Massage.Id], []), Ct);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);
        using var gwenSelf = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], gwen.Id);

        var foreign = await manager.GetAsync(PersonUrl(gwen.Id), Ct);
        var own = await manager.GetAsync(PersonUrl(spa.Anna.Id), Ct);
        var herself = await gwenSelf.GetAsync(PersonUrl(gwen.Id), Ct);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.OK, HttpStatusCode.OK), (foreign.StatusCode, own.StatusCode, herself.StatusCode));
    }
}
