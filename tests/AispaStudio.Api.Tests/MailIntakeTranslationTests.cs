using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Posteingang: Übersetzung für die Rezeption und KI-Überarbeitung des Entwurfs, beides über die Queue (KI-Attrappen).</summary>
public sealed partial class MailIntakeTests
{
    [Fact]
    public async Task Fremdsprachige_Nachricht_und_Entwurf_werden_ins_Deutsche_uebersetzt_deutsche_nicht()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);

        var mail = await spa.ReceiveAsync(spa.Guest, "Booking",
            $"Hello, I would like to book a {spa.Treatment.Name} at {spa.Location.Name} on Monday between 13 and 16 h.\n\nBest regards\nJane Doe", Ct);
        var translated = await spa.WaitAsync(mail.Id, m => m.Translation == MessageTranslationState.Done && m.ReplyTranslation is not null, Ct);
        Assert.Equal("[DE] Booking", translated.TranslatedSubject);
        Assert.StartsWith("[DE] Hello, I would like", translated.TranslatedBody, StringComparison.Ordinal);
        Assert.StartsWith("Hello, I would like", translated.Body, StringComparison.Ordinal);
        Assert.StartsWith("[DE] Hello Jane Doe,", translated.ReplyTranslation, StringComparison.Ordinal);

        // Weicht eine Zahl ab, gilt die Übersetzung als unsicher.
        var wrong = await spa.ReceiveAsync($"x{spa.Guest}", "Booking",
            $"Hello, a {spa.Treatment.Name} at {spa.Location.Name} on Monday at 14 h please. FALSCHE ZAHL\nJohn Doe", Ct);
        await spa.WaitAsync(wrong.Id, m => m.Translation == MessageTranslationState.Mismatch, Ct);

        var german = await spa.ReceiveAsync($"y{spa.Guest}", "Termin",
            $"Hallo, bitte eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.\nEva Sommer", Ct);
        Assert.Equal(MessageTranslationState.None, german.Translation);
        Assert.Null(german.TranslatedBody);
    }

    [Fact]
    public async Task Entwurf_wird_ueberarbeitet_erfundene_Zahlen_verworfen_und_zuruecknehmen_geht()
    {
        var spa = await MailSpa.CreateAsync(fixture, Ct);
        var mail = await spa.ReceiveAsync(spa.Guest, "Termin",
            $"Hallo, bitte eine {spa.Treatment.Name} am 01.03.2027 um 10 Uhr in {spa.Location.Name}.\nEva Sommer", Ct);
        Assert.True(mail.CanRevise);
        Assert.False(mail.CanUndoReply);
        var original = mail.ReplyBody!;

        var revise = await spa.Spa.Client.PostAsJsonAsync($"/api/inbox/{mail.Id}/reply/revise",
            new ReplyRevisionInput(ReplyRevisionKind.Friendlier), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Accepted, revise.StatusCode);
        var friendly = await spa.WaitAsync(mail.Id, m => !m.ReplyRevising, Ct);
        Assert.Equal($"Herzlich willkommen! {original}", friendly.ReplyBody);
        Assert.True(friendly.CanUndoReply);
        Assert.Null(friendly.ReplyNotice);

        // Eine neue Zahl (hier eine Parkplatznummer) kommt nicht aus dem Vorschlag: die Überarbeitung wird verworfen.
        await spa.Spa.Client.PostAsJsonAsync($"/api/inbox/{mail.Id}/reply/revise",
            new ReplyRevisionInput(ReplyRevisionKind.Custom, "bitte Parkplatz mit Zahl nennen"), TestSpa.Json, Ct);
        var rejected = await spa.WaitAsync(mail.Id, m => !m.ReplyRevising && m.ReplyNotice is not null, Ct);
        Assert.Equal(friendly.ReplyBody, rejected.ReplyBody);
        Assert.Contains("verworfen", rejected.ReplyNotice, StringComparison.Ordinal);

        var missing = await spa.Spa.Client.PostAsJsonAsync($"/api/inbox/{mail.Id}/reply/revise",
            new ReplyRevisionInput(ReplyRevisionKind.Custom, " "), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        var undone = await spa.Spa.PostAsync<InboundMailDto>($"/api/inbox/{mail.Id}/reply/undo", new { }, Ct);
        Assert.Equal(original, undone.ReplyBody);
        Assert.False(undone.CanUndoReply);
        var nothing = await spa.Spa.Client.PostAsync($"/api/inbox/{mail.Id}/reply/undo", null, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, nothing.StatusCode);
    }

    [Fact]
    public async Task Speichern_wird_waehrend_einer_Ueberarbeitung_abgelehnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var mail = Revising();
        await StoreAsync(spa.TenantId, [mail]);

        var saved = await spa.Client.PutAsJsonAsync($"/api/inbox/{mail.Id}/reply", new ReplyDraftInput("Re: Termin", "Neu"), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, saved.StatusCode);
        Assert.Contains("Die KI", await saved.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ueberarbeitung_ueberschreibt_einen_inzwischen_geaenderten_Entwurf_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var mail = Revising();
        await StoreAsync(spa.TenantId, [mail]);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        // Während die KI arbeitet, schreibt ein anderer Weg einen neuen Entwurf.
        var reviser = new ChangingReviser(async () =>
        {
            await using var other = fixture.Factory.Services.CreateAsyncScope();
            other.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var db = other.ServiceProvider.GetRequiredService<AispaDbContext>();
            await db.InboundMails.Where(m => m.Id == mail.Id).ExecuteUpdateAsync(s => s.SetProperty(m => m.ReplyBody, "Inzwischen geändert"), Ct);
        });
        var processor = ActivatorUtilities.CreateInstance<MailIntakeProcessor>(scope.ServiceProvider, reviser);

        await processor.ReviseAsync(mail.Id, ReplyRevisionKind.Friendlier, null, Ct);

        var after = await spa.GetAsync<InboundMailDto>($"/api/inbox/{mail.Id}", Ct);
        Assert.Equal(("Inzwischen geändert", false), (after.ReplyBody, after.ReplyRevising));
        Assert.NotNull(after.ReplyNotice);
    }

    private static InboundMail Revising()
    {
        var mail = Stored(InboundMailStatus.NeedsReview, Received, ReplyStatus.Draft);
        mail.ReplyTo = mail.From;
        mail.ReplySubject = "Re: Termin";
        mail.ReplyBody = "Alter Entwurf";
        mail.ReplyRevising = true;
        return mail;
    }

    private sealed class ChangingReviser(Func<Task> change) : IReplyReviser
    {
        public bool Available => true;

        public async Task<string> ReviseAsync(string body, string language, ReplyRevisionKind kind, string? instruction, CancellationToken ct)
        {
            await change();
            return $"Überarbeitet: {body}";
        }
    }
}
