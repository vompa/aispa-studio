using System.Data.Common;
using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Pos;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Wolverine.Attributes;

namespace AispaStudio.Api.Tests;

/// <summary>Kartenterminal: Zahlung über die Queue, Kassieren genau einmal, Storno am Terminal, Gerät im Netz über die Windows-App.</summary>
public sealed class CardTerminalTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Testterminal_genehmigt_und_die_Zahlung_steht_genau_einmal_auf_dem_Beleg()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Test);
        var bill = await OpenBillAsync(spa, register, 40m);

        var tooMuch = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, 41m), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, tooMuch.StatusCode);

        var started = await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, 40m), Ct);
        var approved = await WaitAsync(spa, started.Id);
        Assert.Equal(CardPaymentStatus.Approved, approved.Status);
        Assert.Equal("Testkarte", approved.CardBrand);

        // Der Tagesabschluss wartet, solange genehmigtes Geld keinem Beleg zugeordnet ist.
        var closing = await spa.Client.PostAsJsonAsync($"/api/pos/registers/{register.Id}/day-closings", new DayClosingInput(0, null), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Conflict, closing.StatusCode);

        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 40m, null, null, approved.Id)]), Ct);
        Assert.Equal(approved.Reference, Assert.Single(receipt.Payments).Reference);
        Assert.Equal(receipt.Id, (await spa.GetAsync<CardPaymentDto>($"/api/pos/card-payments/{approved.Id}", Ct)).ReceiptId);

        var second = await OpenBillAsync(spa, register, 40m);
        var reused = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{second.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 40m, null, null, approved.Id)]), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.NotFound, reused.StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await spa.Client.PostAsJsonAsync($"/api/pos/registers/{register.Id}/day-closings", new DayClosingInput(0, null), TestSpa.Json, Ct)).StatusCode);
    }

    /// <summary>T-519: Genehmigtes Geld am Terminal bleibt nicht ohne Beleg, auch wenn ein Gerät nichts von der Karte weiß.</summary>
    [Fact]
    public async Task Eine_genehmigte_Karte_ohne_Beleg_sperrt_das_Kassieren_ohne_sie_bis_zum_Storno()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Test);
        var bill = await OpenBillAsync(spa, register, 40m);
        var approved = await WaitAsync(spa, (await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments",
            new CardPaymentRequest(terminal.Id, 40m), Ct)).Id);
        var cash = new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 40m, null, null)]);

        var without = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/checkout", cash, TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, without.StatusCode);
        Assert.Equal(approved.Id, Assert.Single((await spa.GetAsync<BillDto>($"/api/pos/bills/{bill.Id}", Ct)).Cards!).Id);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{approved.Id}/cancel", new { }, Ct);
        await WaitAsync(spa, approved.Id);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout", cash, Ct);
    }

    /// <summary>Solange die Karte am Gerät ist oder ihr Storno läuft, wird nicht ohne sie kassiert; jeder Stand hat einen Ausweg an der Kassa, ohne dass das Gerät antwortet.</summary>
    [Theory]
    [InlineData(CardPaymentStatus.Pending)]
    [InlineData(CardPaymentStatus.PaymentSent)]
    [InlineData(CardPaymentStatus.ReversalPending)]
    [InlineData(CardPaymentStatus.ReversalSent)]
    public async Task Solange_die_Karte_offen_ist_wird_nicht_ohne_sie_kassiert(CardPaymentStatus state)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Local);
        var bill = await OpenBillAsync(spa, register, 40m);
        var card = (await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, 40m), Ct)).Id;
        var reversal = state is CardPaymentStatus.ReversalPending or CardPaymentStatus.ReversalSent;
        if (state != CardPaymentStatus.Pending)
        {
            await ClaimAsync(spa, card, CardPaymentStatus.Pending);
        }

        if (reversal)
        {
            await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{card}/result",
                new CardTerminalReport(CardPaymentStatus.Pending, Claim(card, CardPaymentStatus.Pending), new(true, null, "Maestro", "**** 1234", "123456", "ZVT-1")), Ct);
            await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{card}/cancel", new { }, Ct);
            if (state == CardPaymentStatus.ReversalSent)
            {
                await ClaimAsync(spa, card, CardPaymentStatus.ReversalPending);
            }
        }

        var cash = new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 40m, null, null)]);
        var shown = Assert.Single((await spa.GetAsync<BillDto>($"/api/pos/bills/{bill.Id}", Ct)).Cards!);
        Assert.Equal(state, shown.Status);

        var without = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/checkout", cash, TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, without.StatusCode);
        var second = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, 40m), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        if (reversal)
        {
            await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{card}/manual-reversal", new ManualCardReversalInput("Gerät antwortet nicht"), Ct);
        }
        else
        {
            await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{card}/cancel", new { }, Ct);
        }

        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout", cash, Ct);
    }

    [Fact]
    public async Task Abgelehnt_und_storniert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Test);
        var bill = await OpenBillAsync(spa, register, 40.13m);

        var declined = await WaitAsync(spa, (await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments",
            new CardPaymentRequest(terminal.Id, 40.13m), Ct)).Id);
        Assert.Equal(CardPaymentStatus.Declined, declined.Status);
        var notApproved = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 40.13m, null, null, declined.Id)]), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, notApproved.StatusCode);

        var approved = await WaitAsync(spa, (await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments",
            new CardPaymentRequest(terminal.Id, 20m), Ct)).Id);
        Assert.Equal(CardPaymentStatus.Approved, approved.Status);
        var reversal = await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{approved.Id}/cancel", new { }, Ct);
        Assert.Equal(CardPaymentStatus.ReversalPending, reversal.Status);
        Assert.Equal(CardPaymentStatus.Reversed, (await WaitAsync(spa, approved.Id)).Status);

        Assert.Equal(HttpStatusCode.NoContent, (await spa.Client.DeleteAsync($"/api/pos/bills/{bill.Id}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Geraet_im_Netz_meldet_das_Ergebnis_ueber_die_Windows_App()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Local);
        var bill = await OpenBillAsync(spa, register, 30m);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var elsewhere = await TestUsers.ClientAsync(fixture, Ct); // anderes Spa

        var started = await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, 30m), Ct);
        var jobs = await reception.GetFromJsonAsync<List<CardPaymentDto>>($"/api/pos/terminals/{terminal.Id}/jobs", TestSpa.Json, Ct);
        Assert.Equal(started.Id, Assert.Single(jobs!).Id);
        Assert.Empty((await elsewhere.GetFromJsonAsync<List<CardPaymentDto>>($"/api/pos/terminals/{terminal.Id}/jobs", TestSpa.Json, Ct))!);

        // An der Kasse abgebrochen, das Gerät hat aber schon genehmigt: das Geld darf nicht verloren gehen.
        await ClaimAsync(spa, started.Id, CardPaymentStatus.Pending);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{started.Id}/cancel", new { }, Ct);
        var result = await reception.PostAsJsonAsync($"/api/pos/card-payments/{started.Id}/result",
            new CardTerminalReport(CardPaymentStatus.Pending, Claim(started.Id, CardPaymentStatus.Pending), new(true, null, "Maestro", "**** 1234", "123456", "ZVT-4711")), TestSpa.Json, Ct);
        var reported = (await result.Content.ReadFromJsonAsync<CardPaymentDto>(TestSpa.Json, Ct))!;
        Assert.Equal(CardPaymentStatus.Approved, reported.Status);
        Assert.Contains("doch genehmigt", reported.Message, StringComparison.Ordinal);

        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 30m, null, null, reported.Id)]), Ct);
        Assert.Equal("ZVT-4711", Assert.Single(receipt.Payments).Reference);
    }

    [Fact]
    public async Task Bei_der_Rueckgabe_weiss_die_Kassa_dass_die_Anzahlung_am_Terminal_bezahlt_ist()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Test);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, appointment.CustomerId, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines", new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, 20m, 0, null, null, null, null, null), Ct);
        var approved = await WaitAsync(spa, (await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments",
            new CardPaymentRequest(terminal.Id, 20m), Ct)).Id);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 20m, null, null, approved.Id)]), Ct);

        Assert.True((await spa.GetAsync<DepositReturnInfo>($"/api/appointments/{appointment.Id}/deposit-return", Ct)).Terminal);
    }

    [Fact]
    public async Task Storno_eines_Kartenbelegs_schreibt_den_Betrag_am_Terminal_gut()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Test);
        var bill = await OpenBillAsync(spa, register, 40m);
        var approved = await WaitAsync(spa, (await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments",
            new CardPaymentRequest(terminal.Id, 40m), Ct)).Id);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 40m, null, null, approved.Id)]), Ct);

        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Falsche Behandlung kassiert"), Ct);
        var refunded = await WaitAsync(spa, approved.Id, until: CardPaymentStatus.Refunded);

        Assert.Equal(CardPaymentStatus.Refunded, refunded.Status);
        Assert.Equal("Gutgeschrieben (Testterminal).", refunded.Message);
        Assert.Equal(receipt.Id, refunded.ReceiptId);
    }

    [Fact]
    public async Task Gutschrift_am_Geraet_im_Netz_kommt_als_Auftrag_und_nennt_einen_Fehlschlag()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Local);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        var bill = await OpenBillAsync(spa, register, 30m);
        var started = await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, 30m), Ct);
        await ClaimAsync(spa, started.Id, CardPaymentStatus.Pending);
        await reception.PostAsJsonAsync($"/api/pos/card-payments/{started.Id}/result",
            new CardTerminalReport(CardPaymentStatus.Pending, Claim(started.Id, CardPaymentStatus.Pending), new(true, null, "Maestro", "**** 1234", "123456", "17")), TestSpa.Json, Ct);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 30m, null, null, started.Id)]), Ct);

        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Doppelt kassiert"), Ct);
        List<CardPaymentDto>? jobs = null;
        for (var i = 0; i < 100 && jobs is not { Count: > 0 }; i++)
        {
            jobs = await reception.GetFromJsonAsync<List<CardPaymentDto>>($"/api/pos/terminals/{terminal.Id}/jobs", TestSpa.Json, Ct);
            await Task.Delay(50, Ct);
        }

        var job = Assert.Single(jobs!);
        Assert.Equal(CardPaymentStatus.RefundPending, job.Status);
        Assert.Equal(30m, job.Amount);
        await ClaimAsync(spa, started.Id, CardPaymentStatus.RefundPending);
        var failed = await (await reception.PostAsJsonAsync($"/api/pos/card-payments/{started.Id}/result",
            new CardTerminalReport(CardPaymentStatus.RefundPending, Claim(started.Id, CardPaymentStatus.RefundPending), new(false, "Gutschrift nicht freigeschaltet", null, null, null, null)), TestSpa.Json, Ct))
            .Content.ReadFromJsonAsync<CardPaymentDto>(TestSpa.Json, Ct);

        Assert.Equal(CardPaymentStatus.RefundFailed, failed!.Status);
        Assert.Contains("Gutschrift nicht freigeschaltet", failed.Message, StringComparison.Ordinal);
        Assert.Contains("direkt am Terminal", failed.Message, StringComparison.Ordinal);
        Assert.Empty((await reception.GetFromJsonAsync<List<CardPaymentDto>>($"/api/pos/terminals/{terminal.Id}/jobs", TestSpa.Json, Ct))!);
    }

    [Fact]
    public async Task Verwerfen_nach_dem_Abbruch_verliert_eine_spaete_Genehmigung_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Local);
        var bill = await OpenBillAsync(spa, register, 30m);
        var started = await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, 30m), Ct);
        await ClaimAsync(spa, started.Id, CardPaymentStatus.Pending);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{started.Id}/cancel", new { }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, (await spa.Client.DeleteAsync($"/api/pos/bills/{bill.Id}", Ct)).StatusCode);

        var reported = await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{started.Id}/result",
            new CardTerminalReport(CardPaymentStatus.Pending, Claim(started.Id, CardPaymentStatus.Pending), new(true, null, "Maestro", "**** 1234", "123456", "ZVT-4712")), Ct);

        // Die Rechnung ist weg, kassieren geht nicht mehr: das Geld geht über das Gerät zurück.
        Assert.Equal(CardPaymentStatus.ReversalPending, reported.Status);
        Assert.Equal("ZVT-4712", Assert.Single(await spa.GetAsync<List<CardPaymentDto>>($"/api/pos/terminals/{terminal.Id}/jobs", Ct)).Reference);
        Assert.Empty(await spa.GetAsync<List<BillDto>>($"/api/pos/registers/{register.Id}/bills", Ct));
    }

    [Fact]
    public async Task Gutschrift_kommt_auch_wenn_der_Aufruf_nach_dem_Speichern_des_Stornos_abbricht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Test);
        var bill = await OpenBillAsync(spa, register, 40m);
        var approved = await WaitAsync(spa, (await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments",
            new CardPaymentRequest(terminal.Id, 40m), Ct)).Id);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 40m, null, null, approved.Id)]), Ct);
        using var abort = new AbortAfterCommit();
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IStartupFilter>(abort);
            s.ConfigureDbContext<AispaDbContext>(o => o.AddInterceptors(abort));
        }));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", spa.Cookie);

        await Record.ExceptionAsync(() => client.PostAsJsonAsync($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Doppelt kassiert"), TestSpa.Json, Ct));

        Assert.True(abort.Hit);
        Assert.Equal(CardPaymentStatus.Refunded, (await WaitAsync(spa, approved.Id, until: CardPaymentStatus.Refunded)).Status);
    }

    [Fact]
    public async Task Geht_die_Antwort_auf_das_Speichern_verloren_bucht_die_Kassa_nichts_doppelt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Test);
        var bill = await OpenBillAsync(spa, register, 40m);
        var approved = await WaitAsync(spa, (await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments",
            new CardPaymentRequest(terminal.Id, 40m), Ct)).Id);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 40m, null, null, approved.Id)]), Ct);
        var lost = new LoseCommitAnswer();
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.ConfigureDbContext<AispaDbContext>(o => o.AddInterceptors(lost))));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", spa.Cookie);

        lost.Armed = true;
        using var deposit = await client.PostAsJsonAsync($"/api/pos/registers/{register.Id}/cash-movements",
            new CashMovementInput(CashMovementKind.Deposit, 50m, "Wechselgeld"), TestSpa.Json, Ct);
        // Position, Teilzahlung und Tagesabschluss: die Wiederholung bucht nichts ein zweites Mal.
        var open = await OpenBillAsync(spa, register, 100m);
        lost.Armed = true;
        using var line = await client.PostAsJsonAsync($"/api/pos/bills/{open.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 20m, 0, "Tee", TaxCategory.Normal, null, null, null), TestSpa.Json, Ct);
        var lines = (await spa.GetAsync<BillDto>($"/api/pos/bills/{open.Id}", Ct)).Lines;
        lost.Armed = true;
        using var part = await client.PostAsJsonAsync($"/api/pos/bills/{open.Id}/checkout",
            new CheckoutRequest([new LineAllocation(lines[0].Id, 40m)], [new PaymentInput(PaymentMethod.Cash, 40m, null, null)]), TestSpa.Json, Ct);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK, 2), (line.StatusCode, part.StatusCode, lines.Count));
        Assert.Equal(40m, (await spa.GetAsync<BillDto>($"/api/pos/bills/{open.Id}", Ct)).Lines.Single(l => l.Id == lines[0].Id).PaidAmount);
        lost.Armed = true;
        using var voided = await client.PostAsJsonAsync($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Doppelt kassiert"), TestSpa.Json, Ct);

        lost.Armed = true;
        using var closing = await client.PostAsJsonAsync($"/api/pos/registers/{register.Id}/day-closings", new DayClosingInput(90m, null), TestSpa.Json, Ct);

        Assert.Equal((HttpStatusCode.OK, 5), (closing.StatusCode, lost.Hits));
        Assert.Single((await spa.GetAsync<DayClosingPage>($"/api/pos/registers/{register.Id}/day-closings", Ct)).Items);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (deposit.StatusCode, voided.StatusCode));
        Assert.Equal(50m, (await closing.Content.ReadFromJsonAsync<DayClosingDto>(TestSpa.Json, Ct))!.CashDeposits);
        Assert.Equal(CardPaymentStatus.Refunded, (await WaitAsync(spa, approved.Id, until: CardPaymentStatus.Refunded)).Status);
    }

    /// <summary>Die Datenbank hat gespeichert, die Antwort geht verloren: die Ausführungsstrategie versucht es noch einmal.</summary>
    private sealed class LoseCommitAnswer : DbTransactionInterceptor
    {
        public bool Armed { get; set; }

        public int Hits { get; private set; }

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            if (Armed && eventData.Context!.ChangeTracker.Entries().Any(e => e.Entity is CashMovement or Receipt or Bill or BillLine or DayClosing))
            {
                Armed = false;
                Hits++;
                throw new NpgsqlException("Antwort verloren", new IOException("reset"));
            }

            return Task.CompletedTask;
        }
    }

    /// <summary>Der Storno-Aufruf bricht genau dann ab, wenn seine Transaktion gespeichert ist (Zeitlimit, App geschlossen).</summary>
    private sealed class AbortAfterCommit : DbTransactionInterceptor, IStartupFilter, IDisposable
    {
        private CancellationTokenSource? _request;

        public bool Hit { get; private set; }

        public void Dispose() => _request?.Dispose();

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, following) =>
            {
                if (context.Request.Path.Value!.EndsWith("/void", StringComparison.Ordinal))
                {
                    _request = new CancellationTokenSource();
                    context.RequestAborted = _request.Token;
                }

                await following(context);
            });
            next(app);
        };

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            if (_request is { IsCancellationRequested: false } request)
            {
                Hit = true;
                request.Cancel();
            }

            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Ein_haengendes_Storno_laesst_sich_nur_mit_Kassenaufsicht_von_Hand_vermerken()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Local);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        var bill = await OpenBillAsync(spa, register, 30m);
        var started = await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, 30m), Ct);
        await ClaimAsync(spa, started.Id, CardPaymentStatus.Pending);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{started.Id}/cancel", new { }, Ct);
        await spa.Client.DeleteAsync($"/api/pos/bills/{bill.Id}", Ct);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{started.Id}/result",
            new CardTerminalReport(CardPaymentStatus.Pending, Claim(started.Id, CardPaymentStatus.Pending), new(true, null, "Maestro", "**** 1234", "123456", "17")), Ct);

        // Das Gerät hat nicht geantwortet: das Storno läuft, „Erneut stornieren“ gibt es dafür nicht.
        var open = Assert.Single((await reception.GetFromJsonAsync<List<OpenCardPaymentDto>>($"/api/pos/registers/{register.Id}/open-card-payments", TestSpa.Json, Ct))!);
        Assert.Equal((30m, "Empfang", CardPaymentStatus.ReversalPending), (open.Amount, open.TerminalName, open.Status));
        var path = $"/api/pos/card-payments/{started.Id}/manual-reversal";
        using var denied = await reception.PostAsJsonAsync(path, new ManualCardReversalInput("Am Gerät storniert"), TestSpa.Json, Ct);
        using var noReason = await spa.Client.PostAsJsonAsync(path, new ManualCardReversalInput(" "), TestSpa.Json, Ct);
        var marked = await spa.PostAsync<CardPaymentDto>(path, new ManualCardReversalInput("Am Gerät storniert"), Ct);

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.BadRequest), (denied.StatusCode, noReason.StatusCode));
        Assert.Equal(CardPaymentStatus.Reversed, marked.Status);
        Assert.Contains("Am Gerät storniert", marked.Message, StringComparison.Ordinal);
        Assert.Empty(await spa.GetAsync<List<OpenCardPaymentDto>>($"/api/pos/registers/{register.Id}/open-card-payments", Ct));
    }

    [Fact]
    public async Task Eine_erneut_uebernommene_Rechnung_oeffnet_wieder_und_stornierte_Kartenzahlungen_bleiben()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Test);
        var article = (await spa.PostAsync<ArticleDto>("/api/pos/articles",
            new ArticleInput("Massageöl", 12m, TaxCategory.Normal, PosModel.Products.Id), Ct)).Id;
        var input = new BillInput(register.Id, null, [], Articles: [new SubstituteArticle(article, 1)], Id: Guid.CreateVersion7());
        await spa.PostAsync<BillDto>("/api/pos/bills", input, Ct);
        var payment = await WaitAsync(spa, (await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{input.Id}/card-payments",
            new CardPaymentRequest(terminal.Id, 12m), Ct)).Id);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{payment.Id}/cancel", new { }, Ct);
        await WaitAsync(spa, payment.Id, until: CardPaymentStatus.Reversed);
        using var discarded = await spa.Client.DeleteAsync($"/api/pos/bills/{input.Id}", Ct);

        var again = await spa.PostAsync<BillDto>("/api/pos/bills", input, Ct);

        Assert.Equal((HttpStatusCode.NoContent, BillStatus.Open, 1), (discarded.StatusCode, again.Status, again.Lines.Count));
        Assert.Equal(CardPaymentStatus.Reversed, (await spa.GetAsync<CardPaymentDto>($"/api/pos/card-payments/{payment.Id}", Ct)).Status);

        // Einmal kassiert und storniert: die verworfene Rechnung hat Belege, die Nacherfassung darf sie nicht für unberührt halten.
        var sold = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{input.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 12m, null, null)]), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{sold.Id}/void", new VoidRequest("Falsch"), Ct);
        await spa.Client.DeleteAsync($"/api/pos/bills/{input.Id}", Ct);
        using var takenOver = await spa.Client.DeleteAsync($"/api/pos/bills/{input.Id}?takenOver=true", Ct);
        Assert.Equal(HttpStatusCode.Conflict, takenOver.StatusCode);
    }

    [Fact]
    public async Task Eine_Meldung_zaehlt_nur_fuer_ihren_Auftrag_und_nach_Barzahlung_geht_das_Geld_zurueck()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Local);
        var approval = new CardTerminalResult(true, null, "Maestro", "**** 1234", "123456", "17");
        var refusal = new CardTerminalResult(false, "Kassenschnitt läuft.", null, null, null, null);

        var first = await StartedAsync(spa, register, terminal);
        Assert.Equal(CardPaymentStatus.PaymentSent, (await ClaimAsync(spa, first.Id, CardPaymentStatus.Pending)).Status);
        using var twice = await spa.Client.PostAsJsonAsync($"/api/pos/card-payments/{first.Id}/claim", new CardTerminalClaim(CardPaymentStatus.Pending, Guid.NewGuid()), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Empty(await spa.GetAsync<List<CardPaymentDto>>($"/api/pos/terminals/{terminal.Id}/jobs", Ct));
        await ReportAsync(spa, first.Id, CardPaymentStatus.Pending, approval);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{first.Id}/cancel", new { }, Ct);
        // Die Antwort ging verloren, die Genehmigung kommt noch einmal: sie ist kein gelungenes Storno.
        Assert.Equal(CardPaymentStatus.ReversalPending, (await ReportAsync(spa, first.Id, CardPaymentStatus.Pending, approval)).Status);
        await ClaimAsync(spa, first.Id, CardPaymentStatus.ReversalPending);
        Assert.Equal(CardPaymentStatus.ReversalSent, (await ReportAsync(spa, first.Id, CardPaymentStatus.Pending, approval)).Status);
        // Richtige Kennung, falsche Auftragsart: ohne Wirkung.
        var wrongJob = await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{first.Id}/result",
            new CardTerminalReport(CardPaymentStatus.Pending, Claim(first.Id, CardPaymentStatus.ReversalPending), approval), Ct);
        Assert.Equal(CardPaymentStatus.ReversalSent, wrongJob.Status);
        Assert.Equal(CardPaymentStatus.Approved, (await ReportAsync(spa, first.Id, CardPaymentStatus.ReversalPending, refusal)).Status);

        var paidInCash = await StartedAsync(spa, register, terminal);
        await ClaimAsync(spa, paidInCash.Id, CardPaymentStatus.Pending);
        // Bar geht erst nach dem Abbruch an der Kassa; das Gerät kann trotzdem noch genehmigen.
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{paidInCash.Id}/cancel", new { }, Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{paidInCash.BillId}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 30m, null, null)]), Ct);
        Assert.Equal(CardPaymentStatus.ReversalPending, (await ReportAsync(spa, paidInCash.Id, CardPaymentStatus.Pending, approval)).Status);

        var uncertain = await StartedAsync(spa, register, terminal);
        await ClaimAsync(spa, uncertain.Id, CardPaymentStatus.Pending);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{uncertain.Id}/cancel", new { }, Ct);
        var open = $"/api/pos/registers/{register.Id}/open-card-payments";
        Assert.Contains(await spa.GetAsync<List<OpenCardPaymentDto>>(open, Ct), c => c.Id == uncertain.Id && c.Status == CardPaymentStatus.Cancelled);
        await ReportAsync(spa, uncertain.Id, CardPaymentStatus.Pending, refusal);
        Assert.DoesNotContain(await spa.GetAsync<List<OpenCardPaymentDto>>(open, Ct), c => c.Id == uncertain.Id);
    }

    [Fact]
    public async Task Meldung_und_Abbruch_zugleich_verlieren_die_Genehmigung_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Local);
        var started = await StartedAsync(spa, register, terminal);
        await ClaimAsync(spa, started.Id, CardPaymentStatus.Pending);

        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync(Ct);
        Task report, cancel;
        await using (var transaction = await connection.BeginTransactionAsync(Ct))
        {
            await using var command = new NpgsqlCommand("SELECT 1 FROM aispa.\"CashRegisters\" WHERE \"LocationId\" = @location FOR UPDATE", connection, transaction);
            command.Parameters.AddWithValue("location", spa.Location.Id);
            await command.ExecuteNonQueryAsync(Ct);
            report = ReportAsync(spa, started.Id, CardPaymentStatus.Pending, new(true, null, "Maestro", "**** 1234", "123456", "17"));
            cancel = spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{started.Id}/cancel", new { }, Ct);
            await Task.Delay(TimeSpan.FromSeconds(2), Ct);
            // Beide warten auf die Sperre der Kasse.
            Assert.False(report.IsCompleted || cancel.IsCompleted);
            await transaction.CommitAsync(Ct);
        }

        await Task.WhenAll(report, cancel);

        var state = await spa.GetAsync<CardPaymentDto>($"/api/pos/card-payments/{started.Id}", Ct);
        Assert.Contains(state.Status, new[] { CardPaymentStatus.Approved, CardPaymentStatus.ReversalPending });
    }

    [Fact]
    public async Task Nach_dem_Vermerk_von_Hand_zaehlt_die_Ablehnung_des_Geraets_und_eine_gescheiterte_Gutschrift_steht_in_der_Liste()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Local);
        var approval = new CardTerminalResult(true, null, "Maestro", "**** 1234", "123456", "17");
        var refusal = new CardTerminalResult(false, "Nicht möglich.", null, null, null, null);
        var open = $"/api/pos/registers/{register.Id}/open-card-payments";
        Task<CardPaymentDto> MarkAsync(Guid id) =>
            spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{id}/manual-reversal", new ManualCardReversalInput("Am Gerät geprüft"), Ct);

        var reversed = await StartedAsync(spa, register, terminal);
        await ClaimAsync(spa, reversed.Id, CardPaymentStatus.Pending);
        await ReportAsync(spa, reversed.Id, CardPaymentStatus.Pending, approval);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{reversed.Id}/cancel", new { }, Ct);
        await ClaimAsync(spa, reversed.Id, CardPaymentStatus.ReversalPending);
        await MarkAsync(reversed.Id);
        var late = await ReportAsync(spa, reversed.Id, CardPaymentStatus.ReversalPending, refusal);
        Assert.Equal(CardPaymentStatus.Approved, late.Status);
        Assert.Contains("Am Gerät geprüft", late.Message, StringComparison.Ordinal);
        Assert.Contains("Steht dort kein Storno", late.Message, StringComparison.Ordinal);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{reversed.Id}/cancel", new { }, Ct);
        await MarkAsync(reversed.Id);

        var refunded = await StartedAsync(spa, register, terminal);
        await ClaimAsync(spa, refunded.Id, CardPaymentStatus.Pending);
        await ReportAsync(spa, refunded.Id, CardPaymentStatus.Pending, approval);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{refunded.BillId}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 30m, null, null, refunded.Id)]), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Doppelt kassiert"), Ct);
        await WaitAsync(spa, refunded.Id, until: CardPaymentStatus.RefundPending);
        await ClaimAsync(spa, refunded.Id, CardPaymentStatus.RefundPending);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{refunded.Id}/manual-reversal",
            new ManualCardReversalInput("Am Gerät geprüft " + new string('x', 470)), Ct);
        await ReportAsync(spa, refunded.Id, CardPaymentStatus.RefundPending, refusal);

        var failed = Assert.Single(await spa.GetAsync<List<OpenCardPaymentDto>>(open, Ct));
        Assert.Equal((refunded.Id, CardPaymentStatus.RefundFailed), (failed.Id, failed.Status));
        Assert.Contains("Am Gerät geprüft", failed.Message, StringComparison.Ordinal);
        Assert.Contains("Nur gutschreiben, wenn dort keine Gutschrift steht", failed.Message, StringComparison.Ordinal);
        Assert.Equal(CardPaymentStatus.Refunded, (await MarkAsync(refunded.Id)).Status);
        Assert.Empty(await spa.GetAsync<List<OpenCardPaymentDto>>(open, Ct));
    }

    [Fact]
    public async Task Zwei_Arbeitsplaetze_starten_nicht_denselben_Betrag()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Local);
        var bill = await OpenBillAsync(spa, register, 30m);
        Task<HttpResponseMessage> StartAsync() => spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/card-payments",
            new CardPaymentRequest(terminal.Id, 30m), TestSpa.Json, Ct);

        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync(Ct);
        Task<HttpResponseMessage[]> both;
        await using (var transaction = await connection.BeginTransactionAsync(Ct))
        {
            await using var command = new NpgsqlCommand("SELECT 1 FROM aispa.\"CashRegisters\" WHERE \"LocationId\" = @location FOR UPDATE", connection, transaction);
            command.Parameters.AddWithValue("location", spa.Location.Id);
            await command.ExecuteNonQueryAsync(Ct);
            both = Task.WhenAll(StartAsync(), StartAsync());
            await Task.Delay(TimeSpan.FromSeconds(2), Ct);
            await transaction.CommitAsync(Ct);
        }

        var answers = await both;

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.BadRequest], answers.Select(a => a.StatusCode).Order());
        Assert.Single(await spa.GetAsync<List<CardPaymentDto>>($"/api/pos/terminals/{terminal.Id}/jobs", Ct));
    }

    [Fact]
    public async Task Die_leere_Rechnung_einer_stillgelegten_Kassa_zieht_nur_am_selben_Standort_um()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Local);
        var id = Guid.CreateVersion7();
        await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [], Id: id), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 30m, 0, "Massage", TaxCategory.Normal, null, null, null), Ct);
        var card = await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{id}/card-payments", new CardPaymentRequest(terminal.Id, 30m), Ct);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{card.Id}/cancel", new { }, Ct);
        await spa.Client.DeleteAsync($"/api/pos/bills/{id}", Ct);
        var other = await spa.CreateLocationAsync("Filiale", Enum.GetValues<DayOfWeek>(), Ct);
        Task<CashRegisterDto> RegisterAtAsync(Guid location) => spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            location, $"U-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien", "Test-Spa GmbH", null, null), Ct);
        var elsewhere = await RegisterAtAsync(other.Id);
        var here = await RegisterAtAsync(spa.Location.Id);
        using var closed = await spa.Client.PostAsJsonAsync($"/api/pos/registers/{register.Id}/decommission", new { }, TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        async Task<HttpStatusCode> TakeOverAsync(Guid target) =>
            (await spa.Client.PostAsJsonAsync("/api/pos/bills", new BillInput(target, null, [], Id: id), TestSpa.Json, Ct)).StatusCode;

        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.OK), (await TakeOverAsync(elsewhere.Id), await TakeOverAsync(here.Id)));
    }

    private static async Task<CardPaymentDto> StartedAsync(TestSpa spa, CashRegisterDto register, PaymentTerminalDto terminal)
    {
        var bill = await OpenBillAsync(spa, register, 30m);
        return await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, 30m), Ct);
    }

    private static Task<CardPaymentDto> ClaimAsync(TestSpa spa, Guid id, CardPaymentStatus job) =>
        spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{id}/claim", new CardTerminalClaim(job, Claim(id, job)), Ct);

    /// <summary>Je Zahlung und Auftrag eine eigene, im Test wiederholbare Kennung der Übernahme.</summary>
    private static Guid Claim(Guid payment, CardPaymentStatus job)
    {
        var bytes = payment.ToByteArray();
        bytes[0] ^= (byte)((int)job + 1);
        return new Guid(bytes);
    }

    private static Task<CardPaymentDto> ReportAsync(TestSpa spa, Guid id, CardPaymentStatus job, CardTerminalResult result) =>
        spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{id}/result", new CardTerminalReport(job, Claim(id, job), result), Ct);

    [Fact]
    public async Task Geraet_im_Netz_merkt_sich_sein_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var opi = await spa.PostAsync<PaymentTerminalDto>("/api/pos/terminals",
            new PaymentTerminalInput(spa.Location.Id, "Empfang OPI", TerminalProvider.Local, "192.168.1.60:20002", TerminalProtocol.Opi), Ct);
        var zvt = await spa.PostAsync<PaymentTerminalDto>("/api/pos/terminals",
            new PaymentTerminalInput(spa.Location.Id, "Empfang ZVT", TerminalProvider.Local, "192.168.1.50:20007"), Ct);
        var unknown = await spa.Client.PostAsJsonAsync("/api/pos/terminals",
            new PaymentTerminalInput(spa.Location.Id, "Unbekannt", TerminalProvider.Local, "192.168.1.70", (TerminalProtocol)7), TestSpa.Json, Ct);
        var listed = await spa.GetAsync<List<PaymentTerminalDto>>($"/api/pos/terminals?locationId={spa.Location.Id}", Ct);

        Assert.Equal(TerminalProtocol.Opi, opi.Protocol);
        Assert.Equal(TerminalProtocol.Zvt, zvt.Protocol);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(TerminalProtocol.Opi, Assert.Single(listed, t => t.Id == opi.Id).Protocol);
    }

    [Fact]
    public async Task Auftrag_ans_Terminal_wird_nach_einem_Fehler_nicht_wiederholt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (register, terminal) = await SetupAsync(spa, TerminalProvider.Test);
        var bill = await OpenBillAsync(spa, register, ThrowingCardTerminal.FailingAmount);
        var before = fixture.CardTerminal.FailedAttempts;

        await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, ThrowingCardTerminal.FailingAmount), Ct);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        while (fixture.CardTerminal.FailedAttempts == before)
        {
            await Task.Delay(50, timeout.Token);
        }

        // Länger als eine Wiederholung im Test bräuchte: 1 s Wartezeit plus 5 s Abfragetakt für geplante Nachrichten.
        await Task.Delay(TimeSpan.FromSeconds(8), Ct);
        Assert.Equal(before + 1, fixture.CardTerminal.FailedAttempts);
    }

    [Fact]
    public void Warteliste_ist_von_der_Wiederholregel_ausgenommen() =>
        Assert.True(typeof(CheckWaitlistHandler).IsDefined(typeof(MoveToErrorQueueOnAttribute), false));

    private static async Task<(CashRegisterDto Register, PaymentTerminalDto Terminal)> SetupAsync(TestSpa spa, TerminalProvider provider)
    {
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14],
            FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien", "Test-Spa GmbH", null, null), Ct);
        var terminal = await spa.PostAsync<PaymentTerminalDto>("/api/pos/terminals",
            new PaymentTerminalInput(spa.Location.Id, "Empfang", provider, provider == TerminalProvider.Local ? "192.168.1.50:20007" : null), Ct);
        Assert.Contains(await spa.GetAsync<List<PaymentTerminalDto>>($"/api/pos/terminals?locationId={spa.Location.Id}", Ct), t => t.Id == terminal.Id);
        return (register, terminal);
    }

    private static async Task<BillDto> OpenBillAsync(TestSpa spa, CashRegisterDto register, decimal amount)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        return await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, amount, 0, "Massage", TaxCategory.Normal, null, null, null), Ct);
    }

    private static async Task<CardPaymentDto> WaitAsync(TestSpa spa, Guid id, CardPaymentStatus? until = null)
    {
        for (var i = 0; ; i++)
        {
            var payment = await spa.GetAsync<CardPaymentDto>($"/api/pos/card-payments/{id}", Ct);
            var done = until is { } wanted
                ? payment.Status == wanted
                : payment.Status is not (CardPaymentStatus.Pending or CardPaymentStatus.ReversalPending or CardPaymentStatus.RefundPending);
            if (done || i == 100)
            {
                return payment;
            }

            await Task.Delay(100, Ct);
        }
    }
}
