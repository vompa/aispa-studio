using System.Net;
using AispaStudio.Client;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Api.Tests;

/// <summary>Der Terminal-Agent der Windows-App gegen die echte API, mit gestörtem Netz je Arbeitsplatz (T-235).</summary>
public sealed class TerminalAgentServerTests(ApiFixture fixture)
{
    private static readonly CardTerminalResult Yes = new(true, null, "VISA", "1234", "AB", "42");
    private static readonly CardTerminalResult No = new(false, "Vom Gerät abgelehnt", null, null, null, null);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Eine_nachgemeldete_alte_Ablehnung_trifft_das_neue_Storno_eines_anderen_Arbeitsplatzes_nicht()
    {
        var place = await JobAsync(CardPaymentStatus.ReversalPending);
        var running = new TaskCompletionSource<CardTerminalResult>();
        var deviceB = new Device(running.Task);
        var (a, wireA) = Workstation(place, new Device(Task.FromResult(No)));
        var (b, _) = Workstation(place, deviceB);
        await using var first = a;
        await using var second = b;
        wireA.LoseAnswer = "/result";
        await a.PollOnceAsync(Ct);
        wireA.Down = true;
        await CancelAsync(place);
        var pollB = b.PollOnceAsync(Ct);
        for (var i = 0; i < 200 && deviceB.Calls == 0; i++)
        {
            await Task.Delay(50, Ct);
        }

        (wireA.Down, wireA.LoseAnswer) = (false, null);
        await a.PollOnceAsync(Ct);
        Assert.Equal(CardPaymentStatus.ReversalSent, (await StateAsync(place)).Status);
        running.SetResult(Yes);
        await pollB;

        Assert.Equal(CardPaymentStatus.Reversed, (await StateAsync(place)).Status);
    }

    [Theory]
    [InlineData(CardPaymentStatus.ReversalPending, CardPaymentStatus.Reversed)]
    [InlineData(CardPaymentStatus.RefundPending, CardPaymentStatus.Refunded)]
    public async Task Eine_Nachmeldung_hebt_den_Vermerk_nach_schon_verbuchter_Ablehnung_nicht_auf(CardPaymentStatus job, CardPaymentStatus marked)
    {
        var place = await JobAsync(job);
        var (agent, wire) = Workstation(place, new Device(Task.FromResult(No)));
        await using var workstation = agent;
        wire.LoseAnswer = "/result";
        await agent.PollOnceAsync(Ct);
        await place.Spa.PostAsync<CardPaymentDto>($"/api/pos/card-payments/{place.Payment}/manual-reversal", new ManualCardReversalInput("Am Gerät erledigt"), Ct);
        wire.LoseAnswer = null;

        await agent.PollOnceAsync(Ct);

        Assert.Equal(marked, (await StateAsync(place)).Status);
    }

    [Theory]
    [InlineData(CardPaymentStatus.Pending, CardPaymentStatus.Declined)]
    [InlineData(CardPaymentStatus.ReversalPending, CardPaymentStatus.Approved)]
    [InlineData(CardPaymentStatus.RefundPending, CardPaymentStatus.RefundFailed)]
    public async Task Geht_die_Antwort_auf_die_Uebernahme_verloren_wird_nicht_geschickt_gemeldet(CardPaymentStatus job, CardPaymentStatus after)
    {
        var place = await JobAsync(job);
        var device = new Device();
        var (agent, wire) = Workstation(place, device);
        await using var workstation = agent;
        wire.LoseAnswer = "/claim";
        await agent.PollOnceAsync(Ct);
        wire.LoseAnswer = null;

        await agent.PollOnceAsync(Ct);

        var payment = await StateAsync(place);
        Assert.Equal((after, 0), (payment.Status, device.Calls));
        Assert.Contains("Nicht an das Gerät geschickt", payment.Message, StringComparison.Ordinal);
    }

    private sealed record Place(TestSpa Spa, BillDto Bill, PaymentTerminalDto Terminal, Guid Payment);

    private sealed class Device(params Task<CardTerminalResult>[] answers) : ICardTerminalDriver
    {
        public int Calls { get; private set; }

        public Task<CardTerminalResult> PayAsync(decimal amount, CancellationToken ct) => answers[Calls++];

        public Task<CardTerminalResult> ReverseAsync(string? reference, CancellationToken ct) => answers[Calls++];

        public Task<CardTerminalResult> RefundAsync(decimal amount, CancellationToken ct) => answers[Calls++];
    }

    /// <summary>Netz eines Arbeitsplatzes: ganz weg, oder die Antwort eines Pfads geht verloren.</summary>
    private sealed class Wire(HttpMessageHandler server, string cookie) : DelegatingHandler(server)
    {
        public bool Down { get; set; }

        public string? LoseAnswer { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Down)
            {
                throw new HttpRequestException("Netz weg");
            }

            request.Headers.Remove("Cookie");
            request.Headers.Add("Cookie", cookie);
            var answer = await base.SendAsync(request, cancellationToken);
            return LoseAnswer is { } path && request.RequestUri!.AbsolutePath.EndsWith(path, StringComparison.Ordinal)
                ? throw new HttpRequestException("Antwort verloren")
                : answer;
        }
    }

    private (TerminalAgent Agent, Wire Wire) Workstation(Place place, ICardTerminalDriver device)
    {
        var wire = new Wire(fixture.Factory.Server.CreateHandler(), place.Spa.Cookie);
        return (new TerminalAgent(new ApiClient(new Uri("http://localhost/"), new MemorySessionStore(), wire), place.Terminal.Id, device), wire);
    }

    /// <summary>Bringt eine Kartenzahlung bis zum gewünschten Auftrag an das Gerät.</summary>
    private async Task<Place> JobAsync(CardPaymentStatus job)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien", "Test-Spa GmbH", null, null), Ct);
        var terminal = await spa.PostAsync<PaymentTerminalDto>("/api/pos/terminals",
            new PaymentTerminalInput(spa.Location.Id, "Empfang", TerminalProvider.Local, "192.168.1.50:20007"), Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 30m, 0, "Massage", TaxCategory.Normal, null, null, null), Ct);
        var started = await spa.PostAsync<CardPaymentDto>($"/api/pos/bills/{bill.Id}/card-payments", new CardPaymentRequest(terminal.Id, 30m), Ct);
        var place = new Place(spa, bill, terminal, started.Id);
        if (job == CardPaymentStatus.Pending)
        {
            return place;
        }

        var (agent, _) = Workstation(place, new Device(Task.FromResult(Yes)));
        await using (agent)
        {
            await agent.PollOnceAsync(Ct);
        }

        if (job == CardPaymentStatus.ReversalPending)
        {
            await CancelAsync(place);
            return place;
        }

        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 30m, null, null, place.Payment)]), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Doppelt kassiert"), Ct);
        for (var i = 0; i < 100 && (await StateAsync(place)).Status != CardPaymentStatus.RefundPending; i++)
        {
            await Task.Delay(100, Ct);
        }

        return place;
    }

    private static Task<CardPaymentDto> StateAsync(Place place) => place.Spa.GetAsync<CardPaymentDto>($"/api/pos/card-payments/{place.Payment}", Ct);

    private static async Task CancelAsync(Place place)
    {
        using var response = await place.Spa.Client.PostAsJsonAsync($"/api/pos/card-payments/{place.Payment}/cancel", new { }, TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
