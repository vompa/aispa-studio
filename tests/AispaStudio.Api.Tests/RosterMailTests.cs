using System.Net;
using System.Text;
using AispaStudio.Api.Data;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Persönliche Dienstpläne per Mail: je Person eine eigene Mail an die Adresse ihres Anmeldekontos, mit ihrem PDF und ihrer Kalenderdatei (nur Dienste), nur der veröffentlichte Stand,
/// Vermerk je Mail. Es geht keine echte Mail hinaus, die Mails fängt <see cref="TestMailbox"/> ab.
/// </summary>
public sealed class RosterMailTests(ApiFixture fixture)
{
    private static readonly DateOnly Monday = TestSpa.Monday;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Url(Guid locationId, Guid? employeeId = null) =>
        $"/api/locations/{locationId}/roster/personal/send?from=2027-03-03&weeks=1{(employeeId is { } id ? $"&employeeId={id}" : "")}";

    private static SendPersonalRostersRequest Request(Guid? employeeId = null) => new(Monday.AddDays(2), 1, employeeId);

    private static Task<RosterDayResult> PlanAsync(TestSpa spa, Guid employeeId, DateOnly date, bool draft = false, params RosterEntry[] entries) =>
        spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{employeeId}/{date:yyyy-MM-dd}", new RosterDayInput(entries, null, draft), Ct);

    private static RosterEntry Work(Guid locationId, int from, int until) => new(RosterKind.Work, locationId, new TimeOnly(from, 0), new TimeOnly(until, 0));

