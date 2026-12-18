using System.Data.Common;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Pos.Fiscal;
using AispaStudio.Api.Pos.Fiscal.Rksv;
using AispaStudio.Api.Sync;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AispaStudio.Api.Tests;

public sealed class PosTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly ViennaToday =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna")).DateTime);

    [Theory]
    [InlineData(FiscalCountry.AT, "test", null, true)]
    [InlineData(FiscalCountry.DE, "test", true, true)]
    [InlineData(FiscalCountry.CH, "none", false, false)]
    [InlineData(FiscalCountry.CH, "none", true, true)]
    public async Task Fiskalanbieter_bestimmt_Uebungsstatus_und_Startbeleg(FiscalCountry country, string providerId, bool? practice, bool expected)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var providers = await spa.GetAsync<List<FiscalProviderDto>>($"/api/pos/fiscal/providers?country={country}", Ct);
        Assert.Equal(providerId, Assert.Single(providers).Id);
        var input = RegisterInput(spa, country) with { Code = Guid.NewGuid().ToString("N").PadRight(50, 'A'), FiscalProvider = providerId, Practice = practice };
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", input, Ct);
        Assert.Equal(expected, register.IsPractice);
        Assert.Equal(providerId, register.FiscalProvider);
        Assert.Equal(expected ? FiscalReadinessState.Practice : FiscalReadinessState.Ready, register.Readiness!.State);
        var receipts = await spa.GetAsync<List<ReceiptDto>>($"/api/pos/registers/{register.Id}/receipts?date={ViennaToday:yyyy-MM-dd}", Ct);
        var receipt = Assert.Single(receipts);
        Assert.Equal(expected, receipt.IsPractice);
        var path = $"/api/pos/receipts/{receipt.Id}";
        var pdf = PdfText.Text(await spa.Client.GetByteArrayAsync($"{path}/pdf", Ct));
        const string Label = "ÜBUNGSKASSA – kein gültiger Beleg";
        Assert.Equal(expected, pdf.Contains(Label, StringComparison.Ordinal));
        foreach (var width in new[] { 32, 42, 64 })
        {
            var print = await spa.Client.GetStringAsync($"{path}/print?width={width}", Ct);
            Assert.All(print.Split('\n'), line => Assert.True(line.Length <= width));
            Assert.Contains(register.Code, print.Replace("\n", "", StringComparison.Ordinal), StringComparison.Ordinal);
            Assert.Contains("0,00", print, StringComparison.Ordinal);
            Assert.Equal(expected, string.Join(' ', print.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Contains(Label, StringComparison.Ordinal));
            var escPos = await spa.Client.GetByteArrayAsync($"{path}/print?format=EscPos&width={width}", Ct);
            Assert.Contains(print, Encoding.GetEncoding(1252).GetString(escPos), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Fiskalanbieter_validiert_Anbieter_Uebungswunsch_und_Recht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        foreach (var input in new[]
        {
            RegisterInput(spa, FiscalCountry.CH) with { FiscalProvider = "test" },
            RegisterInput(spa, FiscalCountry.AT) with { FiscalProvider = "test", Practice = false },
            RegisterInput(spa, FiscalCountry.DE) with { FiscalProvider = "test", Practice = false },
        })
        {
            using var invalid = await spa.Client.PostAsJsonAsync("/api/pos/registers", input, TestSpa.Json, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var denied = await reception.PostAsJsonAsync("/api/pos/registers", RegisterInput(spa, FiscalCountry.CH), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task Fiskalanbieter_DE_ohne_Testschalter_braucht_explizite_Wahl()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        services.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var configuration = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
        var pos = new PosService(services.GetRequiredService<AispaDbContext>(), services.GetRequiredService<FiscalizationResolver>(),
            TimeProvider.System, services.GetRequiredService<IOptions<PaymentOptions>>(), services.GetRequiredService<SiteIdentity>(),
            services.GetRequiredService<FiscalProviderCatalog>(), services.GetRequiredService<FiscalCredentialStore>(), configuration);
        var legacy = await pos.CreateRegisterAsync(RegisterInput(spa, FiscalCountry.DE), Ct);
        Assert.NotNull(legacy.Error);
        var explicitPractice = await pos.CreateRegisterAsync(RegisterInput(spa, FiscalCountry.DE) with { Practice = true }, Ct);
        Assert.True(explicitPractice.Value!.IsPractice);
        Assert.NotNull(explicitPractice.Value.CertificateSerial);
    }

    [Fact]
    public async Task Fiskalanbieter_Karte_beruecksichtigt_nur_erlaubte_Standorte()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var own = await spa.CreateLocationAsync("Zweitstandort", [DayOfWeek.Monday], Ct);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [own.Id]);
        var otherRegister = await CreateRegisterAsync(spa, FiscalCountry.CH);
        using var denied = await manager.PostAsync($"/api/pos/registers/{otherRegister.Id}/decommission?locationId={own.Id}", null, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var setup = await manager.GetFromJsonAsync<PosSetupDto>("/api/pos/setup", TestSpa.Json, Ct);
        Assert.Equal(FiscalReadinessState.NotReady, setup!.State);
        var list = await manager.GetFromJsonAsync<List<CashRegisterDto>>("/api/pos/registers", TestSpa.Json, Ct);
        Assert.Empty(list!);
        using var created = await manager.PostAsJsonAsync("/api/pos/registers", RegisterInput(spa, FiscalCountry.AT) with { LocationId = own.Id }, TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        setup = await manager.GetFromJsonAsync<PosSetupDto>("/api/pos/setup", TestSpa.Json, Ct);
        Assert.Equal(FiscalReadinessState.Practice, setup!.State);

        var legacyProgress = await spa.GetAsync<SetupProgressDto>("/api/setup/progress", Ct);
        var progress = await spa.GetAsync<SetupProgressDto>("/api/setup/progress?includeRegister=false", Ct);
        Assert.Contains(legacyProgress.Steps, s => s.Key == "register");
        Assert.Equal(legacyProgress.Steps.Where(s => s.Key != "register"), progress.Steps);
    }

    [Fact]
    public async Task Fiskalanbieter_Migration_kennzeichnet_bestehende_AT_und_DE_Kassen()
    {
        var connection = await fixture.CreateDatabaseAsync(Ct);
        await using var db = new AispaDbContextDesignTimeFactory().CreateDbContext([]);
        db.Database.SetConnectionString(connection);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE SCHEMA aispa;
            CREATE TABLE aispa."CashRegisters" ("Id" int PRIMARY KEY, "Country" varchar(2));
            CREATE TABLE aispa."TestTseLog" ("ClientId" varchar(30) NOT NULL);
            CREATE TABLE aispa."TestTseClientState" ("ClientId" varchar(30) NOT NULL);
            INSERT INTO aispa."CashRegisters" VALUES (1, 'AT'), (2, 'CH'), (3, 'DE');
            """, Ct);
        var migration = new AispaStudio.Api.Data.Migrations.FiscalProviders();
        var model = db.GetService<IDesignTimeModel>().Model;
        foreach (var command in db.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations, model))
        {
            await db.Database.ExecuteSqlRawAsync(command.CommandText, Ct);
        }

        var practice = await db.Database.SqlQueryRaw<bool>("""SELECT "IsPractice" AS "Value" FROM aispa."CashRegisters" ORDER BY "Country" """).ToListAsync(Ct);
        Assert.Equal([true, false, true], practice);
        var widths = await db.Database.SqlQueryRaw<int>("""
            SELECT character_maximum_length AS "Value" FROM information_schema.columns
            WHERE table_schema = 'aispa' AND table_name IN ('TestTseLog', 'TestTseClientState') AND column_name = 'ClientId'
            """).ToListAsync(Ct);
        Assert.Equal([50, 50], widths);

        await db.Database.OpenConnectionAsync(Ct);
        await db.Database.ExecuteSqlRawAsync("""SELECT set_config('aispa.sync_origin', 'altstandort', false)""", Ct);
        const string Receive = """
            INSERT INTO aispa."CashRegisters" ("Id", "Country", "FiscalProvider", "IsPractice")
            SELECT "Id", "Country", "FiscalProvider", "IsPractice" FROM jsonb_populate_record(NULL::aispa."CashRegisters", {0}::jsonb)
            ON CONFLICT ("Id") DO UPDATE SET ("Country", "FiscalProvider", "IsPractice") =
                ROW(EXCLUDED."Country", EXCLUDED."FiscalProvider", EXCLUDED."IsPractice")
            """;
        foreach (var row in new[]
        {
            """{"Id":4,"Country":"AT"}""",
            """{"Id":5,"Country":"DE"}""",
            """{"Id":6,"Country":"CH"}""",
            """{"Id":7,"Country":"CH","FiscalProvider":"none","IsPractice":true}""",
            """{"Id":7,"Country":"CH"}""",
        })
        {
            await db.Database.ExecuteSqlRawAsync(Receive, [row], Ct);
        }

        var received = await db.Database.SqlQueryRaw<bool>("""SELECT "IsPractice" AS "Value" FROM aispa."CashRegisters" WHERE "Id" >= 4 ORDER BY "Id" """).ToListAsync(Ct);
        Assert.Equal([true, true, false, true], received);
        Assert.Equal("none", await db.Database.SqlQueryRaw<string>("""SELECT "FiscalProvider" AS "Value" FROM aispa."CashRegisters" WHERE "Id" = 7""").SingleAsync(Ct));
        var fullId = new string('A', 50);
        await db.Database.ExecuteSqlAsync($"""INSERT INTO aispa."TestTseClientState" ("ClientId") VALUES ({fullId})""", Ct);
        await db.Database.ExecuteSqlAsync($"""INSERT INTO aispa."TestTseLog" ("ClientId") VALUES ({fullId})""", Ct);
        await using (var rollback = await db.Database.BeginTransactionAsync(Ct))
        {
            foreach (var command in db.GetService<IMigrationsSqlGenerator>().Generate(migration.DownOperations, model))
            {
                await db.Database.ExecuteSqlRawAsync(command.CommandText, Ct);
            }

            await rollback.CommitAsync(Ct);
        }

        Assert.True(await db.Database.SqlQueryRaw<bool>("""SELECT to_regprocedure('aispa.legacy_register_fiscal_fields()') IS NULL AS "Value" """).SingleAsync(Ct));
        var retainedIds = await db.Database.SqlQueryRaw<string>("""
            SELECT "ClientId" AS "Value" FROM aispa."TestTseClientState"
            UNION ALL SELECT "ClientId" FROM aispa."TestTseLog"
            """).ToListAsync(Ct);
        Assert.Equal([fullId, fullId], retainedIds);

        foreach (var command in db.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations, model))
        {
            await db.Database.ExecuteSqlRawAsync(command.CommandText, Ct);
        }

        var incompatible = await db.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*)::int AS "Value" FROM aispa."CashRegisters"
            WHERE "Id" <> 7 AND ("IsPractice" <> ("Country" IN ('AT','DE')) OR "FiscalProvider" IS NOT NULL)
            """).SingleAsync(Ct);
        Assert.Equal(0, incompatible);
        Assert.True(await db.Database.SqlQueryRaw<bool>("""SELECT "IsPractice" AND "FiscalProvider" = 'none' AS "Value" FROM aispa."CashRegisters" WHERE "Id" = 7""").SingleAsync(Ct));
        await db.Database.ExecuteSqlRawAsync(Receive, ["""{"Id":8,"Country":"CH","FiscalProvider":"none","IsPractice":true}"""], Ct);
        await db.Database.ExecuteSqlRawAsync(Receive, ["""{"Id":8,"Country":"CH"}"""], Ct);
        Assert.True(await db.Database.SqlQueryRaw<bool>("""SELECT "IsPractice" AND "FiscalProvider" = 'none' AS "Value" FROM aispa."CashRegisters" WHERE "Id" = 8""").SingleAsync(Ct));
    }

    [Fact]
    public async Task Neue_Kasse_hat_einen_signierten_Startbeleg()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var register = await CreateRegisterAsync(spa);

        Assert.Equal(1, register.LastReceiptNumber);
        Assert.NotNull(register.CertificateSerial);
        Assert.Contains(register.Warnings, w => w.Contains("Test-Signatureinrichtung", StringComparison.Ordinal));
        var dep = await spa.GetAsync<DepExport>($"/api/pos/registers/{register.Id}/dep", Ct);
        var jws = Assert.Single(Assert.Single(dep.Groups).Receipts);
        var code = VerifyJws(jws, dep.Groups[0].Certificate);
        var fields = code.Split('_');
        Assert.Equal("R1-AT0", fields[1]);
        Assert.Equal(register.Code, fields[2]);
        Assert.Equal("1", fields[3]);
        Assert.Equal(["0,00", "0,00", "0,00", "0,00", "0,00"], fields[5..10]);
        Assert.Equal(Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(register.Code)), 0, 8), fields[12]);
    }

    [Fact]
    public async Task Termin_bar_bezahlen_gibt_Rueckgeld_und_verschluesselt_den_Umsatzzaehler()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);

        var receipt = await CheckoutAsync(spa, bill.Id, null, Cash(100m));

        Assert.Equal(spa.Customer.Id, bill.CustomerId);
        Assert.Equal(79m, receipt.Total);
        Assert.Equal(21m, receipt.Change);
        var tax = Assert.Single(receipt.Taxes);
        Assert.Equal((TaxCategory.Normal, 20m, 79m, 65.83m, 13.17m), (tax.TaxCategory, tax.Percent, tax.Gross, tax.Net, tax.Tax));
        Assert.Equal(new PaymentDto(PaymentMethod.Cash, 79m, null, null), Assert.Single(receipt.Payments));
        Assert.Equal(appointment.Id, Assert.Single(receipt.Lines).AppointmentId);
        Assert.False(receipt.SignatureDeviceFailed);
        var fields = receipt.FiscalCode!.Split('_');
        Assert.Equal("2", fields[3]);
        Assert.Equal("79,00", fields[5]);
        Assert.Equal(7900, await DecryptTurnoverAsync(register.Id, fields[10], 2));
        Assert.Equal(BillStatus.Settled, (await spa.GetAsync<BillDto>($"/api/pos/bills/{bill.Id}", Ct)).Status);

        var dep = await spa.GetAsync<DepExport>($"/api/pos/registers/{register.Id}/dep", Ct);
        var receipts = dep.Groups[0].Receipts;
        Assert.Equal(2, receipts.Count);
        VerifyJws(receipts[1], dep.Groups[0].Certificate);
        Assert.Equal(Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(receipts[0])), 0, 8), fields[12]);
    }

    [Fact]
    public async Task Ein_Termin_kann_nur_einmal_abgerechnet_werden()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);

        var second = await spa.Client.PostAsJsonAsync("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), TestSpa.Json, Ct);
        var unbilled = await spa.GetAsync<List<AppointmentDto>>(
            $"/api/pos/locations/{spa.Location.Id}/unbilled-appointments?date={TestSpa.Monday:yyyy-MM-dd}", Ct);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Empty(unbilled);
    }

    [Fact]
    public async Task Rechnung_wird_auf_zwei_Belege_mit_Karte_und_bar_geteilt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        var oil = await spa.PostAsync<ArticleDto>("/api/pos/articles",
            new ArticleInput("Massageöl", 24.90m, TaxCategory.Normal, PosModel.Products.Id), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines", ArticleLine(oil.Id, 2), Ct);
        Assert.Equal(79m + 49.80m, bill.Total);

        // Zwei Personen teilen: die eine zahlt die halbe Massage mit Karte, die andere den Rest bar.
        var massage = bill.Lines[0];
        var first = await CheckoutAsync(spa, bill.Id, [new LineAllocation(massage.Id, 39.50m)],
            new PaymentInput(PaymentMethod.Card, 39.50m, null, "Terminal 4711"));
        var open = await spa.GetAsync<BillDto>($"/api/pos/bills/{bill.Id}", Ct);
        var second = await CheckoutAsync(spa, bill.Id, null, Cash(89.30m));

        Assert.Equal(39.50m, first.Total);
        Assert.Contains("(Teilbetrag)", Assert.Single(first.Lines).Description, StringComparison.Ordinal);
        Assert.Equal(PaymentMethod.Card, Assert.Single(first.Payments).Method);
        Assert.Equal(BillStatus.Open, open.Status);
        Assert.Equal(89.30m, open.Open);
        Assert.Equal(89.30m, second.Total);
        Assert.Equal(2, second.Lines.Count);
        var settled = await spa.GetAsync<BillDto>($"/api/pos/bills/{bill.Id}", Ct);
        Assert.Equal(BillStatus.Settled, settled.Status);
        Assert.Equal([first.Id, second.Id], settled.ReceiptIds);
    }

    [Fact]
    public async Task Gutschein_beim_Online_Buchen_angeben_vermerkt_ihn_am_Termin_ohne_ihn_einzuloesen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var sale = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, spa.Customer.Id, []), Ct);
        sale = await spa.PostAsync<BillDto>($"/api/pos/bills/{sale.Id}/lines", VoucherLine(VoucherKind.MultiPurpose, 100m, null), Ct);
        sale = await spa.PostAsync<BillDto>($"/api/pos/bills/{sale.Id}/lines", VoucherLine(VoucherKind.SinglePurpose, null, spa.MassageTreatment.Id), Ct);
        var vouchers = (await CheckoutAsync(spa, sale.Id, null, new PaymentInput(PaymentMethod.Card, 179m, null, null))).IssuedVouchers;
        var value = vouchers.Single(v => v.Kind == VoucherKind.MultiPurpose);
        var other = await spa.PostAsync<TreatmentDto>("/api/treatments",
            new TreatmentInput("Peeling", 30, 0, 0, 45m, [spa.Massage.Id], [spa.RoomA.Id], []), Ct);
        using var client = spa.OnlineClient();
        OnlineBookingRequest Booking(Guid treatment, int hour, string code) => new(spa.Location.Id, treatment, TestSpa.At(hour),
            new OnlineContact("Vera", "Gutschein", $"vera-{Guid.NewGuid():N}@example.at", null), null, true, "de", false, code);

        var booked = await client.PostAsJsonAsync("/api/online/bookings",
            Booking(spa.MassageTreatment.Id, 10, $" {value.Code.ToLowerInvariant()} "), TestSpa.Json, Ct);
        var unknown = await client.PostAsJsonAsync("/api/online/bookings", Booking(spa.MassageTreatment.Id, 12, "XXXX-XXXX-XXXX"), TestSpa.Json, Ct);
        var wrongTreatment = await client.PostAsJsonAsync("/api/online/bookings",
            Booking(other.Id, 13, vouchers.Single(v => v.Kind == VoucherKind.SinglePurpose).Code), TestSpa.Json, Ct);

        var confirmation = await TestSpa.ReadAsync<OnlineBookingConfirmation>(booked, Ct);
        var appointment = await spa.GetAsync<AppointmentDto>($"/api/appointments/{confirmation.Appointment.Id}", Ct);
        Assert.Equal("Gutschein angegeben, an der Kassa einlösen.", appointment.Note);
        var day = await spa.GetAsync<CalendarDay>($"/api/locations/{spa.Location.Id}/calendar?date={TestSpa.At(10):yyyy-MM-dd}", Ct);
        Assert.DoesNotContain(value.Code, JsonSerializer.Serialize(day, TestSpa.Json), StringComparison.Ordinal);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await BillWithAppointmentAsync(spa, register, appointment.Id);
        Assert.Equal([value.Id], bill.AnnouncedVoucherIds);
        Assert.DoesNotContain(value.Code, JsonSerializer.Serialize(bill, TestSpa.Json), StringComparison.Ordinal);
        Assert.Equal(100m, (await spa.GetAsync<VoucherDto>($"/api/pos/vouchers/{value.Code}", Ct)).Balance);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Contains("voucherCode", await unknown.Content.ReadAsStringAsync(Ct), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.BadRequest, wrongTreatment.StatusCode);
    }

    [Fact]
    public async Task Ein_inzwischen_aufgebrauchter_Gutschein_wird_an_der_Rechnung_nicht_mehr_angeboten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var sale = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, spa.Customer.Id, []), Ct);
        sale = await spa.PostAsync<BillDto>($"/api/pos/bills/{sale.Id}/lines", VoucherLine(VoucherKind.MultiPurpose, 30m, null), Ct);
        var voucher = Assert.Single((await CheckoutAsync(spa, sale.Id, null, new PaymentInput(PaymentMethod.Card, 30m, null, null))).IssuedVouchers);
        using var client = spa.OnlineClient();
        var booked = await client.PostAsJsonAsync("/api/online/bookings", new OnlineBookingRequest(spa.Location.Id, spa.MassageTreatment.Id, TestSpa.At(10),
            new OnlineContact("Vera", "Gutschein", "vera-leer@example.at", null), null, true, "de", false, voucher.Code), TestSpa.Json, Ct);
        var confirmation = await TestSpa.ReadAsync<OnlineBookingConfirmation>(booked, Ct);

        var other = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, spa.Customer.Id, []), Ct);
        other = await spa.PostAsync<BillDto>($"/api/pos/bills/{other.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 30m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
        await CheckoutAsync(spa, other.Id, null, new PaymentInput(PaymentMethod.Voucher, 30m, voucher.Code, null));
        await spa.SetStatusAsync(confirmation.Appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await BillWithAppointmentAsync(spa, register, confirmation.Appointment.Id);

        Assert.Null(bill.AnnouncedVoucherIds);
    }

    private static async Task<BillDto> BillWithAppointmentAsync(TestSpa spa, CashRegisterDto register, Guid appointmentId)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        return await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Appointment, appointmentId, null, 1, null, 0, null, null, null, null, null), Ct);
    }

    [Fact]
    public async Task Wertgutschein_ist_beim_Verkauf_nicht_steuerbar_und_wird_teilweise_eingeloest()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var sale = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, spa.Customer.Id, []), Ct);
        sale = await spa.PostAsync<BillDto>($"/api/pos/bills/{sale.Id}/lines", VoucherLine(VoucherKind.MultiPurpose, 100m, null), Ct);
        var sold = await CheckoutAsync(spa, sale.Id, null, new PaymentInput(PaymentMethod.Card, 100m, null, null));
        var voucher = Assert.Single(sold.IssuedVouchers);

        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        var redeemed = await CheckoutAsync(spa, bill.Id, null,
            new PaymentInput(PaymentMethod.Voucher, 79m, voucher.Code.ToLowerInvariant(), null));
        var after = await spa.GetAsync<VoucherDto>($"/api/pos/vouchers/{voucher.Code}", Ct);

        Assert.Equal(TaxCategory.Zero, Assert.Single(sold.Taxes).TaxCategory);
        Assert.Equal("100,00", sold.FiscalCode!.Split('_')[8]);
        Assert.Equal(TaxCategory.Normal, Assert.Single(redeemed.Taxes).TaxCategory);
        Assert.Equal(new PaymentDto(PaymentMethod.Voucher, 79m, voucher.Code, null), Assert.Single(redeemed.Payments));
        Assert.Equal(21m, after.Balance);
        Assert.Equal(VoucherStatus.Active, after.Status);
    }

    [Fact]
    public async Task Rabatt_einer_offenen_Position_aendern_aber_nicht_bei_Gutscheinen_und_nicht_ueber_den_Betrag()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines", VoucherLine(VoucherKind.MultiPurpose, 50m, null), Ct);
        var (treatment, voucher) = (bill.Lines[0], bill.Lines[1]);

        var discounted = await Read<BillDto>(await spa.Client.PutAsJsonAsync($"/api/pos/bills/{bill.Id}/lines/{treatment.Id}/discount",
            new LineDiscountInput(10m), TestSpa.Json, Ct));
        var onVoucher = await spa.Client.PutAsJsonAsync($"/api/pos/bills/{bill.Id}/lines/{voucher.Id}/discount", new LineDiscountInput(5m), TestSpa.Json, Ct);
        var tooMuch = await spa.Client.PutAsJsonAsync($"/api/pos/bills/{bill.Id}/lines/{treatment.Id}/discount",
            new LineDiscountInput(treatment.UnitPrice), TestSpa.Json, Ct);
        var receipt = await CheckoutAsync(spa, bill.Id, null, Cash(discounted.Open));
        var afterPaid = await spa.Client.PutAsJsonAsync($"/api/pos/bills/{bill.Id}/lines/{treatment.Id}/discount", new LineDiscountInput(0m), TestSpa.Json, Ct);

        Assert.Equal(10m, discounted.Lines[0].Discount);
        Assert.Equal(treatment.Amount - 10m, discounted.Lines[0].Amount);
        Assert.Equal(bill.Total - 10m, discounted.Total);
        Assert.Equal(HttpStatusCode.BadRequest, onVoucher.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooMuch.StatusCode);
        Assert.Equal(treatment.Amount - 10m, receipt.Lines.Single(l => l.AppointmentId == appointment.Id).Amount);
        Assert.False(afterPaid.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Kundenrabatt_aus_der_Kundenkartei_zieht_die_Kassa_ab_und_der_Beleg_weist_ihn_aus()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        await spa.PutAsync<CustomerDto>($"/api/customers/{spa.Customer.Id}/discount", new CustomerDiscount(10m), Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);

        // Tee ohne Kundin, dann der Termin: mit ihm kommt die Kundin, ihr Rabatt gilt dann auch für den Tee. Gutscheine nie.
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 12.50m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
        Assert.Equal(0m, bill.Lines[0].Discount);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Appointment, appointment.Id, null, 1, null, 0, null, null, null, null, null), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines", VoucherLine(VoucherKind.MultiPurpose, 50m, null), Ct);
        var (tea, treatment, voucher) = (bill.Lines[0], bill.Lines[1], bill.Lines[2]);

        Assert.Equal((1.25m, "Kundenrabatt 10 %"), (tea.Discount, tea.DiscountNote));
        Assert.Equal((7.90m, 71.10m, "Kundenrabatt 10 %"), (treatment.Discount, treatment.Amount, treatment.DiscountNote));
        Assert.Equal((0m, (string?)null), (voucher.Discount, voucher.DiscountNote));

        // Von Hand gegebener Rabatt geht vor.
        bill = await Read<BillDto>(await spa.Client.PutAsJsonAsync($"/api/pos/bills/{bill.Id}/lines/{tea.Id}/discount",
            new LineDiscountInput(2m), TestSpa.Json, Ct));
        Assert.Equal((2m, "Rabatt 16 %"), (bill.Lines[0].Discount, bill.Lines[0].DiscountNote));
        Assert.Equal(10.50m + 71.10m + 50m, bill.Total);

        var receipt = await CheckoutAsync(spa, bill.Id, null, Cash(bill.Open));
        var line = receipt.Lines.Single(l => l.AppointmentId == appointment.Id);
        Assert.Equal((71.10m, 7.90m, "Kundenrabatt 10 %"), (line.Amount, line.Discount, line.DiscountNote));
        Assert.Equal(131.60m, receipt.Total);
        Assert.Equal(131.60m, receipt.Taxes.Sum(t => t.Gross));

        var text = await spa.Client.GetStringAsync($"/api/pos/receipts/{receipt.Id}/print?format=Text&width=42", Ct);
        var rows = text.Split('\n');
        var at = Array.FindIndex(rows, r => r.Contains(spa.MassageTreatment.Name, StringComparison.Ordinal));
        Assert.EndsWith("79,00", rows[at], StringComparison.Ordinal);
        Assert.Contains("Kundenrabatt 10 %", rows[at + 1], StringComparison.Ordinal);
        Assert.EndsWith("-7,90", rows[at + 1], StringComparison.Ordinal);

        var voided = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Falsch kassiert"), Ct);
        var back = voided.Lines.Single(l => l.AppointmentId == appointment.Id);
        Assert.Equal((-71.10m, -7.90m), (back.Amount, back.Discount));
    }

    [Fact]
    public async Task Rabatt_in_Prozent_bis_zur_Grenze_fuer_alle_darueber_nur_mit_Kassenaufsicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        var path = $"/api/pos/bills/{bill.Id}/lines/{bill.Lines[0].Id}/discount";

        var settings = await Read<PosSettingsDto>(await reception.GetAsync("/api/pos/settings", Ct));
        var twenty = await Read<BillDto>(await reception.PutAsJsonAsync(path, new LineDiscountInput(0, 20m), TestSpa.Json, Ct));
        var tooMuch = await reception.PutAsJsonAsync(path, new LineDiscountInput(0, 25m), TestSpa.Json, Ct);
        var tooMuchAsAmount = await reception.PutAsJsonAsync(path, new LineDiscountInput(16m), TestSpa.Json, Ct);
        var tooMuchOnNewLine = await reception.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 10m, 5m, "Tee", TaxCategory.Normal, null, null, null), TestSpa.Json, Ct);
        var byOwner = await Read<BillDto>(await spa.Client.PutAsJsonAsync(path, new LineDiscountInput(0, 25m), TestSpa.Json, Ct));
        var amount = await Read<BillDto>(await spa.Client.PutAsJsonAsync(path, new LineDiscountInput(10m), TestSpa.Json, Ct));
        var raisedByReception = await reception.PutAsJsonAsync("/api/pos/settings", new PosSettingsInput(50m), TestSpa.Json, Ct);
        await spa.PutAsync<PosSettingsDto>("/api/pos/settings", new PosSettingsInput(30m), Ct);
        var underNewLimit = await reception.PutAsJsonAsync(path, new LineDiscountInput(0, 25m), TestSpa.Json, Ct);

        Assert.Equal(new PosSettingsDto(20m, false), settings);
        Assert.Equal((15.80m, 63.20m, "Rabatt 20 %"), (twenty.Lines[0].Discount, twenty.Lines[0].Amount, twenty.Lines[0].DiscountNote));
        Assert.Equal(HttpStatusCode.Forbidden, tooMuch.StatusCode);
        Assert.Contains("über 20 %", await tooMuch.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, tooMuchAsAmount.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, tooMuchOnNewLine.StatusCode);
        Assert.Equal((19.75m, "Rabatt 25 %"), (byOwner.Lines[0].Discount, byOwner.Lines[0].DiscountNote));
        Assert.Equal((10m, "Rabatt 12,7 %"), (amount.Lines[0].Discount, amount.Lines[0].DiscountNote));
        Assert.Equal(HttpStatusCode.Forbidden, raisedByReception.StatusCode);
        Assert.Equal(HttpStatusCode.OK, underNewLimit.StatusCode);
    }

    [Fact]
    public async Task Kundenrabatt_nur_auf_Produkte_und_ueber_der_Grenze_nur_von_der_Standortleitung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var path = $"/api/customers/{spa.Customer.Id}/discount";
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);

        var byReception = await reception.PutAsJsonAsync(path, new CustomerDiscount(50m), TestSpa.Json, Ct);
        var withinLimit = await reception.PutAsJsonAsync(path, new CustomerDiscount(20m), TestSpa.Json, Ct);
        var tooHigh = await spa.Client.PutAsJsonAsync(path, new CustomerDiscount(100m), TestSpa.Json, Ct);
        var saved = await spa.PutAsync<CustomerDto>(path, new CustomerDiscount(15m, CustomerDiscountScope.Products), Ct);
        var oil = await spa.PostAsync<ArticleDto>("/api/pos/articles",
            new ArticleInput("Massageöl", 20m, TaxCategory.Normal, PosModel.Products.Id), Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines", ArticleLine(oil.Id, 2), Ct);
        var removed = await spa.PutAsync<CustomerDto>(path, new CustomerDiscount(0m), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, byReception.StatusCode);
        Assert.Equal(HttpStatusCode.OK, withinLimit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooHigh.StatusCode);
        Assert.Equal(new CustomerDiscount(15m, CustomerDiscountScope.Products), saved.Discount);
        Assert.Equal(0m, bill.Lines[0].Discount);
        Assert.Equal((6m, 34m), (bill.Lines[1].Discount, bill.Lines[1].Amount));
        Assert.Null(removed.Discount);
    }

    [Fact]
    public async Task Barzahlungsrabatt_eigene_Zeile_je_Steuersatz_nur_bei_reiner_Barzahlung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var off = await spa.GetAsync<PosSettingsDto>("/api/pos/settings", Ct);
        var tooHigh = await spa.Client.PutAsJsonAsync("/api/pos/settings", new PosSettingsInput(20m, 12m), TestSpa.Json, Ct);
        var on = await spa.PutAsync<PosSettingsDto>("/api/pos/settings", new PosSettingsInput(20m, 3m), Ct);
        var keep = await spa.PutAsync<PosSettingsDto>("/api/pos/settings", new PosSettingsInput(25m), Ct);
        Assert.Equal(0m, off.CashDiscountPercent);
        Assert.Equal(HttpStatusCode.BadRequest, tooHigh.StatusCode);
        Assert.Equal(3m, on.CashDiscountPercent);
        Assert.Equal((25m, 3m), (keep.DiscountLimitPercent, keep.CashDiscountPercent));

        // Behandlung 20 %, Buch 10 %, Gutschein (bleibt beim vollen Wert).
        async Task<BillDto> FullBillAsync(int hour)
        {
            var appointment = await spa.BookOkAsync(TestSpa.At(hour), Ct);
            await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
            var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
            bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
                new BillLineInput(BillLineKind.Custom, null, null, 1, 30m, 0, "Buch", TaxCategory.Reduced1, null, null, null), Ct);
            return await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines", VoucherLine(VoucherKind.MultiPurpose, 50m, null), Ct);
        }

        var bill = await FullBillAsync(10);
        Assert.Equal((3m, 159m, 3.27m), (bill.CashDiscountPercent, bill.Open, bill.CashDiscount));

        var receipt = await CheckoutAsync(spa, bill.Id, null, Cash(200m));
        var discounts = receipt.Lines.Where(l => l.Description.StartsWith("Barzahlungsrabatt", StringComparison.Ordinal)).ToList();
        Assert.Equal([(-0.90m, 10m), (-2.37m, 20m)], discounts.Select(l => (l.Amount, l.TaxPercent)));
        Assert.All(discounts, l => Assert.Equal("Barzahlungsrabatt 3 %", l.Description));
        Assert.Equal(155.73m, receipt.Total);
        Assert.Equal(44.27m, receipt.Change);
        var normal = receipt.Taxes.Single(t => t.Percent == 20m);
        Assert.Equal((76.63m, 12.77m), (normal.Gross, normal.Tax));
        Assert.Equal((29.10m, 2.65m), (receipt.Taxes.Single(t => t.Percent == 10m).Gross, receipt.Taxes.Single(t => t.Percent == 10m).Tax));

        var text = await spa.Client.GetStringAsync($"/api/pos/receipts/{receipt.Id}/print?format=Text&width=42", Ct);
        Assert.Contains("Barzahlungsrabatt 3 %", text, StringComparison.Ordinal);

        var voided = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Falsch kassiert"), Ct);
        Assert.Equal(-155.73m, voided.Total);
        Assert.Contains(voided.Lines, l => l.Amount == 2.37m && l.Description == "Barzahlungsrabatt 3 %");

        // Teilweise mit Karte: kein Barzahlungsrabatt.
        var mixed = await FullBillAsync(13);
        var byCard = await CheckoutAsync(spa, mixed.Id, null, new PaymentInput(PaymentMethod.Card, 100m, null, null), Cash(59m));
        Assert.DoesNotContain(byCard.Lines, l => l.Description.StartsWith("Barzahlungsrabatt", StringComparison.Ordinal));
        Assert.Equal(159m, byCard.Total);
    }

    [Fact]
    public async Task Hoeheren_Rabatt_gibt_die_Leitung_mit_ihrer_PIN_am_Empfang_frei()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var colleague = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        var owner = await spa.GetAsync<CurrentUser>("/api/auth/me", Ct);
        var other = (await colleague.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!;
        (await spa.Client.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("258014"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        (await colleague.PutAsJsonAsync("/api/auth/pin", new QuickSwitchPin("4711"), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        var path = $"/api/pos/bills/{bill.Id}/lines/{bill.Lines[0].Id}/discount";

        var approvers = (await reception.GetFromJsonAsync<List<QuickSwitchPerson>>($"/api/pos/approvers?locationId={spa.Location.Id}", TestSpa.Json, Ct))!;
        var wrongPin = await reception.PutAsJsonAsync(path, new LineDiscountInput(0, 25m, new SupervisorApproval(owner.Id, "000000")), TestSpa.Json, Ct);
        var byColleague = await reception.PutAsJsonAsync(path, new LineDiscountInput(0, 25m, new SupervisorApproval(other.Id, "4711")), TestSpa.Json, Ct);
        var approved = await Read<BillDto>(await reception.PutAsJsonAsync(path,
            new LineDiscountInput(0, 25m, new SupervisorApproval(owner.Id, "258014")), TestSpa.Json, Ct));

        Assert.Equal([owner.Id], approvers.Select(a => a.UserId));
        Assert.Equal(HttpStatusCode.Forbidden, wrongPin.StatusCode);
        Assert.Contains("PIN der Freigabe", await wrongPin.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, byColleague.StatusCode);
        Assert.Contains("nicht freigeben", await byColleague.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal((19.75m, "Rabatt 25 %"), (approved.Lines[0].Discount, approved.Lines[0].DiscountNote));

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        Assert.Equal(owner.Id, await db.BillLines.Where(l => l.Id == bill.Lines[0].Id).Select(l => l.DiscountApprovedByUserId).SingleAsync(Ct));

        // Kundenkartei: dieselbe Freigabe.
        var customerPath = $"/api/customers/{spa.Customer.Id}/discount";
        var withoutApproval = await reception.PutAsJsonAsync(customerPath, new CustomerDiscountInput(30m), TestSpa.Json, Ct);
        var customer = await Read<CustomerDto>(await reception.PutAsJsonAsync(customerPath,
            new CustomerDiscountInput(30m, CustomerDiscountScope.All, new SupervisorApproval(owner.Id, "258014")), TestSpa.Json, Ct));
        Assert.Equal(HttpStatusCode.Forbidden, withoutApproval.StatusCode);
        Assert.Equal(new CustomerDiscount(30m), customer.Discount);
        Assert.Equal(owner.Id, await db.Customers.Where(c => c.Id == spa.Customer.Id).Select(c => c.DiscountApprovedByUserId).SingleAsync(Ct));
    }

    [Fact]
    public async Task Einzweckgutschein_wird_beim_Verkauf_versteuert_und_bei_der_Einloesung_nicht_noch_einmal()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var sale = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        sale = await spa.PostAsync<BillDto>($"/api/pos/bills/{sale.Id}/lines",
            VoucherLine(VoucherKind.SinglePurpose, null, spa.MassageTreatment.Id), Ct);
        var sold = await CheckoutAsync(spa, sale.Id, null, Cash(79m));
        var voucher = Assert.Single(sold.IssuedVouchers);

        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        var redeemed = await CheckoutAsync(spa, bill.Id, null, new PaymentInput(PaymentMethod.Voucher, 0, voucher.Code, null));

        Assert.Equal(13.17m, Assert.Single(sold.Taxes).Tax);
        Assert.Equal(0m, redeemed.Total);
        Assert.Empty(redeemed.Payments);
        Assert.Equal(0m, Assert.Single(redeemed.Taxes).Tax);
        Assert.Equal(-79m, redeemed.Lines[1].Amount);
        Assert.Equal(VoucherStatus.Redeemed, (await spa.GetAsync<VoucherDto>($"/api/pos/vouchers/{voucher.Code}", Ct)).Status);
    }

    [Fact]
    public async Task Paket_wird_beim_Kauf_versteuert_je_Termin_eingeloest_und_steht_im_Kalender()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var package = VoucherLine(VoucherKind.SinglePurpose, 200m, spa.MassageTreatment.Id) with { Units = 3, ValidUntil = ViennaToday.AddYears(1) };
        var anonymous = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        var withoutGuest = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{anonymous.Id}/lines", package, TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, withoutGuest.StatusCode);

        // Heute bezahlt der Gast seine Massage und kauft dazu einen 3er-Block zum Paketpreis.
        var today = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        await spa.SetStatusAsync(today.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [today.Id]), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines", package, Ct);
        var sold = await CheckoutAsync(spa, bill.Id, null, Cash(279m));
        var voucher = Assert.Single(sold.IssuedVouchers);

        Assert.Equal("Paket 3× Massage", sold.Lines[1].Description);
        Assert.Equal(279m, sold.Total);
        Assert.Equal((3, 3, spa.Customer.Id), (voucher.Units, voucher.UnitsLeft, voucher.CustomerId));
        var week = TestSpa.Monday.AddDays(7);
        var first = await spa.BookOkAsync(TestSpa.At(10, date: week), Ct, employee: spa.Anna.Id);
        var second = await spa.BookOkAsync(TestSpa.At(10, date: week), Ct, employee: spa.Ben.Id);
        var day = await spa.GetAsync<CalendarDay>($"/api/locations/{spa.Location.Id}/calendar?date={week:yyyy-MM-dd}", Ct);
        Assert.Equal(new GuestPackage(spa.MassageTreatment.Id, "Massage", 3, 3, ViennaToday.AddYears(1)),
            Assert.Single(Assert.Single(day.Guests!).Packages!));
        Assert.Equal(voucher.Code, Assert.Single(await spa.GetAsync<List<VoucherDto>>($"/api/pos/customers/{spa.Customer.Id}/packages", Ct)).Code);

        // Zwei Termine auf einer Rechnung: beide werden abgezogen, zu zahlen bleibt nichts.
        await spa.SetStatusAsync(first.Id, AppointmentStatus.CheckedIn, Ct);
        await spa.SetStatusAsync(second.Id, AppointmentStatus.CheckedIn, Ct);
        var visit = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [first.Id, second.Id]), Ct);
        var redeemed = await CheckoutAsync(spa, visit.Id, null, new PaymentInput(PaymentMethod.Voucher, 0, voucher.Code, null));
        var after = await spa.GetAsync<VoucherDto>($"/api/pos/vouchers/{voucher.Code}", Ct);

        Assert.Equal(0m, redeemed.Total);
        Assert.Equal(0m, Assert.Single(redeemed.Taxes).Tax);
        Assert.Equal([$"Paket {voucher.Code} eingelöst (1/3)", $"Paket {voucher.Code} eingelöst (2/3)"],
            redeemed.Lines.Where(l => l.Amount < 0).Select(l => l.Description));
        Assert.Equal((1, VoucherStatus.Active), (after.UnitsLeft, after.Status));
        Assert.Equal(200m - 2 * 66.67m, after.Balance);
        var storno = await spa.Client.PostAsJsonAsync($"/api/pos/receipts/{sold.Id}/void", new VoidRequest("Paket zurück"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, storno.StatusCode);

        // Storno der Einlösung gibt beide Behandlungen zurück.
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{redeemed.Id}/void", new VoidRequest("Falsch abgezogen"), Ct);
        var restored = await spa.GetAsync<VoucherDto>($"/api/pos/vouchers/{voucher.Code}", Ct);
        Assert.Equal((3, 200m), (restored.UnitsLeft, restored.Balance));

        // Wieder offen: die letzte Behandlung leert das Paket.
        var three = await CheckoutAsync(spa, visit.Id, null, new PaymentInput(PaymentMethod.Voucher, 0, voucher.Code, null));
        Assert.Equal(0m, three.Total);
        var lastDay = TestSpa.Monday.AddDays(14);
        var last = await spa.BookOkAsync(TestSpa.At(10, date: lastDay), Ct, employee: spa.Anna.Id);
        await spa.SetStatusAsync(last.Id, AppointmentStatus.CheckedIn, Ct);
        var lastBill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [last.Id]), Ct);
        await CheckoutAsync(spa, lastBill.Id, null, new PaymentInput(PaymentMethod.Voucher, 0, voucher.Code, null));
        var empty = await spa.GetAsync<VoucherDto>($"/api/pos/vouchers/{voucher.Code}", Ct);
        Assert.Equal((0, 0m, VoucherStatus.Redeemed), (empty.UnitsLeft, empty.Balance, empty.Status));
        Assert.Empty(await spa.GetAsync<List<VoucherDto>>($"/api/pos/customers/{spa.Customer.Id}/packages", Ct));
    }

    [Fact]
    public async Task Verwerfen_nach_dem_Storno_schliesst_die_Rechnung_und_behaelt_die_Belege_nur_ohne_bezahlte_Position()
    {
        // Given ein Termin über 79,00, in zwei Teilen bezahlt
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        var line = Assert.Single(bill.Lines).Id;
        var first = await CheckoutAsync(spa, bill.Id, [new LineAllocation(line, 40m)], Cash(40m));
        var second = await CheckoutAsync(spa, bill.Id, null, Cash(39m));
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{second.Id}/void", new VoidRequest("Falsch kassiert"), Ct);

        // When verworfen wird, solange noch ein Teil bezahlt ist, Then wird abgelehnt
        var paid = await spa.Client.DeleteAsync($"/api/pos/bills/{bill.Id}", Ct);
        Assert.Equal(HttpStatusCode.BadRequest, paid.StatusCode);

        // When nach dem Storno aller Belege verworfen wird
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{first.Id}/void", new VoidRequest("Falsch kassiert"), Ct);
        var discarded = await spa.Client.DeleteAsync($"/api/pos/bills/{bill.Id}", Ct);

        // Then ist die Rechnung ohne Positionen abgeschlossen, die Belege bleiben, und der Termin lässt sich neu abrechnen
        Assert.True(discarded.IsSuccessStatusCode, await discarded.Content.ReadAsStringAsync(Ct));
        var closed = await spa.GetAsync<BillDto>($"/api/pos/bills/{bill.Id}", Ct);
        Assert.Equal(BillStatus.Settled, closed.Status);
        Assert.Empty(closed.Lines);
        var original = await spa.GetAsync<ReceiptDto>($"/api/pos/receipts/{first.Id}", Ct);
        Assert.Equal(40m, original.Total);
        Assert.NotNull(original.VoidedByReceiptId);
        await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(2)]
    public async Task Anzahlung_mit_Einzweckgutschein_oder_Paket_ueber_den_vollen_Preis_wird_mit_Grund_abgelehnt(int? units)
    {
        // Given ein Gutschein oder Paket zum vollen Preis und ein Termin mit 30,00 Anzahlung
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var full = await SellTreatmentVoucherAsync(spa, register, 79m * (units ?? 1), units);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        var deposit = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{deposit.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, 30m, 0, null, null, null, null, null), Ct);
        await CheckoutAsync(spa, deposit.Id, null, Cash(30m));
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);

        // When mit dem vollen Abzug kassiert wird
        var refused = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Voucher, 0, full.Code, null)]), TestSpa.Json, Ct);

        // Then nennt die Ablehnung die Anzahlung und wer sie retournieren darf, und am Gutschein ändert sich nichts
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var body = await refused.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Auf dem Termin liegt eine Anzahlung von", body, StringComparison.Ordinal);
        Assert.Contains("30,00", body, StringComparison.Ordinal);
        Assert.Contains("Inhaber und Manager", body, StringComparison.Ordinal);
        var untouched = await spa.GetAsync<VoucherDto>($"/api/pos/vouchers/{full.Code}", Ct);
        Assert.Equal((full.Balance, full.UnitsLeft), (untouched.Balance, untouched.UnitsLeft));

        // And ein Gutschein genau über den Rest nach der Anzahlung geht weiter
        if (units is null)
        {
            var rest = await SellTreatmentVoucherAsync(spa, register, 49m, null);
            var receipt = await CheckoutAsync(spa, bill.Id, null, new PaymentInput(PaymentMethod.Voucher, 0, rest.Code, null));
            Assert.Equal(0m, receipt.Total);
        }
    }

    private static async Task<VoucherDto> SellTreatmentVoucherAsync(TestSpa spa, CashRegisterDto register, decimal price, int? units)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, spa.Customer.Id, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            VoucherLine(VoucherKind.SinglePurpose, price, spa.MassageTreatment.Id) with { Units = units }, Ct);
        return Assert.Single((await CheckoutAsync(spa, bill.Id, null, Cash(price))).IssuedVouchers);
    }

    [Fact]
    public async Task Storno_braucht_einen_Grund_zaehlt_negativ_und_oeffnet_die_Rechnung_wieder()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        var receipt = await CheckoutAsync(spa, bill.Id, null, new PaymentInput(PaymentMethod.Card, 79m, null, null));

        var withoutReason = await spa.Client.PostAsJsonAsync($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest(" "), TestSpa.Json, Ct);
        var voided = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Falsche Behandlung"), Ct);
        var twice = await spa.Client.PostAsJsonAsync($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Nochmal"), TestSpa.Json, Ct);
        var reopened = await spa.GetAsync<BillDto>($"/api/pos/bills/{bill.Id}", Ct);
        var again = await CheckoutAsync(spa, bill.Id, null, Cash(79m));

        Assert.Equal(HttpStatusCode.BadRequest, withoutReason.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal(ReceiptKind.Void, voided.Kind);
        Assert.Equal(-79m, voided.Total);
        Assert.Equal(receipt.Id, voided.VoidsReceiptId);
        Assert.Equal(-79m, Assert.Single(voided.Payments).Amount);
        Assert.Equal(RksvCode.VoidMarker, voided.FiscalCode!.Split('_')[10]);
        Assert.Equal("-79,00", voided.FiscalCode.Split('_')[5]);
        Assert.Equal(voided.Id, (await spa.GetAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}", Ct)).VoidedByReceiptId);
        Assert.Equal(BillStatus.Open, reopened.Status);
        Assert.Equal(79m, reopened.Open);
        // Umsatzzähler: +79 −79 +79.
        Assert.Equal(7900, await DecryptTurnoverAsync(register.Id, again.FiscalCode!.Split('_')[10], again.Number));
    }

    [Fact]
    public async Task Bei_Ausfall_der_Signatureinrichtung_wird_weiter_kassiert_und_danach_ein_Nullbeleg_erstellt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var device = fixture.Factory.Services.GetRequiredService<TestSignatureDeviceSwitch>();

        device.SetFailing(register.Id, true);
        var failed = await SellArticleAsync(spa, register);
        var duringFailure = await spa.GetAsync<CashRegisterDto>($"/api/pos/registers/{register.Id}", Ct);
        device.SetFailing(register.Id, false);
        var recovered = await SellArticleAsync(spa, register);
        var receipts = await spa.GetAsync<List<ReceiptDto>>($"/api/pos/registers/{register.Id}/receipts?date={ViennaToday:yyyy-MM-dd}", Ct);

        Assert.True(failed.SignatureDeviceFailed);
        Assert.EndsWith("_" + Convert.ToBase64String(Encoding.UTF8.GetBytes("Sicherheitseinrichtung ausgefallen")), failed.FiscalCode, StringComparison.Ordinal);
        Assert.NotNull(duringFailure.SignatureDeviceFailedSince);
        Assert.Contains(duringFailure.Warnings, w => w.Contains("ausgefallen", StringComparison.Ordinal));
        Assert.False(recovered.SignatureDeviceFailed);
        Assert.Equal(failed.Number + 2, recovered.Number);
        Assert.Contains(receipts, r => r.Kind == ReceiptKind.Null && r.Number == failed.Number + 1 && !r.SignatureDeviceFailed);
        Assert.Null((await spa.GetAsync<CashRegisterDto>($"/api/pos/registers/{register.Id}", Ct)).SignatureDeviceFailedSince);
    }

    [Fact]
    public async Task Tagesabschluss_rechnet_Kassenbestand_und_Differenz()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var account = await spa.PostAsync<RevenueAccountDto>("/api/pos/revenue-accounts",
            new RevenueAccountInput($"48{Random.Shared.Next(10000, 99999)}", "Erlöse Shop Hotel", "KST-SHOP"), Ct);
        var shop = await spa.PostAsync<ArticleDto>("/api/pos/articles", new ArticleInput("Bademantel", 60m, TaxCategory.Normal, account.Id), Ct);
        await spa.PostAsync<CashMovementDto>($"/api/pos/registers/{register.Id}/cash-movements",
            new CashMovementInput(CashMovementKind.Deposit, 150m, "Wechselgeld"), Ct);
        await SellArticleAsync(spa, register, shop.Id, Cash(100m));
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines", ArticleLine(shop.Id, 1), Ct);
        await CheckoutAsync(spa, bill.Id, null, new PaymentInput(PaymentMethod.InstantTransfer, 60m, null, "SEPA Inst"));
        await spa.PostAsync<CashMovementDto>($"/api/pos/registers/{register.Id}/cash-movements",
            new CashMovementInput(CashMovementKind.Withdrawal, 50m, "Bank"), Ct);

        var closing = await spa.PostAsync<DayClosingDto>($"/api/pos/registers/{register.Id}/day-closings", new DayClosingInput(158m, null), Ct);
        var next = await spa.GetAsync<DayClosingDto>($"/api/pos/registers/{register.Id}/day-report", Ct);

        Assert.Equal(2, closing.ReceiptCount);
        Assert.Equal(120m, closing.Revenue);
        Assert.Equal([new PaymentTotal(PaymentMethod.Cash, 60m), new PaymentTotal(PaymentMethod.InstantTransfer, 60m)], closing.Payments);
        Assert.Equal(160m, closing.ExpectedCash);
        Assert.Equal(-2m, closing.Difference);
        var shopTotal = Assert.Single(closing.Accounts);
        Assert.Equal(("KST-SHOP", 120m, 100m), (shopTotal.CostCenter, shopTotal.Gross, shopTotal.Net));
        Assert.Equal(0, next.ReceiptCount);
        Assert.Equal(158m, next.OpeningCash);
    }

    [Fact]
    public async Task Zu_wenig_bezahlt_wird_abgelehnt_und_es_entsteht_kein_Beleg()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);

        var response = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [Cash(50m)]), TestSpa.Json, Ct);
        var tooMuchCard = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 100m, null, null)]), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooMuchCard.StatusCode);
        Assert.Equal(1, (await spa.GetAsync<CashRegisterDto>($"/api/pos/registers/{register.Id}", Ct)).LastReceiptNumber);
        Assert.Equal(79m, (await spa.GetAsync<BillDto>($"/api/pos/bills/{bill.Id}", Ct)).Open);
    }

    [Fact]
    public async Task Gleichzeitiges_Kassieren_ergibt_lueckenlose_Belegnummern()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);

        var receipts = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => SellArticleAsync(spa, register)));

        Assert.Equal(Enumerable.Range(2, 8).Select(i => (long)i), receipts.Select(r => r.Number).Order());
        var dep = await spa.GetAsync<DepExport>($"/api/pos/registers/{register.Id}/dep", Ct);
        var jws = dep.Groups[0].Receipts;
        for (var i = 1; i < jws.Count; i++)
        {
            var chain = VerifyJws(jws[i], dep.Groups[0].Certificate).Split('_')[12];
            Assert.Equal(Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(jws[i - 1])), 0, 8), chain);
        }
    }

    [Fact]
    public async Task Schweizer_Kasse_kassiert_ohne_Signatur()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var swiss = await CreateRegisterAsync(spa, FiscalCountry.CH);
        var receipt = await SellArticleAsync(spa, swiss);

        Assert.Null(receipt.FiscalCode);
        Assert.Equal(8.1m, Assert.Single(receipt.Taxes).Percent);
    }

    [Fact]
    public async Task Sofortueberweisung_liefert_EPC_QR_Code_des_offenen_Betrags()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);

        var qr = await spa.GetAsync<InstantTransferQr>($"/api/pos/bills/{bill.Id}/instant-transfer", Ct);

        var lines = qr.Payload.Split('\n');
        Assert.Equal(["BCD", "002", "1", "SCT"], lines[..4]);
        Assert.Equal("AT611904300234573201", lines[6]);
        Assert.Equal("EUR79.00", lines[7]);
    }

    [Fact]
    public async Task Jahresbelegstatus_beginnt_mit_der_Faelligkeit_der_Kassa()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var clock = new MovableTime(new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero));
        var pos = ActivatorUtilities.CreateInstance<PosService>(scope.ServiceProvider, clock);
        var created = (await pos.CreateRegisterAsync(RegisterInput(spa, FiscalCountry.AT), Ct)).Value!;
        Assert.Null(created.YearlyReceipt);
        Assert.Empty(created.PendingYearlyReceipts!);

        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var register = await db.CashRegisters.SingleAsync(r => r.Id == created.Id, Ct);
        clock.Now = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
        Assert.Null((await pos.RegisterDtoAsync(register, Ct)).YearlyReceipt);
        clock.Now = clock.Now.AddDays(1);
        Assert.Equal(new YearlyReceiptStatusDto(2026, null, false, true), (await pos.RegisterDtoAsync(register, Ct)).YearlyReceipt);

        clock.Now = new(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);
        Assert.Equal(new YearlyReceiptStatusDto(2026, null, false, false), (await pos.RegisterDtoAsync(register, Ct)).YearlyReceipt);
        clock.Now = new(2027, 12, 15, 10, 0, 0, TimeSpan.Zero);
        Assert.Equal(new YearlyReceiptStatusDto(2027, null, false, true), (await pos.RegisterDtoAsync(register, Ct)).YearlyReceipt);
        register.IsActive = false;
        Assert.Null((await pos.RegisterDtoAsync(register, Ct)).YearlyReceipt);
    }

    [Fact]
    public async Task Ausserbetriebnahme_erhaelt_den_offenen_Abschluss_eines_frueheren_Betriebsjahres()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var clock = new MovableTime(new(2026, 12, 27, 10, 0, 0, TimeSpan.Zero));
        var pos = ActivatorUtilities.CreateInstance<PosService>(scope.ServiceProvider, clock);
        var register = (await pos.CreateRegisterAsync(RegisterInput(spa, FiscalCountry.AT), Ct)).Value!;

        await SellAsync(pos, register.Id, 10m);
        var device = fixture.Factory.Services.GetRequiredService<TestSignatureDeviceSwitch>();
        device.SetFailing(register.Id, true);
        clock.Now = new(2027, 1, 2, 10, 0, 0, TimeSpan.Zero);
        await SellAsync(pos, register.Id, 3m);
        device.SetFailing(register.Id, false);

        Assert.Equal(ReceiptKind.Closing, (await pos.DecommissionAsync(register.Id, Ct)).Value!.Kind);
        var inactive = await db.CashRegisters.AsNoTracking().SingleAsync(r => r.Id == register.Id, Ct);
        var closed = await pos.RegisterDtoAsync(inactive, Ct);
        Assert.False(closed.IsActive);
        Assert.Equal(new YearlyReceiptStatusDto(2026, null, false, false), closed.YearlyReceipt);
        foreach (var date in new[] { new DateOnly(2027, 11, 30), new(2027, 12, 1), new(2028, 1, 2) })
        {
            clock.Now = new(date, new TimeOnly(10, 0), TimeSpan.Zero);
            var later = await pos.RegisterDtoAsync(inactive, Ct);
            var visible = later.PendingYearlyReceipts!.Append(later.YearlyReceipt).OfType<YearlyReceiptStatusDto>();
            Assert.Equal(closed.YearlyReceipt, Assert.Single(visible));
            Assert.DoesNotContain(later.Warnings, w => w.Contains("Jahresbeleg 2026", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Monats_und_Jahresbeleg_entstehen_beim_ersten_Beleg_im_neuen_Zeitraum()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var clock = new MovableTime(new DateTimeOffset(2027, 1, 31, 12, 0, 0, TimeSpan.Zero));
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        // Ohne HTTP-Anfrage wie ein Hintergrundauftrag: der Mandant muss ausdrücklich gesetzt werden.
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use((await spa.GetAsync<CurrentUser>("/api/auth/me", Ct)).Access!.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var pos = new PosService(db, scope.ServiceProvider.GetRequiredService<FiscalizationResolver>(), clock, scope.ServiceProvider.GetRequiredService<IOptions<PaymentOptions>>(),
            scope.ServiceProvider.GetRequiredService<SiteIdentity>(), scope.ServiceProvider.GetRequiredService<FiscalProviderCatalog>(),
            scope.ServiceProvider.GetRequiredService<FiscalCredentialStore>());
        var register = (await pos.CreateRegisterAsync(RegisterInput(spa, FiscalCountry.AT), Ct)).Value!;

        var scheduler = ActivatorUtilities.CreateInstance<YearlyReceiptScheduler>(scope.ServiceProvider, clock);
        Assert.Equal(0, await CommandCount.OfAsync(() => scheduler.RunOnceAsync(Ct)));
        await ReceiptPdfTests.RenameAsync(spa, "Altes Spa", "Alte GmbH", "ATU11111111");
        clock.Now = new(2027, 2, 1, 9, 0, 0, TimeSpan.Zero);
        var february = (await pos.NullReceiptAsync(register.Id, Ct)).Value!;
        clock.Now = new(2028, 1, 2, 9, 0, 0, TimeSpan.Zero);
        var nextYear = (await pos.NullReceiptAsync(register.Id, Ct)).Value!;

        var kinds = await db.Receipts.AsNoTracking().Where(r => r.RegisterId == register.Id).OrderBy(r => r.Number).Select(r => r.Kind).ToListAsync(Ct);
        Assert.Equal([ReceiptKind.Start, ReceiptKind.Monthly, ReceiptKind.Null, ReceiptKind.Yearly, ReceiptKind.Null], kinds);
        // Auch die automatischen Belege tragen die Firma vom Ausstellen.
        await ReceiptPdfTests.RenameAsync(spa, "Neues Spa", "Neue GmbH", "ATU22222222");
        var ids = await db.Receipts.AsNoTracking().Where(r => r.RegisterId == register.Id).OrderBy(r => r.Number).Select(r => r.Id).ToListAsync(Ct);
        Assert.Equal([null, "Alte GmbH", "Alte GmbH", "Alte GmbH", "Alte GmbH"], (await pos.GetReceiptsAsync(ids, Ct)).Select(r => r.Company?.LegalName));
        Assert.Equal(3, february.Number);
        Assert.Equal(5, nextYear.Number);

        clock.Now = new(2028, 12, 14, 10, 0, 0, TimeSpan.Zero);
        Assert.Equal(PosErrorKind.Conflict, (await pos.YearlyReceiptAsync(register.Id, Ct)).Error!.Kind);
        clock.Now = clock.Now.AddDays(1);
        var manual = (await pos.YearlyReceiptAsync(register.Id, Ct)).Value!;
        Assert.Equal(manual.Id, (await pos.YearlyReceiptAsync(register.Id, Ct)).Value!.Id);
        Assert.Null((await pos.ConfirmAsync(register.Id, RegisterConfirmationKind.YearlyReceiptCheck, 2028, manual.Id, "owner", false, Ct)).Error);
        Assert.True((await pos.RegisterDtoAsync(await db.CashRegisters.FirstAsync(r => r.Id == register.Id, Ct), Ct)).YearlyReceipt!.Confirmed);
        await pos.NullReceiptAsync(register.Id, Ct);
        Assert.Equal(PosErrorKind.Conflict,
            (await pos.ConfirmAsync(register.Id, RegisterConfirmationKind.YearlyReceiptCheck, 2028, manual.Id, "owner", false, Ct)).Error!.Kind);
        clock.Now = new(2028, 12, 31, 22, 30, 0, TimeSpan.Zero);
        await using var concurrentScope = fixture.Factory.Services.CreateAsyncScope();
        concurrentScope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var concurrent = ActivatorUtilities.CreateInstance<PosService>(concurrentScope.ServiceProvider, clock);
        var secondary = (await pos.CreateRegisterAsync(RegisterInput(spa, FiscalCountry.AT), Ct)).Value!;
        var manualRace = concurrent.YearlyReceiptAsync(register.Id, Ct);
        await Task.WhenAll(pos.ScheduleYearlyAsync(clock.Now, (id, error) => Assert.Fail($"{id}: {error}"), Ct), manualRace);
        Assert.Equal(0, await CommandCount.OfAsync(() =>
            pos.ScheduleYearlyAsync(clock.Now, (id, error) => Assert.Fail($"{id}: {error}"), Ct),
            sql => sql.CommandText.Contains("WITH parts AS", StringComparison.Ordinal)));
        var scheduledId = await db.Receipts.Where(r => r.RegisterId == register.Id && r.ClosingYear == 2028)
            .OrderByDescending(r => r.Number).Select(r => r.Id).FirstAsync(Ct);
        var scheduled = (await pos.YearlyReceiptAsync(register.Id, Ct)).Value!;
        Assert.Equal(scheduledId, scheduled.Id);
        Assert.Equal(scheduledId, (await manualRace).Value!.Id);
        Assert.Equal(2, await db.Receipts.CountAsync(r => r.RegisterId == register.Id && r.ClosingYear == 2028, Ct));
        var secondaryId = await db.Receipts.Where(r => r.RegisterId == secondary.Id && r.ClosingYear == 2028).Select(r => r.Id).SingleAsync(Ct);
        await pos.ConfirmAsync(secondary.Id, RegisterConfirmationKind.YearlyReceiptCheck, 2028, secondaryId, "owner", false, Ct);
        var reportPath = $"/api/reports/locations/{spa.Location.Id}/compliance?date=2029-01-02";
        var reminders = (await spa.GetAsync<ComplianceReportDto>(reportPath, Ct)).Reminders;
        Assert.Contains(reminders, r => r.Contains(register.Code, StringComparison.Ordinal) && r.Contains("2028", StringComparison.Ordinal));
        Assert.DoesNotContain(reminders, r => r.Contains(secondary.Code, StringComparison.Ordinal) && r.Contains("2028", StringComparison.Ordinal));
        await pos.ConfirmAsync(register.Id, RegisterConfirmationKind.YearlyReceiptCheck, 2028, scheduled.Id, "owner", false, Ct);
        Assert.DoesNotContain((await spa.GetAsync<ComplianceReportDto>(reportPath, Ct)).Reminders, r => r.Contains("Jahresbeleg 2028", StringComparison.Ordinal));
        Assert.NotEqual(manual.Id, scheduled.Id);
        Assert.Equal(scheduled.Number, await db.Receipts.Where(r => r.RegisterId == register.Id).MaxAsync(r => r.Number, Ct));
        clock.Now = clock.Now.AddDays(1);
        Assert.Equal(scheduled.Number + 1, (await pos.NullReceiptAsync(register.Id, Ct)).Value!.Number);

        clock.Now = new(2029, 12, 31, 22, 30, 0, TimeSpan.Zero);
        var device = fixture.Factory.Services.GetRequiredService<TestSignatureDeviceSwitch>();
        device.SetFailing(register.Id, true);
        var failed = (await pos.YearlyReceiptAsync(register.Id, Ct)).Value!;
        Assert.True(failed.SignatureDeviceFailed);
        Assert.Equal(PosErrorKind.Conflict,
            (await pos.ConfirmAsync(register.Id, RegisterConfirmationKind.YearlyReceiptCheck, 2029, failed.Id, "owner", false, Ct)).Error!.Kind);
        clock.Now = clock.Now.AddDays(1);
        var januaryBill = (await pos.CreateBillAsync(new(register.Id, null, []), Ct)).Value!;
        await pos.AddLineAsync(januaryBill.Id, new(BillLineKind.Custom, null, null, 1, 3m, 0, "Januar",
            TaxCategory.Normal, PosModel.Treatments.Id, null, null), true, Ct);
        Assert.Null((await pos.CheckoutAsync(januaryBill.Id, new(null, [new(PaymentMethod.Cash, 3m, null, null)]), "owner", Ct)).Error);
        device.SetFailing(register.Id, false);
        await pos.NullReceiptAsync(register.Id, Ct);
        Assert.Empty(await db.Receipts.Where(r => r.RegisterId == register.Id && r.ClosingYear == 2029 && !r.SignatureDeviceFailed).Select(r => r.Id).ToListAsync(Ct));
        var open = await pos.RegisterDtoAsync(await db.CashRegisters.FirstAsync(r => r.Id == register.Id, Ct), Ct);
        Assert.Contains(open.Warnings, w => w.Contains("Jahresbeleg 2029", StringComparison.Ordinal) && w.Contains("Umsatzzähler", StringComparison.Ordinal));
        Assert.Null(open.YearlyReceipt!.ReceiptId);
        clock.Now = new(2031, 12, 15, 10, 0, 0, TimeSpan.Zero);
        Assert.Null((await pos.YearlyReceiptAsync(register.Id, Ct)).Error);
        Assert.Single(await db.Receipts.Where(r => r.RegisterId == register.Id && r.ClosingYear == 2030 && !r.SignatureDeviceFailed).ToListAsync(Ct));

        // Alter Jahreswechsel über eine Betriebspause. Am Standort war es schon der 1. Januar 2033.
        clock.Now = new(2032, 12, 31, 23, 30, 0, TimeSpan.Zero);
        var legacy = (await pos.CreateRegisterAsync(RegisterInput(spa, FiscalCountry.AT), Ct)).Value!;
        clock.Now = new(2035, 1, 1, 9, 0, 0, TimeSpan.Zero);
        await pos.NullReceiptAsync(legacy.Id, Ct);
        var original = await db.Receipts.AsNoTracking().SingleAsync(r => r.RegisterId == legacy.Id && r.Kind == ReceiptKind.Yearly, Ct);
        await db.Receipts.Where(r => r.Id == original.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.ClosingYear, (int?)null), Ct);
        await db.Locations.Where(l => l.Id == spa.Location.Id).ExecuteUpdateAsync(s => s.SetProperty(l => l.TimeZone, "America/Los_Angeles"), Ct);
        var legacyStatus = await pos.RegisterDtoAsync(await db.CashRegisters.SingleAsync(r => r.Id == legacy.Id, Ct), Ct);
        Assert.Contains(legacyStatus.PendingYearlyReceipts!, r => r.Year == 2033 && r.ReceiptId == original.Id);
        Assert.Null(legacyStatus.YearlyReceipt);
        Assert.DoesNotContain(legacyStatus.Warnings, w => w.Contains("2034 fehlt", StringComparison.Ordinal));
        Assert.Null((await pos.ConfirmAsync(legacy.Id, RegisterConfirmationKind.YearlyReceiptCheck, 2033, original.Id, "owner", false, Ct)).Error);
        var checkedStatus = await pos.RegisterDtoAsync(await db.CashRegisters.SingleAsync(r => r.Id == legacy.Id, Ct), Ct);
        Assert.Contains(checkedStatus.Confirmations!, c => c.Year == 2033 && c.ReceiptId == original.Id);
        Assert.Null(checkedStatus.YearlyReceipt);
        var preserved = await db.Receipts.AsNoTracking().SingleAsync(r => r.Id == original.Id, Ct);
        Assert.Equal((original.FiscalCode, original.FiscalSignature), (preserved.FiscalCode, preserved.FiscalSignature));
        Assert.Null(preserved.ClosingYear);
    }

    [Fact]
    public async Task FinanzOnline_zeigt_den_amtlichen_Pruefwert_und_nur_AT_Registrierungsdaten()
    {
        Assert.Equal("qx6p", RksvCode.TurnoverKeyChecksum("cWhay3H4asTvRzXzXGZQ3KyBEu9BZaIxl8J+L4Bhr5A="));
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var route = $"/api/pos/registers/{register.Id}/fiscal-registration";
        using var result = await spa.Client.GetAsync(route, Ct);
        Assert.True(result.IsSuccessStatusCode);
        Assert.True(result.Headers.CacheControl?.NoStore);
        var data = (await result.Content.ReadFromJsonAsync<FiscalRegistrationDto>(TestSpa.Json, Ct))!;
        Assert.Equal(register.Code, data.RegisterCode);
        Assert.True(data.IsPractice);
        Assert.Equal(RksvCode.TurnoverKeyChecksum(data.TurnoverKey), data.Checksum);
        var swiss = await CreateRegisterAsync(spa, FiscalCountry.CH);
        using var unavailable = await spa.Client.GetAsync($"/api/pos/registers/{swiss.Id}/fiscal-registration", Ct);
        Assert.Equal(HttpStatusCode.Conflict, unavailable.StatusCode);
        var foreign = await TestSpa.CreateAsync(fixture, Ct);
        using var other = await foreign.Client.GetAsync(route, Ct);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var denied = await reception.GetAsync(route, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var confirmation = await spa.Client.PutAsync($"/api/pos/registers/{register.Id}/confirmations/StartReceiptCheck", null, Ct);
        var stored = await confirmation.Content.ReadFromJsonAsync<RegisterConfirmationDto>(TestSpa.Json, Ct);
        Assert.False(string.IsNullOrWhiteSpace(stored!.ConfirmedByName));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Jahresende_bleibt_an_Fiskalzeit_und_Jahresendzaehler_gebunden(bool januarySale)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var clock = new MovableTime(new(2028, 12, 27, 10, 0, 0, TimeSpan.Zero));
        var pos = ActivatorUtilities.CreateInstance<PosService>(scope.ServiceProvider, clock);
        var register = (await pos.CreateRegisterAsync(RegisterInput(spa, FiscalCountry.AT), Ct)).Value!;
        await SellAsync(pos, register.Id, 10m);
        var device = fixture.Factory.Services.GetRequiredService<TestSignatureDeviceSwitch>();
        device.SetFailing(register.Id, true);
        clock.Now = new(2028, 12, 31, 23, 10, 0, TimeSpan.Zero);
        if (januarySale)
        {
            await SellAsync(pos, register.Id, 3m);
        }
        else
        {
            await pos.NullReceiptAsync(register.Id, Ct);
        }
        device.SetFailing(register.Id, false);
        if (januarySale)
        {
            await db.Locations.Where(l => l.Id == spa.Location.Id).ExecuteUpdateAsync(s => s.SetProperty(l => l.TimeZone, "America/Los_Angeles"), Ct);
            clock.Now = clock.Now.AddDays(2);
            await pos.NullReceiptAsync(register.Id, Ct);
        }
        else
        {
            clock.Now = new(2029, 12, 15, 10, 0, 0, TimeSpan.Zero);
            Assert.Null((await pos.YearlyReceiptAsync(register.Id, Ct)).Error);
            Assert.Null((await pos.YearlyReceiptAsync(register.Id, Ct)).Error);
        }
        var signed = await db.Receipts.Where(r => r.RegisterId == register.Id && r.ClosingYear == 2028 && !r.SignatureDeviceFailed)
            .Select(r => r.Id).ToListAsync(Ct);
        Assert.Equal(januarySale ? 0 : 1, signed.Count);
        if (januarySale)
        {
            // Simuliert die frühere Fehlzuordnung eines echten 13-Euro-Zählerstands zum 10-Euro-Abschluss.
            clock.Now = new(2029, 12, 15, 12, 0, 0, TimeSpan.Zero);
            var misplaced = (await pos.YearlyReceiptAsync(register.Id, Ct)).Value!;
            await db.Receipts.Where(r => r.Id == misplaced.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.ClosingYear, 2028), Ct);
            var rejected = await pos.ConfirmAsync(register.Id, RegisterConfirmationKind.YearlyReceiptCheck, 2028, misplaced.Id, "owner", false, Ct);
            Assert.Equal(PosErrorKind.Conflict, rejected.Error!.Kind);
            await db.Receipts.Where(r => r.RegisterId == register.Id && r.Number == 1)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.FiscalCode, (string?)null), Ct);
            Assert.Equal(PosErrorKind.Conflict, (await pos.YearlyReceiptAsync(register.Id, Ct)).Error!.Kind);
        }
    }

    [Fact]
    public async Task Online_Kassenauswahl_bevorzugt_echte_lokale_Kassa_und_behaelt_Uebungsrueckfall()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var practice = await CreateRegisterAsync(spa);
        var real = await CreateRegisterAsync(spa, FiscalCountry.CH);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var pos = scope.ServiceProvider.GetRequiredService<PosService>();
        Assert.Equal(real.Id, (await pos.SelectOnlineRegisterAsync(spa.Location.Id, Ct))!.Id);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        await db.CashRegisters.Where(r => r.Id == real.Id).ExecuteUpdateAsync(setters => setters.SetProperty(r => r.SiteId, Guid.NewGuid()), Ct);
        Assert.Equal(practice.Id, (await pos.SelectOnlineRegisterAsync(spa.Location.Id, Ct))!.Id);
    }

    [Fact]
    public async Task Jahresabschluss_Migration_erhaelt_Jahr_und_Person_beim_Downgrade()
    {
        var connection = await fixture.CreateDatabaseAsync(Ct);
        await using var db = new AispaDbContextDesignTimeFactory().CreateDbContext([]);
        db.Database.SetConnectionString(connection);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE SCHEMA aispa;
            CREATE TABLE aispa."Tenants" ("Id" uuid PRIMARY KEY);
            CREATE TABLE aispa."CashRegisters" ("Id" uuid PRIMARY KEY, "TenantId" uuid REFERENCES aispa."Tenants");
            CREATE TABLE aispa."Receipts" ("Id" uuid PRIMARY KEY, "RegisterId" uuid REFERENCES aispa."CashRegisters", "TenantId" uuid REFERENCES aispa."Tenants");
            """, Ct);
        var migration = new AispaStudio.Api.Data.Migrations.FiscalYearlyReceipts();
        async Task MigrateAsync(bool up, Migration? selected = null)
        {
            await using var tx = await db.Database.BeginTransactionAsync(Ct);
            selected ??= migration;
            var ops = up ? selected.UpOperations : selected.DownOperations;
            foreach (var command in db.GetService<IMigrationsSqlGenerator>().Generate(ops, db.GetService<IDesignTimeModel>().Model))
            {
                await db.Database.ExecuteSqlRawAsync(command.CommandText, Ct);
            }
            await tx.CommitAsync(Ct);
        }
        await MigrateAsync(true);
        var tenant = Guid.NewGuid();
        var register = Guid.NewGuid();
        var receipt = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""INSERT INTO aispa."Tenants" VALUES ({tenant})""", Ct);
        await db.Database.ExecuteSqlAsync($"""INSERT INTO aispa."CashRegisters" VALUES ({register}, {tenant})""", Ct);
        await db.Database.ExecuteSqlAsync($"""INSERT INTO aispa."Receipts" VALUES ({receipt}, {register}, {tenant}, 2028)""", Ct);
        await db.Database.ExecuteSqlAsync($"""INSERT INTO aispa."RegisterConfirmation" VALUES ({register}, 2, 2028, {receipt}, now(), 'tester', {tenant})""", Ct);
        await MigrateAsync(false);
        await MigrateAsync(true);
        Assert.Equal(2028, await db.Database.SqlQuery<int>($"""SELECT "ClosingYear" AS "Value" FROM aispa."Receipts" WHERE "Id" = {receipt}""").SingleAsync(Ct));
        Assert.Equal("tester", await db.Database.SqlQuery<string>($"""SELECT "ConfirmedBy" AS "Value" FROM aispa."RegisterConfirmation" WHERE "ReceiptId" = {receipt}""").SingleAsync(Ct));

        var checkpoints = new AispaStudio.Api.Data.Migrations.FiscalHistoryCheckpoint();
        await db.Database.ExecuteSqlRawAsync("""ALTER TABLE aispa."Receipts" ADD COLUMN "Number" bigint NOT NULL DEFAULT 1""", Ct);
        await MigrateAsync(true, checkpoints);
        var backfill = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO aispa_maintenance.fiscal_history_checkpoint (tenant_id,register_id,through_nr) VALUES ({tenant},{register},10);
            INSERT INTO aispa."Receipts" ("Id","TenantId","RegisterId","Number") VALUES ({backfill},{tenant},{register},2)
            """, Ct);
        async Task<long> WatermarkAsync() => await db.Database.SqlQuery<long>($"""
            SELECT through_nr AS "Value" FROM aispa_maintenance.fiscal_history_checkpoint WHERE tenant_id={tenant} AND register_id={register}
            """).SingleAsync(Ct);
        Assert.Equal(0, await WatermarkAsync());
        await db.Database.ExecuteSqlAsync($"""
            UPDATE aispa_maintenance.fiscal_history_checkpoint SET through_nr=10 WHERE tenant_id={tenant} AND register_id={register};
            DELETE FROM aispa."Receipts" WHERE "Id"={backfill}
            """, Ct);
        Assert.Equal(0, await WatermarkAsync());
        await MigrateAsync(false, checkpoints);
        Assert.Equal(2028, await db.Database.SqlQuery<int>($"""SELECT "ClosingYear" AS "Value" FROM aispa."Receipts" WHERE "Id" = {receipt}""").SingleAsync(Ct));
    }

    [Fact]
    public async Task Kasse_einer_anderen_Stelle_kassiert_hier_nicht_und_eine_Kasse_ohne_Stelle_gehoert_der_ersten()
    {
        // Abgleich (ADR 0041): zwei Stellen dürfen nicht an derselben Kasse Belege erzeugen, sonst entstehen zwei Signaturketten.
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var here = scope.ServiceProvider.GetRequiredService<SiteIdentity>().Get(db);
        Assert.NotNull(here);
        Assert.Equal(here, await db.CashRegisters.Where(r => r.Id == register.Id).Select(r => r.SiteId).SingleAsync(Ct));
        Assert.False(register.OtherSite);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);

        // Wie vom Abgleich gebracht: die Kasse gehört einer anderen Stelle.
        await db.CashRegisters.Where(r => r.Id == register.Id).ExecuteUpdateAsync(u => u.SetProperty(r => r.SiteId, Guid.NewGuid()), Ct);
        var shown = await spa.GetAsync<CashRegisterDto>($"/api/pos/registers/{register.Id}", Ct);
        Assert.True(shown.OtherSite);
        Assert.Contains(shown.Warnings, w => w.StartsWith("Diese Kassa kassiert an einer anderen Stelle", StringComparison.Ordinal));

        var other = await spa.Client.PostAsJsonAsync("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode);
        var refused = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/checkout", new CheckoutRequest(null, [Cash(79m)]), Ct);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var drawer = await spa.Client.PostAsJsonAsync($"/api/pos/registers/{register.Id}/cash-movements",
            new CashMovementInput(CashMovementKind.Deposit, 150m, "Wechselgeld"), Ct);
        Assert.Equal(HttpStatusCode.Conflict, drawer.StatusCode);
        var closing = await spa.Client.PostAsJsonAsync($"/api/pos/registers/{register.Id}/day-closings", new DayClosingInput(0m, null), Ct);
        Assert.Equal(HttpStatusCode.Conflict, closing.StatusCode);
        Assert.Equal(1, await db.Receipts.CountAsync(r => r.RegisterId == register.Id, Ct));

        // Kasse aus der Zeit vor der Zuordnung: die erste Stelle, die kassiert, übernimmt sie.
        await db.CashRegisters.Where(r => r.Id == register.Id).ExecuteUpdateAsync(u => u.SetProperty(r => r.SiteId, (Guid?)null), Ct);
        await CheckoutAsync(spa, bill.Id, null, Cash(79m));
        Assert.Equal(here, await db.CashRegisters.Where(r => r.Id == register.Id).Select(r => r.SiteId).SingleAsync(Ct));
    }

    [Fact]
    public async Task Digitaler_Euro_ist_vorbereitet_und_erst_eingeschaltet_waehlbar()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        var digital = new PaymentInput(PaymentMethod.DigitalEuro, bill.Open, null, "DE-TX-1");

        // Ausgeschaltet (Standard): nicht angeboten und abgelehnt.
        Assert.DoesNotContain(PaymentMethod.DigitalEuro, register.PaymentMethods);
        var refused = await spa.Client.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/checkout", new CheckoutRequest(null, [digital]), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("Digitaler Euro ist an dieser Kassa nicht verfügbar", await refused.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

        // Eingeschaltet: in Euro-Ländern wählbar, in der Schweiz nicht.
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var pos = new PosService(db, scope.ServiceProvider.GetRequiredService<FiscalizationResolver>(), TimeProvider.System,
            Options.Create(new PaymentOptions { DigitalEuro = true }), scope.ServiceProvider.GetRequiredService<SiteIdentity>(), scope.ServiceProvider.GetRequiredService<FiscalProviderCatalog>(),
            scope.ServiceProvider.GetRequiredService<FiscalCredentialStore>());
        var swiss = (await pos.CreateRegisterAsync(RegisterInput(spa, FiscalCountry.CH), Ct)).Value!;
        Assert.DoesNotContain(PaymentMethod.DigitalEuro, swiss.PaymentMethods);
        var austrian = pos.ToDto(await db.CashRegisters.AsNoTracking().FirstAsync(r => r.Id == register.Id, Ct));
        Assert.Contains(PaymentMethod.DigitalEuro, austrian.PaymentMethods);

        var receipt = (await pos.CheckoutAsync(bill.Id, new CheckoutRequest(null, [digital]), null, Ct)).Value!;
        var payment = Assert.Single(receipt.Payments);
        Assert.Equal((PaymentMethod.DigitalEuro, bill.Open), (payment.Method, payment.Amount));
    }

    [Theory]
    [InlineData("12.47", "-0.02")]
    [InlineData("12.48", "0.02")]
    [InlineData("12.42", "-0.02")]
    [InlineData("12.43", "0.02")]
    [InlineData("12.45", "0")]
    [InlineData("0", "0")]
    public void Fuenf_Rappen_Rundung(string due, string rounding) =>
        Assert.Equal(decimal.Parse(rounding, CultureInfo.InvariantCulture), PosService.CashRounding(decimal.Parse(due, CultureInfo.InvariantCulture)));

    [Fact]
    public async Task Schweizer_Kasse_rundet_Barzahlung_auf_5_Rappen_Karte_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa, FiscalCountry.CH);

        async Task<ReceiptDto> SellAsync(PaymentMethod method, decimal amount)
        {
            var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
            await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
                new BillLineInput(BillLineKind.Custom, null, null, 1, 12.48m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
            return await CheckoutAsync(spa, bill.Id, null, new PaymentInput(method, amount, null, null));
        }

        var cash = await SellAsync(PaymentMethod.Cash, 20m);
        var card = await SellAsync(PaymentMethod.Card, 12.48m);

        Assert.Equal(12.50m, cash.Total);
        Assert.Equal(7.50m, cash.Change);
        Assert.Contains(cash.Lines, l => l is { Description: "Rundungsdifferenz (5 Rappen)", Amount: 0.02m, TaxPercent: 0 });
        Assert.Equal(12.50m, Assert.Single(cash.Payments).Amount);
        Assert.Equal(12.48m, card.Total);
        Assert.DoesNotContain(card.Lines, l => l.Description.StartsWith("Rundung", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Beleg_fuer_den_Bondrucker_als_Text_und_ESC_POS()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var receipt = await SellArticleAsync(spa, register);

        var text = await spa.Client.GetStringAsync($"/api/pos/receipts/{receipt.Id}/print?format=Text&width=42", Ct);
        var escpos = await spa.Client.GetByteArrayAsync($"/api/pos/receipts/{receipt.Id}/print?format=EscPos", Ct);

        Assert.All(text.TrimEnd('\n').Split('\n'), line => Assert.True(line.Length <= 42, line));
        Assert.Contains("Summe EUR", text, StringComparison.Ordinal);
        Assert.Contains("12,50", text, StringComparison.Ordinal);
        Assert.Equal([0x1B, 0x40], escpos[..2]);
        Assert.NotNull(receipt.FiscalCode);
        Assert.True(escpos.AsSpan().IndexOf(Encoding.UTF8.GetBytes(receipt.FiscalCode!)) > 0);
        Assert.Equal([0x1D, 0x56, 0x42, 0], escpos[^4..]);
    }

    [Fact]
    public async Task Rechnung_mit_Empfaenger_und_Unternehmensangaben_des_Standorts()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var location = (await spa.GetAsync<List<LocationDto>>("/api/locations", Ct)).Single(l => l.Id == spa.Location.Id);
        var updated = await spa.PutAsync<LocationDto>($"/api/locations/{location.Id}", new LocationInput(location.Name, location.TimeZone,
            location.Currency, location.OpeningHours, location.Region, null,
            new LocationCompany("Test-Spa GmbH", " ATU12345678 ", "FN 123456a", "Handelsgericht Wien")), Ct);
        var register = await CreateRegisterAsync(spa);
        var receipt = await SellArticleAsync(spa, register);
        var voided = await SellArticleAsync(spa, register);
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{voided.Id}/void", new VoidRequest("Irrtum"), Ct);
        var plain = await spa.Client.GetStringAsync($"/api/pos/receipts/{receipt.Id}/print?format=Text&width=42", Ct);

        var missing = await spa.Client.PostAsJsonAsync($"/api/pos/receipts/{receipt.Id}/recipient", new InvoiceRecipient("Firma", " "), TestSpa.Json, Ct);
        var invoiced = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/recipient",
            new InvoiceRecipient("Beispiel Consulting GmbH", "Ringstraße 1\n1010 Wien", "atu87654321"), Ct);
        var twice = await spa.Client.PostAsJsonAsync($"/api/pos/receipts/{receipt.Id}/recipient", new InvoiceRecipient("Andere", "Gasse 2"), TestSpa.Json, Ct);
        var ofVoided = await spa.Client.PostAsJsonAsync($"/api/pos/receipts/{voided.Id}/recipient", new InvoiceRecipient("Firma", "Gasse 2"), TestSpa.Json, Ct);
        var text = await spa.Client.GetStringAsync($"/api/pos/receipts/{receipt.Id}/print?format=Text&width=42", Ct);

        Assert.Equal(new LocationCompany("Test-Spa GmbH", "ATU12345678", "FN 123456a", "Handelsgericht Wien"), updated.Company);
        Assert.Equal(400m, receipt.SmallInvoiceLimit);
        Assert.Contains("UID ATU12345678", plain, StringComparison.Ordinal);
        Assert.Contains("FN 123456a, Handelsgericht Wien", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("Rechnung an", plain, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(new InvoiceRecipient("Beispiel Consulting GmbH", "Ringstraße 1\n1010 Wien", "ATU87654321"), invoiced.Recipient);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, ofVoided.StatusCode);
        Assert.Contains("Rechnung an:\nBeispiel Consulting GmbH\nRingstraße 1\n1010 Wien\nUID ATU87654321\n", text, StringComparison.Ordinal);
        Assert.Null(invoiced.RecipientVatCheck);
        Assert.DoesNotContain("UID geprüft", text, StringComparison.Ordinal);
        Assert.Contains($"Rechnung Nr. {register.Code}-{receipt.Number}", text, StringComparison.Ordinal);
        Assert.Contains("Rechnungs- und Leistungsdatum", text, StringComparison.Ordinal);
        Assert.All(text.TrimEnd('\n').Split('\n'), line => Assert.True(line.Length <= 42, line));
    }

    [Fact]
    public async Task UID_Pruefung_ueber_VIES_mit_Nachweis_an_der_Rechnung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var location = (await spa.GetAsync<List<LocationDto>>("/api/locations", Ct)).Single(l => l.Id == spa.Location.Id);
        await spa.PutAsync<LocationDto>($"/api/locations/{location.Id}", new LocationInput(location.Name, location.TimeZone,
            location.Currency, location.OpeningHours, location.Region, null, new LocationCompany("Test-Spa GmbH", "ATU12345678", null, null)), Ct);
        var register = await CreateRegisterAsync(spa);
        var receipt = await SellArticleAsync(spa, register);

        var swiss = await spa.Client.PostAsJsonAsync("/api/pos/vat-checks", new VatIdCheckInput("CHE-123.456.789", register.Id), TestSpa.Json, Ct);
        var started = await spa.PostAsync<VatIdCheckDto>("/api/pos/vat-checks", new VatIdCheckInput("atu 876 543 21", register.Id), Ct);
        var invalid = await spa.PostAsync<VatIdCheckDto>("/api/pos/vat-checks", new VatIdCheckInput("ATU87654000", register.Id), Ct);
        var down = await spa.PostAsync<VatIdCheckDto>("/api/pos/vat-checks", new VatIdCheckInput("DE123456999", register.Id), Ct);
        var valid = await WaitCheckAsync(spa, started.Id);
        var mismatch = await spa.Client.PostAsJsonAsync($"/api/pos/receipts/{receipt.Id}/recipient",
            new InvoiceRecipient("Beispiel GmbH", "Ring 1", "ATU11111111", valid.Id), TestSpa.Json, Ct);
        var invoiced = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/recipient",
            new InvoiceRecipient("Beispiel GmbH", "Ring 1", "ATU87654321", valid.Id), Ct);
        var history = await spa.GetAsync<List<VatIdCheckDto>>("/api/pos/vat-checks?vatId=ATU87654321", Ct);
        var printed = await spa.Client.GetStringAsync($"/api/pos/receipts/{receipt.Id}/print?format=Text&width=42", Ct);
        var checkedOn = TimeZoneInfo.ConvertTime(valid.CheckedAt!.Value, TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna")).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        Assert.Equal(HttpStatusCode.BadRequest, swiss.StatusCode);
        Assert.Equal(("ATU87654321", "ATU12345678", VatIdCheckStatus.Pending), (started.VatId, started.RequesterVatId, started.Status));
        Assert.Equal((VatIdCheckStatus.Valid, "Testfirma GmbH", "TESTU87654321"), (valid.Status, valid.Name, valid.ConsultationNumber));
        Assert.Equal(VatIdCheckStatus.Invalid, (await WaitCheckAsync(spa, invalid.Id)).Status);
        var failed = await WaitCheckAsync(spa, down.Id);
        Assert.Equal(VatIdCheckStatus.Failed, failed.Status);
        Assert.NotNull(failed.Message);
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
        Assert.Equal(valid.Id, invoiced.Recipient!.VatIdCheckId);
        Assert.Equal(valid.Id, Assert.Single(history).Id);
        Assert.Equal(new RecipientVatCheck(valid.CheckedAt, VatIdCheckStatus.Valid, "Testfirma GmbH", "TESTU87654321"), invoiced.RecipientVatCheck);
        Assert.Contains($"UID ATU87654321\nUID geprüft am {checkedOn} (VIES): gültig\nAbfragenummer: TESTU87654321\n", printed, StringComparison.Ordinal);
    }

    private static async Task<VatIdCheckDto> WaitCheckAsync(TestSpa spa, Guid id)
    {
        for (var i = 0; ; i++)
        {
            var check = await spa.GetAsync<VatIdCheckDto>($"/api/pos/vat-checks/{id}", Ct);
            if (check.Status != VatIdCheckStatus.Pending || i == 100)
            {
                return check;
            }

            await Task.Delay(100, Ct);
        }
    }

    [Fact]
    public async Task Rezeption_storniert_nur_eigene_frische_Belege_und_entnimmt_kein_Bargeld()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);

        var bill = await Read<BillDto>(await reception.PostAsJsonAsync("/api/pos/bills", new BillInput(register.Id, null, []), TestSpa.Json, Ct));
        bill = await Read<BillDto>(await reception.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 12.50m, 0, "Tee", TaxCategory.Normal, null, null, null), TestSpa.Json, Ct));
        var own = await Read<ReceiptDto>(await reception.PostAsJsonAsync($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [Cash(bill.Open)]), TestSpa.Json, Ct));
        var byOwner = await SellArticleAsync(spa, register);

        var voidOwn = await reception.PostAsJsonAsync($"/api/pos/receipts/{own.Id}/void", new VoidRequest("Fehlgriff"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, voidOwn.StatusCode);
        var voidOther = await reception.PostAsJsonAsync($"/api/pos/receipts/{byOwner.Id}/void", new VoidRequest("Fehlgriff"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, voidOther.StatusCode);
        Assert.Contains("Standortleitung", await voidOther.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await spa.Client.PostAsJsonAsync($"/api/pos/receipts/{byOwner.Id}/void", new VoidRequest("Fehlgriff"), TestSpa.Json, Ct)).StatusCode);

        var deposit = await reception.PostAsJsonAsync($"/api/pos/registers/{register.Id}/cash-movements",
            new CashMovementInput(CashMovementKind.Deposit, 50m, "Wechselgeld"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, deposit.StatusCode);
        var withdrawal = await reception.PostAsJsonAsync($"/api/pos/registers/{register.Id}/cash-movements",
            new CashMovementInput(CashMovementKind.Withdrawal, 50m, "Bank"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, withdrawal.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reception.GetAsync($"/api/pos/registers/{register.Id}/dep", Ct)).StatusCode);

        // Den Tagesabschluss macht abends oft die Rezeption.
        var closing = await reception.PostAsJsonAsync($"/api/pos/registers/{register.Id}/day-closings", new DayClosingInput(50m, null), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, closing.StatusCode);
    }

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<T>(TestSpa.Json, Ct))!;
    }

    [Fact]
    public async Task Eintritt_in_einen_Bereich_wird_mit_dem_Artikel_des_Bereichs_je_Person_abgerechnet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var dayPass = await spa.PostAsync<ArticleDto>("/api/pos/articles",
            new ArticleInput("Tageseintritt Sauna", 32m, TaxCategory.Reduced2, PosModel.Products.Id), Ct);
        var sauna = await spa.PostAsync<RoomDto>($"/api/locations/{spa.Location.Id}/rooms",
            new RoomInput("Sauna", 0, 10, IsArea: true, AdmissionArticleId: dayPass.Id), Ct);
        var visit = await spa.PostAsync<AreaVisitDto>("/api/area-visits",
            new AreaVisitRequest(spa.Location.Id, sauna.Id, spa.Customer.Id, TestSpa.At(10), TestSpa.At(13), 2), Ct);

        var unbilled = await spa.GetAsync<List<AreaVisitDto>>(
            $"/api/pos/locations/{spa.Location.Id}/unbilled-visits?date={TestSpa.Monday:yyyy-MM-dd}", Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [], [visit.Id]), Ct);
        var receipt = await CheckoutAsync(spa, bill.Id, null, Cash(64m));
        var again = await spa.Client.PostAsJsonAsync("/api/pos/bills", new BillInput(register.Id, null, [], [visit.Id]), TestSpa.Json, Ct);
        var left = await spa.GetAsync<List<AreaVisitDto>>(
            $"/api/pos/locations/{spa.Location.Id}/unbilled-visits?date={TestSpa.Monday:yyyy-MM-dd}", Ct);

        Assert.Equal(visit.Id, Assert.Single(unbilled).Id);
        Assert.Equal(sauna.Id, Assert.Single(unbilled).RoomId);
        Assert.Equal(dayPass.Id, sauna.AdmissionArticleId);
        var line = Assert.Single(bill.Lines);
        Assert.Equal((BillLineKind.AreaVisit, 2, 32m, 64m, TaxCategory.Reduced2, visit.Id),
            (line.Kind, line.Quantity, line.UnitPrice, line.Amount, line.TaxCategory, line.AreaVisitId));
        Assert.StartsWith("Tageseintritt Sauna 01.03.2027 10:00, Sauna", line.Description, StringComparison.Ordinal);
        Assert.Equal(spa.Customer.Id, bill.CustomerId);
        Assert.Equal(13m, Assert.Single(receipt.Taxes).Percent);
        Assert.Equal(64m, receipt.Total);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Empty(left);
    }

    [Fact]
    public async Task Eintritt_ohne_Artikel_am_Bereich_kann_nicht_abgerechnet_werden()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var ruheraum = await spa.PostAsync<RoomDto>($"/api/locations/{spa.Location.Id}/rooms",
            new RoomInput("Ruheraum", 0, 10, IsArea: true), Ct);
        var visit = await spa.PostAsync<AreaVisitDto>("/api/area-visits",
            new AreaVisitRequest(spa.Location.Id, ruheraum.Id, spa.Customer.Id, TestSpa.At(10), TestSpa.At(12)), Ct);

        var response = await spa.Client.PostAsJsonAsync("/api/pos/bills", new BillInput(register.Id, null, [], [visit.Id]), TestSpa.Json, Ct);
        var unknownArticle = await spa.Client.PutAsync($"/api/rooms/{ruheraum.Id}",
            JsonContent.Create(new RoomInput("Ruheraum", 0, 10, IsArea: true, AdmissionArticleId: Guid.NewGuid()), options: TestSpa.Json), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("kein Artikel für den Eintritt", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, unknownArticle.StatusCode);
    }

    [Fact]
    public async Task Belegliste_liefert_dieselben_Belege_wie_die_Einzelabfrage()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var tea = await SellArticleAsync(spa, register);
        _ = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{tea.Id}/void", new VoidRequest("Falsch gebucht"), Ct);
        var voucherSale = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        voucherSale = await spa.PostAsync<BillDto>($"/api/pos/bills/{voucherSale.Id}/lines", VoucherLine(VoucherKind.MultiPurpose, 50m, null), Ct);
        _ = await CheckoutAsync(spa, voucherSale.Id, null, Cash(voucherSale.Open));

        var list = await spa.GetAsync<List<ReceiptDto>>($"/api/pos/registers/{register.Id}/receipts?date={ViennaToday:yyyy-MM-dd}", Ct);
        var single = new List<ReceiptDto>();
        foreach (var receipt in list)
        {
            single.Add(await spa.GetAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}", Ct));
        }

        Assert.Equal(list.Select(r => r.Number).OrderDescending(), list.Select(r => r.Number));
        Assert.Contains(list, r => r.VoidedByReceiptId is not null);
        Assert.Contains(list, r => r.IssuedVouchers.Count > 0);
        Assert.Equal(JsonSerializer.Serialize(single, TestSpa.Json), JsonSerializer.Serialize(list, TestSpa.Json));
    }

    [Fact]
    public async Task Belegliste_fragt_die_Datenbank_unabhaengig_von_der_Zahl_der_Belege_gleich_oft()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            ids.Add((await SellArticleAsync(spa, register)).Id);
        }

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var pos = scope.ServiceProvider.GetRequiredService<PosService>();
        _ = await pos.GetReceiptsAsync(ids, Ct);

        var forOne = await CommandCount.OfAsync(() => pos.GetReceiptsAsync([ids[0]], Ct));
        var forThree = await CommandCount.OfAsync(() => pos.GetReceiptsAsync(ids, Ct));

        Assert.True(forOne > 0);
        Assert.Equal(forOne, forThree);
    }

    [Fact]
    public async Task Scheduler_meldet_den_Kassenfehler_vor_dem_Abbruch_der_naechsten_Kassa()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var now = new DateTimeOffset(2028, 12, 31, 22, 30, 0, TimeSpan.Zero);
        var pos = ActivatorUtilities.CreateInstance<PosService>(scope.ServiceProvider, new MovableTime(now));
        var first = (await pos.CreateRegisterAsync(RegisterInput(spa, FiscalCountry.AT), Ct)).Value!;
        var second = (await pos.CreateRegisterAsync(RegisterInput(spa, FiscalCountry.AT), Ct)).Value!;
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var firstYearly = (await pos.YearlyReceiptAsync(first.Id, Ct)).Value!;
        var secondYearly = (await pos.YearlyReceiptAsync(second.Id, Ct)).Value!;
        await using var writer = fixture.Factory.Services.CreateAsyncScope();
        writer.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var other = ActivatorUtilities.CreateInstance<PosService>(writer.ServiceProvider, new MovableTime(now));
        var otherDb = writer.ServiceProvider.GetRequiredService<AispaDbContext>();
        Assert.Null((await other.NullReceiptAsync(second.Id, Ct)).Error);
        await otherDb.CashRegisters.Where(r => r.Id == second.Id).ExecuteUpdateAsync(
            set => set.SetProperty(r => r.LastReceiptNumber, secondYearly.Number), Ct);

        var checkingMarker = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var written = new ManualResetEventSlim();
        var rejected = new List<(Guid, PosErrorKind)>();
        var scheduler = Task.Run(() => CommandCount.OfAsync(() =>
            pos.ScheduleYearlyAsync(now, (id, error) => rejected.Add((id, error)), Ct), command =>
            {
                if (command.CommandText.Contains("scheduled_nr", StringComparison.Ordinal) && checkingMarker.TrySetResult())
                {
                    if (!written.Wait(TimeSpan.FromSeconds(30), Ct))
                    {
                        throw new TimeoutException("Der andere Kassenvorgang hat die Markerprüfung nicht erreicht.");
                    }
                }
                return false;
            }), Ct);
        try
        {
            await checkingMarker.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            Assert.Null((await other.NullReceiptAsync(first.Id, Ct)).Error);
        }
        finally
        {
            written.Set();
        }
        await scheduler;
        var latestYearly = await db.Receipts.Where(r => r.RegisterId == first.Id && r.ClosingYear == 2028)
            .MaxAsync(r => r.Number, Ct);
        Assert.Multiple(
            () => Assert.True(latestYearly > firstYearly.Number),
            () => Assert.Contains((second.Id, PosErrorKind.Conflict), rejected));

        await db.Receipts.Where(r => r.RegisterId == first.Id || r.RegisterId == second.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.FiscalCode, (string?)null), Ct);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var errors = new List<(Guid, PosErrorKind)>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pos.ScheduleYearlyAsync(now, (id, error) =>
        {
            errors.Add((id, error));
            cancellation.Cancel();
        }, cancellation.Token));
        var failure = Assert.Single(errors);
        Assert.Contains(failure.Item1, new[] { first.Id, second.Id });
        Assert.Equal(PosErrorKind.Conflict, failure.Item2);
    }

    [Theory]
    [InlineData(365)]
    [InlineData(7300)]
    public async Task Normaler_Beleg_prueft_nur_den_neuen_Kettenabschnitt(int length)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var pos = scope.ServiceProvider.GetRequiredService<PosService>();
        await db.Database.ExecuteSqlAsync($$"""
            INSERT INTO aispa."Receipts"
            SELECT (jsonb_populate_record(NULL::aispa."Receipts", to_jsonb(r) || jsonb_build_object(
                'Id', gen_random_uuid(), 'Kind', 'Null', 'Number', n,
                'FiscalCode', replace(r."FiscalCode", '_' || r."Number" || '_', '_' || n || '_')))).*
            FROM aispa."Receipts" r CROSS JOIN generate_series(2, {{length}}) n
            WHERE r."RegisterId" = {{register.Id}} AND r."Number" = 1;
            UPDATE aispa."CashRegisters" SET "LastReceiptNumber" = {{length}} WHERE "Id" = {{register.Id}};
            ANALYZE aispa."Receipts";
            """, Ct);
        Assert.Null((await pos.NullReceiptAsync(register.Id, Ct)).Error);
        await using var explain = db.Database.GetDbConnection().CreateCommand();
        var scans = await CommandCount.OfAsync(async () => Assert.Null((await pos.NullReceiptAsync(register.Id, Ct)).Error),
            command =>
            {
                if (command.CommandText.Contains("RKSV-Nachlauf", StringComparison.Ordinal))
                {
                    explain.CommandText = "EXPLAIN (ANALYZE, FORMAT JSON) " + command.CommandText;
                    foreach (Npgsql.NpgsqlParameter parameter in command.Parameters)
                    {
                        explain.Parameters.Add(parameter.Clone());
                    }
                }
                return IsFullHistory(command);
            });
        Assert.Equal(0, scans);
        await db.Database.OpenConnectionAsync(Ct);
        try
        {
            using var plan = JsonDocument.Parse((string)(await explain.ExecuteScalarAsync(Ct))!);
            var scan = Assert.Single(ReceiptScans(plan.RootElement[0].GetProperty("Plan")));
            Assert.Equal(1, scan.GetProperty("Actual Rows").GetInt32());
            Assert.True(!scan.TryGetProperty("Rows Removed by Filter", out var removed) || removed.GetInt32() <= 2, scan.GetRawText());
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        var access = new AispaStudio.Api.Access.UserAccess("tester", StaffRole.Owner, true, new HashSet<Guid>(), null);
        Assert.Equal(0, await CommandCount.OfAsync(async () =>
        {
            Assert.Single(await pos.RegisterReadinessAsync(access, spa.Location.Id, Ct));
            Assert.Equal(register.Id, (await pos.SelectOnlineRegisterAsync(spa.Location.Id, Ct))?.Id);
        }, sql => IsFullHistory(sql) || sql.CommandText.Contains("RegisterConfirmation", StringComparison.Ordinal)
            || sql.CommandText.Contains("TurnoverKey", StringComparison.Ordinal)));
        await using var writer = fixture.Factory.Services.CreateAsyncScope();
        writer.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var otherDb = writer.ServiceProvider.GetRequiredService<AispaDbContext>();
        async Task TouchPrefixAsync() => await otherDb.Database.ExecuteSqlAsync($"""
            UPDATE aispa."Receipts" SET "FiscalCode" = NULL WHERE "RegisterId" = {register.Id} AND "Number" = 2
            """, Ct);
        await using (var transaction = await otherDb.Database.BeginTransactionAsync(Ct))
        {
            await TouchPrefixAsync();
            await transaction.RollbackAsync(Ct);
        }
        Assert.Equal(0, await CommandCount.OfAsync(() => pos.NullReceiptAsync(register.Id, Ct), IsFullHistory));
        await TouchPrefixAsync();
        Assert.Equal(1, await CommandCount.OfAsync(() => pos.NullReceiptAsync(register.Id, Ct), IsFullHistory));

        static bool IsFullHistory(DbCommand command) => command.CommandText.Contains("WITH parts AS", StringComparison.Ordinal)
            && !command.CommandText.Contains("RKSV-Nachlauf", StringComparison.Ordinal);

        static IEnumerable<JsonElement> ReceiptScans(JsonElement node)
        {
            if (node.TryGetProperty("Relation Name", out var relation) && relation.GetString() == "Receipts")
            {
                yield return node;
            }
            if (node.TryGetProperty("Plans", out var children))
            {
                foreach (var child in children.EnumerateArray().SelectMany(ReceiptScans))
                {
                    yield return child;
                }
            }
        }
    }

    private static async Task<CashRegisterDto> CreateRegisterAsync(TestSpa spa, FiscalCountry country = FiscalCountry.AT) =>
        await spa.PostAsync<CashRegisterDto>("/api/pos/registers", RegisterInput(spa, country), Ct);

    private static async Task SellAsync(PosService pos, Guid registerId, decimal amount)
    {
        var bill = (await pos.CreateBillAsync(new(registerId, null, []), Ct)).Value!;
        await pos.AddLineAsync(bill.Id, new(BillLineKind.Custom, null, null, 1, amount, 0, "Ware",
            TaxCategory.Normal, PosModel.Treatments.Id, null, null), true, Ct);
        Assert.Null((await pos.CheckoutAsync(bill.Id, new(null, [Cash(amount)]), "owner", Ct)).Error);
    }

    private static CashRegisterInput RegisterInput(TestSpa spa, FiscalCountry country) =>
        new(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], country, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null);

    private static async Task<ReceiptDto> CheckoutAsync(TestSpa spa, Guid billId, IReadOnlyList<LineAllocation>? lines, params PaymentInput[] payments) =>
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{billId}/checkout", new CheckoutRequest(lines, payments), Ct);

    private static async Task<ReceiptDto> SellArticleAsync(TestSpa spa, CashRegisterDto register, Guid? articleId = null, PaymentInput? payment = null)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        var line = articleId is { } id
            ? ArticleLine(id, 1)
            : new BillLineInput(BillLineKind.Custom, null, null, 1, 12.50m, 0, "Tee", TaxCategory.Normal, null, null, null);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines", line, Ct);
        return await CheckoutAsync(spa, bill.Id, null, payment ?? Cash(bill.Open));
    }

    private static BillLineInput ArticleLine(Guid articleId, int quantity) =>
        new(BillLineKind.Article, null, articleId, quantity, null, 0, null, null, null, null, null);

    private static BillLineInput VoucherLine(VoucherKind kind, decimal? value, Guid? treatmentId) =>
        new(BillLineKind.Voucher, null, null, 1, value, 0, null, null, null, kind, treatmentId);

    private static PaymentInput Cash(decimal amount) => new(PaymentMethod.Cash, amount, null, null);

    /// <summary>Prüft die ES256-Signatur gegen das Zertifikat aus dem DEP und liefert den maschinenlesbaren Code.</summary>
    private static string VerifyJws(string jws, string certificate)
    {
        var parts = jws.Split('.');
        Assert.Equal(RksvCode.JwsHeader, parts[0]);
        using var cert = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(certificate));
        using var key = cert.GetECDsaPublicKey()!;
        Assert.True(key.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), RksvCode.FromBase64Url(parts[2]), HashAlgorithmName.SHA256),
            "Signatur ungültig");
        return Encoding.UTF8.GetString(RksvCode.FromBase64Url(parts[1]));
    }

    private async Task<long> DecryptTurnoverAsync(Guid registerId, string encrypted, long number)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var register = await scope.ServiceProvider.GetRequiredService<AispaDbContext>().CashRegisters.AsNoTracking().FirstAsync(r => r.Id == registerId, Ct);
        return RksvCode.DecryptTurnover(encrypted, register.Code, number, Convert.FromBase64String(register.TurnoverKey!));
    }

    private sealed class MovableTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
