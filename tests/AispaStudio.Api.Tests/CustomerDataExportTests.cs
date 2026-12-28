using System.Net;
using System.Text.Json;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Export nach Art. 20 DSGVO als JSON-Datei (T-189 B4): nur Daten, die der Gast selbst bereitgestellt hat; die Anamnese nur mit dem Recht, sie zu lesen;
/// ein anonymisierter Gast und ein fremdes Spa sind „nicht gefunden“.
/// </summary>
public sealed class CustomerDataExportTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Der_Export_enthaelt_Stammdaten_und_Termin_aber_nicht_die_interne_Notiz_und_steht_im_Verlauf()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<CustomerDto>($"/api/customers/{spa.Customer.Id}", new CustomerInput("Eva", spa.Customer.LastName, "eva@example.at", "+43 664 111", new DateOnly(1985, 4, 12),
            "Interne Notiz Export", Address: new CustomerAddress("Graben 1", "1010", "Wien", "AT")), Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);

        var response = await spa.Client.GetAsync($"/api/customers/{spa.Customer.Id}/export", Ct);

        response.EnsureSuccessStatusCode();
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("Daten-", response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName, StringComparison.Ordinal);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("Interne Notiz Export", body, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Contains(spa.Customer.LastName, root.GetProperty("profile").GetProperty("name").GetString(), StringComparison.Ordinal);
        Assert.Equal("1985-04-12", root.GetProperty("profile").GetProperty("birthDate").GetString());
        Assert.Equal("eva@example.at", root.GetProperty("contact").GetProperty("email").GetString());
        var appointment = Assert.Single(root.GetProperty("appointments").EnumerateArray());
        Assert.Equal(spa.MassageTreatment.Name, appointment.GetProperty("treatment").GetString());
        Assert.False(root.GetProperty("healthWithheld").GetBoolean());

        var history = await spa.GetAsync<List<HistoryEntry>>($"/api/customers/{spa.Customer.Id}/history", Ct);
        Assert.Contains(history, h => h.Text.Contains("Datenexport erstellt", StringComparison.Ordinal));
    }

    [Fact]
    public void Ohne_das_Recht_Anamnese_zu_lesen_nennt_der_Export_nur_dass_sie_vorhanden_ist()
    {
        var customer = new Customer { FirstName = "Eva", LastName = "Muster" };
        var answers = new AnamnesisRecordDto(Guid.NewGuid(), customer.Id, null, "1", "Tablet", DateTimeOffset.UtcNow, "Eva Muster", [new AnamnesisAnswer("allergies", true, "Nüsse")]);
        CustomerDataExport Export(CustomerDisclosure.Health health) =>
            CustomerDataExporter.Build(new CustomerDisclosure.Data(customer, [], null, [], [], [], [], false, health, []), DateTimeOffset.UtcNow);

        var without = Export(new CustomerDisclosure.Health(true, null));
        var with = Export(new CustomerDisclosure.Health(true, answers));
        var none = Export(new CustomerDisclosure.Health(false, null));

        Assert.True(without.HealthWithheld);
        Assert.Null(without.Anamnesis);
        Assert.False(with.HealthWithheld);
        Assert.Equal(answers, with.Anamnesis);
        Assert.False(none.HealthWithheld);
    }

    [Fact]
    public async Task Ein_anonymisierter_Gast_und_ein_fremdes_Spa_bekommen_404()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var guest = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Paul", $"Neu{Guid.NewGuid():N}", null, null, null, null), Ct);
        Assert.Equal(HttpStatusCode.NoContent, (await spa.Client.PostAsync($"/api/customers/{guest.Id}/anonymize", null, Ct)).StatusCode);

        var anonymized = await spa.Client.GetAsync($"/api/customers/{guest.Id}/export", Ct);
        var foreign = await other.Client.GetAsync($"/api/customers/{spa.Customer.Id}/export", Ct);

        Assert.Equal(HttpStatusCode.NotFound, anonymized.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }
}