    /// <summary>Die Adresse des Anmeldekontos, wie sie die Person selbst sieht.</summary>
    private async Task<string> AddressOfAsync(TestSpa spa, Guid employeeId)
    {
        using var client = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], employeeId);
        return (await client.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.Email;
    }

    private static string Ics(MailParts mail) => Encoding.UTF8.GetString(mail.Ics.Content);

    private async Task<MailParts> MailToAsync(string address)
    {
        var mail = await fixture.Mailbox.WaitForAsync(address, m => m.Attachments is { Count: 2 }, Ct);
        return new MailParts(mail.Subject, mail.Text, mail.Attachments!.Single(a => a.FileName.EndsWith(".pdf", StringComparison.Ordinal)),
            mail.Attachments!.Single(a => a.FileName.EndsWith(".ics", StringComparison.Ordinal)));
    }

    private sealed record MailParts(string Subject, string Text, AispaStudio.Api.Mail.MailAttachment Pdf, AispaStudio.Api.Mail.MailAttachment Ics);

    [Fact]
    public async Task Zwei_Personen_mit_Konto_bekommen_je_eine_Mail_mit_den_eigenen_Diensten_und_die_dritte_ohne_Konto_steht_unter_Missing()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        _ = await spa.CreateEmployeeAsync("Cleo", [spa.Massage.Id], spa.Location.Id, Ct);
        await PlanAsync(spa, spa.Anna.Id, Monday, false, Work(spa.Location.Id, 8, 12));
        await PlanAsync(spa, spa.Ben.Id, Monday, false, Work(spa.Location.Id, 13, 18));
        var anna = await AddressOfAsync(spa, spa.Anna.Id);
        var ben = await AddressOfAsync(spa, spa.Ben.Id);

        var preview = await spa.GetAsync<PersonalRosterRecipients>(Url(spa.Location.Id), Ct);
        var response = await spa.Client.PostAsJsonAsync($"/api/locations/{spa.Location.Id}/roster/personal/send", Request(), TestSpa.Json, Ct);

        Assert.Equal(new[] { anna, ben }.Order(), preview.Recipients.Select(r => r.Email).Order());
        Assert.Equal(["Cleo"], preview.Missing.Select(m => m.Name));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<PersonalRosterSendResult>(TestSpa.Json, Ct))!;
        Assert.Equal(2, result.Queued);
        Assert.Equal(["Cleo"], result.Skipped);

        var forAnna = await MailToAsync(anna);
        var forBen = await MailToAsync(ben);
        Assert.StartsWith("Hallo Anna,", forAnna.Text, StringComparison.Ordinal);
        Assert.StartsWith("Hallo Ben,", forBen.Text, StringComparison.Ordinal);
        Assert.Contains("08:00–12:00", PdfText.Text(forAnna.Pdf.Content), StringComparison.Ordinal);
        Assert.DoesNotContain("13:00–18:00", PdfText.Text(forAnna.Pdf.Content), StringComparison.Ordinal);
        Assert.Contains("T080000", Ics(forAnna), StringComparison.Ordinal);
        Assert.DoesNotContain("T130000", Ics(forAnna), StringComparison.Ordinal);
        Assert.Contains("13:00–18:00", PdfText.Text(forBen.Pdf.Content), StringComparison.Ordinal);
        Assert.DoesNotContain("08:00–12:00", PdfText.Text(forBen.Pdf.Content), StringComparison.Ordinal);
        Assert.Contains("T130000", Ics(forBen), StringComparison.Ordinal);
        Assert.DoesNotContain("T080000", Ics(forBen), StringComparison.Ordinal);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var notes = await scope.ServiceProvider.GetRequiredService<AispaDbContext>().SentDocuments.AsNoTracking()
            .Where(d => d.Kind == SentDocument.PersonalRosterKind).OrderBy(d => d.To).ToListAsync(Ct);
        Assert.Equal(new[] { anna, ben }.Order(), notes.Select(n => n.To).Order());
        Assert.Equal(spa.Anna.Id, notes.Single(n => n.To == anna).TargetId);
        Assert.Equal(spa.Ben.Id, notes.Single(n => n.To == ben).TargetId);
    }

    [Fact]
    public async Task Ein_Entwurf_und_der_Grund_einer_Abwesenheit_stehen_weder_im_PDF_noch_in_der_Kalenderdatei()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await PlanAsync(spa, spa.Anna.Id, Monday, false, Work(spa.Location.Id, 8, 12));
        await PlanAsync(spa, spa.Anna.Id, Monday.AddDays(1), false, new RosterEntry(RosterKind.Vacation, null, null, null));
        await PlanAsync(spa, spa.Anna.Id, Monday.AddDays(2), true, Work(spa.Location.Id, 7, 9));
        var anna = await AddressOfAsync(spa, spa.Anna.Id);

        var response = await spa.Client.PostAsJsonAsync($"/api/locations/{spa.Location.Id}/roster/personal/send", Request(spa.Anna.Id), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var mail = await MailToAsync(anna);
        var pdf = PdfText.Text(mail.Pdf.Content);
        Assert.Contains("08:00–12:00", pdf, StringComparison.Ordinal);
        Assert.Contains("abwesend", pdf, StringComparison.Ordinal);
        Assert.DoesNotContain("07:00", pdf, StringComparison.Ordinal);
        Assert.DoesNotContain("Urlaub", pdf, StringComparison.Ordinal);
        Assert.DoesNotContain("T070000", Ics(mail), StringComparison.Ordinal);
        Assert.DoesNotContain("Urlaub", Ics(mail), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rezeption_und_die_Person_selbst_bekommen_403_ein_fremder_Standort_und_eine_Person_eines_anderen_Standorts_404()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var graz = await spa.CreateLocationAsync("Graz", [DayOfWeek.Monday], Ct);
        var dora = await spa.CreateEmployeeAsync("Dora", [spa.Massage.Id], graz.Id, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var anna = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);
        var post = $"/api/locations/{spa.Location.Id}/roster/personal/send";

        foreach (var client in new[] { reception, anna })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Url(spa.Location.Id), Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(post, Request(spa.Anna.Id), TestSpa.Json, Ct)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync(Url(spa.Location.Id), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PostAsJsonAsync(post, Request(), TestSpa.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await spa.Client.GetAsync(Url(spa.Location.Id, dora.Id), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await spa.Client.PostAsJsonAsync(post, Request(dora.Id), TestSpa.Json, Ct)).StatusCode);

        // Eine Person, die in Wien nur als Entwurf eingeteilt ist, bietet der Dialog an: mit employeeId gefunden, in der Liste aller nicht.
        var eva = await spa.CreateEmployeeAsync("Eva", [spa.Massage.Id], graz.Id, Ct);
        await PlanAsync(spa, eva.Id, Monday, true, Work(spa.Location.Id, 8, 12));
        var all = await spa.GetAsync<PersonalRosterRecipients>(Url(spa.Location.Id), Ct);
        var draftOnly = await spa.GetAsync<PersonalRosterRecipients>(Url(spa.Location.Id, eva.Id), Ct);
        Assert.DoesNotContain("Eva", all.Missing.Select(m => m.Name));
        Assert.Equal(["Eva"], draftOnly.Missing.Select(m => m.Name));
    }

    [Fact]
    public async Task Ein_Dienst_an_einem_Standort_den_die_Leitung_nicht_sieht_steht_in_der_Mail_der_Person_aber_nicht_in_der_Antwort()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var graz = await spa.CreateLocationAsync("Graz", [DayOfWeek.Monday], Ct);
        await PlanAsync(spa, spa.Anna.Id, Monday, false, Work(spa.Location.Id, 8, 10), Work(graz.Id, 14, 18));
        var anna = await AddressOfAsync(spa, spa.Anna.Id);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);

        var response = await manager.PostAsJsonAsync($"/api/locations/{spa.Location.Id}/roster/personal/send", Request(spa.Anna.Id), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("Graz", body, StringComparison.Ordinal);
        var mail = await MailToAsync(anna);
        Assert.Contains("14:00–18:00", PdfText.Text(mail.Pdf.Content), StringComparison.Ordinal);
        Assert.Contains("Dienst Graz", Ics(mail), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_gesperrtes_und_ein_abgelaufenes_Konto_stehen_unter_Skipped_und_bekommen_keine_Mail()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var annaClient = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);
        using var benClient = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Ben.Id);
        var annaId = (await annaClient.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.Id;
        var benId = (await benClient.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.Id;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            await db.StaffAccess.IgnoreQueryFilters().Where(a => a.UserId == annaId).ExecuteUpdateAsync(s => s.SetProperty(a => a.IsActive, false), Ct);
            await db.StaffAccess.IgnoreQueryFilters().Where(a => a.UserId == benId)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1)), Ct);
        }

        var preview = await spa.GetAsync<PersonalRosterRecipients>(Url(spa.Location.Id), Ct);
        var response = await spa.Client.PostAsJsonAsync($"/api/locations/{spa.Location.Id}/roster/personal/send", Request(), TestSpa.Json, Ct);

        Assert.Empty(preview.Recipients);
        Assert.Equal(["Anna", "Ben"], preview.Missing.Select(m => m.Name).Order());
        var result = (await response.Content.ReadFromJsonAsync<PersonalRosterSendResult>(TestSpa.Json, Ct))!;
        Assert.Equal(0, result.Queued);
        Assert.Equal(["Anna", "Ben"], result.Skipped.Order());
        await using var check = fixture.Factory.Services.CreateAsyncScope();
        check.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        Assert.False(await check.ServiceProvider.GetRequiredService<AispaDbContext>().SentDocuments.AnyAsync(d => d.Kind == SentDocument.PersonalRosterKind, Ct));
    }

    [Fact]
    public async Task Ungueltige_Angaben_ergeben_400_zwei_Wochen_Versand_ohne_from_und_Dienste_am_Tag_ohne_date()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var send = $"/api/locations/{spa.Location.Id}/roster/personal/send";

        var twoWeeks = await spa.Client.GetAsync(send + "?from=2027-03-03&weeks=2", Ct);
        var noFrom = await spa.Client.PostAsync(send, new StringContent("{\"weeks\":1}", Encoding.UTF8, "application/json"), Ct);
        var noDate = await spa.Client.GetAsync($"/api/locations/{spa.Location.Id}/roster/day/pdf", Ct);

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (twoWeeks.StatusCode, noFrom.StatusCode, noDate.StatusCode));
    }

    [Fact]
    public async Task Der_Versand_ueber_vier_Wochen_haengt_eine_Mail_mit_einer_Seite_und_allen_vier_Wochen_in_der_Kalenderdatei_an()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var anna = await AddressOfAsync(spa, spa.Anna.Id);

        var response = await spa.Client.PostAsJsonAsync($"/api/locations/{spa.Location.Id}/roster/personal/send", new SendPersonalRostersRequest(Monday, 4, spa.Anna.Id), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var mail = await MailToAsync(anna);
        Assert.Single(PdfText.Pages(mail.Pdf.Content));
        Assert.Contains("vom 01.03.2027 bis 28.03.2027", mail.Subject, StringComparison.Ordinal);
        foreach (var day in new[] { "20270301", "20270308", "20270315", "20270322" })
        {
            Assert.Contains(day, Ics(mail), StringComparison.Ordinal);
        }
    }
}
