using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Threading;

namespace AispaStudio.Desktop.Tests;

public sealed class PosTests
{
    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private static StubApi Api() => new StubApi()
        .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
        .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
        .On("GET /api/pos/articles", SpaSample.Articles)
        .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList())
        .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
        .On("POST /api/pos/bills", SpaSample.Bill())
        .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", SpaSample.Receipt());

    [Fact]
    public async Task Ohne_Rechnung_steht_kein_Alles_gedeckt_und_Bezahlen_ist_gesperrt()
    {
        var pos = new PosViewModel(Api().Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);

        pos.TipText = "0";

        Assert.Null(pos.Bill);
        Assert.Equal("", pos.CoverText);
        Assert.Equal("", pos.ChangeText);
        Assert.False(pos.CanPay);
    }

    [Fact]
    public async Task Decommission_retains_open_bill_at_another_register_and_blocks_stale_checkout()
    {
        var first = SpaSample.Register;
        var last = first with { Id = Guid.NewGuid(), Code = "WIEN-2" };
        var firstBill = SpaSample.Bill();
        var lastBill = firstBill with { Id = Guid.NewGuid(), RegisterId = last.Id };
        var parked = SpaSample.Parked with { RegisterId = last.Id };
        var stub = Api()
            .On("GET /api/pos/registers", new[] { first, last })
            .On($"GET /api/pos/registers/{last.Id}/bills", new[] { lastBill, parked })
            .On($"GET /api/pos/bills/{firstBill.Id}", firstBill)
            .On($"GET /api/pos/bills/{lastBill.Id}", lastBill)
            .On($"GET /api/pos/bills/{parked.Id}", parked);
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);

        await pos.OpenBillByIdAsync(lastBill.Id);
        Assert.Equal(last.Id, pos.Register!.Id);
        Assert.Equal(lastBill.Id, pos.Bill!.Id);
        Assert.NotEmpty(pos.Lines);
        Assert.Contains(pos.OpenBills, bill => bill.Id == parked.Id);

        var payment = pos.Payments.First();
        payment.Amount = "10";
        const string YearlyWarning = "Der gültige Jahresbeleg fehlt.";
        await pos.ApplyRegisterChangeAsync(last with { Warnings = [YearlyWarning] });
        Assert.Equal(lastBill.Id, pos.Bill!.Id);
        Assert.Same(payment, pos.Payments.First());
        Assert.Equal("10", payment.Amount);
        Assert.Contains(YearlyWarning, pos.Registers.Single(item => item.Id == last.Id).Warnings);
        pos.Register = pos.Registers.Single(item => item.Id == first.Id);
        await pos.OpenBillByIdAsync(lastBill.Id);
        Assert.Equal(YearlyWarning, pos.Warning);

        await pos.ApplyRegisterChangeAsync(first with { IsActive = false });
        Assert.Equal(lastBill.Id, pos.Bill!.Id);
        await pos.OpenBillByIdAsync(firstBill.Id);
        Assert.Equal(lastBill.Id, pos.Bill!.Id);

        await pos.ApplyRegisterChangeAsync(last with { IsActive = false });
        Assert.Null(pos.Register);
        Assert.Null(pos.Bill);
        Assert.Empty(pos.OpenBills);
        Assert.Empty(pos.Lines);
        Assert.Empty(pos.Payments);
        Assert.Empty(pos.Unbilled);
        Assert.False(pos.CanPay);

        var calls = stub.Calls.Count;
        await pos.OpenBillByIdAsync(parked.Id);
        Assert.Equal(calls, stub.Calls.Count);
        Assert.Null(pos.Bill);
    }

    [Theory]
    [InlineData("12,50", 12.5)]
    [InlineData("12.50", 12.5)]
    [InlineData("1.234,5", 1234.5)]
    [InlineData("", 0)]
    [InlineData("100 €", 100)]
    public void Betraege_mit_Komma_oder_Punkt(string text, double expected) => Assert.Equal((decimal)expected, Money.ParseInput(text));

    [Fact]
    public void Unlesbare_Betraege_sind_null()
    {
        Assert.Null(Money.ParseInput("zwölf"));
        Assert.Null(Money.ParseInput("-5"));
    }

    [Fact]
    public async Task Eintritte_stehen_unter_heute_abzurechnen_und_kommen_mit_Personenzahl_auf_die_Rechnung()
    {
        var visits = SpaSample.UnbilledVisits();
        var stub = Api()
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList(visits))
            .On($"POST /api/pos/bills/{SpaSample.BillId}/lines", SpaSample.Bill());
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadDayAsync();

        // Termine und Eintritte nach Uhrzeit gemischt; den Preis rechnet der Server (Tagesliste), die App zeigt ihn nur an.
        Assert.Equal(5, pos.Unbilled.Count);
        Assert.Equal(pos.Unbilled.OrderBy(u => u.Time, StringComparer.Ordinal).Select(u => u.Time), pos.Unbilled.Select(u => u.Time));
        var sauna = pos.Unbilled.Single(u => u.Visit?.Id == SpaSample.SaunaVisitId);
        Assert.Equal("2 × Eintritt Finnische Sauna", sauna.Treatment);
        Assert.Equal("58,00 €", sauna.Price);
        Assert.Equal("kein Preis", pos.Unbilled.Single(u => u.Customer == "Brigitte Müller").Price);

        // Ohne offene Rechnung: neue Rechnung mit dem Eintritt, Kundin vom Eintritt.
        await pos.AddUnbilledCommand.ExecuteAsync(sauna);
        var created = stub.Calls.Last(c => c.Route == "POST /api/pos/bills").Body!;
        Assert.Contains($"\"areaVisitIds\":[\"{SpaSample.SaunaVisitId}\"]", created, StringComparison.Ordinal);
        Assert.Contains($"\"customerId\":\"{visits[0].CustomerId}\"", created, StringComparison.Ordinal);
        Assert.NotNull(pos.Bill);

        // Mit offener Rechnung: als Position vom Typ Eintritt.
        await pos.AddUnbilledCommand.ExecuteAsync(sauna);
        var line = stub.Calls.Last(c => c.Route == $"POST /api/pos/bills/{SpaSample.BillId}/lines").Body!;
        Assert.Contains("\"kind\":\"AreaVisit\"", line, StringComparison.Ordinal);
        Assert.Contains($"\"areaVisitId\":\"{SpaSample.SaunaVisitId}\"", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Paket_verkaufen_und_beim_Kassieren_den_Termin_abziehen()
    {
        var stub = Api()
            .On($"GET /api/pos/customers/{SpaSample.Paying.CustomerId}/packages", SpaSample.Packages())
            .On("GET /api/treatments", SpaSample.Treatments.ToList())
            .On($"POST /api/pos/bills/{SpaSample.BillId}/lines", SpaSample.Bill());
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);

        var hint = Assert.Single(pos.PackageHints);
        Assert.StartsWith("Paket ", hint.Text, StringComparison.Ordinal);
        Assert.EndsWith(": 7 von 10 offen, gültig bis 30.06.2027", hint.Text, StringComparison.Ordinal);
        Assert.Equal("1 Termin abziehen", hint.ButtonText);
        pos.UsePackageCommand.Execute(hint);
        var voucher = pos.Payments.First(p => p.IsVoucher);
        Assert.Equal(("PK7Q-M2XA-9RDT", SpaSample.Paying.Price), (voucher.VoucherCode, Money.ParseInput(voucher.Amount)));

        // Paket verkaufen: Anzahl, Paketpreis und Ablaufdatum gehen mit.
        pos.VoucherTreatment = pos.Treatments.First(t => t.Id == SpaSample.Paying.TreatmentId);
        pos.PackageUnits = "10";
        pos.PackagePrice = "699";
        // Klassische Massage: 10 × 89,00 €. Der Hinweis sperrt nichts, der Verkauf unten geht ohne Freigabe.
        Assert.Equal("191,00 € (21 %) unter dem Normalpreis von 890,00 €.", pos.PackagePriceHint?.Replace('\u00A0', ' '));
        pos.PackagePrice = "890";
        Assert.Null(pos.PackagePriceHint);
        var treatment = pos.VoucherTreatment!;
        pos.VoucherTreatment = treatment with { LocationPrices = [new(SpaSample.LocationId, 100m)] };
        Assert.Equal("110,00 € (11 %) unter dem Normalpreis von 1.000,00 €.", pos.PackagePriceHint?.Replace('\u00A0', ' '));
        pos.VoucherTreatment = treatment;
        pos.PackagePrice = "699";
        pos.VoucherValidUntil = "30.6.2027";
        Assert.True(pos.SellPackageCommand.CanExecute(null));
        await pos.SellPackageCommand.ExecuteAsync(null);
        var line = LastLine(stub);
        Assert.Equal((BillLineKind.Voucher, VoucherKind.SinglePurpose, 10, 699m, new DateOnly(2027, 6, 30)),
            (line.Kind, line.VoucherKind, line.Units, line.UnitPrice, line.ValidUntil));
        // Ohne Behandlung und mit zu kleiner Anzahl ist „Paket verkaufen“ aktiv; der Klick meldet die Fehler an den Feldern, setzt den Fokus ins erste und sendet nichts.
        pos.PackageUnits = "1";
        Assert.True(pos.SellPackageCommand.CanExecute(null));
        var lineCalls = stub.Calls.Count(c => c.Route.EndsWith("/lines", StringComparison.Ordinal));
        await pos.SellPackageCommand.ExecuteAsync(null);
        Assert.Equal(("Bitte eine Behandlung wählen.", "Bitte eine Anzahl von 2 bis 50 eintragen.", PosViewModel.VoucherTreatmentField),
            (pos.VoucherTreatmentError, pos.PackageUnitsError, pos.FocusTarget));
        Assert.Equal(lineCalls, stub.Calls.Count(c => c.Route.EndsWith("/lines", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Gutschein_hat_die_Frist_des_Landes_vorbelegt_ein_kuerzeres_Datum_gibt_einen_Hinweis_und_leer_heisst_unbefristet()
    {
        var expiry = $"GET /api/pos/registers/{SpaSample.Register.Id}/voucher-expiry";
        const string Rule = "Vorgabe in Deutschland: bis 31.12. des dritten Jahres nach dem Kauf. Leer: unbefristet.";
        var safe = new DateOnly(2029, 12, 31);
        var stub = Api()
            .On(expiry, new VoucherExpiryDto(safe, Rule, null))
            .On($"{expiry}?until=2027-06-30", new VoucherExpiryDto(safe, Rule, "Kürzer als die übliche Frist bis 31.12.2029; eine kürzere Frist kann unwirksam sein."))
            .On($"POST /api/pos/bills/{SpaSample.BillId}/lines", SpaSample.Bill());
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);

        Assert.Equal(("31.12.2029", Rule, null), (pos.VoucherValidUntil, pos.VoucherExpiryRule, pos.VoucherExpiryWarning));
        pos.VoucherValue = "50";
        await pos.SellVoucherCommand.ExecuteAsync(null);

        // Unveränderte Vorbelegung: kein Datum mitschicken, der Server rechnet am Verkaufstag (über den Jahreswechsel richtig).
        Assert.Equal(((DateOnly?)null, false), (LastLine(stub).ValidUntil, LastLine(stub).WithoutExpiry));

        // Kürzer als die Frist: Hinweis, verkaufen geht trotzdem.
        pos.VoucherValidUntil = "30.6.2027";
        Assert.StartsWith("Kürzer als die übliche Frist", pos.VoucherExpiryWarning, StringComparison.Ordinal);
        pos.VoucherValue = "50";
        await pos.SellVoucherCommand.ExecuteAsync(null);
        Assert.Equal((new DateOnly(2027, 6, 30), false), (LastLine(stub).ValidUntil, LastLine(stub).WithoutExpiry));

        // Bewusst geleert: unbefristet, auch für den Behandlungsgutschein.
        pos.VoucherValidUntil = "";
        Assert.Null(pos.VoucherExpiryWarning);
        pos.VoucherTreatment = SpaSample.Treatments[0];
        await pos.SellTreatmentVoucherCommand.ExecuteAsync(null);
        Assert.Equal(((DateOnly?)null, true), (LastLine(stub).ValidUntil, LastLine(stub).WithoutExpiry));
    }

    [Fact]
    public async Task Ohne_Vorbelegung_vom_Server_schickt_die_Kassa_kein_Datum_und_der_Server_setzt_die_Frist()
    {
        var stub = Api().On($"POST /api/pos/bills/{SpaSample.BillId}/lines", SpaSample.Bill());
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);

        pos.VoucherValue = "50";
        await pos.SellVoucherCommand.ExecuteAsync(null);

        Assert.Equal("", pos.VoucherValidUntil);
        Assert.Equal(((DateOnly?)null, false), (LastLine(stub).ValidUntil, LastLine(stub).WithoutExpiry));
    }

    [Fact]
    public void Beleg_zeigt_unter_dem_ausgestellten_Gutschein_bis_wann_er_einzuloesen_ist()
    {
        var voucher = new VoucherDto(Guid.NewGuid(), "K7M3-Q9XA-B2CD", VoucherKind.MultiPurpose, 50m, 50m, null, VoucherStatus.Active, new DateOnly(2029, 12, 31));
        var receipt = SpaSample.Receipt() with { IssuedVouchers = [voucher, voucher with { Code = "P2RT-7KMX-QA9D", ValidUntil = null }] };

        var rows = new ReceiptViewModel(receipt, TimeZoneInfo.Utc, FiscalCountry.DE).Vouchers.Select(r => r.Label).ToList();

        Assert.Equal(["Gutschein K7M3-Q9XA-B2CD", "   Einzulösen bis 31.12.2029", "Gutschein P2RT-7KMX-QA9D"], rows);
    }

    private static BillLineInput LastLine(StubApi stub) => System.Text.Json.JsonSerializer.Deserialize<BillLineInput>(
        stub.Calls.Last(c => c.Route == $"POST /api/pos/bills/{SpaSample.BillId}/lines").Body!, ApiClient.Json)!;

    [Fact]
    public async Task Nach_dem_Kassieren_und_Senden_steht_der_Vermerk_gleich_unter_dem_Beleg()
    {
        var stub = Api();
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        await pos.PayCommand.ExecuteAsync(null);
        var paid = pos.Receipt!.Receipt;
        Assert.False(pos.Receipt.HasSentMails);
        stub.On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?q={paid.Number}", new List<ReceiptDto>
        {
            paid with { SentMails = [new SentDocumentDto("eva@example.at", SpaSample.At(11, 45), "Anna")] },
        });

        await pos.ReloadReceiptAfterSendingAsync(paid.Id);

        Assert.Equal(["Per Mail gesendet an eva@example.at am 19.10.2026 11:45 von Anna"], pos.Receipt!.SentMailLines);
    }

    [Fact]
    public async Task Gutschein_und_Rest_bar_mit_Rueckgeld()
    {
        var stub = Api();
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        Assert.Equal(4, pos.Payments.Count);
        Assert.Equal(3, pos.Unbilled.Count);

        await pos.AddAppointmentAsync(SpaSample.Paying);
        Assert.Equal(138.80m, pos.Bill!.Open);
        Assert.False(pos.CanPay);

        var voucher = pos.Payments.First(p => p.IsVoucher);
        voucher.Amount = "50";
        Assert.False(pos.CanPay); // Gutschein ohne Code
        voucher.VoucherCode = "GS-7K3M-Q9";
        Assert.Equal("Noch offen: 88,80 €", pos.CoverText);

        var cash = pos.Payments.First(p => p.Method == PaymentMethod.Cash);
        pos.FillRestCommand.Execute(cash);
        Assert.Equal("88,80", cash.Amount);
        cash.Amount = "100";
        Assert.Equal("Alles gedeckt", pos.CoverText);
        Assert.Equal("Rückgeld: 11,20 €", pos.ChangeText);
        Assert.True(pos.CanPay);

        await pos.PayCommand.ExecuteAsync(null);
        var body = stub.Calls.Single(c => c.Route.EndsWith("/checkout", StringComparison.Ordinal)).Body!;
        Assert.Contains("GS-7K3M-Q9", body, StringComparison.Ordinal);
        Assert.NotNull(pos.Receipt);
        Assert.False(pos.HasBill);
        Assert.Equal("11,20 €", pos.Receipt.Change);
    }

    [Fact]
    public async Task Deckt_die_Anzahlung_den_ganzen_Preis_wird_ohne_Zahlung_abgeschlossen()
    {
        // Given eine Rechnung mit einem Termin, dessen Anzahlung den ganzen Preis deckt
        var stub = Api().On("POST /api/pos/bills", FullyDepositedBill());
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        Assert.Equal(0m, pos.Bill!.Open);

        // Then ist nichts einzutragen, und der Beleg lässt sich erstellen
        Assert.True(pos.CanPay);
        Assert.Equal(UiText.T("pos.cash.nothingOpen"), pos.CoverText);
        Assert.Equal("", pos.ChangeText);

        // And der Server bekommt keine Zahlung
        await pos.PayCommand.ExecuteAsync(null);
        var body = stub.Calls.Single(c => c.Route.EndsWith("/checkout", StringComparison.Ordinal)).Body!;
        Assert.Contains("\"payments\":[]", body, StringComparison.Ordinal);
        Assert.NotNull(pos.Receipt);
    }

    [Theory]
    [InlineData("ohne Positionen", "pos.view.coverText2")]
    [InlineData("Trinkgeld", "pos.cash.tipNeedsOpen")]
    [InlineData("bar", "pos.cash.tooMuch")]
    [InlineData("Karte", "pos.cash.tooMuch")]
    public async Task Ohne_offenen_Betrag_sperren_leere_Rechnung_Trinkgeld_und_Zahlung_das_Bezahlen(string state, string coverText)
    {
        var bill = FullyDepositedBill();
        var stub = Api().On("POST /api/pos/bills", state == "ohne Positionen" ? bill with { Lines = [], Total = 0, DepositCredit = 0 } : bill);
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);

        switch (state)
        {
            case "Trinkgeld":
                pos.TipText = "5";
                break;
            case "bar":
                pos.Payments.First(p => p.Method == PaymentMethod.Cash).Amount = "5";
                break;
            case "Karte":
                pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "5";
                break;
        }

        Assert.False(pos.CanPay);
        Assert.Equal(UiText.T(coverText, new { amount = "5,00 €" }), pos.CoverText);
        Assert.Equal("", pos.ChangeText);
    }

    /// <summary>Rechnung mit einem Termin, dessen bezahlte Anzahlung den ganzen Preis deckt.</summary>
    private static BillDto FullyDepositedBill()
    {
        var bill = SpaSample.Bill(withArticle: false);
        return bill with { Open = 0, DepositCredit = bill.Total };
    }

    [Fact]
    public async Task Rabatt_auf_eine_Position_geht_an_den_Server_und_steht_in_der_Zeile()
    {
        var stub = Api().On($"PUT /api/pos/bills/{SpaSample.BillId}/lines/{SpaSample.TreatmentLineId}/discount", SpaSample.Bill(discount: 15m));
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);

        var line = pos.Lines[0];
        var voucherSale = pos.Lines[1] with { Line = pos.Lines[1].Line with { Kind = BillLineKind.Voucher } };
        pos.EditDiscountCommand.Execute(line);
        var titleWhileEditing = pos.DiscountTitle;
        pos.DiscountInput = "fünfzehn";
        // Unlesbar ist „Übernehmen“ aktiv; der Klick meldet den Fehler am Feld, setzt den Fokus dorthin und sendet nichts.
        var canApplyUnreadable = pos.ApplyDiscountCommand.CanExecute(null);
        await pos.ApplyDiscountCommand.ExecuteAsync(null);
        var unreadable = (pos.DiscountInputError, pos.FocusTarget, stub.Calls.Any(c => c.Route.EndsWith("/discount", StringComparison.Ordinal)));
        pos.DiscountInput = "10";
        Assert.Null(pos.DiscountInputError);
        var percentPreview = pos.DiscountPreview;
        pos.DiscountInAmount = true;
        pos.DiscountInput = "15";
        var amountPreview = pos.DiscountPreview;
        var amountTitle = pos.DiscountTitle;
        await pos.ApplyDiscountCommand.ExecuteAsync(null);

        Assert.True(line.CanDiscount);
        Assert.False(voucherSale.CanDiscount);
        Assert.Equal("Rabatt auf „Klassische Massage (Lena Huber)“ in %", titleWhileEditing);
        Assert.Equal("Rabatt auf „Klassische Massage (Lena Huber)“ in EUR", amountTitle);
        Assert.True(canApplyUnreadable);
        Assert.Equal(("Der Rabatt ist nicht lesbar. Bitte z. B. 10 oder 5,50 eintragen.", PosViewModel.DiscountPercentField, false), unreadable);
        Assert.Equal("= −8,90 €", percentPreview);
        Assert.Equal("= 16,9 %", amountPreview);
        Assert.Contains("\"discount\":15", stub.Calls.Single(c => c.Route.EndsWith("/discount", StringComparison.Ordinal)).Body, StringComparison.Ordinal);
        Assert.Equal("20 % USt · Rabatt −15,00 €", pos.Lines[0].Tax);
        Assert.Equal("74,00 €", pos.Lines[0].Amount);
        Assert.False(pos.IsDiscounting);
    }

    [Fact]
    public async Task Rabatt_in_Prozent_geht_als_Prozent_an_den_Server_und_nennt_die_Grenze()
    {
        var stub = Api()
            .On("GET /api/pos/settings", new PosSettingsDto(20m, false))
            .On($"PUT /api/pos/bills/{SpaSample.BillId}/lines/{SpaSample.TreatmentLineId}/discount", SpaSample.Bill(discount: 8.90m));
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);

        pos.EditDiscountCommand.Execute(pos.Lines[0]);
        pos.DiscountInput = "10 %";
        await pos.ApplyDiscountCommand.ExecuteAsync(null);

        Assert.Equal("Bis 20 % möglich, darüber gibt die Standortleitung mit ihrer PIN frei.", pos.DiscountLimitHint);
        var body = stub.Calls.Single(c => c.Route.EndsWith("/discount", StringComparison.Ordinal)).Body!;
        Assert.Contains("\"percent\":10", body, StringComparison.Ordinal);
        pos.EditDiscountCommand.Execute(pos.Lines[0]);
        Assert.Equal("10", pos.DiscountInput);
    }

    [Fact]
    public async Task Rabatt_ueber_der_Grenze_braucht_Freigabe_mit_Leitungs_PIN()
    {
        var manager = new QuickSwitchPerson("u-leitung", "Maria Leitner", StaffRole.Manager);
        var stub = Api()
            .On("GET /api/pos/settings", new PosSettingsDto(20m, false))
            .On($"GET /api/pos/approvers?locationId={SpaSample.LocationId}", new List<QuickSwitchPerson> { manager })
            .On($"PUT /api/pos/bills/{SpaSample.BillId}/lines/{SpaSample.TreatmentLineId}/discount", SpaSample.Bill(discount: 19.75m));
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);

        pos.EditDiscountCommand.Execute(pos.Lines[0]);
        pos.DiscountInput = "10";
        var withinLimit = pos.NeedsApproval;
        pos.DiscountInput = "25";
        for (var i = 0; i < 50 && pos.Approver is null; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        // Ohne PIN ist „Übernehmen“ aktiv; der Klick meldet den Fehler am Feld, setzt den Fokus dorthin und sendet nichts.
        var withoutPin = pos.ApplyDiscountCommand.CanExecute(null);
        await pos.ApplyDiscountCommand.ExecuteAsync(null);
        var pinProblem = (pos.ApprovalPinError, pos.FocusTarget, stub.Calls.Any(c => c.Route.EndsWith("/discount", StringComparison.Ordinal)));
        pos.ApprovalPin = "4711";
        Assert.Null(pos.ApprovalPinError);
        await pos.ApplyDiscountCommand.ExecuteAsync(null);

        Assert.False(withinLimit);
        Assert.True(pos.Approvers.Count == 1);
        Assert.Equal(manager, pos.Approver);
        Assert.True(withoutPin);
        Assert.Equal(("Bitte die PIN mit mindestens 4 Ziffern eintragen.", PosViewModel.ApprovalPinField, false), pinProblem);
        var body = stub.Calls.Single(c => c.Route.EndsWith("/discount", StringComparison.Ordinal)).Body!;
        Assert.Contains("\"approval\":{\"userId\":\"u-leitung\",\"pin\":\"4711\"}", body, StringComparison.Ordinal);
        Assert.Equal("", pos.ApprovalPin);
    }

    /// <summary>Betragsfelder melden jedes getippte Zeichen (Slice 130); die Freigebenden kommen trotzdem nur einmal vom Server.</summary>
    [Fact]
    public async Task Rabatt_ueber_der_Grenze_tippen_laedt_die_Freigebenden_nur_einmal()
    {
        var manager = new QuickSwitchPerson("u-leitung", "Maria Leitner", StaffRole.Manager);
        var slowAnswer = new TaskCompletionSource();
        var approversRoute = $"GET /api/pos/approvers?locationId={SpaSample.LocationId}";
        var stub = Api()
            .On("GET /api/pos/settings", new PosSettingsDto(20m, false))
            .On(approversRoute, new List<QuickSwitchPerson> { manager })
            .Hold(approversRoute, slowAnswer.Task);
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.EditDiscountCommand.Execute(pos.Lines[0]);

        pos.DiscountInput = "2";
        pos.DiscountInput = "25";
        pos.DiscountInput = "25,";
        pos.DiscountInput = "25,0";
        pos.DiscountInput = "25,00";
        slowAnswer.SetResult();
        for (var i = 0; i < 50 && pos.Approver is null; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(manager, pos.Approver);
        Assert.Single(stub.Calls, c => c.Route == approversRoute);
    }

    /// <summary>Gibt es am Standort niemanden, der freigeben darf, fragt das weitere Tippen nicht bei jedem Zeichen erneut nach.</summary>
    [Fact]
    public async Task Rabatt_ueber_der_Grenze_ohne_Freigebende_fragt_beim_Tippen_nur_einmal()
    {
        var approversRoute = $"GET /api/pos/approvers?locationId={SpaSample.LocationId}";
        var stub = Api()
            .On("GET /api/pos/settings", new PosSettingsDto(20m, false))
            .On(approversRoute, new List<QuickSwitchPerson>());
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.EditDiscountCommand.Execute(pos.Lines[0]);

        pos.DiscountInput = "25";
        for (var i = 0; i < 50 && !stub.Calls.Any(c => c.Route == approversRoute); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await Task.Delay(50, TestContext.Current.CancellationToken);
        pos.DiscountInput = "25,";
        pos.DiscountInput = "25,0";
        pos.DiscountInput = "25,00";
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Empty(pos.Approvers);
        Assert.Single(stub.Calls, c => c.Route == approversRoute);
    }

    [Fact]
    public async Task Barzahlungsrabatt_wird_angezeigt_und_nur_bei_reiner_Barzahlung_abgezogen()
    {
        var stub = Api().On("POST /api/pos/bills", SpaSample.Bill() with { CashDiscountPercent = 3m, CashDiscount = 4.16m });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);

        var cash = pos.Payments.First(p => p.Method == PaymentMethod.Cash);
        pos.FillRestCommand.Execute(cash);
        var filled = cash.Amount;
        var cashOnly = pos.CoverText;
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "10";
        cash.Amount = "124,64";
        var mixed = pos.CoverText;

        Assert.Equal("Bar 4,16 € günstiger (3 % Barzahlungsrabatt)", pos.CashDiscountText);
        Assert.Equal("134,64", filled);
        Assert.Equal("Alles gedeckt", cashOnly);
        Assert.Equal("Noch offen: 4,16 €", mixed);
    }

    [Fact]
    public async Task Gutschein_verkaufen_legt_eine_Rechnung_an_und_zeigt_den_Code_auf_dem_Beleg()
    {
        var stub = Api()
            .On("GET /api/treatments", SpaSample.Treatments.ToList())
            .On($"POST /api/pos/bills/{SpaSample.BillId}/lines", SpaSample.Bill(withArticle: false, voucher: 50m))
            .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", SpaSample.Receipt() with
            {
                IssuedVouchers = [new VoucherDto(Guid.NewGuid(), "GS-9Q2A-X1", VoucherKind.MultiPurpose, 50m, 50m, null, VoucherStatus.Active, null)],
            });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);

        // Ohne Betrag und ohne Behandlung sind die Knöpfe aktiv; der Klick meldet den Fehler am Feld, setzt den Fokus dorthin und sendet nichts.
        var canSellEmpty = pos.SellVoucherCommand.CanExecute(null);
        await pos.SellVoucherCommand.ExecuteAsync(null);
        var noValue = (pos.VoucherValueError, pos.FocusTarget);
        await pos.SellTreatmentVoucherCommand.ExecuteAsync(null);
        var noTreatment = (pos.VoucherTreatmentError, pos.FocusTarget);
        Assert.DoesNotContain(stub.Calls, c => c.Route.EndsWith("/lines", StringComparison.Ordinal));
        pos.VoucherValue = "50";
        Assert.Null(pos.VoucherValueError);
        await pos.SellVoucherCommand.ExecuteAsync(null);
        var lineBody = stub.Calls.Single(c => c.Route.EndsWith("/lines", StringComparison.Ordinal)).Body!;
        pos.VoucherTreatment = SpaSample.Treatments[2];
        await pos.SellTreatmentVoucherCommand.ExecuteAsync(null);
        var treatmentBody = stub.Calls.Last(c => c.Route.EndsWith("/lines", StringComparison.Ordinal)).Body!;
        var voucherLine = pos.Lines.Last();
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = Money.Input(pos.Bill!.Open);
        await pos.PayCommand.ExecuteAsync(null);

        Assert.True(canSellEmpty);
        Assert.Equal(("Bitte einen Betrag über 0 eintragen.", PosViewModel.VoucherValueField), noValue);
        Assert.Equal(("Bitte eine Behandlung wählen.", PosViewModel.VoucherTreatmentField), noTreatment);
        Assert.Equal(SpaSample.Treatments.Length, pos.Treatments.Count);
        Assert.Contains("\"voucherKind\":\"MultiPurpose\"", lineBody, StringComparison.Ordinal);
        Assert.Contains("\"unitPrice\":50", lineBody, StringComparison.Ordinal);
        Assert.Contains("\"voucherKind\":\"SinglePurpose\"", treatmentBody, StringComparison.Ordinal);
        Assert.Contains($"\"voucherTreatmentId\":\"{SpaSample.Treatments[2].Id}\"", treatmentBody, StringComparison.Ordinal);
        Assert.Contains("\"unitPrice\":null", treatmentBody, StringComparison.Ordinal);
        Assert.Equal("", pos.VoucherValue);
        Assert.Null(pos.VoucherTreatment);
        Assert.Equal("Wertgutschein", voucherLine.Description);
        Assert.False(voucherLine.CanDiscount);
        Assert.True(pos.Receipt!.HasVouchers);
        Assert.Equal(new ReceiptRow("Gutschein GS-9Q2A-X1", "50,00 €"), Assert.Single(pos.Receipt.Vouchers));
    }

    [Fact]
    public async Task Schweizer_Kasse_zeigt_Franken()
    {
        var register = SpaSample.Register with { Id = Guid.NewGuid(), Country = FiscalCountry.CH, Code = "ZH-1" };
        var stub = Api()
            .On("GET /api/pos/registers", new List<CashRegisterDto> { register })
            .On($"GET /api/pos/registers/{register.Id}/bills", new List<BillDto>())
            .On("POST /api/pos/bills", SpaSample.Bill() with { RegisterId = register.Id, Total = 1288.80m, Open = 1288.80m });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        var cash = pos.Payments.First(p => p.Method == PaymentMethod.Cash);
        pos.FillRestCommand.Execute(cash);

        Assert.Equal("CHF", pos.Currency);
        Assert.Equal("CHF 1’288.80", pos.TotalText);
        Assert.Equal("1288.80", cash.Amount);
        Assert.Equal("Alles gedeckt", pos.CoverText);
        Assert.Equal("CHF 1’234.50", Money.Format(1234.5m, "CHF"));
        Assert.Equal("CHF 1’235", Money.Whole(1234.5m, "CHF"));
        Assert.Equal("1.234,50 €", Money.Format(1234.5m, null));
    }

    [Fact]
    public async Task Rechnung_mit_Empfaenger_prueft_die_UID_und_haengt_den_Nachweis_an()
    {
        var receipt = SpaSample.LargeReceipt();
        var checkId = Guid.NewGuid();
        VatIdCheckDto Check(VatIdCheckStatus status) => new(checkId, "ATU87654321", "ATU12345678", status,
            status == VatIdCheckStatus.Valid ? "Beispiel Consulting GmbH" : null, status == VatIdCheckStatus.Valid ? "Ringstraße 1\n1010 Wien" : null,
            status == VatIdCheckStatus.Valid ? "WAPIAAAAX3RKnNxd" : null, null, SpaSample.At(11, 41), null);
        var stub = Api()
            .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", receipt)
            .On("POST /api/pos/vat-checks", Check(VatIdCheckStatus.Pending))
            .On($"GET /api/pos/vat-checks/{checkId}", Check(VatIdCheckStatus.Valid))
            .On($"POST /api/pos/receipts/{receipt.Id}/recipient", receipt with
            {
                Recipient = SpaSample.Recipient with { VatIdCheckId = checkId },
                RecipientVatCheck = new RecipientVatCheck(SpaSample.At(11, 41), VatIdCheckStatus.Valid, "Beispiel Consulting GmbH", "WAPIAAAAX3RKnNxd"),
            });
        var pos = new PosViewModel(stub.Client(), new SampleTime(), cardPoll: TimeSpan.Zero);
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "480";
        await pos.PayCommand.ExecuteAsync(null);

        var before = pos.Receipt!;
        var hint = before.InvoiceHint;
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        await pos.StartInvoiceCommand.ExecuteAsync(before);
        // Ohne Angaben sind „Empfänger übernehmen“ und „UID prüfen“ aktiv; der Klick meldet den Fehler am Feld, setzt den Fokus dorthin und sendet nichts.
        var canAddEmpty = pos.AddRecipientCommand.CanExecute(null);
        await pos.AddRecipientCommand.ExecuteAsync(null);
        var emptyRecipient = (pos.RecipientNameError, pos.RecipientStreetError, pos.RecipientPostalCodeError, pos.RecipientCityError, pos.FocusTarget);
        await pos.CheckVatIdCommand.ExecuteAsync(null);
        var emptyVatId = (pos.RecipientVatIdError, pos.FocusTarget);
        Assert.DoesNotContain(stub.Calls, c => c.Route.EndsWith("/recipient", StringComparison.Ordinal) || c.Route == "POST /api/pos/vat-checks");
        pos.RecipientVatId = "atu 87654321";
        Assert.Null(pos.RecipientVatIdError);
        await pos.CheckVatIdCommand.ExecuteAsync(null);
        var vatText = pos.VatCheckText;
        await pos.AddRecipientCommand.ExecuteAsync(null);
        var body = stub.Calls.Single(c => c.Route.EndsWith("/recipient", StringComparison.Ordinal)).Body!;

        Assert.True(before.CanAddRecipient);
        Assert.Equal("Über 400,00 €: Für ein Unternehmen braucht die Rechnung Name und Anschrift des Empfängers.", hint);
        Assert.True(canAddEmpty);
        Assert.Equal(("Bitte den Namen oder die Firma eintragen.", "Bitte Straße und Hausnummer eintragen.", "Bitte die PLZ eintragen.", "Bitte den Ort eintragen.", PosViewModel.RecipientNameField), emptyRecipient);
        Assert.Equal(("Bitte die UID-Nummer eintragen, mindestens 4 Zeichen.", PosViewModel.RecipientVatIdField), emptyVatId);
        Assert.Equal("ATU87654321", pos.RecipientVatId);
        Assert.Equal("Beispiel Consulting GmbH", pos.RecipientName);
        Assert.StartsWith("UID gültig: Beispiel Consulting GmbH · Abfrage WAPIAAAAX3RKnNxd", vatText, StringComparison.Ordinal);
        Assert.Contains($"\"vatIdCheckId\":\"{checkId}\"", body, StringComparison.Ordinal);
        Assert.Contains("\"vatId\":\"ATU87654321\"", body, StringComparison.Ordinal);
        Assert.False(pos.IsInvoicing);
        Assert.Equal("Rechnung Nr. 511495-1842", pos.Receipt!.Title);
        Assert.False(pos.Receipt.CanAddRecipient);
        Assert.Equal(["Beispiel Consulting GmbH", "Ringstraße 1", "1010 Wien", "UID ATU87654321"], pos.Receipt.RecipientLines);
        Assert.Equal(["UID geprüft am 19.10.2026 (VIES): gültig", "Abfragenummer: WAPIAAAAX3RKnNxd"], pos.Receipt.RecipientProofLines);
        Assert.False(pos.Receipt.VatIdUnverified);
        Assert.Equal(["FN 123456a, Handelsgericht Wien"], pos.Receipt.CompanyLines);
    }

    [Fact]
    public async Task Rechnung_belegt_ohne_gespeicherten_Empfaenger_die_Kundenanschrift_vor_und_das_Land_nur_wenn_es_vom_Land_der_Kasse_abweicht()
    {
        var receipt = SpaSample.LargeReceipt();
        var customer = new CustomerDto(SpaSample.Paying.CustomerId, "Markus", "Steiner", null, null, null, null,
            Address: new CustomerAddress("Hauptplatz 3", "8010", "Graz", "AT"));
        var stub = Api()
            .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", receipt)
            .On($"GET /api/customers/{customer.Id}", customer);
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "480";
        await pos.PayCommand.ExecuteAsync(null);

        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        var domestic = (pos.RecipientCountry, pos.RecipientCity);
        stub.On($"GET /api/customers/{customer.Id}", customer with { Address = new CustomerAddress("Rue du Lac 5", "1000", "Lausanne", "CH") });
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);

        Assert.Equal(("", "Graz"), domestic);
        Assert.Equal("Schweiz", pos.RecipientCountry);
    }

    [Fact]
    public Task Rechnung_Rueckkehr_des_Uebernehmens_von_Beleg_A_laesst_die_Erfassung_von_Beleg_B_offen() => ViewTests.Session.Dispatch(async () =>
    {
        var gate = new TaskCompletionSource();
        var stub = Api();
        var (pos, _, first, second) = await PaidLargeWithJournal(stub);
        stub.On($"POST /api/pos/receipts/{first.Id}/recipient", first with { Recipient = SpaSample.Recipient })
            .Hold($"POST /api/pos/receipts/{first.Id}/recipient", gate.Task);
        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Confirmed);
        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == first.Id);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
        pos.RecipientName = SpaSample.Recipient.Name;
        pos.SetRecipientAddress(SpaSample.Recipient.Address);

        var adding = pos.AddRecipientCommand.ExecuteAsync(null);
        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == second.Id);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
        // Das Wiederherstellen der Auswahl aus dem Belegwechsel läuft erst jetzt; der gewählte Beleg B bleibt trotzdem stehen.
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(second.Id, pos.SelectedReceiptItem?.Receipt.Id);
        gate.SetResult();
        await adding;

        Assert.True(pos.IsInvoicing);
        Assert.Equal("Beleg Nr. 1843", pos.InvoiceSubtitle);
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Rechnung_UID_Pruefung_nach_Abbrechen_und_neuer_Erfassung_gehoert_nicht_zum_neuen_Beleg()
    {
        var checkId = Guid.NewGuid();
        var gate = new TaskCompletionSource();
        var valid = new VatIdCheckDto(checkId, "ATU87654321", "ATU12345678", VatIdCheckStatus.Valid, "Alte GmbH", "Ringstraße 1\n1010 Wien", "X", null, SpaSample.At(11, 41), null);
        var stub = Api().On("POST /api/pos/vat-checks", valid).Hold("POST /api/pos/vat-checks", gate.Task);
        var (pos, _, first, second) = await PaidLargeWithJournal(stub);
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == first.Id);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
        pos.RecipientVatId = "ATU87654321";

        var check = pos.CheckVatIdCommand.ExecuteAsync(null);
        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == second.Id);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
        gate.SetResult();
        await check;

        Assert.Equal(("", ""), (pos.VatCheckText, pos.RecipientName));
    }

    [Fact]
    public async Task Rechnung_gescheiterte_UID_Pruefung_meldet_am_UID_Feld_und_nicht_als_Nicht_uebernommen()
    {
        var stub = Api().On("POST /api/pos/vat-checks", new { title = "Diese UID hat kein gültiges Format." }, System.Net.HttpStatusCode.BadRequest);
        var (pos, _, _, _) = await PaidLargeWithJournal(stub);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.RecipientVatId = "CHE-123.456.789";

        await pos.CheckVatIdCommand.ExecuteAsync(null);

        Assert.Equal(("Diese UID hat kein gültiges Format.", null, PosViewModel.RecipientVatIdField), (pos.RecipientVatIdError, pos.InvoiceError, pos.FocusTarget));
    }

    [Fact]
    public async Task Rechnung_belegt_den_gespeicherten_Empfaenger_der_Kundin_vor_und_merkt_eine_Aenderung()
    {
        var receipt = SpaSample.LargeReceipt();
        var customer = new CustomerDto(SpaSample.Paying.CustomerId, "Markus", "Steiner", null, null, null, null,
            new CustomerBilling("Steiner Bau GmbH", "Hauptplatz 3\n8010 Graz", "ATU11112222"));
        var stub = Api()
            .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", receipt)
            .On($"GET /api/customers/{customer.Id}", customer)
            .On($"PUT /api/customers/{customer.Id}/billing", customer)
            .On($"POST /api/pos/receipts/{receipt.Id}/recipient",
                receipt with { Recipient = new InvoiceRecipient("Steiner Bau GmbH", "Annenstraße 7\n8020 Graz", "ATU11112222") });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "480";
        await pos.PayCommand.ExecuteAsync(null);

        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        var prefilled = (pos.RecipientName, pos.RecipientAddress, pos.RecipientVatId);
        var remember = (pos.CanRememberRecipient, pos.RememberRecipient, pos.RememberRecipientText);
        pos.SetRecipientAddress("Annenstraße 7\n8020 Graz");
        await pos.AddRecipientCommand.ExecuteAsync(null);
        var saved = stub.Calls.Single(c => c.Route == $"PUT /api/customers/{customer.Id}/billing").Body!;

        Assert.Equal(("Steiner Bau GmbH", "Hauptplatz 3\n8010 Graz", "ATU11112222"), prefilled);
        Assert.Equal((true, true, "Bei Markus Steiner als Rechnungsempfänger merken"), remember);
        Assert.Equal(new CustomerBilling("Steiner Bau GmbH", "Annenstraße 7\n8020 Graz", "ATU11112222"),
            System.Text.Json.JsonSerializer.Deserialize<CustomerBilling>(saved, ApiClient.Json));
        Assert.Null(pos.Error);
        Assert.False(pos.CanRememberRecipient);
        Assert.Empty(pos.Receipt!.RecipientProofLines);
        Assert.True(pos.Receipt.VatIdUnverified);
    }

    [Fact]
    public async Task Rechnung_ohne_Merken_laesst_die_Kundenkarte_unveraendert()
    {
        var receipt = SpaSample.LargeReceipt();
        var customer = new CustomerDto(SpaSample.Paying.CustomerId, "Markus", "Steiner", null, null, null, null);
        var stub = Api()
            .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", receipt)
            .On($"GET /api/customers/{customer.Id}", customer)
            .On($"POST /api/pos/receipts/{receipt.Id}/recipient", receipt with { Recipient = SpaSample.Recipient });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "480";
        await pos.PayCommand.ExecuteAsync(null);

        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        var empty = pos.RecipientName;
        pos.RecipientName = SpaSample.Recipient.Name;
        pos.SetRecipientAddress(SpaSample.Recipient.Address);
        pos.RememberRecipient = false;
        await pos.AddRecipientCommand.ExecuteAsync(null);

        Assert.Equal("", empty);
        Assert.DoesNotContain(stub.Calls, c => c.Route.StartsWith("PUT ", StringComparison.Ordinal));
        Assert.Equal("Rechnung Nr. 511495-1842", pos.Receipt!.Title);
    }

    [Fact]
    public async Task Rechnung_gespeicherte_Anschrift_mit_Praefix_des_Inlands_laesst_das_Land_leer()
    {
        var customer = new CustomerDto(SpaSample.Paying.CustomerId, "Markus", "Steiner", null, null, null, null, new CustomerBilling("Steiner Bau GmbH", "Hauptplatz 3\nA-8010 Graz"));
        var stub = Api().On($"GET /api/customers/{customer.Id}", customer);
        var (pos, _, _, _) = await PaidLargeWithJournal(stub);

        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        var domestic = (pos.RecipientPostalCode, pos.RecipientCity, pos.RecipientCountry);
        stub.On($"GET /api/customers/{customer.Id}", customer with { Billing = new CustomerBilling("Lac SA", "Rue du Lac 5\nCH-1000 Lausanne") });
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);

        Assert.Equal(("8010", "Graz", ""), domestic);
        Assert.Equal("Schweiz", pos.RecipientCountry);
    }

    [Fact]
    public async Task Rechnung_UID_Pruefung_nach_Abbrechen_und_neuer_Erfassung_desselben_Belegs_gehoert_nicht_zur_neuen_Erfassung()
    {
        var gate = new TaskCompletionSource();
        var valid = new VatIdCheckDto(Guid.NewGuid(), "ATU87654321", "ATU12345678", VatIdCheckStatus.Valid, "Alte GmbH", "Ringstraße 1\n1010 Wien", "X", null, SpaSample.At(11, 41), null);
        var stub = Api().On("POST /api/pos/vat-checks", valid).Hold("POST /api/pos/vat-checks", gate.Task);
        var (pos, _, _, _) = await PaidLargeWithJournal(stub);
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.RecipientVatId = "ATU87654321";

        var check = pos.CheckVatIdCommand.ExecuteAsync(null);
        pos.CancelInvoiceCommand.Execute(null);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        gate.SetResult();
        await check;

        Assert.Equal(("", "", ""), (pos.VatCheckText, pos.RecipientName, pos.RecipientVatId));
    }

    [Fact]
    public async Task Rechnung_Rueckfrage_zeigt_das_Land_und_bei_ungeprueftem_UID_den_Hinweis_mit_Zurueck_und_pruefen()
    {
        var (pos, stub, _, _) = await PaidLargeWithJournal();
        var dialogs = new FakeDialogs();
        pos.Dialogs = dialogs;
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.RecipientName = "Lac SA";
        pos.SetRecipientAddress("Rue du Lac 5\n1000 Lausanne\nSchweiz");
        pos.RecipientVatId = "CHE-123.456.789";

        await pos.AddRecipientCommand.ExecuteAsync(null);
        var asked = dialogs.AssertRules().Asked.Single();

        Assert.Equal("Empfänger übernehmen?", asked.Title);
        Assert.EndsWith("Lac SA\nRue du Lac 5\n1000 Lausanne\nSchweiz\nUID CHE-123.456.789\n\nDie UID ist nicht geprüft.", asked.Message, StringComparison.Ordinal);
        Assert.Equal(("Trotzdem übernehmen", "Zurück und prüfen"), (asked.ConfirmText, asked.CancelText));
        Assert.Equal("CheckVatIdButton", pos.FocusTarget);
        Assert.True(pos.IsInvoicing);
        Assert.DoesNotContain(stub.Calls, c => c.Route.EndsWith("/recipient", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rechnung_Belegwechsel_mit_getippten_Eingaben_fragt_nach_und_bleibt_bei_Weiter_bearbeiten_beim_Beleg()
    {
        var (pos, _, first, second) = await PaidLargeWithJournal();
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Confirmed);
        pos.Dialogs = dialogs;
        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == first.Id);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
        pos.RecipientName = "Lac SA";

        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == second.Id);
        var kept = (pos.SelectedReceiptItem!.Receipt.Id, pos.IsInvoicing, pos.RecipientName);
        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == second.Id);

        Assert.Equal((first.Id, true, "Lac SA"), kept);
        Assert.Equal((second.Id, false), (pos.SelectedReceiptItem!.Receipt.Id, pos.IsInvoicing));
        dialogs.AssertRules();
        Assert.Equal(["Eingaben verwerfen?", "Eingaben verwerfen?"], dialogs.Asked.Select(a => a.Title));
        Assert.Equal(("Verwerfen", "Weiter bearbeiten"), (dialogs.Asked[0].ConfirmText, dialogs.Asked[0].CancelText));
    }

    [Fact]
    public async Task Rechnung_Abbrechen_und_Reiterwechsel_fragen_nur_bei_geaenderten_Eingaben_nach()
    {
        var (pos, _, _, _) = await PaidLargeWithJournal();
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Confirmed);
        pos.Dialogs = dialogs;
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.CancelInvoiceCommand.Execute(null);
        var untouchedClosed = (pos.IsInvoicing, dialogs.Asked.Count);

        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.RecipientName = "Lac SA";
        pos.CancelInvoiceCommand.Execute(null);
        await pos.ShowClosingCommand.ExecuteAsync(null);
        var kept = (pos.IsInvoicing, pos.IsCheckout);
        await pos.ShowClosingCommand.ExecuteAsync(null);

        Assert.Equal((false, 0), untouchedClosed);
        Assert.Equal((true, true), kept);
        Assert.Equal((false, true), (pos.IsInvoicing, pos.IsClosing));
        Assert.Equal(3, dialogs.Asked.Count);
    }

    [Fact]
    public async Task Rechnung_Beleg_schliessen_fragt_bei_geaenderten_Eingaben_nach()
    {
        var (pos, _, _, _) = await PaidLargeWithJournal();
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Confirmed);
        pos.Dialogs = dialogs;
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.RecipientName = "Lac SA";

        await pos.CloseReceiptCommand.ExecuteAsync(null);
        var kept = (pos.Receipt is not null, pos.IsInvoicing, pos.RecipientName);
        await pos.CloseReceiptCommand.ExecuteAsync(null);

        Assert.Equal((true, true, "Lac SA"), kept);
        Assert.Null(pos.Receipt);
        Assert.False(pos.IsInvoicing);
    }

    [Fact]
    public async Task Rechnung_Tag_davor_und_Tag_danach_fragen_bei_geaenderten_Eingaben_nach()
    {
        var stub = Api();
        var (pos, _, first, second) = await PaidLargeWithJournal(stub);
        stub.On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-18", new List<ReceiptDto> { first, second });
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Confirmed);
        pos.Dialogs = dialogs;
        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == first.Id);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
        pos.RecipientName = "Lac SA";

        await pos.ShowPreviousReceiptDayCommand.ExecuteAsync(null);
        var keptBack = (pos.ReceiptDaysBack, pos.IsInvoicing, pos.RecipientName);
        await pos.ShowPreviousReceiptDayCommand.ExecuteAsync(null);
        var wentBack = (pos.ReceiptDaysBack, pos.IsInvoicing);

        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == first.Id);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
        pos.RecipientName = "Lac SA";
        await pos.ShowNextReceiptDayCommand.ExecuteAsync(null);
        var keptForward = (pos.ReceiptDaysBack, pos.IsInvoicing);
        await pos.ShowNextReceiptDayCommand.ExecuteAsync(null);

        Assert.Equal((0, true, "Lac SA"), keptBack);
        Assert.Equal((1, false), wentBack);
        Assert.Equal((1, true), keptForward);
        Assert.Equal((0, false), (pos.ReceiptDaysBack, pos.IsInvoicing));
        Assert.Equal(4, dialogs.Asked.Count);
    }

    [Fact]
    public async Task Rechnung_Wege_von_aussen_fragen_nach_und_bleiben_bei_Weiter_bearbeiten_beim_Beleg()
    {
        var first = SpaSample.LargeReceipt();
        var stub = Api().On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", first);
        var shell = new ShellViewModel(stub.Client(), TestData.Owner(), null, new SampleTime(), new ThemeController(new MemorySettingsStore()), "Test", () => Task.CompletedTask);
        var pos = shell.Pos;
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Confirmed);
        pos.Dialogs = dialogs;
        await shell.CheckoutAsync(SpaSample.Paying);
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "480";
        await pos.PayCommand.ExecuteAsync(null);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.RecipientName = "Lac SA";

        await shell.ShowReceiptAsync(first.Id, first.IssuedAt);
        var afterReceiptJump = (pos.Mode, pos.IsInvoicing, pos.RecipientName);
        await shell.CheckoutAsync(SpaSample.Paying);
        var afterCheckout = (pos.Receipt is not null, pos.IsInvoicing);
        await shell.CheckoutAsync(SpaSample.Paying);

        Assert.Equal((PosMode.Checkout, true, "Lac SA"), afterReceiptJump);
        Assert.Equal((true, true), afterCheckout);
        Assert.False(pos.IsInvoicing);
        Assert.Equal(3, dialogs.Asked.Count);
    }

    [Fact]
    public async Task Rechnung_Eingabe_vor_dem_Laden_der_Kundin_wird_nicht_ueberschrieben()
    {
        var gate = new TaskCompletionSource();
        var stub = Api();
        var customer = new CustomerDto(SpaSample.Paying.CustomerId, "Markus", "Steiner", null, null, null, null, new CustomerBilling("Steiner Bau GmbH", "Hauptplatz 3\nA-8010 Graz", "ATU11112222"));
        var (pos, _, _, _) = await PaidLargeWithJournal(stub);
        stub.On($"GET /api/customers/{customer.Id}", customer).Hold($"GET /api/customers/{customer.Id}", gate.Task);
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);

        var starting = pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.RecipientVatId = "ATU87654321";
        gate.SetResult();
        await starting;
        var typed = (pos.RecipientName, pos.RecipientVatId);
        pos.CancelInvoiceCommand.Execute(null);

        Assert.Equal(("", "ATU87654321"), typed);
        Assert.False(pos.IsInvoicing);
    }

    [Fact]
    public async Task Rechnung_Rueckkehr_des_Uebernehmens_schliesst_die_neue_Erfassung_desselben_Belegs()
    {
        var gate = new TaskCompletionSource();
        var stub = Api();
        var (pos, _, first, _) = await PaidLargeWithJournal(stub);
        stub.On($"POST /api/pos/receipts/{first.Id}/recipient", first with { Recipient = SpaSample.Recipient })
            .Hold($"POST /api/pos/receipts/{first.Id}/recipient", gate.Task);
        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Confirmed);
        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == first.Id);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
        pos.RecipientName = SpaSample.Recipient.Name;
        pos.SetRecipientAddress(SpaSample.Recipient.Address);

        var adding = pos.AddRecipientCommand.ExecuteAsync(null);
        pos.CancelInvoiceCommand.Execute(null);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
        gate.SetResult();
        await adding;

        Assert.False(pos.IsInvoicing);
    }

    private static async Task<(PosViewModel Pos, StubApi Stub, ReceiptDto First, ReceiptDto Second)> PaidLargeWithJournal(StubApi? stub = null, TimeSpan? cardPoll = null)
    {
        var first = SpaSample.LargeReceipt();
        var second = first with { Id = Guid.NewGuid(), Number = 1843 };
        stub ??= Api();
        stub.On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", first)
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-19", new List<ReceiptDto> { first, second });
        var pos = new PosViewModel(stub.Client(), new SampleTime(), cardPoll: cardPoll ?? TimeSpan.Zero);
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "480";
        await pos.PayCommand.ExecuteAsync(null);
        return (pos, stub, first, second);
    }

    [Fact]
    public async Task Rechnung_Erfassung_endet_mit_ihrem_Beleg_beim_Schliessen_beim_Belegwechsel_und_beim_Reiterwechsel()
    {
        var (pos, _, first, second) = await PaidLargeWithJournal();

        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.CloseReceiptCommand.Execute(null);
        var afterClose = pos.IsInvoicing;

        await pos.ShowReceiptsCommand.ExecuteAsync(null);
        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == first.Id);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
        var openForFirst = pos.IsInvoicing;
        pos.SelectedReceiptItem = pos.Receipts.First(i => i.Receipt.Id == second.Id);
        var afterSwitch = pos.IsInvoicing;

        await pos.StartInvoiceCommand.ExecuteAsync(pos.SelectedReceipt);
        var openForSecond = pos.IsInvoicing;
        pos.ShowClosingCommand.Execute(null);
        var afterTab = pos.IsInvoicing;

        Assert.False(afterClose);
        Assert.True(openForFirst);
        Assert.False(afterSwitch);
        Assert.True(openForSecond);
        Assert.False(afterTab);
    }

    [Fact]
    public async Task Rechnung_Abbrechen_beendet_die_laufende_UID_Pruefung_und_leert_ihren_Text()
    {
        var checkId = Guid.NewGuid();
        VatIdCheckDto Pending() => new(checkId, "ATU87654321", "ATU12345678", VatIdCheckStatus.Pending, null, null, null, null, SpaSample.At(11, 41), null);
        var gate = new TaskCompletionSource();
        var stub = Api()
            .On("POST /api/pos/vat-checks", Pending())
            .On($"GET /api/pos/vat-checks/{checkId}", Pending())
            .Hold($"GET /api/pos/vat-checks/{checkId}", gate.Task);
        var (pos, _, _, _) = await PaidLargeWithJournal(stub);
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.RecipientVatId = "ATU87654321";

        var check = pos.CheckVatIdCommand.ExecuteAsync(null);
        var running = pos.VatCheckText;
        pos.CancelInvoiceCommand.Execute(null);
        var afterCancel = pos.VatCheckText;
        gate.SetResult();
        await check;

        Assert.Equal("UID wird geprüft …", running);
        Assert.Equal("", afterCancel);
        Assert.Equal("", pos.VatCheckText);
    }

    [Fact]
    public async Task Rechnung_Uebernehmen_fragt_zuerst_Zurueck_sendet_nichts_und_Uebernehmen_sendet_einmal_dann_steht_Rechnung_drucken_bereit()
    {
        var (pos, stub, printer, receipt) = await PaidReceipt(true, SpaSample.LargeReceipt());
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Confirmed);
        pos.Dialogs = dialogs;
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        var subtitle = pos.InvoiceSubtitle;
        pos.RecipientName = SpaSample.Recipient.Name;
        pos.SetRecipientAddress(SpaSample.Recipient.Address);
        pos.RecipientVatId = "ATU87654321";
        pos.RememberRecipient = false;

        await pos.AddRecipientCommand.ExecuteAsync(null);
        var afterBack = (pos.IsInvoicing, pos.RecipientName, pos.RecipientAddress, pos.RecipientVatId, stub.Calls.Count(c => c.Route.EndsWith("/recipient", StringComparison.Ordinal)));
        await pos.AddRecipientCommand.ExecuteAsync(null);
        await pos.PrintInvoiceCommand.ExecuteAsync(pos.Receipt);

        dialogs.AssertRules();
        var asked = dialogs.Asked[0];
        Assert.Equal(("Empfänger übernehmen?", "Trotzdem übernehmen", "Zurück und prüfen", false), (asked.Title, asked.ConfirmText, asked.CancelText, asked.IsDestructive));
        Assert.True(asked.FocusCancel);
        Assert.Contains($"{SpaSample.Recipient.Name}\n", asked.Message, StringComparison.Ordinal);
        Assert.EndsWith("UID ATU87654321\n\nDie UID ist nicht geprüft.", asked.Message, StringComparison.Ordinal);
        Assert.Contains("nicht mehr ändern", asked.Message, StringComparison.Ordinal);
        Assert.Equal("Beleg Nr. 1842", subtitle);
        Assert.Equal((true, SpaSample.Recipient.Name, SpaSample.Recipient.Address, "ATU87654321", 0), afterBack);
        Assert.Equal(1, stub.Calls.Count(c => c.Route == $"POST /api/pos/receipts/{receipt.Id}/recipient"));
        Assert.Equal($"Rechnung Nr. 511495-1842 ausgestellt an {SpaSample.Recipient.Name}.", pos.Receipt!.InvoiceNotice);
        Assert.Single(printer.Printed);
    }

    [Fact]
    public async Task Rechnung_Serverfehler_beim_Uebernehmen_steht_in_der_Leiste_und_die_Eingaben_bleiben()
    {
        var (pos, stub, first, _) = await PaidLargeWithJournal();
        stub.On($"POST /api/pos/receipts/{first.Id}/recipient", new { title = "Zu diesem Beleg gibt es schon einen Empfänger." }, System.Net.HttpStatusCode.Conflict);
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.RecipientName = SpaSample.Recipient.Name;
        pos.SetRecipientAddress(SpaSample.Recipient.Address);

        await pos.AddRecipientCommand.ExecuteAsync(null);

        Assert.Equal("Zu diesem Beleg gibt es schon einen Empfänger.", pos.InvoiceError);
        Assert.True(pos.HasInvoiceError);
        Assert.True(pos.IsInvoicing);
        Assert.Null(pos.Error);
        Assert.Equal(SpaSample.Recipient.Name, pos.RecipientName);
    }

    [Fact]
    public async Task Trinkgeld_Given_Karte_150_bei_138_80_When_Ueberschuss_als_Trinkgeld_Then_geht_11_20_als_Trinkgeld_an_den_Server()
    {
        // Given eine Rechnung über 138,80 und 150,00 mit Karte: zu viel, der Knopf für den Überschuss erscheint
        var stub = Api();
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        var card = pos.Payments.First(p => p.Method == PaymentMethod.Card);
        card.Amount = "150";
        Assert.False(pos.CanPay);
        Assert.True(pos.HasNonCashSurplus);
        Assert.Equal("Zu viel: 11,20 € über dem offenen Betrag", pos.CoverText);

        // When der Überschuss als Trinkgeld eingetragen wird
        pos.TipFromSurplusCommand.Execute(null);

        // Then steht das Trinkgeld im Feld, alles ist gedeckt, und der Server bekommt es eigens
        Assert.Equal("11,20", pos.TipText);
        Assert.False(pos.HasNonCashSurplus);
        Assert.Equal("Alles gedeckt, davon 11,20 € Trinkgeld", pos.CoverText);
        Assert.Equal("", pos.ChangeText);
        Assert.True(pos.CanPay);
        await pos.PayCommand.ExecuteAsync(null);
        var body = stub.Calls.Single(c => c.Route.EndsWith("/checkout", StringComparison.Ordinal)).Body!;
        Assert.Contains("\"tip\":11.20", body, StringComparison.Ordinal);
        Assert.Equal("", pos.TipText);
    }

    [Fact]
    public async Task Trinkgeld_Given_5_00_eingetragen_When_Rest_und_bar_Then_rechnen_Rest_und_Rueckgeld_mit_dem_Trinkgeld()
    {
        var stub = Api();
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);

        pos.TipText = "5";
        var cash = pos.Payments.First(p => p.Method == PaymentMethod.Cash);
        pos.FillRestCommand.Execute(cash);
        Assert.Equal("143,80", cash.Amount);
        cash.Amount = "150";
        Assert.Equal("Rückgeld: 6,20 €", pos.ChangeText);
        Assert.True(pos.CanPay);

        pos.TipText = "abc";
        Assert.Equal("Betrag nicht lesbar", pos.CoverText);
        Assert.False(pos.CanPay);
    }

    [Fact]
    public void Trinkgeld_steht_auf_dem_Beleg_vor_den_Zahlungen_und_im_Tagesbericht_nach_den_Zahlarten()
    {
        var receipt = new ReceiptViewModel(SpaSample.Receipt() with { Tip = 8m }, TimeZoneInfo.Utc, FiscalCountry.AT);

        Assert.Equal(new ReceiptRow("Trinkgeld (kein Umsatz)", "8,00 €"), receipt.Payments[0]);
        Assert.Equal(3, receipt.Payments.Count);
        Assert.Equal(2, new ReceiptViewModel(SpaSample.Receipt(), TimeZoneInfo.Utc, FiscalCountry.AT).Payments.Count);
    }

    [Fact]
    public async Task Karte_ueber_dem_offenen_Betrag_geht_nicht()
    {
        var pos = new PosViewModel(Api().Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "200";
        Assert.False(pos.CanPay);
    }

    [Fact]
    public async Task Ohne_Kasse_eine_verstaendliche_Meldung()
    {
        var pos = new PosViewModel(new StubApi()
            .On("GET /api/locations", new List<LocationDto>())
            .On("GET /api/pos/articles", new List<ArticleDto>())
            .On("GET /api/pos/registers", new List<CashRegisterDto>()).Client(), new SampleTime());
        await pos.InitializeAsync();
        Assert.Contains("keine Kassa", pos.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Kassen_einer_anderen_Stelle_stehen_nicht_zur_Wahl()
    {
        var elsewhere = SpaSample.Register with { Id = Guid.NewGuid(), Code = "SERVER-1", OtherSite = true };
        var pos = new PosViewModel(new StubApi()
            .On("GET /api/locations", new List<LocationDto>())
            .On("GET /api/pos/articles", new List<ArticleDto>())
            .On("GET /api/pos/registers", new List<CashRegisterDto> { elsewhere }).Client(), new SampleTime());
        await pos.InitializeAsync();
        Assert.Empty(pos.Registers);
        Assert.Contains("an einer anderen Stelle", pos.Error, StringComparison.Ordinal);
    }

    private static readonly PaymentTerminalDto Terminal = new(Guid.NewGuid(), SpaSample.LocationId, "Empfang", TerminalProvider.Local, "192.168.1.50", true);

    private static CardPaymentDto Card(CardPaymentStatus status) => new(CardId, SpaSample.BillId, Terminal.Id, 138.80m, "EUR", status, null,
        status == CardPaymentStatus.Approved ? "Mastercard" : null, status == CardPaymentStatus.Approved ? "•••• 4711" : null, null, "42", null,
        SpaSample.At(11, 40), null);

    private static readonly Guid CardId = Guid.NewGuid();

    private sealed class FakePrinter : IReceiptPrinter
    {
        public List<(string Address, byte[] Data)> Printed { get; } = [];

        public string? Address { get; set; }

        public Task<string?> PrintAsync(byte[] escPos, CancellationToken ct)
        {
            Printed.Add((Address!, escPos));
            return Task.FromResult<string?>(null);
        }
    }

    [Fact]
    public async Task Karte_am_Terminal_genehmigt_dann_kassiert_und_gedruckt()
    {
        var receipt = SpaSample.Receipt();
        var stub = Api()
            .On($"GET /api/pos/terminals?locationId={SpaSample.LocationId}", new List<PaymentTerminalDto> { Terminal })
            .On($"POST /api/pos/bills/{SpaSample.BillId}/card-payments", Card(CardPaymentStatus.Pending))
            .On($"GET /api/pos/card-payments/{CardId}", Card(CardPaymentStatus.Approved))
            .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", receipt)
            .OnBytes($"GET /api/pos/receipts/{receipt.Id}/print?format=EscPos&width=48", [0x1B, 0x40]);
        var settings = new MemorySettingsStore();
        settings.Save(new DesktopSettings(PrinterAddress: "192.168.1.60", PrinterWidth: 48));
        var printer = new FakePrinter();
        var pos = new PosViewModel(stub.Client(), new SampleTime(), settings, a => { printer.Address = a; return printer; }, TimeSpan.FromMilliseconds(1));
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        var card = pos.Payments.First(p => p.IsCard);
        Assert.True(card.ShowTerminalButton);
        await pos.StartCardPaymentCommand.ExecuteAsync(card);

        Assert.Equal("138,80", card.Amount);
        Assert.True(card.IsApproved);
        Assert.True(card.IsLocked);
        // Geschützte Leerzeichen vor dem Punkt und vor der Kartennummer: der Umbruch fällt nie vor den Punkt.
        Assert.Equal("Genehmigt\u00A0· Mastercard\u00A0•••• 4711", card.TerminalText);
        Assert.True(pos.CanPay);

        // Genehmigtes Geld am Terminal: Rechnung lässt sich nicht verwerfen.
        await pos.DiscardBillCommand.ExecuteAsync(null);
        Assert.True(pos.HasBill);
        Assert.Contains("am Terminal stornieren", pos.Error, StringComparison.Ordinal);

        await pos.PayCommand.ExecuteAsync(null);
        var body = stub.Calls.Single(c => c.Route.EndsWith("/checkout", StringComparison.Ordinal)).Body!;
        Assert.Contains(CardId.ToString(), body, StringComparison.Ordinal);
        Assert.Equal("192.168.1.60", printer.Printed.Single().Address);
        Assert.Equal("Beleg gedruckt.", pos.PrintText);
    }

    // Gegenlesung K2 (T-490): Ein unlesbarer Betrag galt als 0 und damit als „der ganze Rest“; das Terminal bekam 138,80 statt 12,50.
    [Fact]
    public async Task Terminal_Sofortueberweisung_und_Rest_nehmen_bei_unlesbarem_Betrag_nie_den_ganzen_Rest()
    {
        var stub = Api()
            .On($"GET /api/pos/terminals?locationId={SpaSample.LocationId}", new List<PaymentTerminalDto> { Terminal })
            .On($"POST /api/pos/bills/{SpaSample.BillId}/card-payments", Card(CardPaymentStatus.Pending))
            .On($"GET /api/pos/card-payments/{CardId}", Card(CardPaymentStatus.Approved));
        var pos = new PosViewModel(stub.Client(), new SampleTime(), new MemorySettingsStore(), _ => new FakePrinter(), TimeSpan.FromMilliseconds(1));
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        var card = Entry(pos, PaymentMethod.Card);
        var cash = Entry(pos, PaymentMethod.Cash);
        var transfer = Entry(pos, PaymentMethod.InstantTransfer);

        // Unlesbar in der eigenen Zeile: nichts geht ans Terminal, der Text bleibt stehen.
        card.Amount = "12'50";
        await pos.StartCardPaymentCommand.ExecuteAsync(card);
        var ownRow = (card.Amount, pos.Error);
        // Unlesbar in einer anderen Zeile, die eigene ist leer: Der Rest lässt sich nicht bestimmen.
        card.Amount = "";
        cash.Amount = "CHF 12,50";
        await pos.StartCardPaymentCommand.ExecuteAsync(card);
        var terminalError = pos.Error;
        await pos.ShowTransferCommand.ExecuteAsync(transfer);
        var transferError = pos.Error;
        pos.FillRestCommand.Execute(card);

        Assert.False(string.IsNullOrEmpty(pos.CoverText));
        Assert.Equal(("12'50", pos.CoverText), ownRow);
        Assert.Equal((pos.CoverText, pos.CoverText, pos.CoverText), (terminalError, transferError, pos.Error));
        Assert.Equal(("", ""), (card.Amount, transfer.Amount));
        Assert.DoesNotContain(stub.Calls, c => c.Route.Contains("card-payments", StringComparison.Ordinal) || c.Route.Contains("instant-transfer", StringComparison.Ordinal));

        // Eine leere Zeile heißt weiter „der Rest“.
        cash.Amount = "38,80";
        pos.FillRestCommand.Execute(card);
        Assert.Equal("100,00", card.Amount);
    }

    // Gegenlesung K2 (T-490): Was das Feld rot zeigt, las die Kassa trotzdem („CHF 200.00“ als 200, „1.5“ als 1,5 Prozent) und sendete es.
    [Fact]
    public async Task Ein_Betrag_den_das_Feld_ablehnt_wird_nicht_gesendet_Kassenbewegung_Wertgutschein_Prozentrabatt()
    {
        var stub = Api()
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", Report())
            .On($"POST /api/pos/registers/{SpaSample.Register.Id}/cash-movements", new CashMovementDto(Guid.NewGuid(), CashMovementKind.Deposit, 200m, "Bank", SpaSample.At(11)))
            .On($"POST /api/pos/bills/{SpaSample.BillId}/lines", SpaSample.Bill(withArticle: false, voucher: 50m))
            .On($"PUT /api/pos/bills/{SpaSample.BillId}/lines/{SpaSample.TreatmentLineId}/discount", SpaSample.Bill(discount: 15m));
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReportAsync();
        await pos.AddAppointmentAsync(SpaSample.Paying);

        pos.MovementAmount = "CHF 200.00";
        pos.MovementReason = "Bank";
        await pos.AddMovementCommand.ExecuteAsync(null);
        pos.VoucherValue = "CHF 200.00";
        await pos.SellVoucherCommand.ExecuteAsync(null);
        pos.EditDiscountCommand.Execute(pos.Lines[0]);
        pos.DiscountInput = "1.5";
        await pos.ApplyDiscountCommand.ExecuteAsync(null);

        Assert.DoesNotContain(stub.Calls, c => c.Route.EndsWith("/cash-movements", StringComparison.Ordinal)
            || c.Route.EndsWith("/lines", StringComparison.Ordinal) || c.Route.EndsWith("/discount", StringComparison.Ordinal));
        Assert.NotNull(pos.MovementAmountError);
        Assert.NotNull(pos.VoucherValueError);
        Assert.NotNull(pos.DiscountInputError);
    }

    // Gegenlesung K3 (T-490): „1%5“ las die Kassa als 15 % und sendete es, obwohl das Feld rot war.
    [Fact]
    public async Task Prozentrabatt_mit_Prozentzeichen_mitten_in_der_Zahl_sendet_nichts()
    {
        var stub = Api().On($"PUT /api/pos/bills/{SpaSample.BillId}/lines/{SpaSample.TreatmentLineId}/discount", SpaSample.Bill(discount: 15m));
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);

        pos.EditDiscountCommand.Execute(pos.Lines[0]);
        pos.DiscountInput = "1%5";
        await pos.ApplyDiscountCommand.ExecuteAsync(null);

        Assert.NotNull(pos.DiscountInputError);
        Assert.DoesNotContain(stub.Calls, c => c.Route.EndsWith("/discount", StringComparison.Ordinal));
    }

    // Gegenlesung K3 (T-490): Die Meldung blieb stehen, auch wenn nach der Korrektur „Alles gedeckt“ galt.
    [Fact]
    public async Task Die_Meldung_Betrag_nicht_lesbar_verschwindet_sobald_alle_Betraege_wieder_lesbar_sind()
    {
        var pos = new PosViewModel(Api().Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        var cash = Entry(pos, PaymentMethod.Cash);

        cash.Amount = "12'50";
        pos.FillRestCommand.Execute(Entry(pos, PaymentMethod.Card));
        var whileUnreadable = pos.Error;
        cash.Amount = "138,80";

        Assert.False(string.IsNullOrEmpty(whileUnreadable));
        Assert.Null(pos.Error);
        Assert.True(pos.CanPay);
    }

    private static async Task<(PosViewModel Pos, StubApi Stub, FakePrinter Printer, ReceiptDto Receipt)> PaidReceipt(bool withPrinter, ReceiptDto receipt)
    {
        var stub = Api()
            .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", receipt)
            .On($"POST /api/pos/receipts/{receipt.Id}/recipient", receipt with { Recipient = SpaSample.Recipient })
            .OnBytes($"GET /api/pos/receipts/{receipt.Id}/print?format=EscPos&width=48", [0x1B, 0x40]);
        var settings = new MemorySettingsStore();
        settings.Save(new DesktopSettings(PrinterAddress: withPrinter ? "192.168.1.60" : null, PrinterWidth: 48, PrintAutomatically: false));
        var printer = new FakePrinter();
        var pos = new PosViewModel(stub.Client(), new SampleTime(), settings, a => { printer.Address = a; return printer; });
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = receipt.Total.ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("de-AT"));
        await pos.PayCommand.ExecuteAsync(null);
        return (pos, stub, printer, receipt);
    }

    [Fact]
    public async Task Die_Druckmeldung_verschwindet_wenn_ein_anderer_Beleg_gezeigt_wird()
    {
        var (pos, _, _, receipt) = await PaidReceipt(true, SpaSample.Receipt());
        await pos.PrintReceiptCommand.ExecuteAsync(pos.Receipt);
        Assert.Equal("Beleg gedruckt.", pos.PrintText);

        pos.SelectedReceiptItem = new ReceiptListItem("Nr. 1", "10:15", "1,00 €", "Bar", false, false, receipt);
        Assert.Equal("Beleg gedruckt.", pos.PrintText);
        pos.SelectedReceiptItem = new ReceiptListItem("Nr. 2", "10:20", "1,00 €", "Bar", false, false, receipt with { Id = Guid.NewGuid() });
        Assert.Null(pos.PrintText);

        // Unter „Kassieren“ steht noch der erste Beleg: die Meldung des Belegs aus der Liste geht nicht mit.
        await pos.PrintReceiptCommand.ExecuteAsync(pos.SelectedReceipt);
        Assert.NotNull(pos.PrintText);
        pos.Mode = PosMode.Receipts;
        Assert.NotNull(pos.PrintText);
        pos.Mode = PosMode.Checkout;
        Assert.Null(pos.PrintText);
    }

    [Fact]
    public async Task Nachdruck_aus_der_Belegliste_fordert_den_Bon_mit_Vermerk_Kopie_an()
    {
        var (pos, stub, printer, receipt) = await PaidReceipt(true, SpaSample.Receipt());
        stub.OnBytes($"GET /api/pos/receipts/{receipt.Id}/print?format=EscPos&width=48&copy=true", [0x1B, 0x40, 0x4B]);

        await pos.PrintReceiptCommand.ExecuteAsync(pos.ReceiptFor(receipt, copy: true));

        Assert.Equal([0x1B, 0x40, 0x4B], printer.Printed.Single().Data);
        Assert.Equal("Beleg gedruckt.", pos.PrintText);
    }

    [Fact]
    public async Task Drucken_Given_bezahlter_Beleg_und_Drucker_When_Drucken_gewaehlt_Then_geht_der_Beleg_an_192_168_1_60()
    {
        var (pos, _, printer, _) = await PaidReceipt(true, SpaSample.Receipt());

        await pos.PrintReceiptCommand.ExecuteAsync(pos.Receipt);

        Assert.Equal("192.168.1.60", printer.Printed.Single().Address);
        Assert.Equal("Beleg gedruckt.", pos.PrintText);
    }

    [Fact]
    public async Task Drucken_Given_Empfaenger_erfasst_When_Drucken_gewaehlt_Then_wird_nach_dem_Empfaenger_derselbe_Beleg_gedruckt()
    {
        var (pos, stub, printer, receipt) = await PaidReceipt(true, SpaSample.LargeReceipt());
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.RecipientName = SpaSample.Recipient.Name;
        pos.SetRecipientAddress(SpaSample.Recipient.Address);
        pos.RememberRecipient = false;
        await pos.AddRecipientCommand.ExecuteAsync(null);

        await pos.PrintReceiptCommand.ExecuteAsync(pos.Receipt);

        var routes = stub.Calls.Select(c => c.Route).ToList();
        var recipient = routes.IndexOf($"POST /api/pos/receipts/{receipt.Id}/recipient");
        var print = routes.IndexOf($"GET /api/pos/receipts/{receipt.Id}/print?format=EscPos&width=48");
        Assert.True(recipient >= 0 && print > recipient);
        Assert.Single(printer.Printed);
    }

    [Fact]
    public async Task Drucken_Given_kein_Drucker_When_Drucken_gewaehlt_Then_wird_nichts_abgerufen_und_PrintText_bleibt_leer()
    {
        var (pos, stub, printer, _) = await PaidReceipt(false, SpaSample.Receipt());

        await pos.PrintReceiptCommand.ExecuteAsync(pos.Receipt);

        Assert.Empty(printer.Printed);
        Assert.DoesNotContain(stub.Calls, c => c.Route.Contains("/print", StringComparison.Ordinal));
        Assert.Null(pos.PrintText);
    }

    [Fact]
    public async Task Abgelehnte_Karte_gibt_den_Betrag_frei()
    {
        var stub = Api()
            .On($"GET /api/pos/terminals?locationId={SpaSample.LocationId}", new List<PaymentTerminalDto> { Terminal })
            .On($"POST /api/pos/bills/{SpaSample.BillId}/card-payments", Card(CardPaymentStatus.Pending))
            .On($"GET /api/pos/card-payments/{CardId}", Card(CardPaymentStatus.Declined) with { Message = "Falsche PIN" });
        var pos = new PosViewModel(stub.Client(), new SampleTime(), cardPoll: TimeSpan.FromMilliseconds(1));
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        var card = pos.Payments.First(p => p.IsCard);
        await pos.StartCardPaymentCommand.ExecuteAsync(card);
        Assert.Equal("", card.Amount);
        Assert.False(card.IsLocked);
        Assert.Equal("Nicht genehmigt: Falsche PIN", card.TerminalText);
        Assert.False(pos.CanPay);
    }

    private static ReceiptDto VoidReceipt(ReceiptDto original) => original with
    {
        Id = Guid.NewGuid(),
        Number = original.Number + 1,
        Kind = ReceiptKind.Void,
        Total = -original.Total,
        Change = 0,
        VoidsReceiptId = original.Id,
        VoidReason = "Falsche Behandlung",
    };

    [Fact]
    public async Task Beleg_stornieren_mit_Grund()
    {
        var original = SpaSample.Receipt();
        var storno = VoidReceipt(original);
        var stub = Api()
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-19", new List<ReceiptDto> { original })
            .On($"POST /api/pos/receipts/{original.Id}/void", storno);
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReceiptsAsync();

        Assert.Equal("Nr. 1842", pos.Receipts.Single().Number);
        Assert.True(pos.SelectedReceipt!.CanVoid);
        // Ohne Grund ist „Stornieren“ aktiv; der Klick meldet den Fehler am Feld, setzt den Fokus dorthin und fragt und sendet nichts.
        Assert.True(pos.VoidReceiptCommand.CanExecute(null));
        await pos.AskVoidReceiptCommand.ExecuteAsync(null);
        Assert.Equal("Bitte einen Grund mit mindestens 3 Zeichen eintragen.", pos.VoidReasonError);
        Assert.Equal(PosViewModel.VoidReasonField, pos.FocusTarget);
        Assert.DoesNotContain(stub.Calls, c => c.Route.EndsWith("/void", StringComparison.Ordinal));
        pos.VoidReasonInput = "Falsche Behandlung";
        Assert.Null(pos.VoidReasonError);
        Assert.True(pos.VoidReceiptCommand.CanExecute(null));

        stub.On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-19",
            new List<ReceiptDto> { storno, original with { VoidedByReceiptId = storno.Id } });
        // Stornieren fragt zuerst nach (Rückfragedialog): „Abbrechen“ storniert nichts, „Stornieren“ legt den Stornobeleg an.
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Confirmed);
        pos.Dialogs = dialogs;
        await pos.AskVoidReceiptCommand.ExecuteAsync(null);
        Assert.DoesNotContain(stub.Calls, c => c.Route.EndsWith("/void", StringComparison.Ordinal));
        Assert.Equal("Beleg stornieren?", dialogs.Asked[0].Title);
        Assert.Contains("Nr. 1842", dialogs.Asked[0].Message, StringComparison.Ordinal);
        dialogs.Asked.ForEach(FakeDialogs.AssertRules);
        await pos.AskVoidReceiptCommand.ExecuteAsync(null);

        Assert.Contains("Falsche Behandlung", stub.Calls.Single(c => c.Route.EndsWith("/void", StringComparison.Ordinal)).Body, StringComparison.Ordinal);
        Assert.Equal("Stornobeleg Nr. 1843", pos.SelectedReceipt!.Title);
        Assert.False(pos.SelectedReceipt.CanVoid);
        Assert.True(pos.Receipts.Last().IsVoided);
    }

    [Fact]
    public async Task Verwerfen_der_Rechnung_nimmt_die_Ablehnung_der_Zahlung_mit()
    {
        var stub = Api()
            .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", new { title = "Auf dem Termin liegt eine Anzahlung." }, System.Net.HttpStatusCode.Conflict)
            .On($"DELETE /api/pos/bills/{SpaSample.BillId}", null, System.Net.HttpStatusCode.NoContent)
            // Nach der Ablehnung lädt die Kassa den Stand der Rechnung: offen.
            .On($"GET /api/pos/bills/{SpaSample.BillId}", SpaSample.Bill());
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        await pos.PayCommand.ExecuteAsync(null);
        var rejected = pos.Error;

        await pos.DiscardBillCommand.ExecuteAsync(null);

        // Sonst stünde die Ablehnung weiter über einer Kassa ohne Rechnung.
        Assert.NotNull(rejected);
        Assert.False(pos.HasBill);
        Assert.Null(pos.Error);
    }

    [Fact]
    public async Task Storno_des_eben_bezahlten_Belegs_nimmt_Bezahlt_aus_Kassieren()
    {
        var stub = Api();
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        await pos.PayCommand.ExecuteAsync(null);
        var paid = pos.Receipt!.Receipt;
        var storno = VoidReceipt(paid);
        var receipts = $"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-19";
        stub.On(receipts, new List<ReceiptDto> { paid }).On($"POST /api/pos/receipts/{paid.Id}/void", storno);
        await pos.LoadReceiptsAsync();
        pos.VoidReasonInput = "Falsche Behandlung";
        stub.On(receipts, new List<ReceiptDto> { storno, paid with { VoidedByReceiptId = storno.Id } });

        await pos.VoidReceiptCommand.ExecuteAsync(null);

        // Sonst stünde in „Kassieren“ weiter „Bezahlt · Beleg Nr. …“, obwohl der Beleg storniert ist.
        Assert.Null(pos.Receipt);
    }

    [Fact]
    public async Task Suche_blendet_geparkte_Rechnungen_aus_deren_Gast_nicht_passt()
    {
        var walkIn = SpaSample.Parked with { Id = Guid.NewGuid(), CustomerName = null };
        var stub = Api().On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new[] { SpaSample.Parked, walkIn });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        Assert.Equal(2, pos.ShownOpenBills.Count);

        pos.ScanText = "svob";
        Assert.Equal(SpaSample.Parked.Id, Assert.Single(pos.ShownOpenBills).Id);
        Assert.False(pos.ShowNoHits);

        pos.ScanText = "laufk";
        Assert.Equal(walkIn.Id, Assert.Single(pos.ShownOpenBills).Id);

        pos.ScanText = "qqq";
        Assert.Empty(pos.ShownOpenBills);
        Assert.True(pos.ShowNoHits);

        pos.ScanText = "";
        Assert.Equal(2, pos.ShownOpenBills.Count);
    }

    [Fact]
    public async Task Storno_ohne_Kassenaufsicht_zeigt_den_Grund()
    {
        var original = SpaSample.Receipt();
        var stub = Api()
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-19", new List<ReceiptDto> { original })
            .On($"POST /api/pos/receipts/{original.Id}/void", new { message = "Ältere Belege storniert nur die Kassenaufsicht." }, System.Net.HttpStatusCode.Forbidden);
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReceiptsAsync();
        pos.VoidReasonInput = "Doppelt kassiert";
        await pos.VoidReceiptCommand.ExecuteAsync(null);
        Assert.Equal("Ältere Belege storniert nur die Kassenaufsicht.", pos.Error);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Einen_Anzahlungsbeleg_storniert_nur_die_Leitung_und_der_gesperrte_Knopf_nennt_den_Grund(bool ownerLevel, bool canVoid)
    {
        var deposit = SpaSample.Receipt() with { IsDepositReceipt = true };
        var stub = Api().On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-19", new List<ReceiptDto> { deposit });
        var pos = new PosViewModel(stub.Client(), new SampleTime()) { OwnerLevel = ownerLevel };
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReceiptsAsync();
        pos.VoidReasonInput = "Falsch kassiert";

        Assert.Equal(canVoid, pos.VoidReceiptCommand.CanExecute(null));
        Assert.Equal(canVoid, pos.AskVoidReceiptCommand.CanExecute(null));
        Assert.Equal(!canVoid, pos.SelectedReceipt!.VoidBlockedByRole);
        Assert.Equal(canVoid ? null : "Anzahlungsbelege storniert nur die Leitung.", pos.VoidDisabledHint);
    }

    [Fact]
    public async Task Ein_gewoehnlicher_Beleg_bleibt_ohne_Leitungsrolle_stornierbar()
    {
        var stub = Api().On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-19", new List<ReceiptDto> { SpaSample.Receipt() });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReceiptsAsync();
        pos.VoidReasonInput = "Falsch kassiert";

        Assert.True(pos.VoidReceiptCommand.CanExecute(null));
        Assert.False(pos.SelectedReceipt!.VoidBlockedByRole);
    }

    private static DayClosingDto Report(decimal counted = 0, decimal difference = 0) => new(Guid.Empty, SpaSample.Register.Id, SpaSample.At(8), SpaSample.At(11, 40),
        12, 1, 1384.60m,
        [new(PaymentMethod.Cash, 412.30m), new(PaymentMethod.Card, 922.30m), new(PaymentMethod.Voucher, 50m)],
        [new(TaxCategory.Normal, 20, 1384.60m, 1153.83m, 230.77m)],
        [new(SpaSample.Revenue, "4000", "Behandlungen", null, 1210m, 1008.33m)],
        150m, 0, 100m, 462.30m, counted, difference, null);

    [Fact]
    public async Task Einlage_und_Tagesabschluss()
    {
        var stub = Api()
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", Report())
            .On($"POST /api/pos/registers/{SpaSample.Register.Id}/cash-movements",
                new CashMovementDto(Guid.NewGuid(), CashMovementKind.Withdrawal, 100m, "Bank", SpaSample.At(11)))
            .On($"POST /api/pos/registers/{SpaSample.Register.Id}/day-closings", Report(460.30m, -2m) with { Id = Guid.NewGuid() });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReportAsync();
        Assert.Equal("462,30 €", pos.ExpectedCashText);

        pos.MovementIsWithdrawal = true;
        // Ohne Betrag und Grund ist „Buchen“ aktiv; der Klick meldet die Fehler an den Feldern, setzt den Fokus ins erste und bucht nichts.
        Assert.True(pos.AddMovementCommand.CanExecute(null));
        await pos.AddMovementCommand.ExecuteAsync(null);
        Assert.Equal(("Bitte einen Betrag über 0 eintragen.", "Bitte einen Grund eintragen.", PosViewModel.MovementAmountField),
            (pos.MovementAmountError, pos.MovementReasonError, pos.FocusTarget));
        Assert.DoesNotContain(stub.Calls, c => c.Route.EndsWith("/cash-movements", StringComparison.Ordinal));
        pos.MovementAmount = "100";
        pos.MovementReason = "Bank";
        Assert.Null(pos.MovementAmountError);
        await pos.AddMovementCommand.ExecuteAsync(null);
        Assert.Contains("\"kind\":\"Withdrawal\"", stub.Calls.Single(c => c.Route.EndsWith("/cash-movements", StringComparison.Ordinal)).Body,
            StringComparison.Ordinal);
        Assert.Equal("", pos.MovementAmount);

        // Ohne gezählten Bestand ist „Tagesabschluss durchführen“ aktiv; der Klick meldet den Fehler am Feld, setzt den Fokus dorthin und speichert nichts.
        Assert.True(pos.CloseDayCommand.CanExecute(null));
        await pos.CloseDayCommand.ExecuteAsync(null);
        Assert.Equal("Bitte den gezählten Bargeldbestand eintragen, z. B. 120,50.", pos.CountedCashError);
        Assert.Equal(PosViewModel.CountedCashField, pos.FocusTarget);
        Assert.DoesNotContain(stub.Calls, c => c.Route == DayClosingRoute);
        pos.CountedCash = "460,30";
        Assert.Null(pos.CountedCashError);
        Assert.Equal("Differenz −2,00 €", pos.DifferenceText);
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        await pos.CloseDayCommand.ExecuteAsync(null);
        Assert.True(pos.IsClosed);
        Assert.Equal("Tagesabschluss gespeichert", pos.ReportTitle);
        Assert.Equal("Differenz −2,00 €", pos.DifferenceText);
        Assert.False(pos.CloseDayCommand.CanExecute(null));
    }

    private static string DayClosingRoute => $"POST /api/pos/registers/{SpaSample.Register.Id}/day-closings";

    [Fact]
    public async Task Given_offene_Rueckfrage_When_Kassa_gewechselt_Then_Eingaben_leer_und_gespeichert_ist_was_bestaetigt_wurde()
    {
        var other = SpaSample.Register with { Id = Guid.NewGuid(), Code = "K2" };
        var stub = Api()
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register, other })
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", Report())
            .On(DayClosingRoute, Report(460.30m, -2m) with { Id = Guid.NewGuid() });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReportAsync();
        (pos.CountedCash, pos.ClosingNote) = ("460,30", "Wechselgeld gefehlt");
        // Betrag 0: „Buchen“ meldet den Fehler am Feld und bucht nichts.
        (pos.MovementAmount, pos.MovementReason) = ("0", "Abschöpfung zur Bank");
        await pos.AddMovementCommand.ExecuteAsync(null);
        Assert.NotNull(pos.MovementAmountError);
        // Dieselbe Kassa mit neuem Stand vom Server ist kein Wechsel: die Eingabe bleibt.
        await pos.ApplyRegisterChangeAsync(SpaSample.Register with { Warnings = ["Jahresbeleg fehlt"] });
        Assert.Equal(("460,30", "Wechselgeld gefehlt"), (pos.CountedCash, pos.ClosingNote));
        Assert.Equal(("0", "Abschöpfung zur Bank"), (pos.MovementAmount, pos.MovementReason));
        pos.Dialogs = new ConfirmAfter(() => pos.Register = pos.Registers[1]);

        await pos.CloseDayCommand.ExecuteAsync(null);

        Assert.Equal(("", ""), (pos.CountedCash, pos.ClosingNote));
        Assert.Equal(("", "", null), (pos.MovementAmount, pos.MovementReason, pos.MovementAmountError));
        Assert.Equal("{\"countedCash\":460.30,\"note\":\"Wechselgeld gefehlt\"}", stub.Calls.Single(c => c.Route == DayClosingRoute).Body);
        // Der gespeicherte Abschluss gehört zur vorigen Kassa; unter der neuen steht er nicht.
        Assert.False(pos.IsClosed);
        Assert.Null(pos.ClosingDocument);

        // Fehler an leeren Feldern gehen beim Wechsel mit, obwohl sich am Inhalt nichts ändert.
        await pos.AddMovementCommand.ExecuteAsync(null);
        Assert.NotNull(pos.MovementAmountError);
        Assert.NotNull(pos.MovementReasonError);
        pos.Register = pos.Registers[0];
        Assert.Null(pos.MovementAmountError);
        Assert.Null(pos.MovementReasonError);
    }

    [Fact]
    public async Task Given_Abschluss_laedt_When_Kassa_hin_und_zurueck_gewechselt_Then_keine_Rueckfrage_und_nichts_gespeichert()
    {
        var other = SpaSample.Register with { Id = Guid.NewGuid(), Code = "K2" };
        var dayReport = $"GET /api/pos/registers/{SpaSample.Register.Id}/day-report";
        var stub = Api()
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register, other })
            .On(dayReport, Report())
            .On(DayClosingRoute, Report(460.30m, -2m) with { Id = Guid.NewGuid() });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReportAsync();
        pos.CountedCash = "460,30";
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        pos.Dialogs = dialogs;
        var gate = new TaskCompletionSource();
        stub.Hold(dayReport, gate.Task);

        var closing = pos.CloseDayCommand.ExecuteAsync(null);
        pos.Register = pos.Registers[1];
        pos.Register = pos.Registers[0];
        gate.SetResult();
        await closing;

        Assert.Empty(dialogs.Asked);
        Assert.DoesNotContain(stub.Calls, c => c.Route == DayClosingRoute);
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "Kassa WIEN-1, Einlage oder Entnahme: Die Lade ist gesperrt.")]
    public async Task Given_Buchung_laeuft_When_Kassa_gewechselt_Then_bleibt_die_neue_Eingabe_und_ein_Fehler_nennt_die_Kassa(bool saved, string? error)
    {
        var other = SpaSample.Register with { Id = Guid.NewGuid(), Code = "K2" };
        var booking = $"POST /api/pos/registers/{SpaSample.Register.Id}/cash-movements";
        var stub = Api()
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register, other })
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", Report())
            .On($"GET /api/pos/registers/{other.Id}/day-report", Report() with { RegisterId = other.Id })
            .On(booking, saved ? new CashMovementDto(Guid.NewGuid(), CashMovementKind.Deposit, 100m, "Bank", SpaSample.At(11)) : new { title = "Die Lade ist gesperrt." },
                saved ? System.Net.HttpStatusCode.OK : System.Net.HttpStatusCode.BadRequest);
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.ShowClosingCommand.ExecuteAsync(null);
        (pos.MovementAmount, pos.MovementReason) = ("100", "Bank");
        var gate = new TaskCompletionSource();
        var reportGate = new TaskCompletionSource();
        stub.Hold(booking, gate.Task).Hold($"GET /api/pos/registers/{other.Id}/day-report", reportGate.Task);

        var running = pos.AddMovementCommand.ExecuteAsync(null);
        pos.Register = pos.Registers[1];
        (pos.MovementAmount, pos.MovementReason) = ("50", "Wechselgeld");
        gate.SetResult();
        if (!saved)
        {
            await running;
        }

        // Der Bericht der neuen Kassa kommt erst nach der Antwort der Buchung an und löscht deren Fehler nicht.
        reportGate.SetResult();
        await running;
        for (var round = 0; pos.Report is null && round < 200; round++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(other.Id, pos.Report?.RegisterId);
        Assert.Equal(("50", "Wechselgeld"), (pos.MovementAmount, pos.MovementReason));
        Assert.Equal(error, pos.Error);
    }

    [Fact]
    public async Task Given_Tagesabschluss_gespeichert_When_Einlage_gebucht_Then_bleiben_die_Zahlen_des_Abschlusses()
    {
        var stub = Api()
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", Report())
            .On(DayClosingRoute, Report(460.30m, -2m) with { Id = Guid.NewGuid() });
        var pos = new PosViewModel(stub.Client(), new SampleTime()) { Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed) };
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReportAsync();
        pos.CountedCash = "460,30";
        await pos.CloseDayCommand.ExecuteAsync(null);
        var closing = pos.Report;
        stub.On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", Report() with { ExpectedCash = 100m });

        (pos.MovementAmount, pos.MovementReason) = ("100", "Wechselgeld");
        var booking = $"POST /api/pos/registers/{SpaSample.Register.Id}/cash-movements";
        stub.On(booking, new { title = "Die Lade ist gesperrt." }, System.Net.HttpStatusCode.BadRequest);
        await pos.AddMovementCommand.ExecuteAsync(null);
        Assert.Equal("Die Lade ist gesperrt.", pos.Error);
        stub.On(booking, new CashMovementDto(Guid.NewGuid(), CashMovementKind.Deposit, 100m, "Wechselgeld", SpaSample.At(19)));
        await pos.AddMovementCommand.ExecuteAsync(null);

        Assert.Null(pos.Error);
        Assert.Equal("", pos.MovementAmount);
        Assert.True(pos.IsClosed);
        Assert.Equal(closing, pos.Report);
    }

    /// <summary>Während die Rückfrage offen ist, passiert etwas (hier ein Kassawechsel); danach wird bestätigt.</summary>
    private sealed class ConfirmAfter(Action whileOpen) : IConfirmDialogs
    {
        public Task<ConfirmResult> AskAsync(ConfirmRequest request)
        {
            whileOpen();
            return Task.FromResult(new ConfirmResult(ConfirmChoice.Confirmed, null));
        }

        public Task<ConfirmResult> ShowAsync(Func<Action<ConfirmResult>, ConfirmDialogViewModel> create) => throw new NotSupportedException();
    }

    [Fact]
    public async Task Given_Zaehlbestand_When_Tagesabschluss_Then_fragt_vorher_und_Abbrechen_speichert_nichts()
    {
        var stub = Api()
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", Report())
            .On(DayClosingRoute, Report(460.30m, -2m) with { Id = Guid.NewGuid() });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReportAsync();
        pos.CountedCash = "460,30";
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Confirmed);
        pos.Dialogs = dialogs;

        await pos.CloseDayCommand.ExecuteAsync(null);
        Assert.DoesNotContain(stub.Calls, c => c.Route == DayClosingRoute);
        Assert.False(pos.IsClosed);
        Assert.Equal("460,30", pos.CountedCash);

        await pos.CloseDayCommand.ExecuteAsync(null);
        Assert.Single(stub.Calls, c => c.Route == DayClosingRoute);
        Assert.True(pos.IsClosed);

        Assert.Equal(2, dialogs.Asked.Count);
        Assert.Equal("Tagesabschluss durchführen?", dialogs.Asked[0].Title);
        Assert.Equal("Abschließen", dialogs.Asked[0].ConfirmText);
        Assert.True(dialogs.Asked[0].IsDestructive);
        Assert.StartsWith("Der Abschluss wird unveränderlich gespeichert.", dialogs.Asked[0].Message, StringComparison.Ordinal);
        dialogs.AssertRules();
    }

    [Fact]
    public async Task Given_neuer_Beleg_nach_dem_Oeffnen_When_Tagesabschluss_Then_nennt_die_Rueckfrage_die_frische_Differenz()
    {
        var stub = Api()
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", Report())
            .On(DayClosingRoute, Report(460.30m, -12m) with { Id = Guid.NewGuid() });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReportAsync();
        pos.CountedCash = "460,30";
        Assert.Equal("Differenz −2,00 €", pos.DifferenceText);
        // Zwischen Öffnen des Reiters und Abschluss kommt eine Barzahlung dazu: Soll-Bestand 472,30 €.
        stub.On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", Report() with { ExpectedCash = 472.30m });
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled);
        pos.Dialogs = dialogs;

        await pos.CloseDayCommand.ExecuteAsync(null);

        Assert.Contains("Differenz zum Soll: −12,00 €.", dialogs.Asked.Single().Message, StringComparison.Ordinal);
        Assert.Equal("Differenz −12,00 €", pos.DifferenceText);
    }

    [Fact]
    public async Task Given_Zaehlbestand_gleich_Soll_When_Tagesabschluss_Then_Rueckfrage_ohne_Differenz()
    {
        var stub = Api().On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", Report());
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReportAsync();
        pos.CountedCash = "462,30";
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled);
        pos.Dialogs = dialogs;

        await pos.CloseDayCommand.ExecuteAsync(null);

        Assert.DoesNotContain("Differenz", dialogs.Asked.Single().Message, StringComparison.Ordinal);
        Assert.Contains("stimmt mit dem Soll überein", dialogs.Asked.Single().Message, StringComparison.Ordinal);
    }

    private static async Task<PosViewModel> PayingBillAsync(StubApi? stub = null)
    {
        var pos = new PosViewModel((stub ?? Api()).Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        return pos;
    }

    private static PaymentEntry Entry(PosViewModel pos, PaymentMethod method) => pos.Payments.First(p => p.Method == method);

    [Fact]
    public async Task Betrag_Given_Rechnung_138_80_ohne_Zahlung_When_Rest_vorbelegt_Then_steht_in_Bar_138_80()
    {
        var pos = await PayingBillAsync();

        var filled = pos.PrefillRest(Entry(pos, PaymentMethod.Cash));

        Assert.True(filled);
        Assert.Equal("138,80", Entry(pos, PaymentMethod.Cash).Amount);
    }

    [Fact]
    public async Task Betrag_Given_50_00_mit_Karte_eingetragen_When_Bar_vorbelegt_Then_steht_in_Bar_88_80()
    {
        var pos = await PayingBillAsync();
        Entry(pos, PaymentMethod.Card).Amount = "50";

        pos.PrefillRest(Entry(pos, PaymentMethod.Cash));

        Assert.Equal("88,80", Entry(pos, PaymentMethod.Cash).Amount);
    }

    [Fact]
    public async Task Betrag_Given_Karte_20_00_When_Karte_erneut_vorbelegt_Then_bleibt_20_00()
    {
        var pos = await PayingBillAsync();
        Entry(pos, PaymentMethod.Card).Amount = "20,00";

        var filled = pos.PrefillRest(Entry(pos, PaymentMethod.Card));

        Assert.False(filled);
        Assert.Equal("20,00", Entry(pos, PaymentMethod.Card).Amount);
    }

    [Fact]
    public async Task Betrag_Given_Rechnung_komplett_gedeckt_When_weitere_Zahlart_vorbelegt_Then_bleibt_sie_leer()
    {
        var pos = await PayingBillAsync();
        Entry(pos, PaymentMethod.Card).Amount = "138,80";

        var filled = pos.PrefillRest(Entry(pos, PaymentMethod.Cash));

        Assert.False(filled);
        Assert.Equal("", Entry(pos, PaymentMethod.Cash).Amount);
    }

    [Fact]
    public async Task Betrag_Given_Barzahlungsrabatt_und_nur_bar_When_Bar_vorbelegt_Then_steht_der_Betrag_abzueglich_Rabatt()
    {
        var pos = await PayingBillAsync(Api().On("POST /api/pos/bills", SpaSample.Bill() with { CashDiscountPercent = 3m, CashDiscount = 4.16m }));

        pos.PrefillRest(Entry(pos, PaymentMethod.Cash));

        Assert.Equal("134,64", Entry(pos, PaymentMethod.Cash).Amount);
    }
}
