using System.Data.Common;
using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.Online;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Dieselbe Online-Zahlung wird zweimal gleichzeitig verarbeitet (erste Nachricht und Nachholen durch <see cref="PaymentRecovery"/>): ein Beleg, ein Gutschein,
/// eine Mail (T-512). Die Kassa ist dabei so lange gesperrt, bis beide Läufe den Auftrag gelesen haben.
/// </summary>
public sealed class OnlinePaymentConcurrencyTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private IServiceScopeFactory Scopes => fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>();

    [Fact]
    public async Task Zwei_gleichzeitige_Läufe_zur_Anzahlung_ergeben_einen_Beleg_und_eine_Mail()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var deposit = await PaidDepositAsync(spa, email);
        var before = fixture.Mailbox.To(email).Count;

        await BothBehindRegisterLockAsync(spa, () => ReceiptOnlineDepositHandler.Handle(new(deposit.Id), Scopes, Ct));

        var state = await OnlineAsync(o => o.Deposits.AsNoTracking().SingleAsync(d => d.Id == deposit.Id, Ct));
        Assert.Equal((1, 1, 0, 1, (string?)null, OnlineDepositStatus.Receipted),
            await OutcomeAsync(spa, deposit.CustomerId, email, before, state.Error, state.Status));
    }

    [Fact]
    public async Task Zwei_gleichzeitige_Läufe_zum_Gutschein_ergeben_einen_Gutschein_und_eine_Mail()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var order = await PaidVoucherOrderAsync(spa, email);
        var before = fixture.Mailbox.To(email).Count;

        await BothBehindRegisterLockAsync(spa, () => IssueOnlineVoucherHandler.Handle(new(order.Id), Scopes, Ct));

        var state = await OnlineAsync(o => o.VoucherOrders.AsNoTracking().SingleAsync(v => v.Id == order.Id, Ct));
        Assert.Equal((1, 1, 1, 1, (string?)null, VoucherOrderStatus.Issued),
            await OutcomeAsync(spa, order.CustomerId, email, before, state.Error, state.Status));
    }

    [Fact]
    public async Task Wartender_Lauf_bricht_am_Zeitlimit_ab_und_der_nächste_stellt_den_Gutschein_aus()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var order = await PaidVoucherOrderAsync(spa, NewEmail());
        var locks = fixture.Factory.Services.GetRequiredService<IOrderLock>();

        await using (await locks.AcquireAsync(order.Id, Ct))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => IssueOnlineVoucherHandler.Handle(new(order.Id), Scopes, timeout.Token));
        }

        await IssueOnlineVoucherHandler.Handle(new(order.Id), Scopes, Ct);

        var state = await OnlineAsync(o => o.VoucherOrders.AsNoTracking().SingleAsync(v => v.Id == order.Id, Ct));
        Assert.Equal(VoucherOrderStatus.Issued, state.Status);
    }

    [Fact]
    public async Task Bricht_die_Verbindung_der_Sperre_ab_entsteht_trotzdem_nur_ein_Gutschein()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var order = await PaidVoucherOrderAsync(spa, email);
        var before = fixture.Mailbox.To(email).Count;

        // Given der erste Lauf wartet an der Kassa; When seine Sperre mit der Verbindung wegfällt und ein zweiter beginnt
        await BehindRegisterLockAsync(spa, async () =>
        {
            var first = Task.Run(() => IssueOnlineVoucherHandler.Handle(new(order.Id), Scopes, Ct), Ct);
            await Task.Delay(TimeSpan.FromSeconds(3), Ct);
            await TerminateOrderLockAsync(order.Id);
            return Task.WhenAll(first, Task.Run(() => IssueOnlineVoucherHandler.Handle(new(order.Id), Scopes, Ct), Ct));
        });

        var state = await OnlineAsync(o => o.VoucherOrders.AsNoTracking().SingleAsync(v => v.Id == order.Id, Ct));
        Assert.Equal((1, 1, 1, 1, (string?)null, VoucherOrderStatus.Issued),
            await OutcomeAsync(spa, order.CustomerId, email, before, state.Error, state.Status));
    }

    // Die Datenbank hat die Rechnung gemerkt, die Antwort geht mit der Verbindung verloren, EF wiederholt: Die eigene Rechnung darf nicht als fremde gelten.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Geht_die_Antwort_beim_Merken_der_Rechnung_verloren_bleibt_die_eigene(bool fee)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var provider = new TwiceProvider(secondSucceeds: true);
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IOnlinePaymentProvider>(provider);
            s.ConfigureDbContext<OnlineDbContext>(o => o.AddInterceptors(new LostAnswer()));
        }));
        var scopes = host.Services.GetRequiredService<IServiceScopeFactory>();

        if (fee)
        {
            var guarantee = await ChargingGuaranteeAsync(spa, email);
            await ChargeNoShowFeeHandler.Handle(new(guarantee.Id), scopes, Ct);
            var charged = await OnlineAsync(o => o.CardGuarantees.AsNoTracking().SingleAsync(g => g.Id == guarantee.Id, Ct));
            Assert.Equal((CardGuaranteeStatus.Charged, (string?)null, 1), (charged.Status, charged.Error, provider.Charges));
        }
        else
        {
            var order = await PaidVoucherOrderAsync(spa, email);
            await IssueOnlineVoucherHandler.Handle(new(order.Id), scopes, Ct);
            var issued = await OnlineAsync(o => o.VoucherOrders.AsNoTracking().SingleAsync(v => v.Id == order.Id, Ct));
            Assert.Equal((VoucherOrderStatus.Issued, (string?)null), (issued.Status, issued.Error));
        }
    }

    // Absturz zwischen der Position auf der Rechnung und dem Merken der Rechnung: Der nächste Lauf übernimmt die eigene, statt an ihr zu scheitern.
    [Fact]
    public async Task Nach_einem_Absturz_übernimmt_der_nächste_Lauf_die_eigene_Anzahlungsrechnung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var deposit = await PaidDepositAsync(spa, email);
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.ConfigureDbContext<OnlineDbContext>(o => o.AddInterceptors(new CrashBeforeBillId()))));
        await Assert.ThrowsAnyAsync<Exception>(() =>
            ReceiptOnlineDepositHandler.Handle(new(deposit.Id), host.Services.GetRequiredService<IServiceScopeFactory>(), Ct));

        await ReceiptOnlineDepositHandler.Handle(new(deposit.Id), Scopes, Ct);

        var state = await OnlineAsync(o => o.Deposits.AsNoTracking().SingleAsync(d => d.Id == deposit.Id, Ct));
        var bills = await InSpaAsync(spa, db => db.Bills.CountAsync(b => b.CustomerId == deposit.CustomerId, Ct));
        Assert.Equal((OnlineDepositStatus.Receipted, (string?)null, 1), (state.Status, state.Error, bills));
    }

    // Die Rechnung von der Kassa ist nicht die eigene: Sie bleibt liegen. Ist sie weg, holt der Nachholjob den Beleg trotz Fehlertext nach.
    [Fact]
    public async Task Eine_von_Hand_angelegte_Anzahlungsrechnung_wird_nie_übernommen_und_nach_dem_Löschen_nachgeholt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var deposit = await PaidDepositAsync(spa, NewEmail());
        Guid manual;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var pos = scope.ServiceProvider.GetRequiredService<PosService>();
            var register = await pos.SelectOnlineRegisterAsync(deposit.LocationId, Ct);
            manual = (await pos.CreateBillAsync(new BillInput(register!.Id, deposit.CustomerId, []), Ct)).Value!.Id;
            Assert.Null((await pos.AddLineAsync(manual, new BillLineInput(
                BillLineKind.Deposit, deposit.AppointmentId, null, 1, deposit.Amount, 0, null, null, null, null, null), false, Ct)).Error);
        }

        await ReceiptOnlineDepositHandler.Handle(new(deposit.Id), Scopes, Ct);
        var blocked = await OnlineAsync(o => o.Deposits.AsNoTracking().SingleAsync(d => d.Id == deposit.Id, Ct));
        Assert.Equal((OnlineDepositStatus.Paid, (Guid?)null), (blocked.Status, blocked.BillId));

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            Assert.Null(await scope.ServiceProvider.GetRequiredService<PosService>().DeleteBillAsync(manual, Ct));
        }

        await fixture.Factory.Services.GetRequiredService<PaymentRecovery>().RunOnceAsync(DateTimeOffset.UtcNow.AddMinutes(20), spa.Location.Id, Ct);
        await Task.Delay(TimeSpan.FromSeconds(4), Ct);
        var state = await OnlineAsync(o => o.Deposits.AsNoTracking().SingleAsync(d => d.Id == deposit.Id, Ct));
        Assert.Equal((OnlineDepositStatus.Receipted, (string?)null), (state.Status, state.Error));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Eine_nach_abgebrochener_Kartenzahlung_verworfene_Anzahlungsrechnung_bekommt_beim_Nachholen_ihren_Beleg(bool registerClosed)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var deposit = await PaidDepositAsync(spa, NewEmail());
        var terminal = await spa.PostAsync<PaymentTerminalDto>("/api/pos/terminals",
            new PaymentTerminalInput(spa.Location.Id, "Empfang", TerminalProvider.Local, "192.168.1.50:20007"), Ct);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var pos = scope.ServiceProvider.GetRequiredService<PosService>();
            var register = await pos.SelectOnlineRegisterAsync(deposit.LocationId, Ct);
            await pos.CreateBillAsync(new BillInput(register!.Id, deposit.CustomerId, [], Id: deposit.Id), Ct);
            await pos.AddLineAsync(deposit.Id, new BillLineInput(
                BillLineKind.Deposit, deposit.AppointmentId, null, 1, deposit.Amount, 0, null, null, null, null, null), false, Ct);
        }

        await OnlineAsync(o => o.Deposits.Where(d => d.Id == deposit.Id).ExecuteUpdateAsync(u => u.SetProperty(d => d.BillId, deposit.Id), Ct));
        var card = await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{deposit.Id}/card-payments", new CardPaymentRequest(terminal.Id, deposit.Amount), Ct);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{card.Id}/cancel", new { }, Ct);
        using var discarded = await spa.Client.DeleteAsync($"/api/pos/bills/{deposit.Id}", Ct);
        Assert.Equal(HttpStatusCode.NoContent, discarded.StatusCode);
        if (registerClosed)
        {
            // Die Kassa der verworfenen Rechnung geht außer Betrieb, eine andere übernimmt.
            var registers = await spa.GetAsync<List<CashRegisterDto>>("/api/pos/registers", Ct);
            var old = Assert.Single(registers, r => r.LocationId == deposit.LocationId);
            await RegisterAsync(spa);
            using var closed = await spa.Client.PostAsJsonAsync($"/api/pos/registers/{old.Id}/decommission", new { }, TestSpa.Json, Ct);
            Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        }

        await ReceiptOnlineDepositHandler.Handle(new(deposit.Id), Scopes, Ct);

        var state = await OnlineAsync(o => o.Deposits.AsNoTracking().SingleAsync(d => d.Id == deposit.Id, Ct));
        Assert.Equal((OnlineDepositStatus.Receipted, (string?)null), (state.Status, state.Error));
    }

    [Fact]
    public async Task Eine_nach_abgebrochener_Kartenzahlung_verworfene_Gutscheinrechnung_bekommt_beim_Nachholen_ihren_Beleg()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var order = await PaidVoucherOrderAsync(spa, NewEmail());
        var terminal = await spa.PostAsync<PaymentTerminalDto>("/api/pos/terminals",
            new PaymentTerminalInput(spa.Location.Id, "Empfang", TerminalProvider.Local, "192.168.1.50:20007"), Ct);
        Guid billId;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var pos = scope.ServiceProvider.GetRequiredService<PosService>();
            var register = await pos.SelectOnlineRegisterAsync(order.LocationId, Ct);
            billId = (await pos.CreateBillAsync(new BillInput(register!.Id, order.CustomerId, []), Ct)).Value!.Id;
            await pos.AddLineAsync(billId, new BillLineInput(
                BillLineKind.Voucher, null, null, 1, order.Amount, 0, null, null, null, order.Kind, order.TreatmentId), true, Ct);
        }

        await OnlineAsync(o => o.VoucherOrders.Where(v => v.Id == order.Id).ExecuteUpdateAsync(u => u.SetProperty(v => v.BillId, billId), Ct));
        var card = await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{billId}/card-payments", new CardPaymentRequest(terminal.Id, order.Amount), Ct);
        await spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{card.Id}/cancel", new { }, Ct);
        using var discarded = await spa.Client.DeleteAsync($"/api/pos/bills/{billId}", Ct);
        Assert.Equal(HttpStatusCode.NoContent, discarded.StatusCode);

        await IssueOnlineVoucherHandler.Handle(new(order.Id), Scopes, Ct);

        var state = await OnlineAsync(o => o.VoucherOrders.AsNoTracking().SingleAsync(v => v.Id == order.Id, Ct));
        Assert.Equal((VoucherOrderStatus.Issued, (string?)null), (state.Status, state.Error));
    }

    [Fact]
    public async Task Geht_beim_Storno_der_Anzahlung_die_Antwort_der_Datenbank_verloren_wird_trotzdem_erstattet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var deposit = await PaidDepositAsync(spa, NewEmail());
        await ReceiptOnlineDepositHandler.Handle(new(deposit.Id), Scopes, Ct);
        var receiptId = (await OnlineAsync(o => o.Deposits.AsNoTracking().SingleAsync(d => d.Id == deposit.Id, Ct))).ReceiptId!.Value;
        var abort = new Abort(afterCommit: true);
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.ConfigureDbContext<AispaDbContext>(o => o.AddInterceptors(new AbortCommit(abort)))));
        var scopes = host.Services.GetRequiredService<IServiceScopeFactory>();

        abort.Armed = true;
        await RefundOnlineDepositHandler.Handle(new(deposit.Id), scopes, Ct);

        Assert.True(abort.Hit);
        var refunded = false;
        for (var i = 0; i < 100 && !refunded; i++)
        {
            await Task.Delay(100, Ct);
            refunded = await OnlineAsync(o => o.Refunds.AnyAsync(r => r.ReceiptId == receiptId, Ct));
        }

        Assert.True(refunded, "Zum Storno der Anzahlung entsteht keine Erstattung.");
    }

    [Theory]
    [InlineData("deposit")]
    [InlineData("voucher")]
    [InlineData("fee")]
    public async Task Fällt_die_Sperre_weg_bleibt_am_erledigten_Auftrag_kein_Fehler_stehen(string kind)
    {
        var voucher = kind == "voucher";
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var deposit = kind == "deposit" ? await PaidDepositAsync(spa, email) : null;
        var guarantee = kind == "fee" ? await ChargingGuaranteeAsync(spa, email) : null;
        if (guarantee is not null)
        {
            // Schon belastet, Rechnung liegt offen.
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var pos = scope.ServiceProvider.GetRequiredService<PosService>();
            var register = await pos.SelectOnlineRegisterAsync(guarantee.LocationId, Ct);
            var billId = (await pos.CreateBillAsync(new BillInput(register!.Id, guarantee.CustomerId, []), Ct)).Value!.Id;
            Assert.Null((await pos.AddLineAsync(billId, new BillLineInput(
                BillLineKind.Custom, null, null, 1, guarantee.FeeAmount, 0, "Ausfallgebühr", TaxCategory.Normal, PosModel.Treatments.Id, null, null), true, Ct)).Error);
            await OnlineAsync(o => o.CardGuarantees.Where(g => g.Id == guarantee.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(g => g.BillId, billId).SetProperty(g => g.ChargeReference, "belastet"), Ct));
        }

        var order = voucher ? await PaidVoucherOrderAsync(spa, email) : null;
        if (order is not null)
        {
            // Rechnung liegt schon offen: Beide Läufe wollen dieselbe kassieren.
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var pos = scope.ServiceProvider.GetRequiredService<PosService>();
            var register = await pos.SelectOnlineRegisterAsync(order.LocationId, Ct);
            var billId = (await pos.CreateBillAsync(new BillInput(register!.Id, order.CustomerId, []), Ct)).Value!.Id;
            Assert.Null((await pos.AddLineAsync(billId, new BillLineInput(
                BillLineKind.Voucher, null, null, 1, order.Amount, 0, null, null, null, order.Kind, order.TreatmentId), true, Ct)).Error);
            await OnlineAsync(o => o.VoucherOrders.Where(v => v.Id == order.Id).ExecuteUpdateAsync(u => u.SetProperty(v => v.BillId, billId), Ct));
        }

        var id = deposit?.Id ?? order?.Id ?? guarantee!.Id;
        Task Run() => kind switch
        {
            "voucher" => IssueOnlineVoucherHandler.Handle(new(id), Scopes, Ct),
            "fee" => ChargeNoShowFeeHandler.Handle(new(id), Scopes, Ct),
            _ => ReceiptOnlineDepositHandler.Handle(new(id), Scopes, Ct),
        };
        var before = fixture.Mailbox.To(email).Count;
        await BehindRegisterLockAsync(spa, async () =>
        {
            var first = Task.Run(Run, Ct);
            await Task.Delay(TimeSpan.FromSeconds(3), Ct);
            await TerminateOrderLockAsync(id);
            return Task.WhenAll(first, Task.Run(Run, Ct));
        });
        await Task.Delay(TimeSpan.FromSeconds(4), Ct);

        var error = kind switch
        {
            "voucher" => await OnlineAsync(o => o.VoucherOrders.Where(v => v.Id == id).Select(v => v.Error).SingleAsync(Ct)),
            "fee" => await OnlineAsync(o => o.CardGuarantees.Where(g => g.Id == id).Select(g => g.Error).SingleAsync(Ct)),
            _ => await OnlineAsync(o => o.Deposits.Where(d => d.Id == id).Select(d => d.Error).SingleAsync(Ct)),
        };
        Assert.Equal(((string?)null, 1), (error, fixture.Mailbox.To(email).Count - before));
    }

    // Abbruch rund um den Abschluss: Status und Mail werden gemeinsam gespeichert, die Mail geht genau einmal hinaus.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Abbruch_rund_um_den_Abschluss_ergibt_genau_eine_Mail(bool afterCommit)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var order = await PaidVoucherOrderAsync(spa, email);
        var before = fixture.Mailbox.To(email).Count;
        var abort = new Abort(afterCommit);
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.ConfigureDbContext<OnlineDbContext>(o => o.AddInterceptors(new AbortSave(abort), new AbortCommit(abort)))));

        // Erst den Host starten (auch er speichert), dann die Störung scharf schalten.
        var scopes = host.Services.GetRequiredService<IServiceScopeFactory>();
        abort.Armed = true;
        await Record.ExceptionAsync(() => IssueOnlineVoucherHandler.Handle(new(order.Id), scopes, Ct));
        if (!afterCommit)
        {
            Assert.Equal(VoucherOrderStatus.Paid, (await OnlineAsync(o => o.VoucherOrders.AsNoTracking().SingleAsync(v => v.Id == order.Id, Ct))).Status);
        }

        await IssueOnlineVoucherHandler.Handle(new(order.Id), Scopes, Ct);
        await Task.Delay(TimeSpan.FromSeconds(4), Ct);

        var state = await OnlineAsync(o => o.VoucherOrders.AsNoTracking().SingleAsync(v => v.Id == order.Id, Ct));
        Assert.Equal((VoucherOrderStatus.Issued, 1, true), (state.Status, fixture.Mailbox.To(email).Count - before, abort.Hit));
    }

    // Der Verlierer zweier Erstattungsaufträge findet den Beleg storniert vor: Das ist kein „Nicht erstattet“.
    [Fact]
    public async Task Zweiter_Erstattungsauftrag_meldet_keinen_Fehler_über_einen_stornierten_Beleg()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var deposit = await PaidDepositAsync(spa, NewEmail());
        await ReceiptOnlineDepositHandler.Handle(new(deposit.Id), Scopes, Ct);
        var complaints = new Complaints();
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.ConfigureDbContext<OnlineDbContext>(o => o.AddInterceptors(complaints))));
        var scopes = host.Services.GetRequiredService<IServiceScopeFactory>();

        await BothBehindRegisterLockAsync(spa, () => RefundOnlineDepositHandler.Handle(new(deposit.Id), scopes, Ct));

        Assert.Equal(0, complaints.Count);
    }

    private sealed class Complaints : DbCommandInterceptor
    {
        private int _count;

        public int Count => _count;

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (command.Parameters.Cast<DbParameter>().Any(p => p.Value is string text && text.StartsWith("Nicht erstattet", StringComparison.Ordinal)))
            {
                Interlocked.Increment(ref _count);
            }

            return new(result);
        }
    }

    private async Task<T> InSpaAsync<T>(TestSpa spa, Func<AispaDbContext, Task<T>> read)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return await read(scope.ServiceProvider.GetRequiredService<AispaDbContext>());
    }

    private static bool WritesBillId(DbCommand command) =>
        command.CommandText.StartsWith("UPDATE", StringComparison.Ordinal) && command.CommandText.Contains("\"BillId\" =", StringComparison.Ordinal);

    private sealed class LostAnswer : DbCommandInterceptor
    {
        private int _hits;

        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default) =>
            WritesBillId(command) && Interlocked.Increment(ref _hits) == 1
                ? throw new NpgsqlException("Antwort verloren", new IOException("reset"))
                : new(result);
    }

    private sealed class CrashBeforeBillId : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            WritesBillId(command) ? throw new OperationCanceledException("Absturz") : new(result);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) =>
            WritesBillId(command) ? throw new OperationCanceledException("Absturz") : new(result);
    }

    private sealed class Abort(bool afterCommit)
    {
        private int _hits;

        public bool AfterCommit => afterCommit;

        public bool Hit => _hits > 0;

        public bool Armed { get; set; }

        public void Once()
        {
            if (Armed && Interlocked.Increment(ref _hits) == 1)
            {
                throw AfterCommit ? new NpgsqlException("Antwort verloren", new IOException("reset")) : new OperationCanceledException("Zeitlimit");
            }
        }
    }

    // Trifft den Abschluss auch dann, wenn er ohne eigene Transaktion gespeichert wird.
    private sealed class AbortSave(Abort abort) : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<VoucherOrder>().Any(e => e.Entity.Status == VoucherOrderStatus.Issued))
            {
                abort.Once();
            }

            return new(result);
        }
    }

    private sealed class AbortCommit(Abort abort) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            // Die Transaktion eines SaveChanges trifft AbortSave erst nach dem Speichern, also zwischen Stand und Mail.
            if (!abort.AfterCommit && !eventData.Context!.ChangeTracker.Entries<VoucherOrder>().Any())
            {
                abort.Once();
            }

            return new(result);
        }

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            if (abort.AfterCommit)
            {
                abort.Once();
            }

            return Task.CompletedTask;
        }
    }

    private async Task TerminateOrderLockAsync(Guid orderId)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var kill = new NpgsqlCommand(
            "SELECT count(pg_terminate_backend(l.pid, 5000)) FROM pg_locks l, (SELECT hashtextextended(@key, 0) AS k) x "
            + "WHERE l.locktype = 'advisory' AND l.granted AND l.classid = ((x.k >> 32) & 4294967295)::oid AND l.objid = (x.k & 4294967295)::oid", connection);
        kill.Parameters.AddWithValue("key", $"online-order:{orderId}");
        Assert.Equal(1L, await kill.ExecuteScalarAsync(Ct));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Zweiter_Lauf_der_Erstattung_ändert_nichts_und_schickt_keine_zweite_Mail(bool secondSucceeds)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var deposit = await PaidDepositAsync(spa, email);
        await ReceiptOnlineDepositHandler.Handle(new(deposit.Id), Scopes, Ct);
        var provider = new TwiceProvider(secondSucceeds);
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IOnlinePaymentProvider>(provider)));
        var refund = await PendingRefundAsync(spa, deposit.Id);
        var scopes = host.Services.GetRequiredService<IServiceScopeFactory>();
        await WaitForMailsAsync(email, 2);
        var before = fixture.Mailbox.To(email).Count;

        await Task.WhenAll(
            Task.Run(() => RefundOnlinePaymentHandler.Handle(new(refund.Id, 1), scopes, Ct), Ct),
            Task.Run(() => RefundOnlinePaymentHandler.Handle(new(refund.Id, 1), scopes, Ct), Ct));
        await WaitForMailsAsync(email, before + 1);
        await Task.Delay(TimeSpan.FromSeconds(3), Ct);

        var state = await OnlineAsync(o => o.Refunds.AsNoTracking().SingleAsync(r => r.Id == refund.Id, Ct));
        Assert.Equal((OnlineRefundStatus.Refunded, (string?)null, 1), (state.Status, state.Error, fixture.Mailbox.To(email).Count - before));
    }

    [Fact]
    public async Task Zwei_gleichzeitige_Läufe_zur_Ausfallgebühr_ergeben_einen_Beleg_und_eine_Mail()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var guarantee = await ChargingGuaranteeAsync(spa, email);
        var provider = new TwiceProvider(true);
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IOnlinePaymentProvider>(provider)));
        var scopes = host.Services.GetRequiredService<IServiceScopeFactory>();

        await BothBehindRegisterLockAsync(spa, () => ChargeNoShowFeeHandler.Handle(new(guarantee.Id), scopes, Ct));
        await WaitForFeeMailAsync(email);
        await Task.Delay(TimeSpan.FromSeconds(3), Ct);

        var state = await OnlineAsync(o => o.CardGuarantees.AsNoTracking().SingleAsync(g => g.Id == guarantee.Id, Ct));
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var bills = await db.Bills.CountAsync(b => b.CustomerId == guarantee.CustomerId, Ct);
        var receipts = await db.Receipts.CountAsync(r => r.CustomerId == guarantee.CustomerId, Ct);
        var mails = fixture.Mailbox.To(email).Count(m => m.Subject.StartsWith("Ausfallgebühr", StringComparison.Ordinal));
        Assert.Equal((1, 1, 1, 1, (string?)null, CardGuaranteeStatus.Charged), (provider.Charges, bills, receipts, mails, state.Error, state.Status));
    }

    private Task<OutgoingMail> WaitForFeeMailAsync(string email) =>
        fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Ausfallgebühr", StringComparison.Ordinal), Ct);

    /// <summary>Karte hinterlegt, nicht erschienen, Gebühr ausgelöst, ohne dass eine Nachricht in der Queue liegt.</summary>
    [Fact]
    public async Task Zeitlimit_nach_der_Belastung_endet_mit_einer_Belastung_und_einem_Beleg()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var provider = new LostAnswerProvider();
        await using var factory = With(provider);
        var guarantee = await ChargingGuaranteeAsync(spa, email);
        var scopes = factory.Services.GetRequiredService<IServiceScopeFactory>();

        await Record.ExceptionAsync(() => ChargeNoShowFeeHandler.Handle(new(guarantee.Id), scopes, Ct));
        await ChargeNoShowFeeHandler.Handle(new(guarantee.Id), scopes, Ct);

        var state = await GuaranteeAsync(guarantee.Id);
        Assert.Equal((CardGuaranteeStatus.Charged, 1, true), (state.Status, provider.Booked, state.ReceiptId is not null));
    }

    [Fact]
    public async Task Nach_unklarem_Versuch_behauptet_ein_späterer_Lauf_ohne_Kassa_nicht_dass_nichts_belastet_wurde()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var provider = new LostAnswerProvider();
        await using var factory = With(provider);
        var guarantee = await ChargingGuaranteeAsync(spa, NewEmail());
        var scopes = factory.Services.GetRequiredService<IServiceScopeFactory>();
        await Record.ExceptionAsync(() => ChargeNoShowFeeHandler.Handle(new(guarantee.Id), scopes, Ct));
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            await scope.ServiceProvider.GetRequiredService<AispaDbContext>().CashRegisters.Where(r => r.LocationId == spa.Location.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(r => r.IsActive, false), Ct);
        }

        await ChargeNoShowFeeHandler.Handle(new(guarantee.Id), scopes, Ct);

        var state = await GuaranteeAsync(guarantee.Id);
        Assert.Equal((CardGuaranteeStatus.Charging, 1), (state.Status, provider.Calls));
    }

    [Fact]
    public async Task Nach_Ablauf_des_Schlüssels_belastet_eine_verspätete_Nachricht_nicht_mehr()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var provider = new LostAnswerProvider();
        await using var factory = With(provider);
        var guarantee = await ChargingGuaranteeAsync(spa, NewEmail());
        var scopes = factory.Services.GetRequiredService<IServiceScopeFactory>();
        await Record.ExceptionAsync(() => ChargeNoShowFeeHandler.Handle(new(guarantee.Id), scopes, Ct));
        await StartedAsync(guarantee.Id, DateTimeOffset.UtcNow.AddHours(-13));

        await ChargeNoShowFeeHandler.Handle(new(guarantee.Id), scopes, Ct);

        var dto = await spa.GetAsync<CardGuaranteeStaffDto>($"/api/appointments/{guarantee.AppointmentId}/card-guarantee", Ct);
        Assert.Equal((CardGuaranteeStatus.ChargeFailed, true, true, 1), (dto.Status, dto.OutcomeUnclear, dto.CanCharge, provider.Calls));
        Assert.Contains("Ausgang unklar", dto.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Das_Nachholen_wiederholt_hängende_Gebühren_nur_solange_der_Schlüssel_gilt_und_zeigt_sie_dem_Betreiber()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var guarantee = await ChargingGuaranteeAsync(spa, NewEmail());
        var recovery = fixture.Factory.Services.GetServices<IHostedService>().OfType<PaymentRecovery>().Single();
        var now = DateTimeOffset.UtcNow;
        await StartedAsync(guarantee.Id, now.AddHours(-13));
        var stuck = (await recovery.HealthAsync(now, Ct)).StuckNoShowFees;

        Assert.Equal(0, await recovery.RunOnceAsync(now, spa.Location.Id, Ct));
        var expired = await GuaranteeAsync(guarantee.Id);
        await OnlineAsync(o => o.CardGuarantees.Where(g => g.Id == guarantee.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(g => g.Status, CardGuaranteeStatus.Charging), Ct));
        await StartedAsync(guarantee.Id, now.AddHours(-1));
        var republished = await recovery.RunOnceAsync(now, spa.Location.Id, Ct);

        // Belastet, aber nicht verbucht: offen, also bleibt die Karte, und auch ohne Karte lässt sich noch verbuchen.
        await OnlineAsync(o => o.CardGuarantees.Where(g => g.Id == guarantee.Id).ExecuteUpdateAsync(u => u
            .SetProperty(g => g.Status, CardGuaranteeStatus.ChargeFailed).SetProperty(g => g.ChargeReference, "belastet")
            .SetProperty(g => g.CardRemovedAt, now), Ct));
        var open = await spa.GetAsync<CardGuaranteeStaffDto>($"/api/appointments/{guarantee.AppointmentId}/card-guarantee", Ct);
        await OnlineAsync(o => o.CardGuarantees.Where(g => g.Id == guarantee.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(g => g.CardRemovedAt, (DateTimeOffset?)null), Ct));
        // Mit eingerichtetem Anbieter, sonst bliebe die Karte auch aus diesem Grund.
        await using var factory = With(new LostAnswerProvider());
        await RemoveSavedCardHandler.Handle(new(guarantee.Id), factory.Services.GetRequiredService<IServiceScopeFactory>(), Ct);

        Assert.True(open.CanCharge);
        Assert.Null((await GuaranteeAsync(guarantee.Id)).CardRemovedAt);
        Assert.True(stuck >= 1);
        Assert.Equal((CardGuaranteeStatus.ChargeFailed, 1), (expired.Status, republished));
    }

    [Fact]
    public async Task Vor_dem_Löschen_der_Karte_wird_ein_unklarer_Fall_nachgeschlagen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var provider = new LostAnswerProvider();
        await using var factory = With(provider);
        var scopes = factory.Services.GetRequiredService<IServiceScopeFactory>();
        var paid = await UnclearAsync(spa, NewEmail());
        var unpaid = await UnclearAsync(spa, NewEmail(), 11);

        provider.Earlier = new EarlierCharge("belastet", 0);
        await RemoveSavedCardHandler.Handle(new(paid.Id), scopes, Ct);
        provider.Earlier = new EarlierCharge(null, 0);
        HttpStatusCode? clicked = null;
        provider.Removing = async () =>
        {
            using var response = await spa.Client.PostAsync($"/api/appointments/{unpaid.AppointmentId}/card-guarantee/charge", null, Ct);
            clicked = response.StatusCode;
        };
        await RemoveSavedCardHandler.Handle(new(unpaid.Id), scopes, Ct);

        var found = await GuaranteeAsync(paid.Id);
        var none = await GuaranteeAsync(unpaid.Id);
        Assert.Equal(((DateTimeOffset?)null, true, 1), (found.CardRemovedAt, found.Status != CardGuaranteeStatus.ChargeFailed, provider.Removed));
        Assert.Equal((HttpStatusCode.Conflict, true, (DateTimeOffset?)null), (clicked, none.CardRemovedAt is not null, none.ChargedAt));
        Assert.StartsWith("Nicht belastet", none.Error, StringComparison.Ordinal);

        // Scheitert das Löschen, ist die Karte noch da; der Text darf nichts anderes sagen.
        var kept = await UnclearAsync(spa, NewEmail(), 12);
        provider.Removing = () => throw new InvalidOperationException("Anbieter nicht erreichbar.");
        await RemoveSavedCardHandler.Handle(new(kept.Id), scopes, Ct);
        var still = await GuaranteeAsync(kept.Id);
        Assert.Null(still.CardRemovedAt);
        Assert.DoesNotContain("gelöscht", still.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Eine_Erstattung_beim_Anbieter_wird_nicht_über_den_vollen_Betrag_verbucht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var provider = new LostAnswerProvider();
        await using var factory = With(provider);
        var scopes = factory.Services.GetRequiredService<IServiceScopeFactory>();
        var partly = await ChargingGuaranteeAsync(spa, NewEmail());
        var fully = await ChargingGuaranteeAsync(spa, NewEmail(), 11);

        provider.Earlier = new EarlierCharge("belastet", 9m);
        await ChargeNoShowFeeHandler.Handle(new(partly.Id), scopes, Ct);
        provider.Earlier = new EarlierCharge("erstattet", fully.FeeAmount);
        await ChargeNoShowFeeHandler.Handle(new(fully.Id), scopes, Ct);

        var booked = await GuaranteeAsync(partly.Id);
        var refunded = await GuaranteeAsync(fully.Id);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var total = await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Receipts
            .Where(r => r.Id == booked.ReceiptId).Select(r => r.Total).SingleAsync(Ct);
        Assert.Equal((partly.FeeAmount - 9m, CardGuaranteeStatus.ChargeFailed, (Guid?)null, (string?)null, 0),
            (total, refunded.Status, refunded.ReceiptId, refunded.ChargeReference, provider.Calls));
        Assert.Contains("erstattet", booked.Error, StringComparison.Ordinal);
        // Der Verlauf nennt, was auf dem Beleg steht.
        var page = await spa.GetAsync<ActivityPage>($"/api/locations/{spa.Location.Id}/history?kinds=StatusChanged", Ct);
        Assert.Equal(total, page.Items.Single(i => i.AppointmentId == booked.AppointmentId && i.FeeReceiptNumber is not null).FeeAmount);
    }

    [Fact]
    public async Task Ist_die_Belastung_bekannt_wird_auch_ohne_Zugang_zum_Anbieter_verbucht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var provider = new LostAnswerProvider { LookupError = new HttpRequestException("Gestört.", null, HttpStatusCode.ServiceUnavailable) };
        await using var factory = With(provider);
        var scopes = factory.Services.GetRequiredService<IServiceScopeFactory>();
        var guarantee = await ChargingGuaranteeAsync(spa, NewEmail());
        await OnlineAsync(o => o.CardGuarantees.Where(g => g.Id == guarantee.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(g => g.ChargeReference, "belastet"), Ct));

        await Record.ExceptionAsync(() => ChargeNoShowFeeHandler.Handle(new(guarantee.Id), scopes, Ct));
        var waiting = (await GuaranteeAsync(guarantee.Id)).Status;
        provider.LookupError = new HttpRequestException("Schlüssel entzogen.", null, HttpStatusCode.Unauthorized);
        await Record.ExceptionAsync(() => ChargeNoShowFeeHandler.Handle(new(guarantee.Id), scopes, Ct));

        var state = await GuaranteeAsync(guarantee.Id);
        Assert.Equal((CardGuaranteeStatus.Charging, CardGuaranteeStatus.Charged, 0), (waiting, state.Status, provider.Calls));
    }

    [Fact]
    public async Task Eine_an_der_Kassa_gelöschte_Rechnung_wird_neu_angelegt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var fee = await ChargingGuaranteeAsync(spa, NewEmail());
        await OnlineAsync(o => o.CardGuarantees.Where(g => g.Id == fee.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(g => g.ChargeReference, "belastet").SetProperty(g => g.BillId, Guid.NewGuid()), Ct));
        var deposit = await PaidDepositAsync(spa, NewEmail(), 13);
        await OnlineAsync(o => o.Deposits.Where(d => d.Id == deposit.Id).ExecuteUpdateAsync(u => u.SetProperty(d => d.BillId, Guid.NewGuid()), Ct));

        var order = await PaidVoucherOrderAsync(spa, NewEmail());
        await OnlineAsync(o => o.VoucherOrders.Where(v => v.Id == order.Id).ExecuteUpdateAsync(u => u.SetProperty(v => v.BillId, Guid.NewGuid()), Ct));

        await ChargeNoShowFeeHandler.Handle(new(fee.Id), Scopes, Ct);
        await ReceiptOnlineDepositHandler.Handle(new(deposit.Id), Scopes, Ct);
        await IssueOnlineVoucherHandler.Handle(new(order.Id), Scopes, Ct);

        var state = await OnlineAsync(o => o.Deposits.AsNoTracking().SingleAsync(d => d.Id == deposit.Id, Ct));
        var voucher = await OnlineAsync(o => o.VoucherOrders.AsNoTracking().SingleAsync(v => v.Id == order.Id, Ct));
        Assert.Equal((CardGuaranteeStatus.Charged, OnlineDepositStatus.Receipted, VoucherOrderStatus.Issued),
            ((await GuaranteeAsync(fee.Id)).Status, state.Status, voucher.Status));
    }

    [Fact]
    public async Task Eine_beim_Löschlauf_gefundene_Zahlung_behält_die_Karte_auch_ohne_Kassa()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var provider = new LostAnswerProvider { Earlier = new EarlierCharge("belastet", 0) };
        await using var factory = With(provider);
        var scopes = factory.Services.GetRequiredService<IServiceScopeFactory>();
        var paid = await UnclearAsync(spa, NewEmail());
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            await scope.ServiceProvider.GetRequiredService<AispaDbContext>().CashRegisters.Where(r => r.LocationId == spa.Location.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(r => r.IsActive, false), Ct);
        }

        await RemoveSavedCardHandler.Handle(new(paid.Id), scopes, Ct);
        await ChargeNoShowFeeHandler.Handle(new(paid.Id), scopes, Ct);
        await RemoveSavedCardHandler.Handle(new(paid.Id), scopes, Ct);

        var state = await GuaranteeAsync(paid.Id);
        Assert.Equal(("belastet", (DateTimeOffset?)null, 0), (state.ChargeReference, state.CardRemovedAt, provider.Removed));
    }

    [Fact]
    public async Task Scheitert_das_Nachschlagen_vor_dem_ersten_Versuch_steht_der_Grund_sofort_am_Termin()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var provider = new LostAnswerProvider { LookupError = new InvalidOperationException("Kein Stripe-Schlüssel.") };
        await using var factory = With(provider);
        var guarantee = await ChargingGuaranteeAsync(spa, NewEmail());

        await Record.ExceptionAsync(() => ChargeNoShowFeeHandler.Handle(new(guarantee.Id), factory.Services.GetRequiredService<IServiceScopeFactory>(), Ct));

        var state = await GuaranteeAsync(guarantee.Id);
        Assert.Equal((CardGuaranteeStatus.ChargeFailed, "Nicht belastet: Kein Stripe-Schlüssel.", 0), (state.Status, state.Error, provider.Calls));
    }

    private async Task<CardGuarantee> UnclearAsync(TestSpa spa, string email, int hour = 10)
    {
        var guarantee = await ChargingGuaranteeAsync(spa, email, hour);
        await OnlineAsync(o => o.CardGuarantees.Where(g => g.Id == guarantee.Id).ExecuteUpdateAsync(u => u
            .SetProperty(g => g.Status, CardGuaranteeStatus.ChargeFailed).SetProperty(g => g.Error, "Ausgang unklar")
            .SetProperty(g => g.ChargedAt, DateTimeOffset.UtcNow.AddHours(-13)), Ct));
        return guarantee;
    }

    private WebApplicationFactory<Program> With(IOnlinePaymentProvider provider) =>
        fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton(provider)));

    private Task<CardGuarantee> GuaranteeAsync(Guid id) => OnlineAsync(o => o.CardGuarantees.AsNoTracking().SingleAsync(g => g.Id == id, Ct));

    private Task<int> StartedAsync(Guid id, DateTimeOffset at) => OnlineAsync(o => o.CardGuarantees.Where(g => g.Id == id)
        .ExecuteUpdateAsync(u => u.SetProperty(g => g.ChargedAt, at), Ct));

    private async Task<CardGuarantee> ChargingGuaranteeAsync(TestSpa spa, string email, int hour = 10)
    {
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules",
            new LocationOnlineRules(true, 60, 365, 24, 15, null, false, 50), Ct);
        await RegisterAsync(spa);
        using var client = spa.OnlineClient();
        var response = await client.PostAsJsonAsync("/api/online/bookings", new OnlineBookingRequest(
            spa.Location.Id, spa.MassageTreatment.Id, TestSpa.At(hour), new OnlineContact("Nora", "Karte", email, null), null, true, "de", true), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booked = await TestSpa.ReadAsync<OnlineBookingConfirmation>(response, Ct);
        var saved = await client.PostAsJsonAsync($"/api/online/bookings/{booked.ManageToken}/card/test", new TestCardResult(true), TestSpa.Json, Ct);
        saved.EnsureSuccessStatusCode();
        await spa.SetStatusAsync(booked.Appointment.Id, AppointmentStatus.NoShow, Ct);
        await OnlineAsync(o => o.CardGuarantees.Where(g => g.AppointmentId == booked.Appointment.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(g => g.Status, CardGuaranteeStatus.Charging).SetProperty(g => g.Provider, TwiceProvider.ProviderName), Ct));
        return await OnlineAsync(o => o.CardGuarantees.AsNoTracking().SingleAsync(g => g.AppointmentId == booked.Appointment.Id, Ct));
    }

    private static string NewEmail() => $"doppelt-{Guid.NewGuid():N}@example.at";

    private async Task<T> OnlineAsync<T>(Func<OnlineDbContext, Task<T>> read)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<OnlineDbContext>());
    }

    private async Task<(int Bills, int Receipts, int Vouchers, int Mails, string? Error, TStatus Status)> OutcomeAsync<TStatus>(
        TestSpa spa, Guid customerId, string email, int mailsBefore, string? error, TStatus status)
    {
        // Erst auf die Mail warten, dann noch kurz auf eine zweite.
        await WaitForMailsAsync(email, mailsBefore + 1);
        await Task.Delay(TimeSpan.FromSeconds(3), Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var bills = await db.Bills.CountAsync(b => b.CustomerId == customerId, Ct);
        var receipts = await db.Receipts.Where(r => r.CustomerId == customerId).Select(r => r.Id).ToListAsync(Ct);
        var vouchers = await db.Vouchers.CountAsync(v => receipts.Contains(v.SoldOnReceiptId), Ct);
        return (bills, receipts.Count, vouchers, fixture.Mailbox.To(email).Count - mailsBefore, error, status);
    }

    private async Task WaitForMailsAsync(string email, int count)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        while (fixture.Mailbox.To(email).Count < count)
        {
            await Task.Delay(100, timeout.Token);
        }
    }

    /// <summary>Hält die Kassa gesperrt, startet den Lauf zweimal und gibt sie erst frei, wenn beide den Auftrag gelesen haben.</summary>
    private Task BothBehindRegisterLockAsync(TestSpa spa, Func<Task> run) =>
        BehindRegisterLockAsync(spa, () => Task.FromResult(Task.WhenAll(Task.Run(run, Ct), Task.Run(run, Ct))));

    /// <summary>Hält die Kassa gesperrt, während <paramref name="start"/> die Läufe beginnt, und wartet nach der Freigabe auf sie.</summary>
    private async Task BehindRegisterLockAsync(TestSpa spa, Func<Task<Task>> start)
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync(Ct);
        Task runs;
        await using (var transaction = await connection.BeginTransactionAsync(Ct))
        {
            await using var command = new NpgsqlCommand("SELECT 1 FROM aispa.\"CashRegisters\" WHERE \"LocationId\" = @location FOR UPDATE", connection, transaction);
            command.Parameters.AddWithValue("location", spa.Location.Id);
            await command.ExecuteNonQueryAsync(Ct);
            runs = await start();
            await Task.Delay(TimeSpan.FromSeconds(3), Ct);
            await transaction.CommitAsync(Ct);
        }

        await runs;
    }

    private static Task<CashRegisterDto> RegisterAsync(TestSpa spa) =>
        spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"N-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    /// <summary>Online gebucht und bezahlt, ohne dass eine Nachricht in der Queue liegt; die Bestätigung der Buchung ist schon angekommen.</summary>
    private async Task<DepositOrder> PaidDepositAsync(TestSpa spa, string email, int hour = 10)
    {
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules",
            new LocationOnlineRules(true, 60, 365, 24, 15, null, false, 0, 0, false, 30), Ct);
        await RegisterAsync(spa);
        using var client = spa.OnlineClient();
        var response = await client.PostAsJsonAsync("/api/online/bookings", new OnlineBookingRequest(
            spa.Location.Id, spa.MassageTreatment.Id, TestSpa.At(hour), new OnlineContact("Ida", "Anzahl", email, null), null, true, "de", true), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booked = await TestSpa.ReadAsync<OnlineBookingConfirmation>(response, Ct);
        await WaitForMailsAsync(email, 1);
        await OnlineAsync(o => o.Deposits.Where(d => d.AppointmentId == booked.Appointment.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.Status, OnlineDepositStatus.Paid).SetProperty(d => d.PaidAt, DateTimeOffset.UtcNow), Ct));
        return await OnlineAsync(o => o.Deposits.AsNoTracking().SingleAsync(d => d.AppointmentId == booked.Appointment.Id, Ct));
    }

    private async Task<VoucherOrder> PaidVoucherOrderAsync(TestSpa spa, string email)
    {
        await RegisterAsync(spa);
        using var client = spa.OnlineClient();
        var response = await client.PostAsJsonAsync("/api/online/vouchers/orders", new VoucherOrderRequest(
            spa.Location.Id, VoucherKind.MultiPurpose, 50m, null, new OnlineContact("Gerda", "Schenk", email, null), "Mama", "Alles Gute", true, "de"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await OnlineAsync(o => o.VoucherOrders.Where(v => v.BuyerEmail == email)
            .ExecuteUpdateAsync(u => u.SetProperty(v => v.Status, VoucherOrderStatus.Paid).SetProperty(v => v.PaidAt, DateTimeOffset.UtcNow), Ct));
        return await OnlineAsync(o => o.VoucherOrders.AsNoTracking().SingleAsync(v => v.BuyerEmail == email, Ct));
    }

    /// <summary>Anzahlungsbeleg storniert und Erstattung begonnen, ohne Nachricht in der Queue.</summary>
    private async Task<OnlineRefund> PendingRefundAsync(TestSpa spa, Guid depositId)
    {
        var deposit = await OnlineAsync(o => o.Deposits.AsNoTracking().SingleAsync(d => d.Id == depositId, Ct));
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var voided = await scope.ServiceProvider.GetRequiredService<PosService>().VoidAsync(deposit.ReceiptId!.Value, "Test", null, true, Ct);
        Assert.Null(voided.Error);
        var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
        var refund = new OnlineRefund
        {
            ReceiptId = deposit.ReceiptId.Value,
            VoidReceiptId = voided.Value!.Id,
            Source = OnlinePaymentSource.Deposit,
            SourceId = deposit.Id,
            LocationId = deposit.LocationId,
            Provider = TwiceProvider.ProviderName,
            PaymentReference = deposit.ProviderReference!,
            Amount = deposit.Amount,
            Currency = deposit.Currency,
            Email = deposit.Email,
            Language = deposit.Language,
            Status = OnlineRefundStatus.Pending,
            RequestedAt = DateTimeOffset.UtcNow,
            Attempts = 1,
        };
        online.Refunds.Add(refund);
        await online.SaveChangesAsync(Ct);
        return refund;
    }

    /// <summary>Bucht beim ersten Aufruf, die Antwort geht verloren (503); derselbe Auftrag bekommt danach das gespeicherte Ergebnis.</summary>
    private sealed class LostAnswerProvider : IOnlinePaymentProvider
    {
        private readonly HashSet<Guid> _booked = [];

        public int Calls { get; private set; }

        public EarlierCharge Earlier { get; set; } = new(null, 0);

        public Func<Task>? Removing { get; set; }

        public int Removed { get; private set; }

        public Exception? LookupError { get; set; }

        public Task<EarlierCharge> FindSavedCardChargeAsync(SavedCardCharge charge, CancellationToken ct) =>
            LookupError is { } error ? Task.FromException<EarlierCharge>(error) : Task.FromResult(Earlier);

        public int Booked => _booked.Count;

        public string Name => TwiceProvider.ProviderName;

        public bool IsTest => false;

        public Task<CardChargeResult> ChargeSavedCardAsync(SavedCardCharge charge, CancellationToken ct)
        {
            Calls++;
            _booked.Add(charge.GuaranteeId);
            return Calls == 1
                ? throw new HttpRequestException("Antwort verloren.", null, HttpStatusCode.ServiceUnavailable)
                : Task.FromResult(new CardChargeResult(true, "belastet", null));
        }

        public Task<RefundResult> RefundAsync(PaymentRefund refund, CancellationToken ct) => throw new NotSupportedException();

        public Task<PaymentSession> StartAsync(PaymentStart payment, CancellationToken ct) => throw new NotSupportedException();

        public Task<PaymentSessionState> ExpireAsync(PaymentExpiry expiry, CancellationToken ct) => throw new NotSupportedException();

        public Task<PaymentSession> StartCardSetupAsync(CardSetupStart setup, CancellationToken ct) => throw new NotSupportedException();

        public async Task RemoveSavedCardAsync(SavedCardRemoval removal, CancellationToken ct)
        {
            Removed++;
            if (Removing is { } meanwhile)
            {
                await meanwhile();
            }
        }

        public WebhookOutcome ReadWebhook(ReadOnlySpan<byte> body, IHeaderDictionary headers) => new WebhookOutcome.Invalid("Kein Webhook im Test.");
    }

    /// <summary>
    /// Der erste Aufruf gelingt, sobald ein zweiter da ist (oder nach zwei Sekunden); der zweite antwortet erst, nachdem der erste fertig sein konnte,
    /// und gelingt auch oder wird abgelehnt.
    /// </summary>
    private sealed class TwiceProvider(bool secondSucceeds) : IOnlinePaymentProvider
    {
        public const string ProviderName = "Doppelt";

        private readonly TaskCompletionSource _second = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _calls;

        private int _charges;

        public int Charges => _charges;

        public string Name => ProviderName;

        public bool IsTest => false;

        public async Task<RefundResult> RefundAsync(PaymentRefund refund, CancellationToken ct)
        {
            if (Interlocked.Increment(ref _calls) == 1)
            {
                await Task.WhenAny(_second.Task, Task.Delay(TimeSpan.FromSeconds(2), ct));
                return new RefundResult(true, "erstattet", null);
            }

            _second.TrySetResult();
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
            return secondSucceeds ? new RefundResult(true, "erstattet", null) : new RefundResult(false, null, "Schlüssel wird gerade verwendet.");
        }

        public Task<PaymentSession> StartAsync(PaymentStart payment, CancellationToken ct) => throw new NotSupportedException();

        public Task<PaymentSessionState> ExpireAsync(PaymentExpiry expiry, CancellationToken ct) => throw new NotSupportedException();

        public Task<PaymentSession> StartCardSetupAsync(CardSetupStart setup, CancellationToken ct) => throw new NotSupportedException();

        public Task<CardChargeResult> ChargeSavedCardAsync(SavedCardCharge charge, CancellationToken ct)
        {
            Interlocked.Increment(ref _charges);
            return Task.FromResult(new CardChargeResult(true, "belastet", null));
        }

        public Task RemoveSavedCardAsync(SavedCardRemoval removal, CancellationToken ct) => Task.CompletedTask;

        public WebhookOutcome ReadWebhook(ReadOnlySpan<byte> body, IHeaderDictionary headers) => new WebhookOutcome.Invalid("Kein Webhook im Test.");
    }
}
