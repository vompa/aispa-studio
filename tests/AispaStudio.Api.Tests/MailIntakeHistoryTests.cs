using AispaStudio.Contracts;
using Npgsql;

namespace AispaStudio.Api.Tests;

/// <summary>Ä184, Slice 90: Termine der Terminannahme tragen im Verlauf den Kanal der Nachricht.</summary>
public sealed partial class MailIntakeTests
{
    [Fact]
    public async Task Portal_Buchung_steht_als_Angelegt_ueber_ein_Buchungsportal_mit_Zeitpunkt_im_Verlauf()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        // Selbst bucht die Terminannahme ab Werk nur noch nach einer Absender-Regel „automatisch“.
        var platform = $"auto-{Guid.NewGuid():N}.example";
        await RuleAsync(spa, platform, SenderHandling.Automatic, SenderPlatform.Other);

        var before = DateTimeOffset.UtcNow.AddSeconds(-5);
        var mail = await spa.ReceiveAsync($"buchung@{platform}", "Neue Buchung", PortalBody(spa, NewReference(), "10:00"), Ct);
        Assert.Equal(InboundMailStatus.Booked, mail.Status);

        var created = (await spa.Spa.GetAsync<List<HistoryEntry>>($"/api/appointments/{mail.AppointmentId}/history", Ct))[^1];
        Assert.Equal("Angelegt über ein Buchungsportal", created.Text);
        Assert.InRange(created.At, before, DateTimeOffset.UtcNow.AddSeconds(5));

        // Der Kanal steht in der Zeile selbst (die Terminannahme setzt ihn), nicht nur aus der Quelle des Termins abgeleitet.
        await using var db = new NpgsqlConnection(fixture.ConnectionString);
        await db.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            $$"""SELECT channel FROM sync.history WHERE table_name = 'Appointments' AND operation = 'I' AND row_key = '{"Id": "{{mail.AppointmentId}}"}'::jsonb""", db);
        Assert.Equal("Platform", await command.ExecuteScalarAsync(Ct));
    }
}
