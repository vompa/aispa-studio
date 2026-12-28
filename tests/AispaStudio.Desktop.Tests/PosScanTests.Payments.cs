using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-519: Der Stand einer Zahlung und ihrer Karte kommt vom Server, nicht aus dem Gedächtnis einer Kassa.</summary>
public sealed partial class PosScanTests
{
    private const string AlreadyPaid = "Die Rechnung ist schon bezahlt.";

    private static async Task<PosViewModel> SignIn(Server server, ApiClient api, OpenPayments payments)
    {
        var model = new PosViewModel(api, new SampleTime(), cardPoll: TimeSpan.FromMilliseconds(1), openPayments: payments);
        await model.InitializeAsync(SpaSample.LocationId);
        await model.LoadDayAsync();
        model.Register = model.Registers.First(r => r.Id == First.Id);
        return model;
    }

    /// <summary>Am Terminal genehmigt; die Rechnung nennt die Zahlung ab jetzt selbst.</summary>
    private static async Task<CardPaymentDto> ApproveCard(PosViewModel pos, Server server)
    {
        var bill = pos.Bill!;
        var approved = new CardPaymentDto(Guid.NewGuid(), bill.Id, Terminal.Id, bill.Open, "EUR", CardPaymentStatus.Approved, null, null, null, null, "42", null, SpaSample.At(11, 40), null);
        server.Api.On($"POST /api/pos/bills/{bill.Id}/card-payments", approved with { Status = CardPaymentStatus.Pending })
            .On($"GET /api/pos/card-payments/{approved.Id}", approved);
        await pos.StartCardPaymentCommand.ExecuteAsync(pos.Payments.First(p => p.IsCard));
        server.Bills[bill.Id] = server.Bills[bill.Id] with { Cards = [approved] };
        return approved;
    }

    private static PaymentEntry CardOf(PosViewModel pos) => pos.Payments.First(p => p.IsCard);

    [Fact]
    public async Task Die_Karte_des_gefundenen_Belegs_haelt_die_Rechnung_nicht_fest()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        await ApproveCard(pos, server);
        server.Api.On($"POST /api/pos/bills/{bill}/checkout", null, HttpStatusCode.ServiceUnavailable);
        await pos.PayCommand.ExecuteAsync(null);

        Book(server, bill);
        server.Bills[bill] = server.Bills[bill] with { Cards = [] };
        await pos.LoadDayAsync();
        await Until(() => pos.PaidNotice is not null);

