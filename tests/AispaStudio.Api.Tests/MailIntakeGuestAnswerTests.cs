using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Posteingang: Antworten des Gasts auf einen Vorschlag (neue Runde, schon gezeigte Zeiten bleiben ausgelassen).</summary>
public sealed partial class MailIntakeTests
{
    [Fact]
    public async Task Antwort_des_Gasts_auf_den_Vorschlag_wird_verknuepft_und_schlaegt_neu_vor()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        await spa.BookAsync(TestSpa.At(10), Ct);
        var mail = await spa.ReceiveAsync(spa.Guest, "Massage",
            $"Guten Tag, gibt es am 1.3.2027 um 10:00 einen Termin für {spa.Treatment.Name} im {spa.Location.Name}? Danke\nLukas Berg", Ct);
        await spa.Spa.Client.PostAsync($"/api/inbox/{mail.Id}/send", null, Ct);
        await spa.WaitAsync(mail.Id, m => m.ReplyStatus == ReplyStatus.Sent, Ct);

        // Eine Nachricht eines anderen Absenders gehört nicht dazu.
        var other = await spa.ReceiveAsync($"o{spa.Guest}", "Re: Massage", "Das passt leider nicht, lieber am Nachmittag.", Ct,
            received: DateTimeOffset.UtcNow);
        Assert.Null(other.PreviousMailId);

        var answer = await spa.ReceiveAsync(spa.Guest.ToUpperInvariant(), "Re: Massage",
            "Das passt leider nicht, lieber am Nachmittag.\n\nLiebe Grüße\nLukas Berg", Ct, received: DateTimeOffset.UtcNow);

        Assert.Equal(mail.Id, answer.PreviousMailId);
        Assert.True(answer.Status == InboundMailStatus.Proposed, $"{answer.Status}: {answer.Note} {answer.Summary}");
        Assert.Equal(spa.Treatment.Id, answer.TreatmentId);
        Assert.Equal(2, answer.ProposalRound);
        Assert.Equal(mail.Proposals.Select(p => p.Start).Order(), answer.RejectedStarts!.Order());
        Assert.All(answer.Proposals, p => Assert.InRange(p.Start, TestSpa.At(12), TestSpa.At(18)));
        Assert.All(answer.Proposals, p => Assert.DoesNotContain(mail.Proposals, r => Math.Abs((r.Start - p.Start).TotalMinutes) < 15));

        var closed = await spa.Spa.GetAsync<InboundMailDto>($"/api/inbox/{mail.Id}", Ct);
        Assert.Equal(InboundMailStatus.Ignored, closed.Status);
        Assert.Contains("geantwortet", closed.Note, StringComparison.Ordinal);
    }
}
