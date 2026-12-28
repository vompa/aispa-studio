using System.Net;
using System.Net.Http.Headers;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Abrufprotokoll auf den Wegen neben Termin und Behandlungskarte (ADR 0013, Nachtrag 08.12.2026): KI-Assistent, Foto des Papierbogens und die
/// Antwort auf das Übernehmen; Allergie-Kennzeichen im eigenen Tagesplan (ADR 0013, Nachtrag 09.12.2026).
/// </summary>
public sealed class HealthAccessLogTests(ApiFixture fixture)
{
    private const string Question = "hat herr steiner die anamnese ausgefüllt";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly AnswerKit _kit = new(fixture);

    private static List<AnamnesisAnswer> Answers() =>
    [
        new("allergies", true, "Lavendelöl"), new("skin", false, null), new("circulation", false, null), new("pregnancy", false, null),
        new("medication", false, null), new("surgery", false, null), new("other", null, null),
    ];

    private static Task<CustomerDto> SteinerAsync(TestSpa spa) =>
        spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Christian", "Steiner", null, null, null, null, Salutation: CustomerSalutation.Male), Ct);

    private static Task<List<HealthAccessEntry>> AccessesAsync(TestSpa spa, Guid customerId) =>
        spa.GetAsync<List<HealthAccessEntry>>($"/api/customers/{customerId}/anamnesis/accesses", Ct);

    private static async Task<Guid> UploadAsync(TestSpa spa, Guid customerId, Guid appointmentId)
    {
        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(FakeAnamnesisReader.Unreadable());
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        content.Add(file, "file", "bogen.jpg");
        content.Add(new StringContent(appointmentId.ToString()), "appointmentId");
        content.Add(new StringContent("true"), "consentConfirmed");
        var upload = await spa.Client.PostAsync($"/api/customers/{customerId}/anamnesis/scans", content, Ct);
        Assert.Equal(HttpStatusCode.Accepted, upload.StatusCode);
        return (await TestSpa.ReadAsync<AnamnesisScanDto>(upload, Ct)).Id;
    }

