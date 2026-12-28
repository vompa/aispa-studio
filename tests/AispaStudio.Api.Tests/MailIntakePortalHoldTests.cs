using System.Net;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Verarbeitung „Im Kalender vormerken“ für Buchungsportale (T-445, Paket 5h).</summary>
public sealed partial class MailIntakeTests
{
    private async Task<(MailSpa Spa, string From)> HoldingPortalAsync()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var domain = Portal();
        await RuleAsync(spa, domain, SenderHandling.Hold, SenderPlatform.Other);
        return (spa, $"noreply@{domain}");
    }

    private static Task<List<AppointmentHoldDto>> HoldsAsync(MailSpa spa) =>
        spa.Spa.GetAsync<List<AppointmentHoldDto>>($"/api/locations/{spa.Location.Id}/appointment-holds", Ct);

    [Fact]
    public async Task Portal_Buchung_wird_vorgemerkt_Absage_bleibt_auf_Pruefen_und_Bestaetigen_bucht_fest()
    {
        var (spa, from) = await HoldingPortalAsync();
        var reference = NewReference();

        var held = await spa.ReceiveAsync(from, "Neue Buchung", PortalBody(spa, reference, "14:00", "Zahlung: vorab bezahlt"), Ct);
        Assert.Equal((InboundMailStatus.Proposed, TestSpa.At(14), ReplyStatus.None), (held.Status, held.HeldStart, held.ReplyStatus));
        Assert.Contains("im Kalender vorgemerkt", held.Note, StringComparison.Ordinal);
        var appointment = await AppointmentAsync(spa, held.AppointmentId);
        Assert.NotNull(appointment.HeldSince);
        Assert.Equal(held.Id, appointment.HoldMailId);
        var reminder = Assert.Single(await HoldsAsync(spa));
        Assert.Equal((held.AppointmentId, "Buchungsportal"), (reminder.AppointmentId, reminder.Portal));
        Assert.True(reminder.RemindAt <= DateTimeOffset.UtcNow);
        var duplicate = await spa.ReceiveAsync(from, "Neue Buchung", PortalBody(spa, reference, "14:00"), Ct);
        Assert.Equal(InboundMailStatus.Ignored, duplicate.Status);

        var cancel = await spa.ReceiveAsync(from, "Buchung storniert", PortalBody(spa, reference, "14:00", "Status: storniert"), Ct);
        Assert.Equal((InboundMailStatus.NeedsReview, held.AppointmentId), (cancel.Status, cancel.AppointmentId));
        Assert.Contains("vorgemerkte Buchung", cancel.Note, StringComparison.Ordinal);
        var moved = await spa.ReceiveAsync(from, "Buchung geändert", PortalBody(spa, reference, "15:30", "Status: geändert"), Ct);
        Assert.Equal((InboundMailStatus.NeedsReview, held.AppointmentId), (moved.Status, moved.AppointmentId));
        appointment = await AppointmentAsync(spa, held.AppointmentId);
        Assert.Equal((AppointmentStatus.Booked, TestSpa.At(14)), (appointment.Status, appointment.Start));

        var confirmed = await TestSpa.ReadAsync<AppointmentDto>(await spa.Spa.Client.PostAsync($"/api/appointments/{held.AppointmentId}/hold/confirm", null, Ct), Ct);
        Assert.Null(confirmed.HeldSince);
        var after = await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{held.Id}", Ct);
        Assert.Equal((InboundMailStatus.Booked, ReplyStatus.None), (after.Status, after.ReplyStatus));
        Assert.Contains("nicht erneut kassieren", after.Note, StringComparison.Ordinal);
        Assert.DoesNotContain("vorgemerkt", after.Note, StringComparison.Ordinal);
        var open = await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{cancel.Id}", Ct);
        Assert.Equal((InboundMailStatus.NeedsReview, cancel.Note), (open.Status, open.Note));
        var ignored = await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{duplicate.Id}", Ct);
        Assert.Equal((InboundMailStatus.Ignored, duplicate.Note), (ignored.Status, ignored.Note));

        // Auch bestätigt wird bei dieser Regel nichts von selbst storniert.
        var later = await spa.ReceiveAsync(from, "Buchung storniert", PortalBody(spa, reference, "14:00", "Status: storniert"), Ct);
        Assert.Equal(InboundMailStatus.NeedsReview, later.Status);
        Assert.DoesNotContain("vorgemerkte Buchung", later.Note, StringComparison.Ordinal);
        Assert.Equal(AppointmentStatus.Booked, (await AppointmentAsync(spa, held.AppointmentId)).Status);
    }

    [Fact]
    public async Task Freigeben_storniert_die_vorgemerkte_Portal_Buchung()
    {
        var (spa, from) = await HoldingPortalAsync();
        var held = await spa.ReceiveAsync(from, "Neue Buchung", PortalBody(spa, NewReference(), "14:00"), Ct);

        var released = await spa.Spa.Client.PostAsync($"/api/appointments/{held.AppointmentId}/hold/release", null, Ct);

        Assert.Equal(HttpStatusCode.OK, released.StatusCode);
        Assert.Equal(AppointmentStatus.Cancelled, (await AppointmentAsync(spa, held.AppointmentId)).Status);
        Assert.Equal(InboundMailStatus.NeedsReview, (await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{held.Id}", Ct)).Status);
    }

    [Fact]
    public async Task Vormerken_legt_bei_Kollision_oder_unbestaetigtem_Absender_nichts_an()
    {
        var (spa, from) = await HoldingPortalAsync();

        var unverified = await spa.ReceiveAsync(from, "Neue Buchung", PortalBody(spa, NewReference(), "14:00"), Ct, verified: false);
        Assert.Equal((InboundMailStatus.NeedsReview, (Guid?)null), (unverified.Status, unverified.AppointmentId));
        Assert.Contains("Absender nicht bestätigt", unverified.Note, StringComparison.Ordinal);

        await spa.BookAsync(TestSpa.At(10), Ct);
        var colliding = await spa.ReceiveAsync(from, "Neue Buchung", PortalBody(spa, NewReference(), "10:00"), Ct);
        Assert.Equal((InboundMailStatus.NeedsReview, (Guid?)null), (colliding.Status, colliding.AppointmentId));
        Assert.Empty(await HoldsAsync(spa));
    }

    [Fact]
    public async Task Treatwell_Mail_ohne_Regel_laesst_sich_nach_dem_Anlegen_der_Regel_erneut_lesen()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        foreach (var rule in await spa.Spa.GetAsync<List<SenderRuleDto>>("/api/intake/sender-rules", Ct))
        {
            await spa.Spa.Client.DeleteAsync($"/api/intake/sender-rules/{rule.Id}", Ct);
        }

        var waiting = await ReceiveHtmlAsync(spa, "synthetic-not-from-treatwell-booking-table.html", NewReference());
        Assert.Equal((InboundMailStatus.NeedsReview, (Guid?)null), (waiting.Status, waiting.AppointmentId));

        await RuleAsync(spa, "*@*.treatwell.*", SenderHandling.Hold);
        var retry = await spa.Spa.Client.PostAsync($"/api/inbox/{waiting.Id}/retry", null, Ct);
        Assert.Equal(HttpStatusCode.Accepted, retry.StatusCode);
        var held = await spa.WaitAsync(waiting.Id, m => m.Status == InboundMailStatus.Proposed, Ct);
        Assert.NotNull((await AppointmentAsync(spa, held.AppointmentId)).HeldSince);
    }
}
