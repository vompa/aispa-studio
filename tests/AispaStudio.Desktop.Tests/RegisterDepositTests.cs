using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>„Anzahlung kassieren …“ im Termin und in der Kassa (T-265).</summary>
public sealed class RegisterDepositTests
{
    private static readonly AppointmentDto Booked = SpaSample.Paying with { Id = Guid.NewGuid(), Status = AppointmentStatus.Booked };

    private static string Route => $"GET /api/appointments/{Booked.Id}/deposit/register";

    [Fact]
    public async Task Panel_bietet_das_Kassieren_nur_an_wenn_der_Server_es_zulaesst_und_nennt_die_bezahlte_Anzahlung()
    {
        var stub = new StubApi().On(Route, new RegisterDepositDto(true, 30m, 100m, "EUR", null));
        var requested = new List<Guid>();
        AppointmentViewModel Panel() => new(stub.Client(), Booked, "Anna", "Lotus", TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna"), true, true,
            _ => Task.CompletedTask, () => { })
        {
            CollectDepositRequested = appointment =>
            {
                requested.Add(appointment.Id);
                return Task.CompletedTask;
            },
        };

        var open = Panel();
        await open.LoadDepositAsync();

        Assert.True(open.CanCollectDeposit && open.HasDepositCard);
        await open.CollectDepositCommand.ExecuteAsync(null);
        Assert.Equal([Booked.Id], requested);

        stub.On(Route, new RegisterDepositDto(false, 30m, 100m, "EUR", new RegisterDepositPayment(30m, SpaSample.At(9), "WIEN-1 Nr. 7")));
        var paid = Panel();
        await paid.LoadDepositAsync();

        Assert.False(paid.CanCollectDeposit);
        Assert.True(paid.HasDepositCard && paid.HasRegisterDepositPaid);
        Assert.StartsWith("Anzahlung bezahlt: 30,00 € am ", paid.RegisterDepositPaidText, StringComparison.Ordinal);
        Assert.EndsWith("Beleg WIEN-1 Nr. 7", paid.RegisterDepositPaidText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Kassa_legt_nach_der_Betragsfrage_eine_Rechnung_mit_der_Anzahlungszeile_an()
    {
        var bill = SpaSample.Bill();
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
            .On(Route, new RegisterDepositDto(true, 30m, 100m, "EUR", null))
            .On("POST /api/pos/bills", bill)
            .On($"POST /api/pos/bills/{bill.Id}/lines", bill);
        var dialogs = new FakeDialogs()
            .Answer(ConfirmChoice.Confirmed, "100,01")
            .Answer(ConfirmChoice.Confirmed, "40");
        var pos = new PosViewModel(stub.Client(), TimeProvider.System) { Dialogs = dialogs };
        await pos.InitializeAsync(SpaSample.LocationId);

        await pos.AddDepositAsync(Booked);

        dialogs.AssertRules();
        Assert.Equal(["30,00", "100,01"], dialogs.Asked.Select(a => a.InputText));
        var posts = stub.Calls.Where(c => c.Route.StartsWith("POST ", StringComparison.Ordinal)).ToList();
        Assert.Equal(["POST /api/pos/bills", $"POST /api/pos/bills/{bill.Id}/lines"], posts.Select(c => c.Route));
        Assert.Contains("\"kind\":\"Deposit\"", posts[1].Body, StringComparison.Ordinal);
        Assert.Contains("\"unitPrice\":40", posts[1].Body, StringComparison.Ordinal);
        Assert.NotNull(pos.Bill);
    }

    [Fact]
    public async Task Kassa_wechselt_bei_genehmigter_Kartenzahlung_nicht_den_Standort()
    {
        var bill = SpaSample.Bill();
        var terminal = new PaymentTerminalDto(Guid.NewGuid(), SpaSample.LocationId, "Empfang", TerminalProvider.Local, "192.168.1.50", true);
        var cardId = Guid.NewGuid();
        CardPaymentDto Card(CardPaymentStatus status) => new(cardId, bill.Id, terminal.Id, 138.80m, "EUR", status, null, "Mastercard", "•••• 4711", null, "42", null, SpaSample.At(11, 40), null);
        var linz = SpaSample.Register with { Id = Guid.NewGuid(), LocationId = SpaSample.Salzburg.Id, Code = "SBG-1" };
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna, SpaSample.Salzburg })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register, linz })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
            .On($"GET /api/pos/terminals?locationId={SpaSample.LocationId}", new List<PaymentTerminalDto> { terminal })
            .On("POST /api/pos/bills", bill)
            .On($"POST /api/pos/bills/{bill.Id}/card-payments", Card(CardPaymentStatus.Pending))
            .On($"GET /api/pos/card-payments/{cardId}", Card(CardPaymentStatus.Approved));
        var pos = new PosViewModel(stub.Client(), TimeProvider.System, cardPoll: TimeSpan.FromMilliseconds(1));
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        await pos.StartCardPaymentCommand.ExecuteAsync(pos.Payments.First(p => p.IsCard));
        Assert.Contains(pos.Payments, p => p.IsLocked);
        var calls = stub.Calls.Count;

        await pos.AddDepositAsync(Booked with { LocationId = SpaSample.Salzburg.Id });

        Assert.Equal(SpaSample.Register.Id, pos.Register!.Id);
        Assert.Contains(pos.Payments, p => p.IsLocked);
        Assert.NotNull(pos.Error);
        Assert.DoesNotContain(stub.Calls.Skip(calls), c => c.Route.StartsWith("POST ", StringComparison.Ordinal));
    }
}