    /// <summary>Wartet über den Stand, der keine Gesundheitsdaten liefert und deshalb nichts protokolliert.</summary>
    private static async Task WaitReadAsync(TestSpa spa, Guid customerId)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        while ((await spa.GetAsync<AnamnesisOverview>($"/api/customers/{customerId}/anamnesis/overview", Ct)).OpenScans
            .Any(s => s.Status == AnamnesisScanStatus.Reading))
        {
            await Task.Delay(50, timeout.Token);
        }
    }

    [Fact]
    public async Task Antwort_des_Assistenten_aus_dem_Bogen_steht_mit_Person_und_Zweck_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var steiner = await SteinerAsync(spa);
        var link = await spa.PostAsync<AnamnesisTabletLink>($"/api/customers/{steiner.Id}/anamnesis/tablet", new AnamnesisLinkRequest(null, "de"), Ct);
        using var tablet = fixture.CreateClient();
        var token = link.Url.Split("#/anamnese/")[1].Split('?')[0];
        var submitted = await tablet.PostAsJsonAsync($"/api/online/anamnesis/{token}",
            new AnamnesisSubmission(Answers(), true, "Christian Steiner", "de"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.NoContent, submitted.StatusCode);
        using var reception = await _kit.JoinAsync(spa, StaffRole.Reception);

        var block = await AnswerKit.BlockAsync(reception, Question, spa.Location.Id);

        Assert.Contains("Allergie", block.Text, StringComparison.Ordinal);
        var access = Assert.Single(await AccessesAsync(spa, steiner.Id));
        Assert.Equal((HealthAccessPurpose.Assistant, "Reception Person", (string?)null), (access.Purpose, access.Person, access.Treatment));
    }

    [Fact]
    public async Task Antwort_des_Assistenten_ohne_Bogen_steht_nicht_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var steiner = await SteinerAsync(spa);
        using var reception = await _kit.JoinAsync(spa, StaffRole.Reception);

        var block = await AnswerKit.BlockAsync(reception, Question, spa.Location.Id);

        Assert.Equal("Christian Steiner: Kein Fragebogen hinterlegt.", block.Text);
        Assert.Empty(await AccessesAsync(spa, steiner.Id));
    }

    [Fact]
    public async Task Abruf_des_Fotos_steht_mit_Termin_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        var scanId = await UploadAsync(spa, spa.Customer.Id, appointment.Id);

        var image = await spa.Client.GetAsync($"/api/customers/{spa.Customer.Id}/anamnesis/scans/{scanId}/image", Ct);

        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        var access = Assert.Single(await AccessesAsync(spa, spa.Customer.Id));
        Assert.Equal((HealthAccessPurpose.Scan, (DateTimeOffset?)appointment.Start), (access.Purpose, access.AppointmentStart));
    }

    [Fact]
    public async Task Uebernehmen_eines_Papierbogens_steht_mit_Termin_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        var scanId = await UploadAsync(spa, spa.Customer.Id, appointment.Id);
        await WaitReadAsync(spa, spa.Customer.Id);

        var confirmed = await spa.Client.PostAsJsonAsync($"/api/customers/{spa.Customer.Id}/anamnesis/scans/{scanId}/confirm",
            new AnamnesisScanConfirmation(Answers(), true, true, "Eva Muster", null), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        var access = Assert.Single(await AccessesAsync(spa, spa.Customer.Id));
        Assert.Equal((HealthAccessPurpose.Anamnesis, (DateTimeOffset?)appointment.Start), (access.Purpose, access.AppointmentStart));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static string DayPlan(TestSpa spa) => $"/api/reports/locations/{spa.Location.Id}/day-plan?date={TestSpa.Monday:yyyy-MM-dd}";

    private static async Task<EmployeeDto> LenaWithAppointmentAsync(TestSpa spa)
    {
        var lena = await spa.CreateEmployeeAsync("Lena", [spa.Massage.Id], spa.Location.Id, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, lena.Id);
        return lena;
    }

    private static async Task SubmitAnamnesisAsync(TestSpa spa)
    {
        var link = await spa.PostAsync<AnamnesisTabletLink>($"/api/customers/{spa.Customer.Id}/anamnesis/tablet", new AnamnesisLinkRequest(null, "de"), Ct);
        using var tablet = spa.Fixture.CreateClient();
        var token = link.Url.Split("#/anamnese/")[1].Split('?')[0];
        var submitted = await tablet.PostAsJsonAsync($"/api/online/anamnesis/{token}", new AnamnesisSubmission(Answers(), true, "Eva Muster", "de"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.NoContent, submitted.StatusCode);
    }

    [Fact]
    public async Task Allergie_Kennzeichen_im_eigenen_Tagesplan_steht_einmal_je_Gast_und_Tag_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var lena = await LenaWithAppointmentAsync(spa);
        await SubmitAnamnesisAsync(spa);
        using var app = await ChannelTests.StaffAppAsync(spa, StaffRole.Therapist, lena.Id, Ct);

        var first = await TestSpa.ReadAsync<DayPlanDto>(await app.GetAsync(DayPlan(spa), Ct), Ct);
        _ = await app.GetAsync(DayPlan(spa), Ct);

        Assert.True(first.Cards[0].AllergyFlag);
        var access = Assert.Single(await AccessesAsync(spa, spa.Customer.Id));
        Assert.Equal((HealthAccessPurpose.AllergyFlag, "Test Person", (DateTimeOffset?)null), (access.Purpose, access.Person, access.AppointmentStart));
    }

    [Fact]
    public async Task Allergie_Kennzeichen_an_einem_anderen_Tag_steht_noch_einmal_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var lena = await LenaWithAppointmentAsync(spa);
        await SubmitAnamnesisAsync(spa);
        using var app = await ChannelTests.StaffAppAsync(spa, StaffRole.Therapist, lena.Id, Ct);
        _ = await app.GetAsync(DayPlan(spa), Ct);
        var tomorrow = fixture.Factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(new FixedTime(DateTimeOffset.UtcNow.AddDays(1)))));
        using var later = tomorrow.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        later.DefaultRequestHeaders.Add("Cookie", app.DefaultRequestHeaders.GetValues("Cookie"));

        var plan = await later.GetAsync(DayPlan(spa), Ct);

        Assert.Equal(HttpStatusCode.OK, plan.StatusCode);
        Assert.Equal(2, (await AccessesAsync(spa, spa.Customer.Id)).Count);
    }

    [Fact]
    public async Task Allergie_Kennzeichen_ohne_Bogen_oder_im_fremden_Plan_steht_nicht_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var lena = await LenaWithAppointmentAsync(spa);
        using var app = await ChannelTests.StaffAppAsync(spa, StaffRole.Therapist, lena.Id, Ct);
        _ = await app.GetAsync(DayPlan(spa), Ct);
        await SubmitAnamnesisAsync(spa);

        _ = await spa.GetAsync<DayPlanDto>($"{DayPlan(spa)}&employeeId={lena.Id}", Ct);

        Assert.Empty(await AccessesAsync(spa, spa.Customer.Id));
        _ = await app.GetAsync(DayPlan(spa), Ct);
        Assert.Single(await AccessesAsync(spa, spa.Customer.Id));
    }

    [Fact]
    public async Task Allergie_Kennzeichen_zaehlt_je_Person_und_Zweck_getrennt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var first = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Ben.Id);
        await SubmitAnamnesisAsync(spa);
        using var anna = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);
        using var ben = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Ben.Id);

        (await anna.GetAsync($"/api/reports/appointments/{first.Id}/health", Ct)).EnsureSuccessStatusCode();
        (await anna.GetAsync(DayPlan(spa), Ct)).EnsureSuccessStatusCode();
        (await ben.GetAsync(DayPlan(spa), Ct)).EnsureSuccessStatusCode();
        (await anna.GetAsync(DayPlan(spa), Ct)).EnsureSuccessStatusCode();

        var purposes = (await AccessesAsync(spa, spa.Customer.Id)).Select(a => a.Purpose).Order().ToList();
        Assert.Equal([HealthAccessPurpose.TreatmentCard, HealthAccessPurpose.AllergyFlag, HealthAccessPurpose.AllergyFlag], purposes);
    }

    [Fact]
    public async Task Allergie_Kennzeichen_im_fremden_Plan_steht_auch_mit_Gesundheitshinweisen_nicht_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await SubmitAnamnesisAsync(spa);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);

        var plan = await TestSpa.ReadAsync<DayPlanDto>(await reception.GetAsync($"{DayPlan(spa)}&employeeId={spa.Anna.Id}", Ct), Ct);

        Assert.True(Assert.Single(plan.Cards).HasHealthHints);
        Assert.Empty(await AccessesAsync(spa, spa.Customer.Id));
    }

    [Fact]
    public async Task Allergie_Kennzeichen_bei_Termin_ohne_Namen_steht_nicht_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booker = spa.Customer.Id;
        await SubmitAnamnesisAsync(spa);
        var massage = spa.MassageTreatment.Id;
        var created = await spa.Client.PostAsJsonAsync("/api/appointment-groups", new GroupBookingRequest(spa.Location.Id, TestSpa.At(10),
            [new GroupBookingItem(massage, booker, 0, spa.Anna.Id, PlaceholderGuest: 1), new GroupBookingItem(massage, booker, 1, spa.Ben.Id)], 30), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var anna = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);

        var plan = await TestSpa.ReadAsync<DayPlanDto>(await anna.GetAsync(DayPlan(spa), Ct), Ct);

        Assert.NotNull(Assert.Single(plan.Cards).PlaceholderGuest);
        Assert.Empty(await AccessesAsync(spa, booker));
    }

    [Fact]
    public async Task Allergie_Kennzeichen_zaehlt_je_Gast_getrennt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var paul = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Paul", "Zweit", null, null, null, null), Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Anna.Id, customer: paul.Id);
        await SubmitAnamnesisAsync(spa);
        var link = await spa.PostAsync<AnamnesisTabletLink>($"/api/customers/{paul.Id}/anamnesis/tablet", new AnamnesisLinkRequest(null, "de"), Ct);
        using var tablet = spa.Fixture.CreateClient();
        var token = link.Url.Split("#/anamnese/")[1].Split('?')[0];
        Assert.Equal(HttpStatusCode.NoContent,
            (await tablet.PostAsJsonAsync($"/api/online/anamnesis/{token}", new AnamnesisSubmission(Answers(), true, "Paul Zweit", "de"), TestSpa.Json, Ct)).StatusCode);
        using var anna = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);

        (await anna.GetAsync(DayPlan(spa), Ct)).EnsureSuccessStatusCode();

        Assert.Single(await AccessesAsync(spa, spa.Customer.Id));
        Assert.Single(await AccessesAsync(spa, paul.Id));
    }
}
