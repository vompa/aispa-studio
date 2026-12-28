using System.Collections.Specialized;
using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

public sealed class InboxAndWaitlistTests
{
    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    private static readonly Guid MailId = Guid.NewGuid();
    private static readonly Guid OtherId = Guid.NewGuid();

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => TestData.At(10);

        public override TimeZoneInfo LocalTimeZone => Vienna;
    }

    private static InboundMailSummary Summary(Guid id, InboundMailStatus status, BookingChannel channel = BookingChannel.Email) =>
        new(id, channel, "eva@example.at", "Eva Muster", "Terminanfrage", TestData.At(9, 12), status, InboundMailKind.BookingRequest,
            ReplyStatus.Draft, "Massage morgen 15 Uhr", null);

    private static InboundMailDto Mail(InboundMailStatus status = InboundMailStatus.Proposed, ReplyStatus reply = ReplyStatus.Draft,
        string replyBody = "Liebe Frau Muster, gerne um 15:00.", Guid? appointmentId = null) =>
        new(MailId, BookingChannel.Email, "eva@example.at", "Eva Muster", "Terminanfrage", "Hallo, Massage morgen 15 Uhr?", TestData.At(9, 12),
            status, InboundMailKind.BookingRequest, "de", "Massage morgen 15 Uhr", status == InboundMailStatus.Proposed ? "15 Uhr ist belegt." : null,
            TestData.LocationId, TestData.MassageTreatment.Id, null, appointmentId,
            [new AvailableSlot(TestData.At(16), TestData.At(16, 50), TestData.Anna.Id, TestData.Room.Id, null)],
            reply, "eva@example.at", "Ihr Termin", replyBody, "Diese Antwort wurde mit KI erstellt.", TestData.At(9, 13), null);

    [Fact]
    public async Task Eine_geleerte_Nachricht_heisst_Inhalt_geloescht_und_bietet_keinen_Rueckweg()
    {
        var erased = Mail(InboundMailStatus.Ignored, ReplyStatus.None) with
        {
            From = "",
            FromName = null,
            Subject = "",
            Body = "",
            ReplyTo = null,
            ReplySubject = null,
            ReplyBody = null,
            CanRepropose = true,
        };
        var api = Api()
            .On("GET /api/inbox", new List<InboundMailSummary> { Summary(MailId, InboundMailStatus.Ignored) with { From = "", FromName = null, Subject = "" } })
            .On($"GET /api/inbox/{MailId}", erased);
        var vm = await OpenAsync(api);

        var detail = await SelectAsync(vm, MailId);
        var sortedOut = new InboxDetailViewModel(api.Client(), erased with { Status = InboundMailStatus.SortedOut }, TimeZoneInfo.Utc, TimeSpan.Zero,
            () => Task.CompletedTask, () => { });

        Assert.Equal(("Inhalt gelöscht", "Inhalt gelöscht"), (vm.Mails[0].From, detail.HeaderName));
        Assert.Equal((false, false, false), (detail.CanReopen, sortedOut.CanRestore, detail.ShowFreeTime));
        Assert.Equal((false, false), (vm.Mails[0].HasSubject, detail.ShowMessage));
    }

    private static StubApi Api() => new StubApi()
        .On("GET /api/locations", new List<LocationDto> { TestData.Location })
        .On("GET /api/inbox", new List<InboundMailSummary>
        {
            Summary(MailId, InboundMailStatus.Proposed),
            Summary(OtherId, InboundMailStatus.Booked, BookingChannel.WhatsApp),
        })
        .On($"GET /api/inbox/{MailId}", Mail())
        .On("GET /api/inbox/alerts", new InboxAlerts(0, null, [], 1));

    private static async Task<InboxViewModel> OpenAsync(StubApi api, FakeLive? live = null)
    {
        var vm = new InboxViewModel(api.Client(), live, new FixedTime(), poll: TimeSpan.Zero);
        await vm.InitializeAsync();
        return vm;
    }

    private static async Task<InboxDetailViewModel> SelectAsync(InboxViewModel vm, Guid id)
    {
        vm.SelectedRow = vm.Mails.First(m => m.Mail.Id == id);
        for (var i = 0; i < 50 && vm.Detail?.Id != id; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        return vm.Detail!;
    }

    [Fact]
    public async Task Posteingang_zeigt_Stand_Kanal_und_Uhrzeit()
    {
        var api = Api();
        var vm = await OpenAsync(api);

        var detail = await SelectAsync(vm, MailId);

        Assert.Equal(["Vorschlag", "Eingetragen"], vm.Mails.Select(m => m.StatusText));
        Assert.Equal("WhatsApp", vm.Mails[1].ChannelText);
        Assert.True(vm.Mails[1].ShowChannel);
        Assert.Equal("09:12", vm.Mails[0].TimeText);
        Assert.Equal(1, vm.OpenCount);
        Assert.Equal("Vorschlag", detail.StatusText);
    }

    [Theory]
    [InlineData(99, false)]
    [InlineData(100, true)]
    public async Task Ab_100_erledigten_steht_dass_aeltere_fehlen(int done, bool hint)
    {
        var mails = Enumerable.Range(0, done).Select(_ => Summary(Guid.NewGuid(), InboundMailStatus.Booked))
            .Append(Summary(MailId, InboundMailStatus.NeedsReview)).ToList();

        var vm = await OpenAsync(Api().On("GET /api/inbox", mails));

        Assert.Equal(hint, vm.OlderDoneHidden);
    }

    [Fact]
    public async Task Hinweise_zu_Absender_Anhang_und_Weiterleitung_stehen_nur_wo_sie_zutreffen()
    {
        var api = Api().On($"GET /api/inbox/{MailId}", Mail() with
        {
            AttachmentCount = 4,
            AttachmentNames = ["Müller & Co.pdf", "<b>.jpg"],
            ForwardedFrom = "Eva Muster <eva@example.at>",
        });
        var vm = await OpenAsync(api);
        var detail = await SelectAsync(vm, MailId);

        Assert.True(detail.SenderUnverified);
        Assert.Equal("4 Anhänge nicht übernommen: Müller & Co.pdf, <b>.jpg und 2 weitere", detail.AttachmentNote);
        Assert.Equal("Ursprünglich von Eva Muster <eva@example.at>, weitergeleitet von Eva Muster <eva@example.at>. Die Antwort geht an eva@example.at.", detail.ForwardedNote);

        var changed = new List<string?>();
        detail.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        async Task ReloadAsync(InboundMailDto mail)
        {
            api.On($"POST /api/inbox/{MailId}/restore", mail);
            await detail.RestoreCommand.ExecuteAsync(null);
        }

        await ReloadAsync(Mail() with { Channel = BookingChannel.Platform, AttachmentCount = 1, AttachmentNames = ["angebot.pdf"] });

        Assert.False(detail.SenderUnverified);
        Assert.Equal("1 Anhang nicht übernommen: angebot.pdf", detail.AttachmentNote);
        Assert.False(detail.HasForwardedNote);
        Assert.Contains(nameof(detail.SenderUnverified), changed);
        Assert.Contains(nameof(detail.AttachmentNote), changed);

        await ReloadAsync(Mail() with { SenderVerified = true, AttachmentCount = 2 });

        Assert.False(detail.SenderUnverified);
        Assert.Equal("2 Anhänge nicht übernommen", detail.AttachmentNote);

        await ReloadAsync(Mail() with { SenderVerified = true });

        Assert.False(detail.HasAttachmentNote);

        // Namen kommen von Fremden: ein Verweis auf den Katalog bleibt wörtlich stehen.
        await ReloadAsync(Mail() with { AttachmentCount = 1, AttachmentNames = ["$t(inbox:detail.senderUnverified).pdf"], ForwardedFrom = "$t(inbox:detail.forwardedFrom)" });

        Assert.Equal("1 Anhang nicht übernommen: $t(inbox:detail.senderUnverified).pdf", detail.AttachmentNote);
        Assert.Equal("Ursprünglich von $t(inbox:detail.forwardedFrom), weitergeleitet von Eva Muster <eva@example.at>. Die Antwort geht an eva@example.at.", detail.ForwardedNote);
    }

    [Fact]
    public async Task Wohin_die_Antwort_geht_steht_nur_bei_abweichender_Adresse_und_bei_Weiterleitung_mit_dem_Verfasser()
    {
        var mail = Mail() with { From = "formular@spa.at", FromName = "Kontaktformular", ReplyTo = "gast@example.org" };
        var api = Api().On($"GET /api/inbox/{MailId}", mail);
        var detail = await SelectAsync(await OpenAsync(api), MailId);

        Assert.Equal("Antwort geht an gast@example.org.", detail.ReplyTargetNote);

        var changed = new List<string?>();
        detail.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        api.On($"POST /api/inbox/{MailId}/restore", mail with { ReplyTo = "Formular@spa.at", ForwardedFrom = "Eva Muster <eva@example.at>" });
        await detail.RestoreCommand.ExecuteAsync(null);

        Assert.False(detail.HasReplyTargetNote);
        Assert.Contains(nameof(detail.ReplyTargetNote), changed);
        Assert.Equal("Ursprünglich von Eva Muster <eva@example.at>, weitergeleitet von Kontaktformular <formular@spa.at>. Die Antwort geht an Formular@spa.at.",
            detail.ForwardedNote);
    }

    [Fact]
    public async Task Antwort_erst_speichern_dann_senden_und_bis_gesendet_nachfragen()
    {
        var api = Api();
        var vm = await OpenAsync(api);
        var detail = await SelectAsync(vm, MailId);
        api.On($"PUT /api/inbox/{MailId}/reply", Mail(replyBody: "Liebe Frau Muster, gerne um 16:00."))
            .On($"POST /api/inbox/{MailId}/send", Mail(reply: ReplyStatus.Sending, replyBody: "Liebe Frau Muster, gerne um 16:00."));

        var sendBefore = detail.SendCommand.CanExecute(null);
        detail.ReplyBody = "Liebe Frau Muster, gerne um 16:00.";
        var canSave = detail.SaveDraftCommand.CanExecute(null);
        var canSendEdited = detail.SendCommand.CanExecute(null);
        await detail.SaveDraftCommand.ExecuteAsync(null);
        var saved = JsonSerializer.Deserialize<ReplyDraftInput>(api.Calls.Last(c => c.Route.StartsWith("PUT", StringComparison.Ordinal)).Body!, ApiClient.Json)!;
        api.On($"GET /api/inbox/{MailId}", Mail(reply: ReplyStatus.Sent, replyBody: "Liebe Frau Muster, gerne um 16:00."));
        await detail.SendCommand.ExecuteAsync(null);

        Assert.True(sendBefore);
        Assert.True(canSave);
        Assert.True(canSendEdited);
        Assert.Equal("Liebe Frau Muster, gerne um 16:00.", saved.Body);
        Assert.Equal("Ihr Termin", saved.Subject);
        Assert.Equal("Gesendet.", detail.ReplyState);
        Assert.False(detail.IsDraft);
        Assert.Equal("Beim Senden angehängt: „Diese Antwort wurde mit KI erstellt.“", detail.DraftHint);

        // „Senden“ speichert selbst, erst danach geht die Antwort hinaus; scheitert das Speichern, wird nicht gesendet.
        api.On($"GET /api/inbox/{MailId}", Mail());
        await detail.ReloadAsync();
        detail.ReplyBody = "Neuer Text";
        api.On($"PUT /api/inbox/{MailId}/reply", new { title = "Speichern gescheitert." }, HttpStatusCode.BadRequest);
        api.Calls.Clear();
        await detail.SendCommand.ExecuteAsync(null);

        Assert.Equal([$"PUT /api/inbox/{MailId}/reply"], api.Calls.Select(c => c.Route));
        Assert.Equal("Neuer Text", detail.ReplyBody);
        Assert.True(detail.NoticeIsError);

        api.On($"PUT /api/inbox/{MailId}/reply", Mail(replyBody: "Neuer Text"));
        api.Calls.Clear();
        await detail.SendCommand.ExecuteAsync(null);

        Assert.Equal([$"PUT /api/inbox/{MailId}/reply", $"POST /api/inbox/{MailId}/send"], api.Calls.Select(c => c.Route).Take(2));
    }

    [Fact]
    public async Task Geaenderter_Entwurf_wird_vor_Zeilenwechsel_Schliessen_und_Zuordnen_gespeichert()
    {
        var api = Api().On($"GET /api/inbox/{OtherId}", Mail() with { Id = OtherId })
            .On($"PUT /api/inbox/{MailId}/reply", new { title = "Speichern gescheitert." }, HttpStatusCode.BadRequest);
        var vm = await OpenAsync(api);
        var detail = await SelectAsync(vm, MailId);
        detail.ReplyBody = "Mein eigener Text";

        // Scheitert das Speichern, bleibt die Nachricht offen.
        vm.SelectedRow = vm.Mails[1];
        await UntilAsync(() => detail.Notice is not null && vm.SelectedRow?.Mail.Id == MailId);
        await detail.CloseCommand.ExecuteAsync(null);

        Assert.Same(detail, vm.Detail);
        Assert.Equal(MailId, vm.SelectedRow?.Mail.Id);
        Assert.Equal("Mein eigener Text", detail.ReplyBody);
        Assert.True(detail.NoticeIsError);

        api.On($"PUT /api/inbox/{MailId}/reply", Mail(replyBody: "Mein eigener Text"));
        api.Calls.Clear();
        await SelectAsync(vm, OtherId);
        api.On($"GET /api/inbox/{MailId}", Mail(replyBody: "Mein eigener Text"));
        detail = await SelectAsync(vm, MailId);

        Assert.Contains(api.Calls, c => c.Route == $"PUT /api/inbox/{MailId}/reply" && c.Body!.Contains("Mein eigener Text", StringComparison.Ordinal));
        Assert.Equal("Mein eigener Text", detail.ReplyBody);

        detail.ReplyBody = "Vor dem Lösen";
        api.On($"PUT /api/inbox/{MailId}/reply", Mail(replyBody: "Vor dem Lösen"))
            .On($"POST /api/inbox/{MailId}/customer/release", Mail(replyBody: "Vor dem Lösen"));
        api.Calls.Clear();
        await detail.ReleaseCustomerCommand.ExecuteAsync(null);

        Assert.Equal([$"PUT /api/inbox/{MailId}/reply", $"POST /api/inbox/{MailId}/customer/release"], api.Calls.Select(c => c.Route).Take(2));
        Assert.Equal("Vor dem Lösen", detail.ReplyBody);

        detail.ReplyBody = "Vor dem Schließen";
        api.Calls.Clear();
        detail.CloseCommand.Execute(null);
        await UntilAsync(() => vm.Detail is null);

        Assert.Contains(api.Calls, c => c.Route == $"PUT /api/inbox/{MailId}/reply");
        Assert.Null(vm.Detail);
    }

    [Fact]
    public async Task Aktualisieren_laedt_auch_die_offene_Nachricht()
    {
        var api = Api();
        var vm = await OpenAsync(api);
        var detail = await SelectAsync(vm, MailId);
        api.On($"GET /api/inbox/{MailId}", Mail(InboundMailStatus.NeedsReview, replyBody: "Neuer Entwurf"));

        await vm.RefreshAsync();

        Assert.Same(detail, vm.Detail);
        Assert.Equal(("Prüfen", "Neuer Entwurf"), (detail.StatusText, detail.ReplyBody));
    }

    private static async Task UntilAsync(Func<bool> done)
    {
        for (var i = 0; i < 100 && !done(); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task Live_Meldung_laedt_nach_ohne_den_bearbeiteten_Entwurf_zu_ueberschreiben()
    {
        var api = Api();
        var live = new FakeLive();
        var vm = await OpenAsync(api, live);
        var detail = await SelectAsync(vm, MailId);
        detail.ReplyBody = "Mein eigener Text";
        api.On($"GET /api/inbox/{MailId}", Mail(InboundMailStatus.NeedsReview, replyBody: "Neuer Entwurf der KI"))
            .On("GET /api/inbox", new List<InboundMailSummary> { Summary(MailId, InboundMailStatus.NeedsReview), Summary(Guid.NewGuid(), InboundMailStatus.Failed) })
            .On("GET /api/inbox/alerts", new InboxAlerts(0, null, [], 2));

        live.SendInbox(MailId);
        for (var i = 0; i < 50 && detail.StatusText != "Prüfen"; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(live.WatchingInbox);
        Assert.True(vm.IsLive);
        Assert.Equal("Prüfen", detail.StatusText);
        Assert.Equal("Mein eigener Text", detail.ReplyBody);
        Assert.True(detail.DraftChanged);
        Assert.Equal(2, vm.OpenCount);
        Assert.Same(detail, vm.Detail);
    }

    [Fact]
    public async Task Neu_laden_laesst_die_Detailansicht_offen_und_Schliessen_wirkt_auch_ohne_markierte_Zeile()
    {
        var api = Api();
        var vm = await OpenAsync(api);
        // Die ListBox der Maske nimmt beim Leeren der Liste die Auswahl zurück.
        vm.Mails.CollectionChanged += (_, e) =>
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                vm.SelectedRow = null;
            }
        };
        var detail = await SelectAsync(vm, MailId);

        await vm.RefreshAsync();

        Assert.Same(detail, vm.Detail);
        Assert.Equal(MailId, vm.SelectedRow?.Mail.Id);

        api.On("GET /api/inbox", new List<InboundMailSummary> { Summary(OtherId, InboundMailStatus.Booked) });
        await vm.RefreshAsync();
        detail.CloseCommand.Execute(null);

        Assert.Null(vm.SelectedRow);
        Assert.Null(vm.Detail);

        // Lässt sich die Nachricht nicht laden, bleibt die Zeile unmarkiert und ein zweiter Klick versucht es neu.
        api.On($"GET /api/inbox/{OtherId}", new { title = "Gibt es nicht mehr." }, HttpStatusCode.NotFound);
        vm.SelectedRow = vm.Mails[0];
        for (var i = 0; i < 50 && vm.Error is null; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.NotNull(vm.Error);
        Assert.Null(vm.SelectedRow);
    }

    [Fact]
    public async Task Erledigen_und_Fehler_beim_erneuten_Verarbeiten_werden_gemeldet()
    {
        var api = Api();
        var vm = await OpenAsync(api);
        var detail = await SelectAsync(vm, MailId);
        api.On($"POST /api/inbox/{MailId}/retry", new { errors = new Dictionary<string, string[]> { ["status"] = ["Nur fehlgeschlagene Mails werden erneut verarbeitet."] } },
                HttpStatusCode.BadRequest)
            .On($"POST /api/inbox/{MailId}/dismiss", Mail(InboundMailStatus.Ignored, reply: ReplyStatus.None))
            .On($"POST /api/inbox/{MailId}/reopen", Mail(InboundMailStatus.NeedsReview, replyBody: ""));

        await detail.RetryCommand.ExecuteAsync(null);
        var error = detail.Notice;
        var wasError = detail.NoticeIsError;
        await detail.DismissCommand.ExecuteAsync(null);

        Assert.Equal("Nur fehlgeschlagene Mails werden erneut verarbeitet.", error);
        Assert.True(wasError);
        Assert.Equal("Erledigt", detail.StatusText);
        Assert.False(detail.CanDismiss);
        Assert.False(detail.ShowReply);
        // Erfolg meldet der Toast; der Fehler von vorher ist weg.
        Assert.Equal("Als erledigt markiert", vm.Toast.Text);
        Assert.Equal((null, false), (detail.Notice, detail.NoticeIsError));
        Assert.True(detail.CanReopen);

        await detail.ReopenCommand.ExecuteAsync(null);

        Assert.Equal("Prüfen", detail.StatusText);
        Assert.False(detail.CanReopen);
        Assert.Equal("Wieder geöffnet", vm.Toast.Text);
        Assert.Equal((true, true, ""), (detail.ShowReply, detail.IsDraft, detail.ReplyBody));
    }

    [Fact]
    public async Task Fehler_einer_Aktion_bleibt_ohne_Toast_stehen_bis_eine_andere_Nachricht_gewaehlt_wird()
    {
        var api = Api().On($"GET /api/inbox/{OtherId}", Mail() with { Id = OtherId })
            .On($"POST /api/inbox/{MailId}/dismiss", new { title = "Ablegen gescheitert." }, HttpStatusCode.BadRequest);
        var vm = await OpenAsync(api);
        var detail = await SelectAsync(vm, MailId);

        await detail.DismissCommand.ExecuteAsync(null);

        Assert.True(detail is { HasNotice: true, NoticeIsError: true });
        Assert.Null(vm.Toast.Text);

        var other = await SelectAsync(vm, OtherId);
        var back = await SelectAsync(vm, MailId);

        Assert.Equal((false, false), (other.HasNotice, back.HasNotice));
    }

    [Fact]
    public async Task Abgeschlossene_Zeile_mit_ungesendetem_Entwurf_zaehlt_als_offen()
    {
        var vm = await OpenAsync(Api().On("GET /api/inbox", new List<InboundMailSummary>
        {
            Summary(MailId, InboundMailStatus.Booked) with { ReplyOpen = true },
            Summary(OtherId, InboundMailStatus.Booked),
        }));

        Assert.Equal([true, false], vm.Mails.Select(m => m.HasOpenReply));
        Assert.Equal([true, false], vm.Mails.Select(m => m.IsOpen));
        Assert.StartsWith("Eingetragen, Antwort offen, Eva Muster", vm.Mails[0].AccessibleName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Zaehler_kommt_vom_Server_und_bleibt_bei_aktivem_Filter_aktuell()
    {
        var api = Api().On("GET /api/inbox?open=true", new List<InboundMailSummary> { Summary(MailId, InboundMailStatus.Proposed) })
            .On("GET /api/inbox/alerts", new InboxAlerts(0, null, [], 7));
        var vm = await OpenAsync(api);
        var before = vm.OpenCount;

        vm.OnlyOpen = true;
        api.On("GET /api/inbox/alerts", new InboxAlerts(0, null, [], 3));
        await vm.RefreshAsync();

        Assert.Equal((7, 3), (before, vm.OpenCount));
        Assert.Single(vm.Mails);
    }

    [Fact]
    public async Task Warteliste_steht_in_der_Seitenleiste_mit_Zeitraum_und_Stand()
    {
        WaitlistStaffEntry Entry(string name, int day, DayPart part, int offers = 0) =>
            new(Guid.NewGuid(), Guid.NewGuid(), name, TestData.MassageTreatment.Id, "Massage", TestData.Monday.AddDays(day),
                TestData.Monday.AddDays(day + 4), part, WaitlistStatus.Waiting, TestData.At(8), offers, null);
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day())
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-03", TestData.Day())
            .On($"GET /api/locations/{TestData.LocationId}/waitlist", new List<WaitlistStaffEntry>
            {
                Entry("Eva Muster", 2, DayPart.Morning, offers: 2), Entry("Paul Huber", 3, DayPart.Any), Entry("Ida Berger", 5, DayPart.Evening),
                Entry("Otto Lang", 6, DayPart.Afternoon),
            });
        var vm = new CalendarViewModel(api.Client(), TestData.Reception(), null, new FixedTime());
        await vm.InitializeAsync();
        await vm.LoadAsync();

        vm.OpenWaitlistCommand.Execute(null);
        var panel = vm.WaitlistPanel!;

        Assert.Equal("WARTELISTE · 4", vm.WaitlistTitle);
        Assert.Equal(3, vm.WaitlistPreview.Count);
        Assert.Equal("und 1 weitere", vm.WaitlistMore);
        Assert.Equal("Mi. 3.3. bis So. 7.3., vormittags", panel.Rows[0].Period);
        Assert.Equal("2× freien Termin gemeldet", panel.Rows[0].State);
        Assert.Equal("Wartet", panel.Rows[1].State);
        Assert.True(vm.HasPanel);
    }
}
