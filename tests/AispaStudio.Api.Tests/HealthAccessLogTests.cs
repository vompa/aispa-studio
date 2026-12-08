using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Abrufprotokoll auf den Wegen neben Termin und Behandlungskarte (ADR 0013, Nachtrag 08.12.2026): KI-Assistent, Foto des Papierbogens und die
/// Antwort auf das Übernehmen.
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
}