        Assert.Null(pos.Bill);
        Assert.Null(CardOf(pos).CardPayment);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Eine_genehmigte_Karte_haengt_nach_dem_Wechsel_wieder_an_ihrer_Rechnung(bool person)
    {
        var server = new Server();
        var payments = new OpenPayments();
        var api = server.Api.Client();
        var pos = await SignIn(server, api, payments);
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        var approved = await ApproveCard(pos, server);
        server.Api.On($"POST /api/pos/bills/{bill}/checkout", null, HttpStatusCode.ServiceUnavailable);
        await pos.PayCommand.ExecuteAsync(null);
        if (person)
        {
            pos = await SignIn(server, api, payments);
        }
        else
        {
            pos.Register = pos.Registers.First(r => r.Id == Second.Id);
        }

        await pos.LoadDayAsync();
        await Until(() => pos.UnclearPayment?.Contains("noch nicht gebucht", StringComparison.Ordinal) == true);
        Assert.Contains("Karte ist am Terminal genehmigt", pos.UnclearPayment, StringComparison.Ordinal);
        Assert.DoesNotContain("erneut bezahlen", pos.UnclearPayment, StringComparison.Ordinal);

        await pos.OpenPaymentBillCommand.ExecuteAsync(null);

        Assert.Equal(approved.Id, CardOf(pos).CardPayment?.Id);
        Assert.Equal(Money.Input(approved.Amount, "EUR"), CardOf(pos).Amount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Gelingt_die_Zahlung_nach_dem_Personenwechsel_meldet_es_die_neue_Kassa(bool opened)
    {
        var server = new Server();
        var payments = new OpenPayments();
        var api = server.Api.Client();
        var old = await SignIn(server, api, payments);
        var (pay, gate, bill) = await Paying(old, server);
        var next = await SignIn(server, api, payments);
        if (opened)
        {
            await next.OpenBillByIdAsync(bill);
        }

        Book(server, bill);
        gate.SetResult();
        await pay;
        await Until(() => next.PaidNotice is not null);
        await Until(() => next.Bill is null);

        var receipt = SpaSample.Receipt();
        Assert.Contains($"{receipt.Number}", next.PaidNotice, StringComparison.Ordinal);
        Assert.Contains(Money.Format(receipt.Total + receipt.Tip, "EUR"), next.PaidNotice, StringComparison.Ordinal);
        Assert.Null(next.UnclearPayment);
    }

    [Fact]
    public async Task Nach_einer_Ablehnung_wird_der_Stand_der_Rechnung_geprueft()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        Book(server, bill);
        server.Api.On($"POST /api/pos/bills/{bill}/checkout", new { title = AlreadyPaid }, HttpStatusCode.BadRequest);

        await pos.PayCommand.ExecuteAsync(null);
        await Until(() => pos.PaidNotice is not null);

        Assert.Null(pos.Bill);
        Assert.Null(pos.Error);
    }

    [Fact]
    public async Task Nur_die_angezeigte_Kassa_prueft()
    {
        var server = new Server();
        var payments = new OpenPayments();
        var api = server.Api.Client();
        await SignIn(server, api, payments);
        var next = await SignIn(server, api, payments);
        await Scan(next, "111");
        var bill = next.Bill!.Id;
        next.FillRestCommand.Execute(next.Payments.First(p => p.Method == PaymentMethod.Cash));
        server.Api.Down = true;
        await next.PayCommand.ExecuteAsync(null);
        Book(server, bill);
        server.Api.Down = false;

        await api.GetAsync<SystemStatus>("api/system/status", TestContext.Current.CancellationToken);
        await Until(() => next.PaidNotice is not null);

        await Until(() => next.Bill is null);
    }

    [Fact]
    public async Task Eine_Antwort_von_vor_dem_zweiten_Versuch_gilt_nicht_mehr()
    {
        var (pos, server) = await Open();
        var bill = await PayWithoutAnswer(pos, server, "111");
        var get = $"GET /api/pos/bills/{bill}";
        var gate = new TaskCompletionSource();
        var stale = server.Bills[bill];
        server.Api.On(get, stale).Hold(get, gate.Task);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        await pos.LoadDayAsync();
        await Arrived(server.Api, get);
        var checkout = $"POST /api/pos/bills/{bill}/checkout";
        server.Api.On(checkout, new { title = AlreadyPaid }, HttpStatusCode.BadRequest).Hold(checkout, Task.CompletedTask);
        await pos.PayCommand.ExecuteAsync(null);

        // Die erste Prüfung antwortet mit dem alten Stand; die zweite Anfrage sieht den Beleg.
        Book(server, bill);
        var booked = server.Bills[bill];
        var first = true;
        server.Api.OnJson(get, _ =>
        {
            var answer = first ? stale : booked;
            first = false;
            return answer;
        });
        gate.SetResult();

        await Until(() => pos.PaidNotice is not null);
        Assert.Null(pos.UnclearPayment);
    }

    [Fact]
    public async Task Ein_abgelehntes_Verwerfen_prueft_die_offene_Zahlung()
    {
        var (pos, server) = await Open();
        var bill = await PayWithoutAnswer(pos, server, "111");
        await pos.LoadDayAsync();
        await Until(() => pos.UnclearPayment?.Contains("noch nicht gebucht", StringComparison.Ordinal) == true);
        Book(server, bill);
        server.Api.On($"DELETE /api/pos/bills/{bill}", new { title = AlreadyPaid }, HttpStatusCode.BadRequest);

        await pos.DiscardBillCommand.ExecuteAsync(null);

        await Until(() => pos.PaidNotice is not null);
        Assert.Null(pos.UnclearPayment);
        Assert.Null(pos.Error);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Haelt_Parken_an_kommt_der_naechste_Artikel_nicht_auf_die_alte_Rechnung(HttpStatusCode status)
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        var gate = new TaskCompletionSource();
        server.Api.On(ByCode("222"), null, status).Hold(ByCode("222"), gate.Task);
        var failing = Scan(pos, "222");
        await Arrived(server.Api, ByCode("222"));
        var park = pos.ParkBillCommand.ExecuteAsync(null);
        var next = Scan(pos, "333");
        gate.SetResult();
        await Task.WhenAll(failing, park, next);

        Assert.Equal(bill, pos.Bill?.Id);
        Assert.Single(server.Bills[bill].Lines);
        Assert.Contains("333", pos.MissedText, StringComparison.Ordinal);
        Assert.Contains("Nicht geparkt", pos.Error, StringComparison.Ordinal);
    }

    /// <summary>Die alte Kassa sendet noch, die neue verwirft und wird abgelehnt; bleibt die Antwort der alten aus, muss der Vorgang dastehen.</summary>
    [Fact]
    public async Task Eine_ausgebliebene_Antwort_bleibt_auch_nach_einem_abgelehnten_Verwerfen_stehen()
    {
        var server = new Server();
        var payments = new OpenPayments();
        var api = server.Api.Client();
        var old = await SignIn(server, api, payments);
        await Scan(old, "111");
        var bill = old.Bill!.Id;
        old.FillRestCommand.Execute(old.Payments.First(p => p.Method == PaymentMethod.Cash));
        var checkout = $"POST /api/pos/bills/{bill}/checkout";
        var gate = new TaskCompletionSource();
        server.Api.On(checkout, null, HttpStatusCode.ServiceUnavailable).Hold(checkout, gate.Task);
        var pay = old.PayCommand.ExecuteAsync(null);
        await Arrived(server.Api, checkout);
        var next = await SignIn(server, api, payments);
        await next.OpenBillByIdAsync(bill);
        server.Api.On($"DELETE /api/pos/bills/{bill}", new { title = "Die Zahlung läuft." }, HttpStatusCode.Conflict);
        await next.DiscardBillCommand.ExecuteAsync(null);

        gate.SetResult();
        await pay;

        await Until(() => next.UnclearPayment is not null);
    }

    [Fact]
    public async Task Nach_dem_Personenwechsel_wird_der_Beleg_weiter_automatisch_gedruckt()
    {
        var server = new Server();
        var payments = new OpenPayments();
        var api = server.Api.Client();
        var settings = new MemorySettingsStore();
        settings.Save(settings.Load() with { PrintAutomatically = true, PrinterAddress = "192.168.1.60" });
        var old = new PosViewModel(api, new SampleTime(), settings, openPayments: payments);
        await old.InitializeAsync(SpaSample.LocationId);
        old.Register = old.Registers.First(r => r.Id == First.Id);
        var (pay, gate, _) = await Paying(old, server);
        await SignIn(server, api, payments);

        gate.SetResult();
        await pay;

        Assert.Contains(server.Api.Calls.ToList(), c => c.Route.StartsWith("GET /api/pos/receipts/", StringComparison.Ordinal) && c.Route.Contains("/print", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Haelt_Parken_an_kommt_auch_der_naechste_Termin_nicht_auf_die_alte_Rechnung()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        var gate = new TaskCompletionSource();
        server.Api.On(ByCode("222"), null, HttpStatusCode.NotFound).Hold(ByCode("222"), gate.Task);
        var failing = Scan(pos, "222");
        await Arrived(server.Api, ByCode("222"));
        var park = pos.ParkBillCommand.ExecuteAsync(null);
        var appointment = pos.AddAppointmentAsync(SpaSample.Paying);
        gate.SetResult();
        await Task.WhenAll(failing, park, appointment);

        Assert.Single(server.Bills[bill].Lines);
        Assert.Contains(SpaSample.Paying.TreatmentName, pos.MissedText, StringComparison.Ordinal);
    }

    /// <summary>Wird geparkt, während die Kartenzahlung startet, hängt die Karte nicht an der nächsten Rechnung.</summary>
    [Fact]
    public async Task Eine_spaet_gestartete_Karte_haengt_sich_nicht_an_eine_andere_Ansicht()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!;
        var post = $"POST /api/pos/bills/{bill.Id}/card-payments";
        var gate = new TaskCompletionSource();
        var started = new CardPaymentDto(Guid.NewGuid(), bill.Id, Terminal.Id, bill.Open, "EUR", CardPaymentStatus.Approved, null, null, null, null, "42", null, SpaSample.At(11, 40), null);
        server.Api.On(post, started).Hold(post, gate.Task);
        var card = pos.StartCardPaymentCommand.ExecuteAsync(CardOf(pos));
        await Arrived(server.Api, post);
        await pos.ParkBillCommand.ExecuteAsync(null);

        gate.SetResult();
        await card;

        Assert.Null(pos.Bill);
        Assert.Null(CardOf(pos).CardPayment);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Scheitert_das_Oeffnen_mit_einer_Ausnahme_wird_der_naechste_Artikel_nur_genannt(bool shown)
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        if (!shown)
        {
            await pos.ParkBillCommand.ExecuteAsync(null);
        }

        var other = server.Add(Guid.NewGuid(), First.Id, "Anna Zweitgast");
        var get = $"GET /api/pos/bills/{other.Id}";
        var gate = new TaskCompletionSource();
        server.Api.OnJson(get, _ => throw new InvalidOperationException("Ausnahme beim Öffnen")).Hold(get, gate.Task);
        var open = pos.OpenBillByIdAsync(other.Id);
        await Arrived(server.Api, get);
        var next = Scan(pos, "222");

        gate.SetResult();
        await Task.WhenAll(open, next);

        Assert.Single(server.Bills[bill].Lines);
        Assert.Contains("222", pos.MissedText, StringComparison.Ordinal);
    }

    /// <summary>Am zweiten Platz storniert oder von Hand vermerkt: Die Zeile zeigt den Stand des Servers statt einer genehmigten Karte.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Eine_anderswo_stornierte_Karte_laesst_die_Kassa_wieder_los(bool byCancel)
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var card = await ApproveCard(pos, server);
        var reversed = card with { Status = CardPaymentStatus.Reversed };
        server.Api.On($"GET /api/pos/card-payments/{card.Id}", reversed)
            .On($"POST /api/pos/card-payments/{card.Id}/cancel", new { title = "Diese Zahlung ist schon abgeschlossen." }, HttpStatusCode.Conflict)
            .On($"POST /api/pos/card-payments/{card.Id}/manual-reversal", reversed)
            .On($"GET /api/pos/registers/{First.Id}/open-card-payments", new List<OpenCardPaymentDto>());

        if (byCancel)
        {
            await pos.CancelCardPaymentCommand.ExecuteAsync(CardOf(pos));
        }
        else
        {
            var host = new ConfirmDialogHost();
            pos.Dialogs = host;
            var mark = pos.MarkReversedCommand.ExecuteAsync(new OpenCardItem(card.Id, "Karte", "genehmigt", true, "", ""));
            host.Current!.Input = "am Gerät storniert";
            host.Current!.ConfirmCommand.Execute(null);
            await mark;
        }

        Assert.False(CardOf(pos).IsLocked);
    }

    [Fact]
    public async Task Nach_dem_Verbindungsverlust_wird_die_wartende_Karte_wieder_verfolgt()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!;
        var pending = new CardPaymentDto(Guid.NewGuid(), bill.Id, Terminal.Id, bill.Open, "EUR", CardPaymentStatus.PaymentSent, null, null, null, null, "42", null, SpaSample.At(11, 40), null);
        server.Api.On($"POST /api/pos/bills/{bill.Id}/card-payments", pending)
            .On($"GET /api/pos/card-payments/{pending.Id}", null, HttpStatusCode.ServiceUnavailable);
        await pos.StartCardPaymentCommand.ExecuteAsync(CardOf(pos));

        var approved = pending with { Status = CardPaymentStatus.Approved };
        server.Api.On($"GET /api/pos/card-payments/{pending.Id}", approved);
        server.Bills[bill.Id] = server.Bills[bill.Id] with { Cards = [approved] };
        await pos.RefreshCommand.ExecuteAsync(null);

        await Until(() => CardOf(pos).IsApproved);
    }

    [Fact]
    public async Task Eine_zweite_Rueckfrage_wartet_auf_die_erste()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var host = new ConfirmDialogHost();
        pos.Dialogs = host;
        var foreign = host.AskAsync(new ConfirmRequest("Fremde Frage", "", "Ja"));

        var discard = pos.AskDiscardBillCommand.ExecuteAsync(null);
        Assert.Equal("Fremde Frage", host.Current?.Title);
        host.Current!.CancelCommand.Execute(null);
        await foreign;
        await Until(() => host.Current is { Title: not "Fremde Frage" });
        host.Current!.CancelCommand.Execute(null);
        await discard;

        Assert.NotNull(pos.Bill);
    }
}
