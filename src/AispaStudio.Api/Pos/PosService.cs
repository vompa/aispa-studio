using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Pos.Fiscal;
using AispaStudio.Api.Pos.Terminals;
using AispaStudio.Api.Pos.VatIds;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Sync;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Wolverine;
using Wolverine.RDBMS;
using Wolverine.Runtime;

namespace AispaStudio.Api.Pos;

/// <summary>
/// Kassieren: offene Rechnungen, Bezahlen (auch geteilt und mit Gutscheinen), Storno, Einlagen/Entnahmen und Tagesabschluss.
/// Alles, was einen Beleg erzeugt, läuft in einer Transaktion, die die Kasse sperrt: Belegnummern, Umsatzzähler und Signaturkette bleiben lückenlos,
/// auch wenn an zwei Plätzen gleichzeitig kassiert wird.
/// </summary>
internal sealed partial class PosService(AispaDbContext db, FiscalizationResolver fiscal, TimeProvider time, IOptions<PaymentOptions> paymentOptions,
    SiteIdentity site, FiscalProviderCatalog providers, FiscalCredentialStore credentials, IConfiguration? configuration = null, IWolverineRuntime? runtime = null,
    ILogger<PosService>? logger = null)
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-AT");

    private const string StuckCardPaymentWarning = "Eine Kartenzahlung ohne Beleg ist nicht storniert. Unter „Tagesabschluss“ erledigen.";

    // ---------- Kassen ----------

    public async Task<PosResult<CashRegisterDto>> CreateRegisterAsync(CashRegisterInput input, CancellationToken ct)
    {
        try
        {
            var location = await db.Locations.AsNoTracking().FirstOrDefaultAsync(l => l.Id == input.LocationId, ct)
                ?? throw PosFailure.NotFound("Standort");
            if (input.Code is null || !RegisterCode().IsMatch(input.Code))
            {
                throw PosFailure.Invalid(nameof(input.Code), "Kurzname aus Buchstaben, Ziffern und Bindestrich, höchstens 50 Zeichen, z. B. „WIEN-1“.");
            }

            if (string.IsNullOrWhiteSpace(input.ReceiptHeader))
            {
                throw PosFailure.Invalid(nameof(input.ReceiptHeader), "Belegkopf mit Firmenname und Anschrift ist Pflicht.");
            }

            var iban = input.Iban?.Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
            if (!string.IsNullOrEmpty(iban) && !IsValidIban(iban))
            {
                throw PosFailure.Invalid(nameof(input.Iban), "Keine gültige IBAN.");
            }

            RejectControlCharacters(Blank(input.PayeeName), Blank(input.Bic));

            if (await db.CashRegisters.AnyAsync(r => r.Code == input.Code, ct))
            {
                throw PosFailure.Invalid(nameof(input.Code), "Diesen Kurznamen gibt es schon.");
            }

            var provider = providers.Select(input.Country, input.FiscalProvider)
                ?? throw PosFailure.Invalid(nameof(input.FiscalProvider), "Dieser Anbieter steht für das gewählte Land nicht zur Verfügung.");
            if (provider.IsTest && input.Practice == false)
            {
                throw PosFailure.Invalid(nameof(input.Practice), "Mit einer Testeinrichtung ist nur Übungsbetrieb möglich.");
            }

            if (input.Country == FiscalCountry.DE && provider.IsTest && string.IsNullOrEmpty(input.FiscalProvider)
                && input.Practice is null && configuration?.GetValue<bool>("Fiscal:TestTse") != true)
            {
                throw PosFailure.Invalid(nameof(input.Practice), "Für eine deutsche Übungskassa die Test-TSE ausdrücklich wählen.");
            }

            // Sechs Ziffern können sich wiederholen: Was diese Datenbank schon kennt, wird nicht noch einmal vergeben.
            Guid registerId;
            string fiscalId;
            do
            {
                registerId = Guid.CreateVersion7();
                fiscalId = RegisterCodes.FiscalId(input.Code, registerId, input.Country);
            }
            while (await db.CashRegisters.AnyAsync(r => r.FiscalId == fiscalId, ct));

            var strategy = db.Database.CreateExecutionStrategy();
            var retry = false;
            var created = await strategy.ExecuteAsync(async () =>
            {
                if (retry)
                {
                    db.ChangeTracker.Clear();
                    if (await db.CashRegisters.AsNoTracking().FirstOrDefaultAsync(r => r.Id == registerId, ct) is { } committed)
                    {
                        return committed;
                    }
                }

                retry = true;
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                var register = new CashRegister
                {
                    Id = registerId,
                    LocationId = location.Id,
                    Code = input.Code,
                    FiscalId = fiscalId,
                    Country = input.Country,
                    FiscalProvider = provider.Id,
                    IsPractice = provider.IsTest || input.Practice == true,
                    ReceiptHeader = input.ReceiptHeader.Trim(),
                    PayeeName = Blank(input.PayeeName),
                    Iban = string.IsNullOrEmpty(iban) ? null : iban,
                    Bic = Blank(input.Bic)?.ToUpperInvariant(),
                    CreatedAt = time.GetUtcNow(),
                    SiteId = site.Get(db),
                };
                if (fiscal.For(register.Country).IsTestProvider(register) != provider.IsTest)
                {
                    throw PosFailure.Conflict("Der Übungsstatus des Fiskalanbieters stimmt nicht mit der Einrichtung überein.");
                }

                db.CashRegisters.Add(register);
                await credentials.StageAsync(register.Id, provider, input.FiscalCredentials, ct);
                await db.SaveChangesAsync(ct);

                try
                {
                    if (await fiscal.For(register.Country).InitializeAsync(register, ct) is { } problem)
                    {
                        throw PosFailure.Invalid(nameof(input.Country), problem);
                    }

                    var start = await IssueAsync(register, ReceiptKind.Start, ct, automatic: false);
                    if (start.SignatureDeviceFailed)
                    {
                        throw PosFailure.Invalid(nameof(input.Country), "Die Signatureinrichtung ist nicht erreichbar; der Startbeleg muss signiert sein.");
                    }
                }
                catch (Exception ex) when (provider.Fields.Count > 0 && ex is not OperationCanceledException)
                {
                    // Antworten externer Anbieter können Zugangsdaten enthalten.
                    throw PosFailure.Invalid("fiscalCredentials", "Die Einrichtung hat den Startbeleg nicht bestätigt. Bitte Zugangsdaten und Verbindung prüfen.");
                }

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return register;
            });

            return new PosResult<CashRegisterDto>(await RegisterDtoAsync(created, ct), null);
        }
        catch (PosFailure f)
        {
            db.ChangeTracker.Clear();
            return f.Error;
        }
    }

    /// <summary>Ab dieser Dauer ist ein Ausfall der Registrierkasse in Österreich zu melden.</summary>
    internal static readonly TimeSpan LongOutage = TimeSpan.FromHours(48);

    /// <summary>So lange erinnert die Kasse nach der Nacherfassung an die Meldung.</summary>
    internal static readonly TimeSpan LongOutageReminder = TimeSpan.FromDays(7);

    public CashRegisterDto ToDto(CashRegister r)
    {
        var warnings = new List<string>();
        if (r is { LongOutageSince: { } outageFrom, LongOutageReenteredAt: { } outageUntil } && time.GetUtcNow() - outageUntil <= LongOutageReminder)
        {
            warnings.Add($"Die Kassa war länger als 48 Stunden nicht erreichbar: Ersatzbeleg vom {outageFrom.ToUniversalTime():yyyy-MM-dd HH:mm} UTC, " +
                $"nacherfasst am {outageUntil.ToUniversalTime():yyyy-MM-dd HH:mm} UTC." +
                (r.Country == FiscalCountry.AT
                    ? " Beginn und Ende des Ausfalls ohne unnötigen Aufschub über FinanzOnline melden, im Allgemeinen längstens binnen einer Woche."
                    : " Den Ausfall dokumentieren."));
        }

        if (r.SignatureDeviceFailedSince is { } since)
        {
            warnings.Add($"Signatureinrichtung ausgefallen seit {since.ToUniversalTime():yyyy-MM-dd HH:mm} UTC. " +
                "Belege tragen den Hinweis „Sicherheitseinrichtung ausgefallen“.");
            if (time.GetUtcNow() - since > TimeSpan.FromHours(48))
            {
                warnings.Add(r.Country switch
                {
                    FiscalCountry.AT => "Der Ausfall dauert länger als 48 Stunden: ohne unnötigen Aufschub über FinanzOnline melden, " +
                        "im Allgemeinen längstens binnen einer Woche. Auch das Ende des Ausfalls melden.",
                    FiscalCountry.DE => "Der Ausfall der TSE dauert länger als 48 Stunden: Ursache unverzüglich beheben lassen. " +
                        "Ausfallzeit und Ausfallgrund dokumentieren.",
                    _ => "Der Ausfall dauert länger als 48 Stunden: Ursache beheben lassen und den Ausfall dokumentieren.",
                });
            }
        }

        if (!r.IsActive)
        {
            warnings.Add("Kassa außer Betrieb (Schlussbeleg erstellt).");
        }

        if (fiscal.For(r.Country).Notice(r) is { } notice)
        {
            warnings.Add(notice);
        }

        var otherSite = IsOtherSite(r);
        if (otherSite)
        {
            warnings.Add(OtherSiteMessage);
        }

        return new(r.Id, r.LocationId, r.Code, r.Country, r.ReceiptHeader, r.IsActive, r.LastReceiptNumber,
            r.SignatureDeviceFailedSince, r.CertificateSerial, warnings, PaymentMethods.Available(r.Country, paymentOptions.Value), otherSite,
            r.FiscalProvider ?? providers.Select(r.Country, null)?.Id, r.IsPractice, FiscalId: r.FiscalId);
    }

    public async Task<CashRegisterDto> RegisterDtoAsync(CashRegister register, CancellationToken ct) =>
        await RegisterDtoAsync(register, await db.Receipts.AnyAsync(r => r.RegisterId == register.Id && r.Kind == ReceiptKind.Start, ct), ct);

    private async Task<FiscalReadinessDto> ReadinessAsync(CashRegister register, bool hasStart, CancellationToken ct)
    {
        var reasons = new List<string>();
        if (!register.IsActive)
        {
            reasons.Add("Die Kassa ist außer Betrieb.");
        }

        if (!hasStart)
        {
            reasons.Add("Der Startbeleg fehlt.");
        }

        if (IsOtherSite(register))
        {
            reasons.Add(OtherSiteMessage);
        }
        if (reasons.Count == 0 && !await FiscalReadyAsync(register, ct))
        {
            reasons.Add("Die Signatureinrichtung ist nicht erreichbar.");
        }

        var state = FiscalReadinessState.NotReady;
        if (reasons.Count == 0)
        {
            state = register.IsPractice ? FiscalReadinessState.Practice : FiscalReadinessState.Ready;
            if (register.IsPractice)
            {
                reasons.Add("Diese Kassa ist für den Übungsbetrieb eingerichtet.");
            }
        }

        return new(state, reasons);
    }

    private async Task<CashRegisterDto> RegisterDtoAsync(CashRegister register, bool hasStart, CancellationToken ct)
    {
        var dto = ToDto(register);
        if (await OpenCards(register.Id).AnyAsync(c => c.Status == CardPaymentStatus.Approved
                && db.Bills.Any(b => b.Id == c.BillId && b.Status != BillStatus.Open), ct))
        {
            dto = dto with { Warnings = [.. dto.Warnings, StuckCardPaymentWarning] };
        }

        var readiness = await ReadinessAsync(register, hasStart, ct);
        var zone = await ZoneAsync(register, ct);
        var closing = await ClosingStatusAsync(register, LocalTime.LocalDate(time.GetUtcNow(), zone), ct);
        return dto with
        {
            Readiness = readiness,
            Confirmations = closing.Confirmations,
            YearlyReceipt = closing.Status,
            PendingYearlyReceipts = closing.Pending,
            Warnings = [.. dto.Warnings, .. closing.Warnings]
        };
    }

    private static IQueryable<CashRegister> ReadinessRegisters(IQueryable<CashRegister> rows) => rows.Select(r => new CashRegister
    {
        Id = r.Id,
        LocationId = r.LocationId,
        Code = r.Code,
        FiscalId = r.FiscalId,
        Country = r.Country,
        SiteId = r.SiteId,
        FiscalProvider = r.FiscalProvider,
        CertificateSerial = r.CertificateSerial,
        IsPractice = r.IsPractice,
        IsActive = r.IsActive,
        ReceiptHeader = ""
    });

    public async Task<CashRegister?> SelectOnlineRegisterAsync(Guid locationId, CancellationToken ct)
    {
        var here = site.Get(db);
        var candidates = await ReadinessRegisters(db.CashRegisters.AsNoTracking()
            .Where(r => r.LocationId == locationId && r.IsActive && (here == null || r.SiteId == null || r.SiteId == here)
                && db.Receipts.Any(receipt => receipt.RegisterId == r.Id && receipt.Kind == ReceiptKind.Start))
            .OrderBy(r => r.IsPractice).ThenBy(r => r.Code).ThenBy(r => r.Id)).ToListAsync(ct);
        foreach (var register in candidates)
        {
            if (await FiscalReadyAsync(register, ct))
            {
                return register;
            }
        }

        return null;
    }

    private IQueryable<CashRegister> AccessibleRegisters(UserAccess access, Guid? locationId)
    {
        var query = db.CashRegisters.AsNoTracking().Where(r => locationId == null || r.LocationId == locationId);
        if (!access.AllLocations)
        {
            var allowed = access.LocationIds.ToArray();
            query = query.Where(r => allowed.Contains(r.LocationId));
        }

        return query.OrderBy(r => r.Code);
    }

    public async Task<List<(string Code, FiscalReadinessDto Readiness)>> RegisterReadinessAsync(UserAccess access, Guid? locationId, CancellationToken ct)
    {
        var result = new List<(string, FiscalReadinessDto)>();
        var rows = await ReadinessRegisters(AccessibleRegisters(access, locationId)).Select(r => new
        {
            Register = r,
            HasStart = db.Receipts.Any(s => s.RegisterId == r.Id && s.Kind == ReceiptKind.Start)
        }).ToListAsync(ct);
        foreach (var row in rows)
        {
            result.Add((row.Register.Code, await ReadinessAsync(row.Register, row.HasStart, ct)));
        }
        return result;
    }

    public async Task<List<CashRegisterDto>> RegistersAsync(UserAccess access, Guid? locationId, CancellationToken ct)
    {
        var result = new List<CashRegisterDto>();
        var rows = await AccessibleRegisters(access, locationId).Select(r => new
        {
            Register = r,
            HasStart = db.Receipts.Any(receipt => receipt.RegisterId == r.Id && receipt.Kind == ReceiptKind.Start),
        }).ToListAsync(ct);
        foreach (var row in rows)
        {
            result.Add(await RegisterDtoAsync(row.Register, row.HasStart, ct));
        }

        return result;
    }

    public async Task<PosResult<FiscalRegistrationDto>> FiscalRegistrationAsync(Guid registerId, CancellationToken ct)
    {
        var register = await db.CashRegisters.AsNoTracking().SingleOrDefaultAsync(r => r.Id == registerId, ct);
        if (register is null)
        {
            return PosFailure.NotFound("Kassa").Error;
        }

        if (IsOtherSite(register))
        {
            return PosFailure.Conflict(OtherSiteMessage).Error;
        }

        if (register.Country != FiscalCountry.AT || register.TurnoverKey is not { Length: > 0 } key)
        {
            return PosFailure.Conflict("Für diese Kassa liegen keine FinanzOnline-Registrierungsdaten vor.").Error;
        }

        return new(new(register.FiscalId, key, Fiscal.Rksv.RksvCode.TurnoverKeyChecksum(key), register.CertificateSerial,
            register.FiscalProvider ?? "test", register.IsPractice, register.IsPractice ? "Übungskassa – bitte nicht bei FinanzOnline registrieren." : null), null);
    }

    public async Task<PosResult<FiscalCredentialsDto>> FiscalCredentialsAsync(Guid registerId, CancellationToken ct)
    {
        if (!await db.CashRegisters.AnyAsync(r => r.Id == registerId, ct))
        {
            return PosFailure.NotFound("Kassa").Error;
        }

        try
        {
            return new(await credentials.StatusAsync(registerId, ct), null);
        }
        catch (PosFailure failure)
        {
            return failure.Error;
        }
    }

    public async Task<PosResult<FiscalCredentialsDto>> SaveFiscalCredentialsAsync(Guid registerId, FiscalCredentialsInput input, CancellationToken ct)
    {
        FiscalCredentialsDto? status = null;
        var (_, error) = await InRegisterAsync(registerId, async register =>
        {
            if (input.Values is null)
            {
                throw PosFailure.Invalid("values", "Bitte die Zugangsfelder angeben.");
            }

            var provider = providers.Select(register.Country, register.FiscalProvider) ?? throw PosFailure.Conflict("Anbieter nicht verfügbar.");
            status = await credentials.StageAsync(register.Id, provider, input.Values, ct);
            return register.Id;
        }, ct);
        return new(status, error);
    }

    public async Task<PosResult<RegisterBankAccountDto>> BankAccountAsync(Guid registerId, CancellationToken ct) =>
        await db.CashRegisters.AsNoTracking().Where(r => r.Id == registerId)
            .Select(r => new RegisterBankAccountDto(r.PayeeName, r.Iban, r.Bic)).FirstOrDefaultAsync(ct) is { } account
                ? new(account, null)
                : new(null, PosFailure.NotFound("Kassa").Error);

    public async Task<PosResult<RegisterBankAccountDto>> SaveBankAccountAsync(Guid registerId, RegisterBankAccountDto input, CancellationToken ct)
    {
        var account = new RegisterBankAccountDto(Blank(input.PayeeName),
            Blank(input.Iban?.Replace(" ", "", StringComparison.Ordinal))?.ToUpperInvariant(),
            Blank(input.Bic)?.ToUpperInvariant());
        var (_, error) = await InRegisterAsync(registerId, register =>
        {
            if (account.Iban is { } iban && !IsValidIban(iban))
            {
                throw PosFailure.Invalid(nameof(input.Iban), "Keine gültige IBAN.");
            }

            if (account.Iban is not null && account.PayeeName is null)
            {
                throw PosFailure.Invalid(nameof(input.PayeeName), "Zur IBAN gehört der Kontoinhaber.");
            }

            if (account.PayeeName?.Length > 70)
            {
                throw PosFailure.Invalid(nameof(input.PayeeName), "Kontoinhaber mit höchstens 70 Zeichen.");
            }

            RejectControlCharacters(account.PayeeName, account.Bic);

            if (account.Bic?.Length > 11)
            {
                throw PosFailure.Invalid(nameof(input.Bic), "BIC mit höchstens 11 Zeichen.");
            }

            (register.PayeeName, register.Iban, register.Bic) = (account.PayeeName, account.Iban, account.Bic);
            return Task.FromResult(register.Id);
        }, ct);
        return error is null ? new(account, null) : new(null, error);
    }

    /// <summary>Der EPC-QR-Code trennt seine Felder mit Zeilenumbrüchen: ein Umbruch im Namen oder in der BIC verschiebt die IBAN.</summary>
    public static bool HasControlCharacters(string? value) => value?.Any(char.IsControl) == true;

    private static void RejectControlCharacters(string? payeeName, string? bic)
    {
        if (HasControlCharacters(payeeName))
        {
            throw PosFailure.Invalid(nameof(CashRegisterInput.PayeeName), "Kontoinhaber ohne Zeilenumbrüche und Steuerzeichen eingeben.");
        }

        if (HasControlCharacters(bic))
        {
            throw PosFailure.Invalid(nameof(CashRegisterInput.Bic), "BIC ohne Zeilenumbrüche und Steuerzeichen eingeben.");
        }
    }

    public async Task<PosError?> DeleteFiscalCredentialsAsync(Guid registerId, CancellationToken ct)
    {
        var (_, error) = await InRegisterAsync(registerId, async register =>
        {
            await db.Set<FiscalCredential>().Where(c => c.RegisterId == register.Id).ExecuteDeleteAsync(ct);
            return register.Id;
        }, ct);
        return error;
    }

    public async Task<PosResult<FiscalCheckDto>> CheckFiscalAsync(Guid registerId, CancellationToken ct)
    {
        var register = await db.CashRegisters.AsNoTracking().FirstOrDefaultAsync(r => r.Id == registerId, ct);
        if (register is null)
        {
            return PosFailure.NotFound("Kassa").Error;
        }

        if (IsOtherSite(register))
        {
            return PosFailure.Conflict(OtherSiteMessage).Error;
        }

        try
        {
            var available = await FiscalAvailableAsync(register, ct);
            return new(new(available, available ? "Die Einrichtung ist erreichbar." : "Die Einrichtung ist nicht erreichbar. Bitte Zugangsdaten und Verbindung prüfen."), null);
        }
        catch (PosFailure failure)
        {
            return failure.Error;
        }
    }

    private async Task<bool> FiscalReadyAsync(CashRegister register, CancellationToken ct)
    {
        try
        {
            return await FiscalAvailableAsync(register, ct);
        }
        catch (PosFailure)
        {
            return false;
        }
    }

    private Task<bool> FiscalAvailableAsync(CashRegister register, CancellationToken ct) =>
        fiscal.For(register.Country).IsDeviceAvailableAsync(register, ct);

    /// <summary>Nullbeleg auf Wunsch, z. B. zur Prüfung mit der Belegcheck-App.</summary>
    public Task<PosResult<ReceiptDto>> NullReceiptAsync(Guid registerId, CancellationToken ct) =>
        ReceiptTransactionAsync(registerId, async register =>
        {
            EnsureActive(register);
            return await IssueAsync(register, ReceiptKind.Null, ct);
        }, ct);

    /// <summary>Kasse außer Betrieb nehmen: Schlussbeleg, danach sind keine Belege mehr möglich.</summary>
    public Task<PosResult<ReceiptDto>> DecommissionAsync(Guid registerId, CancellationToken ct) =>
        ReceiptTransactionAsync(registerId, async register =>
        {
            EnsureActive(register);
            if (await db.Bills.AnyAsync(b => b.RegisterId == registerId && b.Status == BillStatus.Open && b.Lines.Any(l => l.PaidAmount > 0), ct))
            {
                throw PosFailure.Invalid("bills", "Es gibt noch teilweise bezahlte Rechnungen.");
            }

            var receipt = await IssueAsync(register, ReceiptKind.Closing, ct);
            register.IsActive = false;
            return receipt;
        }, ct);

    // ---------- Rechnungen ----------

    public Task<PosResult<BillDto>> CreateBillAsync(BillInput input, CancellationToken ct) =>
        BillTransactionAsync(input.RegisterId, async register =>
        {
            EnsureActive(register);
            if (input.CustomerId is { } customerId && !await db.Customers.AnyAsync(c => c.Id == customerId && c.DeletedAt == null, ct))
            {
                throw PosFailure.NotFound("Kunde");
            }

            await DiscardTakenOverBillAsync(register, input.Id, ct);
            var bill = input.Id is { } reused ? await db.Bills.Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == reused, ct) : null;
            if (bill is null)
            {
                bill = new Bill { Id = input.Id ?? Guid.CreateVersion7(), RegisterId = register.Id, CustomerId = input.CustomerId, CreatedAt = time.GetUtcNow() };
                db.Bills.Add(bill);
            }
            else if (bill.Lines.Count > 0 || await db.Receipts.AnyAsync(r => r.BillId == bill.Id, ct))
            {
                // Schon kassiert und storniert: ihre Belege bleiben, also auch sie.
                throw PosFailure.Conflict(TakenOverElsewhere);
            }
            else
            {
                // Beim Verwerfen wegen einer Kartenzahlung leer abgeschlossen: dieselbe Übernahme öffnet sie wieder.
                bill.Status = BillStatus.Open;
                bill.CustomerId = input.CustomerId;
                if (bill.RegisterId != register.Id)
                {
                    // Auch die alte Kasse sperren: eine laufende Meldung zu einer Kartenzahlung der Rechnung hält deren Sperre.
                    await LockRegisterAsync(bill.RegisterId, ct);
                    bill.RegisterId = register.Id;
                }
            }

            foreach (var appointmentId in input.AppointmentIds ?? [])
            {
                await AddLineAsync(register, bill, new BillLineInput(BillLineKind.Appointment, appointmentId, null, 1, null, 0, null, null, null, null, null), ct);
            }

            foreach (var visitId in input.AreaVisitIds ?? [])
            {
                await AddLineAsync(register, bill, new BillLineInput(BillLineKind.AreaVisit, null, null, 1, null, 0, null, null, null, null, null, visitId), ct);
            }

            foreach (var article in input.Articles ?? [])
            {
                await AddLineAsync(register, bill, new BillLineInput(BillLineKind.Article, null, article.ArticleId, article.Quantity, null, 0, null, null, null, null, null), ct);
            }

            return bill.Id;
        }, ct);

    private const string TakenOverElsewhere = "Diese Rechnung ist an der Kassa schon bezahlt oder weiterbearbeitet. Unter „Offene Rechnungen“ und „Belege“ nachsehen.";

    /// <summary>
    /// Die Rechnung mit der Id, die die Windows-App vergeben hat (ADR 0096), falls sie schon hier liegt: Ging nur die Antwort der Übernahme verloren, macht sie
    /// der nächsten Übernahme oder der Nacherfassung Platz. Eine bezahlte bleibt, und der Aufruf wird abgelehnt.
    /// </summary>
    private async Task DiscardTakenOverBillAsync(CashRegister register, Guid? billId, CancellationToken ct)
    {
        if (billId is not { } id || await db.Bills.AsNoTracking().Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == id, ct) is not { } known)
        {
            return;
        }

        // Nur was die App ohne Verbindung selbst anlegen kann: eine Rechnung mit Gutschein, Anzahlung oder Rabatt von Hand hat hier jemand weiterbearbeitet.
        // Leer abgeschlossen an einer Kassa desselben Standorts, die inzwischen außer Betrieb ist: sie zieht an die aufrufende Kassa um.
        if ((known.RegisterId == register.Id
                || await db.CashRegisters.AnyAsync(r => r.Id == known.RegisterId && !r.IsActive && r.LocationId == register.LocationId, ct))
            && known.Status != BillStatus.Open && known.Lines.Count == 0
            && !await db.Receipts.AnyAsync(r => r.BillId == id, ct))
        {
            // Schon verworfen und nie kassiert: nichts aufzuräumen. Mit Belegen bleibt es beim Konflikt unten.
            return;
        }

        if (known.RegisterId != register.Id || known.Status != BillStatus.Open
            || known.Lines.Any(l => l.Kind is not (BillLineKind.Appointment or BillLineKind.AreaVisit or BillLineKind.Article) || HasManualDiscount(l)))
        {
            throw PosFailure.Conflict(TakenOverElsewhere);
        }

        await DiscardOpenBillAsync(register, id, ct);
        // Gleich schreiben: dieselbe Id und dieselben Termine kommen in dieser Transaktion wieder.
        await db.SaveChangesAsync(ct);
    }

    public async Task<PosResult<BillDto>> AddLineAsync(Guid billId, BillLineInput input, bool supervisor, CancellationToken ct) =>
        await BillTransactionAsync(await RegisterOfBillAsync(billId, ct), async register =>
        {
            var bill = await LoadOpenBillAsync(register, billId, ct);
            if (await MergeIntoSameArticleLineAsync(bill, input, ct))
            {
                return bill.Id;
            }

            var line = await AddLineAsync(register, bill, input, ct);
            // Nur ein von Hand gegebener Rabatt; der Kundenrabatt wurde beim Festlegen in der Kundenkartei geprüft.
            if (input.Discount != 0)
            {
                await EnsureDiscountAllowedAsync(register, input.Discount, line.UnitPrice * line.Quantity, supervisor, ct);
            }

            return bill.Id;
        }, ct);

    /// <summary>
    /// Kassa-Pfad: Ein Artikel, der schon unbezahlt und ohne Rabatt von Hand auf der Rechnung steht, wird zur Menge dieser Zeile addiert, statt eine
    /// zweite Zeile anzulegen. Gleicher Preis, ohne Rabatt im Aufruf und höchstens <see cref="MaxQuantity"/> Stück; sonst entsteht wie bisher eine neue Zeile.
    /// </summary>
    private async Task<bool> MergeIntoSameArticleLineAsync(Bill bill, BillLineInput input, CancellationToken ct)
    {
        if (input.Kind != BillLineKind.Article || input.Discount != 0 || input.ArticleId is not { } articleId)
        {
            return false;
        }

        var quantity = input.Quantity <= 0 ? 1 : input.Quantity;
        // Nach einer Änderung am Artikel (Name, Preis, Steuersatz) entsteht eine neue Zeile; die erfasste bleibt, wie sie ist.
        var article = await db.Articles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == articleId && a.IsActive, ct);
        if (article is null)
        {
            return false;
        }

        var line = bill.Lines.Where(l => l.Kind == BillLineKind.Article && l.ArticleId == articleId && l.UnitPrice == article.Price
            && l.Description == article.Name && l.TaxCategory == article.TaxCategory
            && l.PaidAmount == 0 && !HasManualDiscount(l)).OrderBy(l => l.Position).FirstOrDefault();
        if (line is null || quantity > MaxQuantity - line.Quantity)
        {
            return false;
        }

        line.Quantity += quantity;
        RecalculateLine(line);
        return true;
    }

    private const int MaxQuantity = 999;

    /// <summary>Menge einer offenen Artikelzeile ändern (1 bis 999); der Kundenrabatt wird für die neue Menge neu gerechnet.</summary>
    public async Task<PosResult<BillDto>> SetQuantityAsync(Guid billId, Guid lineId, LineQuantityInput input, CancellationToken ct) =>
        await BillTransactionAsync(await RegisterOfBillAsync(billId, ct), async register =>
        {
            var bill = await LoadOpenBillAsync(register, billId, ct);
            var line = bill.Lines.FirstOrDefault(l => l.Id == lineId) ?? throw PosFailure.NotFound("Position");
            if (QuantityLockReason(line) is { } reason)
            {
                throw PosFailure.Invalid("lineId", reason);
            }

            if (input.Quantity is < 1 or > MaxQuantity)
            {
                throw PosFailure.Invalid(nameof(input.Quantity), $"Menge zwischen 1 und {MaxQuantity}.");
            }

            line.Quantity = input.Quantity;
            RecalculateLine(line);
            return bill.Id;
        }, ct);

    /// <summary>Warum die Menge der Position nicht geändert werden kann; null, wenn sie frei ist.</summary>
    internal static string? QuantityLockReason(BillLine line) =>
        line.Kind != BillLineKind.Article ? "Nur bei Artikeln lässt sich die Menge ändern."
        : line.PaidAmount != 0 ? "Die Position ist schon (teilweise) bezahlt; zuerst den Beleg stornieren."
        : HasManualDiscount(line) ? "Die Position hat einen Rabatt von Hand; zuerst den Rabatt zurücknehmen."
        : null;

    /// <summary>
    /// Rabatt, der nicht der Kundenrabatt ist: von Hand gegeben oder aus einer Aktion. Aktionen gelten nur für Behandlungen und Pakete, nie für
    /// Artikelzeilen; eine Zeile mit Aktion würde hier wie ein Rabatt von Hand behandelt (nicht zusammengeführt, Menge gesperrt).
    /// </summary>
    internal static bool HasManualDiscount(BillLine line) =>
        line.PromotionId is not null
        || (line.Discount != 0 && line.DiscountNote?.StartsWith(CustomerDiscountNote, StringComparison.Ordinal) != true);

    /// <summary>
    /// Betrag der Zeile für die neue Menge. Hatte die Zeile den Kundenrabatt, rechnet sie mit dessen Prozentsatz weiter, nicht mit dem der
    /// Kundenkartei; hatte sie keinen, bleibt sie ohne (ein anderer Rabatt kommt hier nie vor).
    /// </summary>
    private static void RecalculateLine(BillLine line)
    {
        var percent = CustomerDiscountPercentOf(line);
        line.Discount = 0;
        line.DiscountNote = null;
        line.Amount = line.UnitPrice * line.Quantity;
        if (percent is { } p)
        {
            DiscountLines([line], p, CustomerDiscountScope.All);
        }
    }

    public async Task<PosResult<BillDto>> RemoveLineAsync(Guid billId, Guid lineId, CancellationToken ct) =>
        await BillTransactionAsync(await RegisterOfBillAsync(billId, ct), async register =>
        {
            var bill = await LoadOpenBillAsync(register, billId, ct);
            var line = bill.Lines.FirstOrDefault(l => l.Id == lineId) ?? throw PosFailure.NotFound("Position");
            if (line.PaidAmount != 0)
            {
                throw PosFailure.Invalid("lineId", "Die Position ist schon (teilweise) bezahlt; zuerst den Beleg stornieren.");
            }

            bill.Lines.Remove(line);
            db.BillLines.Remove(line);
            return bill.Id;
        }, ct);

    /// <summary>
    /// Rabatt einer offenen Position in Prozent oder als Betrag ändern (0 nimmt ihn zurück). Gutscheine werden zum vollen Wert
    /// verkauft, bezahlte Positionen bleiben, wie sie sind. Über der Rabattgrenze des Spas nur mit Kassenaufsicht.
    /// </summary>
    /// <param name="approvedBy">Person mit Kassenaufsicht, die den Rabatt per PIN freigegeben hat; sie gilt dann als <paramref name="supervisor"/>.</param>
    public async Task<PosResult<BillDto>> SetDiscountAsync(Guid billId, Guid lineId, LineDiscountInput input, bool supervisor, string? approvedBy,
        CancellationToken ct) =>
        await BillTransactionAsync(await RegisterOfBillAsync(billId, ct), async register =>
        {
            var bill = await LoadOpenBillAsync(register, billId, ct);
            var line = bill.Lines.FirstOrDefault(l => l.Id == lineId) ?? throw PosFailure.NotFound("Position");
            if (line.PaidAmount != 0)
            {
                throw PosFailure.Invalid("lineId", "Die Position ist schon (teilweise) bezahlt; zuerst den Beleg stornieren.");
            }

            var gross = line.UnitPrice * line.Quantity;
            if (input.Percent is { } percent && (percent < 0 || percent >= 100 || decimal.Round(percent, 2) != percent))
            {
                throw PosFailure.Invalid(nameof(input.Percent), "Rabatt in Prozent zwischen 0 und 99,99.");
            }

            var discount = input.Percent is { } p ? decimal.Round(gross * p / 100, 2, MidpointRounding.AwayFromZero) : input.Discount;
            if (line.Kind is BillLineKind.Voucher or BillLineKind.Deposit && discount != 0)
            {
                throw PosFailure.Invalid(nameof(input.Discount), line.Kind == BillLineKind.Voucher
                    ? "Gutscheine werden zum vollen Wert verkauft."
                    : "Auf eine Anzahlung gibt es keinen Rabatt.");
            }

            if (discount < 0 || discount >= gross || decimal.Round(discount, 2) != discount)
            {
                throw PosFailure.Invalid(nameof(input.Discount), "Rabatt muss zwischen 0 und dem Positionsbetrag liegen.");
            }

            if (discount != 0)
            {
                await EnsureDiscountAllowedAsync(register, discount, gross, supervisor, ct);
            }

            line.Discount = discount;
            line.DiscountNote = discount == 0 ? null : ManualNote(discount, gross, input.Percent);
            line.PromotionId = null;
            line.DiscountApprovedByUserId = discount == 0 ? null : approvedBy;
            line.Amount = gross - discount;
            return bill.Id;
        }, ct);

    /// <summary>
    /// Schließt eine durch Storno wieder geöffnete Rechnung, deren Positionen nicht neu kassiert werden sollen (z. B. online
    /// bezahlt und zurückerstattet): unbezahlte Positionen entfernen. Belege bleiben, deshalb wird die Rechnung nicht gelöscht.
    /// Eine schon abgeschlossene Rechnung ohne bezahlte Position (die Anzahlung wurde retourniert) ist damit erledigt.
    /// </summary>
    public async Task<PosError?> CloseAfterVoidAsync(Guid billId, CancellationToken ct)
    {
        var result = await BillTransactionAsync(await RegisterOfBillAsync(billId, ct), async register =>
        {
            var bill = await LoadBillAsync(register, billId, ct);
            if (bill.Lines.Any(l => l.PaidAmount != 0))
            {
                throw PosFailure.Invalid("billId", "Auf diese Rechnung ist noch etwas bezahlt.");
            }

            CloseWithoutLines(bill);
            return bill.Id;
        }, ct, loadAfter: false);
        return result.Error;
    }

    private void CloseWithoutLines(Bill bill)
    {
        db.BillLines.RemoveRange(bill.Lines);
        bill.Lines.Clear();
        bill.Status = BillStatus.Settled;
    }

    /// <summary>
    /// Offene Rechnung ohne bezahlte Position verwerfen. Das ist kein Umsatz und braucht keinen Beleg. Gibt es nach einem Storno schon
    /// Belege zur Rechnung oder eine abgebrochene bzw. stornierte Kartenzahlung, bleibt sie damit bestehen: die Positionen fallen weg, die Rechnung ist abgeschlossen.
    /// </summary>
    /// <param name="onlyTakenOver">Aufräumen der Windows-App nach einer verlorenen Antwort (ADR 0096): eine hier weiterbearbeitete Rechnung bleibt.</param>
    public async Task<PosError?> DeleteBillAsync(Guid billId, CancellationToken ct, bool onlyTakenOver = false)
    {
        var result = await BillTransactionAsync(await RegisterOfBillAsync(billId, ct), async register =>
        {
            if (onlyTakenOver)
            {
                await DiscardTakenOverBillAsync(register, billId, ct);
            }
            else
            {
                await DiscardOpenBillAsync(register, billId, ct);
            }

            return billId;
        }, ct, loadAfter: false);
        return result.Error;
    }

    private async Task DiscardOpenBillAsync(CashRegister register, Guid billId, CancellationToken ct)
    {
        var bill = await LoadOpenBillAsync(register, billId, ct);
        if (bill.Lines.Any(l => l.PaidAmount != 0))
        {
            throw PosFailure.Invalid("billId", "Auf diese Rechnung wurde schon bezahlt; zuerst die Belege stornieren.");
        }

        var cards = await db.CardPayments.Where(c => c.BillId == billId).ToListAsync(ct);
        // Auf einem Beleg verbuchte Kartenzahlungen sind mit dessen Storno erledigt; nur offene sperren.
        if (cards.Any(c => c.ReceiptId is null && UnsettledCardStatuses.Contains(c.Status)))
        {
            throw PosFailure.Invalid("billId", "Am Terminal läuft oder liegt eine Kartenzahlung für diese Rechnung; zuerst kassieren oder stornieren.");
        }

        // Nach einem Abbruch kann das Gerät noch „genehmigt“ melden: dafür bleiben Zahlung und Rechnung, sonst wäre das Geld nirgends verzeichnet.
        if (await db.Receipts.AnyAsync(r => r.BillId == billId, ct) || cards.Any(c => c.ReceiptId is null && c.Status is CardPaymentStatus.Cancelled or CardPaymentStatus.Reversed))
        {
            CloseWithoutLines(bill);
        }
        else
        {
            db.CardPayments.RemoveRange(cards);
            db.Bills.Remove(bill);
        }
    }

    /// <summary>
    /// Gelöscht, oder beim Verwerfen wegen einer Kartenzahlung leer und ohne Beleg abgeschlossen: eine Online-Zahlung braucht ihre Rechnung dann neu.
    /// </summary>
    public async Task<bool> IsBillDiscardedAsync(Guid billId, CancellationToken ct) =>
        !await db.Bills.AnyAsync(b => b.Id == billId
            && (b.Status != BillStatus.Settled || b.Lines.Count > 0 || db.Receipts.Any(r => r.BillId == b.Id)), ct);

    public async Task<BillDto?> GetBillAsync(Guid billId, CancellationToken ct)
    {
        var bill = await db.Bills.AsNoTracking().Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == billId, ct);
        if (bill is null)
        {
            return null;
        }

        var customer = bill.CustomerId is { } id
            ? await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct)
            : null;
        var receipts = await db.Receipts.AsNoTracking().Where(r => r.BillId == billId).OrderBy(r => r.Number).Select(r => r.Id).ToListAsync(ct);
        var lines = bill.Lines.OrderBy(l => l.Position).ToList();
        var total = lines.Sum(l => l.Amount);
        var paid = lines.Sum(l => l.PaidAmount);
        // Bezahlte Anzahlungen auf noch offene Termine der Rechnung werden beim Kassieren abgezogen.
        var openAppointments = lines.Where(l => l.Kind == BillLineKind.Appointment && l.Amount > l.PaidAmount && l.AppointmentId != null)
            .Select(l => l.AppointmentId!.Value).ToList();
        var deposits = openAppointments.Count == 0
            ? new Dictionary<Guid, decimal>()
            : await db.AppointmentDeposits.AsNoTracking()
                .Where(d => openAppointments.Contains(d.AppointmentId) && d.SettledOnReceiptId == null && d.VoidedAt == null)
                .GroupBy(d => d.AppointmentId).Select(g => new { AppointmentId = g.Key, Amount = g.Sum(d => d.Amount) })
                .ToDictionaryAsync(d => d.AppointmentId, d => d.Amount, ct);
        decimal CreditOf(BillLine l) =>
            l.Kind == BillLineKind.Appointment && l.Amount > l.PaidAmount && l.AppointmentId is { } a && deposits.TryGetValue(a, out var amount) ? amount : 0;
        var credit = lines.Sum(CreditOf);
        var cashPercent = await CashDiscountPercentAsync(bill.RegisterId, ct);
        var cashDiscount = CashDiscountParts(lines.Select(l => (l.Kind, l.TaxCategory, l.TaxPercent, l.RevenueAccountId, l.Amount - l.PaidAmount - CreditOf(l))),
            cashPercent).Sum(p => p.Discount);
        var (prepaid, prepaidReference) = await PlatformPrepaidAsync(lines.Select(l => (l.Kind, l.AppointmentId, l.Amount - l.PaidAmount - CreditOf(l))), ct);
        var announcedVouchers = await AnnouncedVoucherIdsAsync(bill.RegisterId, openAppointments, ct);
        var cards = await db.CardPayments.AsNoTracking().Where(c => c.BillId == billId && c.ReceiptId == null && UnsettledCardStatuses.Contains(c.Status))
            .OrderBy(c => c.CreatedAt).ToListAsync(ct);
        return new BillDto(bill.Id, bill.RegisterId, bill.CustomerId, customer?.InHouseName, bill.Status,
            [.. lines.Select(l => new BillLineDto(l.Id, l.Kind, l.Description, l.Quantity, l.UnitPrice, l.Discount, l.Amount, l.PaidAmount,
                l.TaxCategory, l.TaxPercent, l.RevenueAccountId, l.AppointmentId, l.AreaVisitId, l.DiscountNote, l.TreatmentId, CreditOf(l),
                QuantityLockReason(l) is not null, QuantityLockReason(l), l.ArticleId))],
            total, paid, total - paid - credit, receipts, cashPercent, cashDiscount, credit, prepaid, prepaidReference, customer?.LegalName, announcedVouchers,
            [.. cards.Select(Terminals.CardTerminalService.ToDto)]);
    }

    /// <summary>Beim Online-Buchen angegebene Gutscheine der offenen Termine, soweit sie heute noch einlösbar sind; ohne solche <c>null</c>.</summary>
    private async Task<IReadOnlyList<Guid>?> AnnouncedVoucherIdsAsync(Guid registerId, List<Guid> openAppointments, CancellationToken ct)
    {
        if (openAppointments.Count == 0)
        {
            return null;
        }

        var announced = db.Appointments.Where(a => openAppointments.Contains(a.Id) && a.VoucherId != null).Select(a => a.VoucherId);
        var vouchers = await db.Vouchers.AsNoTracking()
            .Where(v => announced.Contains(v.Id) && v.Status == VoucherStatus.Active && (v.Units == null ? v.Balance > 0 : v.UnitsLeft > 0))
            .Select(v => new { v.Id, v.ValidUntil })
            .ToListAsync(ct);
        if (vouchers.Count == 0)
        {
            return null;
        }

        var zone = await db.CashRegisters.Where(r => r.Id == registerId)
            .Join(db.Locations, r => r.LocationId, l => l.Id, (_, l) => l.TimeZone).FirstAsync(ct);
        var today = LocalTime.LocalDate(time.GetUtcNow(), LocalTime.Zone(zone));
        List<Guid> valid = [.. vouchers.Where(v => v.ValidUntil is not { } until || until >= today).Select(v => v.Id).Order()];
        return valid.Count == 0 ? null : valid;
    }

    /// <summary>
    /// Betrag der Termine, den der Gast vorab über Treatwell bezahlt hat und der noch nicht an einer Kassa verrechnet wurde (höchstens der offene
    /// Betrag je Termin), samt Buchungsnummern. Die Zahlungsart „Über Treatwell bezahlt“ darf nur diesen Betrag decken; der Umsatz läuft
    /// trotzdem über die Kassa (ADR 0010, ADR 0062).
    /// </summary>
    private async Task<(decimal Amount, string? Reference)> PlatformPrepaidAsync(IEnumerable<(BillLineKind Kind, Guid? AppointmentId, decimal Open)> lines, CancellationToken ct)
    {
        var open = lines.Where(l => l is { Kind: BillLineKind.Appointment, AppointmentId: not null, Open: > 0 })
            .GroupBy(l => l.AppointmentId!.Value).ToDictionary(g => g.Key, g => g.Sum(l => l.Open));
        if (open.Count == 0)
        {
            return (0, null);
        }

        var ids = open.Keys.ToList();
        var prepaid = await db.Appointments.AsNoTracking()
            .Where(a => ids.Contains(a.Id) && a.PlatformPayment == PlatformPayment.Prepaid && a.PrepaidAmount > 0 && a.Status != AppointmentStatus.Cancelled)
            .Select(a => new { a.Id, Amount = a.PrepaidAmount!.Value })
            .ToListAsync(ct);
        // Schon an einem (nicht stornierten) Beleg verrechnet: nicht ein zweites Mal.
        var used = await db.Receipts.AsNoTracking()
            .Where(r => r.Kind == ReceiptKind.Sale && r.Payments.Any(p => p.Method == PaymentMethod.Treatwell)
                && !db.Receipts.Any(v => v.VoidsReceiptId == r.Id))
            .SelectMany(r => r.Lines).Where(l => l.AppointmentId != null).Select(l => l.AppointmentId!.Value).Distinct()
            .ToListAsync(ct);
        var usable = prepaid.Where(p => !used.Contains(p.Id)).ToList();
        if (usable.Count == 0)
        {
            return (0, null);
        }

        var usableIds = usable.Select(p => p.Id).ToList();
        var references = await db.ChannelBookings.AsNoTracking()
            .Where(b => b.Channel == BookingChannel.Treatwell && b.AppointmentId != null && usableIds.Contains(b.AppointmentId.Value))
            .Select(b => b.ExternalId).ToListAsync(ct);
        return (usable.Sum(p => Math.Min(p.Amount, open[p.Id])), references.Count == 0 ? null : string.Join(", ", references));
    }

    private async Task<BillLine> AddLineAsync(CashRegister register, Bill bill, BillLineInput input, CancellationToken ct,
        bool withCustomerDiscount = true)
    {
        var hadCustomer = bill.CustomerId is not null;
        var quantity = input.Quantity <= 0 ? 1 : input.Quantity;
        string description;
        decimal unitPrice;
        TaxCategory category;
        Guid account;
        Guid? appointmentId = null, treatmentId = null, articleId = null, areaVisitId = null;
        VoucherKind? voucherKind = null;
        int? units = null;
        DateOnly? validUntil = null;

        switch (input.Kind)
        {
            case BillLineKind.Appointment:
                {
                    var appointment = await db.Appointments.AsNoTracking().Include(a => a.Treatment).Include(a => a.Customer)
                        .FirstOrDefaultAsync(a => a.Id == input.AppointmentId, ct) ?? throw PosFailure.NotFound("Termin");
                    if (appointment.LocationId != register.LocationId)
                    {
                        throw PosFailure.Invalid(nameof(input.AppointmentId), "Der Termin gehört zu einem anderen Standort.");
                    }

                    if (appointment.Status == AppointmentStatus.Cancelled)
                    {
                        throw PosFailure.Invalid(nameof(input.AppointmentId), "Der Termin ist storniert.");
                    }

                    // L1: Kassiert wird nur, wer da war; die Kassa-Liste bietet sonst „Einchecken und kassieren“ an.
                    if (appointment.Status is not (AppointmentStatus.CheckedIn or AppointmentStatus.Completed))
                    {
                        throw PosFailure.Conflict("Der Gast ist noch nicht eingecheckt. Zuerst im Kalender einchecken.");
                    }

                    if (await db.BillLines.AnyAsync(l => l.AppointmentId == appointment.Id && l.Kind == BillLineKind.Appointment, ct))
                    {
                        throw PosFailure.Conflict("Dieser Termin steht schon auf einer Rechnung.");
                    }

                    var zone = await ZoneAsync(register, ct);
                    var local = TimeZoneInfo.ConvertTime(appointment.Start, zone);
                    description = $"{appointment.Treatment.Name} {local:dd.MM.yyyy HH:mm}";
                    unitPrice = appointment.Price;
                    (category, account) = await TreatmentSettingsAsync(appointment.TreatmentId, ct);
                    appointmentId = appointment.Id;
                    treatmentId = appointment.TreatmentId;
                    quantity = 1;
                    bill.CustomerId ??= appointment.CustomerId;
                    break;
                }

            case BillLineKind.Deposit:
                {
                    // Anzahlung auf einen bevorstehenden Termin: versteuert wie die Behandlung, verrechnet beim Kassieren der Behandlung.
                    var appointment = await db.Appointments.AsNoTracking().Include(a => a.Treatment)
                        .FirstOrDefaultAsync(a => a.Id == input.AppointmentId, ct) ?? throw PosFailure.NotFound("Termin");
                    if (appointment.LocationId != register.LocationId)
                    {
                        throw PosFailure.Invalid(nameof(input.AppointmentId), "Der Termin gehört zu einem anderen Standort.");
                    }

                    // Bewusst auch für stornierte Termine: kommt eine Online-Zahlung nach dem Storno an, braucht sie trotzdem ihren
                    // Beleg, bevor sie erstattet wird.
                    if (await db.BillLines.AnyAsync(l => l.AppointmentId == appointment.Id && l.Kind == BillLineKind.Appointment && l.PaidAmount > 0, ct))
                    {
                        throw PosFailure.Conflict("Die Behandlung ist schon kassiert; eine Anzahlung ist nicht mehr möglich.");
                    }

                    if (await AppointmentDepositQueries.HasDepositAsync(db, appointment.Id, ct))
                    {
                        throw PosFailure.Conflict("Auf diesen Termin gibt es schon eine Anzahlung.");
                    }

                    unitPrice = input.UnitPrice ?? 0;
                    if (unitPrice > appointment.Price)
                    {
                        throw PosFailure.Invalid(nameof(input.UnitPrice), $"Die Anzahlung darf den Preis von {Money(appointment.Price)} nicht übersteigen.");
                    }

                    var zone = await ZoneAsync(register, ct);
                    var local = TimeZoneInfo.ConvertTime(appointment.Start, zone);
                    description = $"Anzahlung {appointment.Treatment.Name} {local:dd.MM.yyyy HH:mm}";
                    (category, account) = await TreatmentSettingsAsync(appointment.TreatmentId, ct);
                    appointmentId = appointment.Id;
                    treatmentId = appointment.TreatmentId;
                    quantity = 1;
                    bill.CustomerId ??= appointment.CustomerId;
                    break;
                }

            case BillLineKind.AreaVisit:
                {
                    var visit = await db.AreaVisits.AsNoTracking().FirstOrDefaultAsync(v => v.Id == input.AreaVisitId, ct) ?? throw PosFailure.NotFound("Eintritt");
                    if (visit.LocationId != register.LocationId)
                    {
                        throw PosFailure.Invalid(nameof(input.AreaVisitId), "Der Eintritt gehört zu einem anderen Standort.");
                    }

                    if (visit.IsCancelled)
                    {
                        throw PosFailure.Invalid(nameof(input.AreaVisitId), "Der Eintritt ist storniert.");
                    }

                    if (await db.BillLines.AnyAsync(l => l.AreaVisitId == visit.Id, ct))
                    {
                        throw PosFailure.Conflict("Dieser Eintritt steht schon auf einer Rechnung.");
                    }

                    var room = await db.Rooms.AsNoTracking().FirstAsync(r => r.Id == visit.RoomId, ct);
                    var article = room.AdmissionArticleId is { } admission
                        ? await db.Articles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == admission && a.IsActive, ct)
                        : null;
                    if (article is null)
                    {
                        throw PosFailure.Invalid(nameof(input.AreaVisitId),
                            $"Für „{room.Name}“ ist kein Artikel für den Eintritt hinterlegt (Verwaltung › Betrieb › Standorte & Räume › Räume).");
                    }

                    var zone = await ZoneAsync(register, ct);
                    var local = TimeZoneInfo.ConvertTime(visit.From, zone);
                    description = $"{article.Name} {local:dd.MM.yyyy HH:mm}, {room.Name}";
                    unitPrice = input.UnitPrice ?? article.Price;
                    category = article.TaxCategory;
                    account = article.RevenueAccountId;
                    articleId = article.Id;
                    areaVisitId = visit.Id;
                    quantity = visit.Persons;
                    bill.CustomerId ??= visit.CustomerId;
                    break;
                }

            case BillLineKind.Article:
                {
                    if (input.Quantity > MaxQuantity)
                    {
                        throw PosFailure.Invalid(nameof(input.Quantity), $"Menge zwischen 1 und {MaxQuantity}.");
                    }

                    var article = await db.Articles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == input.ArticleId && a.IsActive, ct)
                        ?? throw PosFailure.NotFound("Artikel");
                    description = article.Name;
                    unitPrice = article.Price;
                    category = article.TaxCategory;
                    account = article.RevenueAccountId;
                    articleId = article.Id;
                    break;
                }

            case BillLineKind.Voucher:
                {
                    quantity = 1;
                    voucherKind = input.VoucherKind ?? VoucherKind.MultiPurpose;
                    validUntil = VoucherValidUntil(register.Country, input, LocalTime.LocalDate(time.GetUtcNow(), await ZoneAsync(register, ct)));
                    if (voucherKind == VoucherKind.SinglePurpose)
                    {
                        var treatment = await db.Treatments.AsNoTracking().Include(t => t.LocationPrices)
                            .FirstOrDefaultAsync(t => t.Id == input.VoucherTreatmentId && t.IsActive, ct)
                            ?? throw PosFailure.NotFound("Behandlung");
                        description = $"Gutschein {treatment.Name}";
                        unitPrice = input.UnitPrice ?? treatment.PriceAt(register.LocationId);
                        (category, account) = await TreatmentSettingsAsync(treatment.Id, ct);
                        treatmentId = treatment.Id;
                        if (input.Units is { } count)
                        {
                            if (count is < 2 or > 50)
                            {
                                throw PosFailure.Invalid(nameof(input.Units), "Ein Paket hat 2 bis 50 Behandlungen.");
                            }

                            if (bill.CustomerId is null)
                            {
                                throw PosFailure.Invalid(nameof(input.Units), "Ein Paket gehört einem Gast: zuerst einen Termin oder Eintritt des Gastes auf die Rechnung setzen.");
                            }

                            units = count;
                            description = $"Paket {count}× {treatment.Name}";
                            unitPrice = input.UnitPrice ?? treatment.PriceAt(register.LocationId) * count;
                        }
                    }
                    else
                    {
                        description = "Wertgutschein";
                        unitPrice = input.UnitPrice ?? 0;
                        category = TaxCategory.Zero;
                        account = PosModel.MultiPurposeVouchers.Id;
                    }

                    break;
                }

            default:
                {
                    if (string.IsNullOrWhiteSpace(input.Description))
                    {
                        throw PosFailure.Invalid(nameof(input.Description), "Pflichtfeld.");
                    }

                    description = input.Description.Trim();
                    unitPrice = input.UnitPrice ?? 0;
                    category = input.TaxCategory ?? TaxCategory.Normal;
                    account = input.RevenueAccountId ?? PosModel.Products.Id;
                    break;
                }
        }

        var line = NewBillLine(register, bill, input,
            new LineBasis(description, unitPrice, quantity, category, account, appointmentId, treatmentId, articleId, areaVisitId, voucherKind, units, validUntil));
        if (!await db.RevenueAccounts.AnyAsync(a => a.Id == account, ct))
        {
            throw PosFailure.NotFound("Erlöskonto");
        }

        db.BillLines.Add(line);

        // Kundenrabatt: auf die neue Position; kam die Kundin erst mit dieser Position (Termin, Eintritt), auch auf die schon offenen.
        if (withCustomerDiscount)
        {
            await ApplyCustomerDiscountAsync(bill, hadCustomer ? [line] : bill.Lines, ct);
        }

        return line;
    }

    /// <summary>Was die Art einer Position festlegt: Text, Preis, Steuer, Erlöskonto und Bezug (aus Termin, Artikel, Behandlung …).</summary>
    internal sealed record LineBasis(
        string Description, decimal UnitPrice, int Quantity, TaxCategory Category, Guid Account, Guid? AppointmentId, Guid? TreatmentId,
        Guid? ArticleId, Guid? AreaVisitId, VoucherKind? VoucherKind, int? Units, DateOnly? VoucherValidUntil);

    /// <summary>
    /// Ablaufdatum eines verkauften Gutscheins: ausdrücklich unbefristet, das eingetragene Datum (nach heute) oder ohne Angabe die Frist des
    /// Landes der Kasse (<see cref="VoucherExpiry"/>). <paramref name="today"/> ist das Ortsdatum des Standorts.
    /// </summary>
    internal static DateOnly? VoucherValidUntil(FiscalCountry country, BillLineInput input, DateOnly today)
    {
        if (input.WithoutExpiry)
        {
            return input.ValidUntil is null
                ? null
                : throw PosFailure.Invalid(nameof(input.ValidUntil), "Entweder ein Ablaufdatum oder unbefristet, nicht beides.");
        }

        if (input.ValidUntil is { } until)
        {
            return until > today ? until : throw PosFailure.Invalid(nameof(input.ValidUntil), "Das Ablaufdatum muss in der Zukunft liegen.");
        }

        return VoucherExpiry.Default(country, today);
    }

    /// <summary>Vorbelegung, Regel und Hinweis zum Ablaufdatum eines Gutscheins an dieser Kasse, gerechnet ab dem heutigen Ortsdatum.</summary>
    public async Task<VoucherExpiryDto?> VoucherExpiryAsync(Guid registerId, DateOnly? until, CancellationToken ct)
    {
        var register = await db.CashRegisters.AsNoTracking().FirstOrDefaultAsync(r => r.Id == registerId, ct);
        if (register is null)
        {
            return null;
        }

        var today = LocalTime.LocalDate(time.GetUtcNow(), await ZoneAsync(register, ct));
        return new(VoucherExpiry.Default(register.Country, today), VoucherExpiry.Rule(register.Country), VoucherExpiry.Warning(register.Country, today, until));
    }

    /// <summary>Prüft Preis, Rabatt und Steuersatz und hängt die neue Position an die Rechnung (ohne Datenbank).</summary>
    internal static BillLine NewBillLine(CashRegister register, Bill bill, BillLineInput input, LineBasis basis)
    {
        var (unitPrice, quantity) = (basis.UnitPrice, basis.Quantity);
        var position = bill.Lines.Count == 0 ? 1 : bill.Lines.Max(l => l.Position) + 1;
        if (unitPrice <= 0 || decimal.Round(unitPrice, 2) != unitPrice)
        {
            throw PosFailure.Invalid(nameof(input.UnitPrice), "Preis muss größer als 0 sein und höchstens zwei Nachkommastellen haben.");
        }

        var gross = unitPrice * quantity;
        if (input.Discount < 0 || input.Discount >= gross || decimal.Round(input.Discount, 2) != input.Discount)
        {
            throw PosFailure.Invalid(nameof(input.Discount), "Rabatt muss zwischen 0 und dem Positionsbetrag liegen.");
        }

        if (input.Kind is BillLineKind.Voucher or BillLineKind.Deposit && input.Discount != 0)
        {
            throw PosFailure.Invalid(nameof(input.Discount), input.Kind == BillLineKind.Voucher
                ? "Gutscheine werden zum vollen Wert verkauft."
                : "Auf eine Anzahlung gibt es keinen Rabatt.");
        }

        if (!TaxRates.TryGet(register.Country, basis.Category, out var percent))
        {
            throw PosFailure.Invalid(nameof(input.TaxCategory), $"Steuersatz {basis.Category} gibt es in {register.Country} nicht.");
        }

        var line = new BillLine
        {
            BillId = bill.Id,
            Position = position,
            Kind = input.Kind,
            Description = basis.Description,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Discount = input.Discount,
            DiscountNote = input.Discount == 0 ? null : ManualNote(input.Discount, gross, null),
            Amount = gross - input.Discount,
            TaxCategory = basis.Category,
            TaxPercent = percent,
            RevenueAccountId = basis.Account,
            AppointmentId = basis.AppointmentId,
            TreatmentId = basis.TreatmentId,
            ArticleId = basis.ArticleId,
            VoucherKind = basis.VoucherKind,
            VoucherUnits = basis.Units,
            VoucherValidUntil = basis.VoucherValidUntil,
            AreaVisitId = basis.AreaVisitId,
        };
        bill.Lines.Add(line);
        return line;
    }

    private const string ManualDiscount = "Rabatt";

    /// <summary>Beginn des Rabatttexts, den der Server für den Kundenrabatt erzeugt; daran erkennt <see cref="HasManualDiscount"/>, dass ein Rabatt nicht von Hand kommt.</summary>
    private const string CustomerDiscountNote = "Kundenrabatt";

    /// <summary>Der Beleg nennt immer den Prozentsatz, auch wenn der Rabatt als Betrag gegeben wurde.</summary>
    private static string ManualNote(decimal discount, decimal gross, decimal? percent) =>
        $"{ManualDiscount} {PercentText(percent ?? decimal.Round(discount * 100 / gross, 1, MidpointRounding.AwayFromZero))} %";

    internal static string PercentText(decimal percent) => percent.ToString("0.##", German);

    /// <summary>Gegenstück zu <see cref="PercentText"/>: der Prozentsatz aus dem Text „Kundenrabatt &lt;p&gt; %“ der Zeile; null, wenn sie keinen Kundenrabatt hat.</summary>
    private static decimal? CustomerDiscountPercentOf(BillLine line)
    {
        const string Suffix = " %";
        var note = line.DiscountNote;
        if (line.Discount == 0 || note is null || !note.StartsWith($"{CustomerDiscountNote} ", StringComparison.Ordinal) || !note.EndsWith(Suffix, StringComparison.Ordinal))
        {
            return null;
        }

        var number = note[(CustomerDiscountNote.Length + 1)..^Suffix.Length];
        return decimal.TryParse(number, NumberStyles.Number, German, out var percent) ? percent : null;
    }

    /// <summary>Rabattgrenze des Spas (Standard 20 %): darüber nur mit Kassenaufsicht.</summary>
    private async Task EnsureDiscountAllowedAsync(CashRegister register, decimal discount, decimal gross, bool supervisor, CancellationToken ct)
    {
        if (supervisor)
        {
            return;
        }

        var limit = await DiscountLimitAsync(register.Id, ct);
        if (discount * 100 > limit * gross)
        {
            throw PosFailure.Forbidden($"Rabatte über {PercentText(limit)} % gibt die Standortleitung oder die Inhaberin.");
        }
    }

    private async Task<decimal> DiscountLimitAsync(Guid registerId, CancellationToken ct)
    {
        var tenantId = await TenantModel.TenantOfAsync(db.CashRegisters.Where(r => r.Id == registerId), ct);
        return await db.Tenants.Where(t => t.Id == tenantId).Select(t => (decimal?)t.DiscountLimitPercent).FirstOrDefaultAsync(ct) ?? 20m;
    }

    private async Task<decimal> CashDiscountPercentAsync(Guid registerId, CancellationToken ct)
    {
        var tenantId = await TenantModel.TenantOfAsync(db.CashRegisters.Where(r => r.Id == registerId), ct);
        return await db.Tenants.Where(t => t.Id == tenantId).Select(t => (decimal?)t.CashDiscountPercent).FirstOrDefaultAsync(ct) ?? 0m;
    }

    /// <summary>
    /// Barzahlungsrabatt je Steuersatz und Erlöskonto, damit die Umsatzsteuer vom verminderten Betrag gerechnet wird und die
    /// Buchhaltung den Nachlass beim richtigen Erlös sieht. Verkaufte Gutscheine bleiben beim vollen Wert.
    /// </summary>
    internal static List<(TaxCategory TaxCategory, decimal TaxPercent, Guid RevenueAccountId, decimal Discount)> CashDiscountParts(
        IEnumerable<(BillLineKind Kind, TaxCategory TaxCategory, decimal TaxPercent, Guid RevenueAccountId, decimal Amount)> lines, decimal percent) =>
        percent <= 0
            ? []
            : [.. lines.Where(l => l.Kind is not (BillLineKind.Voucher or BillLineKind.Deposit) && l.Amount > 0)
                .GroupBy(l => (l.TaxCategory, l.TaxPercent, l.RevenueAccountId))
                .Select(g => (g.Key.TaxCategory, g.Key.TaxPercent, g.Key.RevenueAccountId,
                    Discount: decimal.Round(g.Sum(l => l.Amount) * percent / 100, 2, MidpointRounding.AwayFromZero)))
                .Where(p => p.Discount > 0)
                .OrderBy(p => p.TaxPercent).ThenBy(p => p.RevenueAccountId)];

    /// <summary>
    /// Zieht den Rabatt aus der Kundenkartei von offenen Positionen ohne eigenen Rabatt ab. Gutscheine bleiben beim vollen Wert,
    /// ein von Hand gegebener Rabatt geht vor.
    /// </summary>
    private async Task ApplyCustomerDiscountAsync(Bill bill, IEnumerable<BillLine> lines, CancellationToken ct)
    {
        if (bill.CustomerId is not { } customerId)
        {
            return;
        }

        var customer = await db.Customers.AsNoTracking().Where(c => c.Id == customerId)
            .Select(c => new { c.DiscountPercent, c.DiscountScope }).FirstOrDefaultAsync(ct);
        if (customer?.DiscountPercent is { } percent)
        {
            DiscountLines(lines, percent, customer.DiscountScope);
        }
    }

    /// <summary>Zieht den Rabatt der Kundenkartei von offenen Positionen ohne eigenen Rabatt ab (ohne Datenbank).</summary>
    internal static void DiscountLines(IEnumerable<BillLine> lines, decimal percent, CustomerDiscountScope scope)
    {
        if (percent <= 0)
        {
            return;
        }

        var note = $"{CustomerDiscountNote} {PercentText(percent)} %";
        foreach (var line in lines.Where(l => l.Discount == 0 && l.PaidAmount == 0 && CustomerDiscountApplies(scope, l.Kind)))
        {
            var gross = line.UnitPrice * line.Quantity;
            var discount = decimal.Round(gross * percent / 100, 2, MidpointRounding.AwayFromZero);
            if (discount <= 0 || discount >= gross)
            {
                continue;
            }

            line.Discount = discount;
            line.DiscountNote = note;
            line.Amount = gross - discount;
        }
    }

    internal static bool CustomerDiscountApplies(CustomerDiscountScope scope, BillLineKind kind) => kind is not (BillLineKind.Voucher or BillLineKind.Deposit) && scope switch
    {
        CustomerDiscountScope.Treatments => kind == BillLineKind.Appointment,
        CustomerDiscountScope.Products => kind == BillLineKind.Article,
        _ => true,
    };

    private async Task<(TaxCategory, Guid)> TreatmentSettingsAsync(Guid treatmentId, CancellationToken ct) =>
        await db.TreatmentPosSettings.AsNoTracking().FirstOrDefaultAsync(s => s.TreatmentId == treatmentId, ct) is { } s
            ? (s.TaxCategory, s.RevenueAccountId)
            : (TaxCategory.Normal, PosModel.Treatments.Id);

    // ---------- Bezahlen ----------

    /// <summary>Geld am Terminal darf nicht ohne Beleg bleiben (ADR 0034): Solange eine Karte offen ist und nicht mitgeschickt wird, wird die Rechnung nicht kassiert.</summary>
    private async Task EnsureOpenCardsSentAsync(Guid billId, CheckoutRequest request, CancellationToken ct)
    {
        Guid[] sent = [.. (request.Payments ?? []).Select(p => p.CardPaymentId).OfType<Guid>()];
        if (await db.CardPayments.AnyAsync(c => c.BillId == billId && c.ReceiptId == null && UnsettledCardStatuses.Contains(c.Status) && !sent.Contains(c.Id), ct))
        {
            throw PosFailure.Invalid("payments", "Zu dieser Rechnung ist eine Kartenzahlung offen. Zuerst mit ihr kassieren, sie abbrechen oder stornieren.");
        }
    }

    public async Task<PosResult<ReceiptDto>> CheckoutAsync(Guid billId, CheckoutRequest request, string? userId, CancellationToken ct,
        Announce? announce = null) =>
        await ReceiptTransactionAsync(await RegisterOfBillAsync(billId, ct), async register =>
        {
            EnsureActive(register);
            var bill = await LoadOpenBillAsync(register, billId, ct);
            await EnsureOpenCardsSentAsync(billId, request, ct);
            var now = time.GetUtcNow();
            var today = LocalTime.LocalDate(now, await ZoneAsync(register, ct));
            var draft = await BuildCheckoutAsync(register, bill, request, now, today, PaymentMethods.Available(register.Country, paymentOptions.Value),
                new DbCheckoutLookups(this, db), ct);
            db.Vouchers.AddRange(draft.NewVouchers);
            db.AppointmentDeposits.AddRange(draft.NewDeposits);
            var tipEmployee = await TipEmployeeAsync(draft, request.TipEmployeeId, ct);
            return await IssueAsync(register, ReceiptKind.Sale, ct, (number, at) => new Receipt
            {
                Id = draft.ReceiptId,
                RegisterId = register.Id,
                Number = number,
                Kind = ReceiptKind.Sale,
                IssuedAt = at,
                BillId = bill.Id,
                CustomerId = bill.CustomerId,
                Total = draft.Total,
                Change = draft.Change,
                Tip = draft.Tip,
                TipEmployeeId = tipEmployee,
                CreatedByUserId = userId,
                Lines = draft.Lines,
                Payments = draft.Payments,
            });
        }, ct, announce);

    /// <summary>
    /// Nacherfassung eines Ersatzbelegs (ADR 0096): Rechnung und Beleg entstehen in einem Schritt aus dem, was auf dem Ersatzbeleg steht,
    /// daher ohne Kunden- und Barzahlungsrabatt.
    /// Dieselbe Id liefert denselben Beleg. Stimmen Positionen oder Summe nicht mit dem Stand am Server überein, wird nichts gebucht.
    /// </summary>
    public async Task<PosResult<ReceiptDto>> ReenterSubstituteAsync(Guid registerId, SubstituteReceiptInput input, string? userId, CancellationToken ct,
        Announce? announce = null)
    {
        if (await db.Receipts.AsNoTracking().Where(r => r.SubstituteId == input.Id).Select(r => (Guid?)r.Id).FirstOrDefaultAsync(ct) is { } done)
        {
            // Ein zweites Senden schickt die Nachrichten noch einmal.
            if (announce is not null)
            {
                await announce(new MessageContext(runtime!), done);
            }

            return new PosResult<ReceiptDto>(await GetReceiptAsync(done, ct), null);
        }

        return await ReceiptTransactionAsync(registerId, async register =>
        {
            // Noch einmal unter der Sperre der Kasse: dieselbe Id kann gleichzeitig ein zweites Mal angekommen sein.
            if (await db.Receipts.AsNoTracking().FirstOrDefaultAsync(r => r.SubstituteId == input.Id, ct) is { } booked)
            {
                return booked;
            }

            EnsureActive(register);
            var number = input.Number?.Trim() ?? "";
            if (input.Id == Guid.Empty || number.Length is 0 or > 60)
            {
                throw PosFailure.Invalid(nameof(input.Number), "Nummer des Ersatzbelegs angeben (höchstens 60 Zeichen).");
            }

            var now = time.GetUtcNow();
            if (input.IssuedAt > now.AddMinutes(5))
            {
                throw PosFailure.Invalid(nameof(input.IssuedAt), "Der Ersatzbeleg liegt in der Zukunft. Uhrzeit des Geräts prüfen.");
            }

            if ((input.AppointmentIds?.Count ?? 0) + (input.Articles?.Count ?? 0) + (input.AreaVisitIds?.Count ?? 0) == 0)
            {
                throw PosFailure.Invalid(nameof(input.AppointmentIds), "Der Ersatzbeleg hat keine Positionen.");
            }

            if (input.CustomerId is { } customerId && !await db.Customers.AnyAsync(c => c.Id == customerId && c.DeletedAt == null, ct))
            {
                throw PosFailure.NotFound("Kunde");
            }

            await DiscardTakenOverBillAsync(register, input.BillId, ct);
            var bill = new Bill { RegisterId = register.Id, CustomerId = input.CustomerId, CreatedAt = now };
            db.Bills.Add(bill);
            foreach (var appointmentId in input.AppointmentIds ?? [])
            {
                await AddLineAsync(register, bill, new BillLineInput(BillLineKind.Appointment, appointmentId, null, 1, null, 0, null, null, null, null, null), ct, withCustomerDiscount: false);
            }

            foreach (var visitId in input.AreaVisitIds ?? [])
            {
                await AddLineAsync(register, bill, new BillLineInput(BillLineKind.AreaVisit, null, null, 1, null, 0, null, null, null, null, null, visitId), ct, withCustomerDiscount: false);
            }

            foreach (var article in input.Articles ?? [])
            {
                await AddLineAsync(register, bill, new BillLineInput(BillLineKind.Article, null, article.ArticleId, article.Quantity, null, 0, null, null, null, null, null), ct, withCustomerDiscount: false);
            }

            // Das Geld ist schon kassiert: gebucht wird nur, was genau dem Ersatzbeleg entspricht; alles andere klärt ein Mensch.
            PosFailure Mismatch(decimal atRegister) => PosFailure.Conflict(
                $"Der Ersatzbeleg {number} nennt {Money(input.Total)}, an der Kassa ergeben die Positionen {Money(atRegister)}. "
                + "Den Ersatzbeleg von Hand an der Kassa nacherfassen.");
            // Bezahlte Anzahlungen und die Rundung des bar bezahlten Teils (Schweiz) stehen auf dem Ersatzbeleg wie unten beim Kassieren.
            var deposits = await AppointmentDepositQueries.OpenAsync(db, input.AppointmentIds ?? [], ct);
            var expected = bill.Lines.Sum(l => l.Amount) - deposits.SelectMany(d => d).Sum(d => d.Amount);
            if (register.Country == FiscalCountry.CH)
            {
                expected += CashRounding(expected + input.Tip - input.Payments.Where(p => p.Method != PaymentMethod.Cash).Sum(p => p.Amount));
            }

            if (expected != input.Total)
            {
                throw Mismatch(expected);
            }

            var today = LocalTime.LocalDate(now, await ZoneAsync(register, ct));
            var draft = await BuildCheckoutAsync(register, bill, new CheckoutRequest(null, input.Payments, input.Tip), now, today,
                PaymentMethods.Available(register.Country, paymentOptions.Value), new SubstituteLookups(new DbCheckoutLookups(this, db)), ct);
            // Gebucht wird nur dieselbe Summe ohne Rückgeld.
            if (draft.Total != input.Total || draft.Change != 0)
            {
                throw Mismatch(draft.Total);
            }

            // Mehr als 48 Stunden zwischen Ersatzbeleg und Nacherfassung: die Kasse erinnert an die Meldung des Ausfalls (§ 17 RKSV).
            if (now - input.IssuedAt > LongOutage)
            {
                var fresh = register.LongOutageReenteredAt is not { } last || now - last > LongOutageReminder;
                register.LongOutageSince = fresh || register.LongOutageSince is not { } since || input.IssuedAt < since ? input.IssuedAt : register.LongOutageSince;
                register.LongOutageReenteredAt = now;
            }

            db.Vouchers.AddRange(draft.NewVouchers);
            db.AppointmentDeposits.AddRange(draft.NewDeposits);
            var tipEmployee = await TipEmployeeAsync(draft, null, ct);
            return await IssueAsync(register, ReceiptKind.Sale, ct, (receiptNumber, at) => new Receipt
            {
                Id = draft.ReceiptId,
                RegisterId = register.Id,
                Number = receiptNumber,
                Kind = ReceiptKind.Sale,
                IssuedAt = at,
                BillId = bill.Id,
                CustomerId = bill.CustomerId,
                Total = draft.Total,
                Change = draft.Change,
                Tip = draft.Tip,
                TipEmployeeId = tipEmployee,
                SubstituteId = input.Id,
                SubstituteNumber = number,
                SubstituteIssuedAt = input.IssuedAt,
                CreatedByUserId = userId,
                Lines = draft.Lines,
                Payments = draft.Payments,
            });
        }, ct, announce);
    }

    /// <summary>
    /// Nacherfassung: wie das Kassieren, aber ohne Barzahlungsrabatt. Ohne Verbindung hat die App ihn nicht gewährt, und gebucht wird,
    /// was auf dem Ersatzbeleg steht.
    /// </summary>
    private sealed class SubstituteLookups(ICheckoutLookups inner) : ICheckoutLookups
    {
        public Task<string> NewVoucherCodeAsync(CancellationToken ct) => inner.NewVoucherCodeAsync(ct);

        public Task<Voucher?> FindVoucherAsync(string code, CancellationToken ct) => inner.FindVoucherAsync(code, ct);

        public Task<List<AppointmentDeposit>> OpenDepositsAsync(Guid appointmentId, CancellationToken ct) => inner.OpenDepositsAsync(appointmentId, ct);

        public Task<(long Number, string RegisterPrefix)> DepositReceiptAsync(Guid receiptId, CashRegister current, CancellationToken ct) =>
            inner.DepositReceiptAsync(receiptId, current, ct);

        public Task<decimal> CashDiscountPercentAsync(Guid registerId, CancellationToken ct) => Task.FromResult(0m);

        public Task<(decimal Amount, string? Reference)> PlatformPrepaidAsync(IEnumerable<(BillLineKind Kind, Guid? AppointmentId, decimal Open)> lines,
            CancellationToken ct) => inner.PlatformPrepaidAsync(lines, ct);

        public Task<CardPayment?> FindCardPaymentAsync(Guid id, Guid billId, CancellationToken ct) => inner.FindCardPaymentAsync(id, billId, ct);
    }

    /// <summary>
    /// Wem das Trinkgeld eines Belegs gilt (ADR 0095): die genannte Person, sonst die eine Person, die alle Termine des Belegs behandelt hat;
    /// bei mehreren Personen oder ohne Termin gilt es dem Team (null). Ohne Trinkgeld immer null.
    /// </summary>
    private async Task<Guid?> TipEmployeeAsync(CheckoutDraft draft, Guid? requested, CancellationToken ct)
    {
        if (draft.Tip <= 0)
        {
            return null;
        }

        if (requested is { } chosen)
        {
            return await db.Employees.AnyAsync(e => e.Id == chosen, ct)
                ? chosen
                : throw PosFailure.Invalid("tipEmployeeId", "Die Person für das Trinkgeld gibt es nicht.");
        }

        var appointments = draft.Lines.Where(l => l.AppointmentId is not null && l.Amount > 0).Select(l => l.AppointmentId!.Value).Distinct().ToList();
        if (appointments.Count == 0)
        {
            return null;
        }

        var employees = await db.Appointments.AsNoTracking().Where(a => appointments.Contains(a.Id)).Select(a => a.EmployeeId).Distinct().ToListAsync(ct);
        return employees.Count == 1 ? employees[0] : null;
    }

    /// <summary>Die Abfragen des Kassierens gegen die Datenbank.</summary>
    private sealed class DbCheckoutLookups(PosService owner, AispaDbContext db) : ICheckoutLookups
    {
        public Task<string> NewVoucherCodeAsync(CancellationToken ct) => owner.NewVoucherCodeAsync(ct);

        public Task<Voucher?> FindVoucherAsync(string code, CancellationToken ct) => db.Vouchers.FirstOrDefaultAsync(v => v.Code == code, ct);

        public Task<List<AppointmentDeposit>> OpenDepositsAsync(Guid appointmentId, CancellationToken ct) =>
            db.AppointmentDeposits
                .Where(d => d.AppointmentId == appointmentId && d.SettledOnReceiptId == null && d.VoidedAt == null)
                .OrderBy(d => d.CreatedAt).ToListAsync(ct);

        public async Task<(long Number, string RegisterPrefix)> DepositReceiptAsync(Guid receiptId, CashRegister current, CancellationToken ct)
        {
            var depositReceipt = await db.Receipts.AsNoTracking().Where(r => r.Id == receiptId)
                .Select(r => new { r.Number, r.RegisterId }).FirstAsync(ct);
            var register = depositReceipt.RegisterId == current.Id
                ? current
                : await db.CashRegisters.AsNoTracking().FirstAsync(r => r.Id == depositReceipt.RegisterId, ct);
            return (depositReceipt.Number, RegisterCodes.DocumentPrefix(register.Code, register.FiscalId));
        }

        public Task<decimal> CashDiscountPercentAsync(Guid registerId, CancellationToken ct) => owner.CashDiscountPercentAsync(registerId, ct);

        public Task<(decimal Amount, string? Reference)> PlatformPrepaidAsync(IEnumerable<(BillLineKind Kind, Guid? AppointmentId, decimal Open)> lines,
            CancellationToken ct) => owner.PlatformPrepaidAsync(lines, ct);

        public Task<CardPayment?> FindCardPaymentAsync(Guid id, Guid billId, CancellationToken ct) =>
            db.CardPayments.FirstOrDefaultAsync(c => c.Id == id && c.BillId == billId, ct);
    }

    /// <summary>Was ein Kassiervorgang ergibt, bevor der Beleg nummeriert und signiert wird.</summary>
    internal sealed record CheckoutDraft(Guid ReceiptId, List<ReceiptLine> Lines, List<ReceiptPayment> Payments, decimal Total, decimal Change,
        List<Voucher> NewVouchers, List<AppointmentDeposit> NewDeposits, decimal Tip = 0);

    /// <summary>Was das Kassieren aus der Datenbank (oder dem Speicher beim Einspielen der Beispieldaten) braucht.</summary>
    internal interface ICheckoutLookups
    {
        Task<string> NewVoucherCodeAsync(CancellationToken ct);

        Task<Voucher?> FindVoucherAsync(string code, CancellationToken ct);

        /// <summary>Offene (weder verrechnete noch stornierte) Anzahlungen auf einen Termin, älteste zuerst.</summary>
        Task<List<AppointmentDeposit>> OpenDepositsAsync(Guid appointmentId, CancellationToken ct);

        /// <summary>Nummer des Anzahlungsbelegs und Vorsatz seiner Kassa (<see cref="RegisterCodes.DocumentPrefix"/>).</summary>
        Task<(long Number, string RegisterPrefix)> DepositReceiptAsync(Guid receiptId, CashRegister current, CancellationToken ct);

        Task<decimal> CashDiscountPercentAsync(Guid registerId, CancellationToken ct);

        Task<(decimal Amount, string? Reference)> PlatformPrepaidAsync(IEnumerable<(BillLineKind Kind, Guid? AppointmentId, decimal Open)> lines, CancellationToken ct);

        Task<CardPayment?> FindCardPaymentAsync(Guid id, Guid billId, CancellationToken ct);
    }

    /// <summary>
    /// Verteilt die Zahlung auf die Positionen der Rechnung und baut Zeilen und Zahlungen des Belegs (Gutscheine, Anzahlungen, Rabatte,
    /// Rundung). Ändert die Rechnung (bezahlte Beträge, Status) und die eingelösten Gutscheine; speichert nichts.
    /// </summary>
    internal static async Task<CheckoutDraft> BuildCheckoutAsync(CashRegister register, Bill bill, CheckoutRequest request, DateTimeOffset now,
        DateOnly today, IReadOnlyList<PaymentMethod> available, ICheckoutLookups lookups, CancellationToken ct)
    {
        var receiptId = Guid.CreateVersion7();
        if ((request.Payments ?? []).FirstOrDefault(p => !available.Contains(p.Method)) is { } unavailable)
        {
            throw PosFailure.Invalid("payments", $"{PaymentMethods.Label(unavailable.Method)} ist an dieser Kassa nicht verfügbar.");
        }

        // Welche Beträge welcher Positionen jetzt bezahlt werden; ohne Angabe alles noch Offene.
        var allocations = request.Lines is { Count: > 0 } requested
            ? requested.GroupBy(a => a.LineId).Select(g =>
            {
                var line = bill.Lines.FirstOrDefault(l => l.Id == g.Key) ?? throw PosFailure.NotFound("Position");
                return (Line: line, Amount: g.Sum(a => a.Amount));
            }).ToList()
            : [.. bill.Lines.Where(l => l.Amount > l.PaidAmount).OrderBy(l => l.Position).Select(l => (Line: l, Amount: l.Amount - l.PaidAmount))];
        if (allocations.Count == 0)
        {
            throw PosFailure.Invalid("lines", "Auf dieser Rechnung ist nichts mehr offen.");
        }

        var lines = new List<ReceiptLine>();
        var newVouchers = new List<Voucher>();
        var newDeposits = new List<AppointmentDeposit>();
        var position = 0;
        foreach (var (line, amount) in allocations.OrderBy(a => a.Line.Position))
        {
            var open = line.Amount - line.PaidAmount;
            if (amount <= 0 || amount > open || decimal.Round(amount, 2) != amount)
            {
                throw PosFailure.Invalid("lines", $"{line.Description}: offen sind {Money(open)}.");
            }

            if (line.Kind is BillLineKind.Voucher or BillLineKind.Deposit && amount != line.Amount)
            {
                throw PosFailure.Invalid("lines", line.Kind == BillLineKind.Voucher
                    ? "Gutscheine können nicht geteilt bezahlt werden."
                    : "Eine Anzahlung wird in einem Betrag bezahlt.");
            }

            if (line.Kind == BillLineKind.Deposit)
            {
                // Der Anzahlungsbeleg: ab jetzt verrechnet die Kasse den Betrag beim Kassieren der Behandlung.
                newDeposits.Add(new AppointmentDeposit
                {
                    AppointmentId = line.AppointmentId!.Value,
                    Amount = line.Amount,
                    TaxCategory = line.TaxCategory,
                    TaxPercent = line.TaxPercent,
                    RevenueAccountId = line.RevenueAccountId,
                    ReceiptId = receiptId,
                    CreatedAt = now,
                });
            }

            Guid? voucherId = null;
            if (line.Kind == BillLineKind.Voucher)
            {
                var voucher = new Voucher
                {
                    Code = await lookups.NewVoucherCodeAsync(ct),
                    Kind = line.VoucherKind!.Value,
                    InitialValue = line.Amount,
                    Balance = line.Amount,
                    TreatmentId = line.VoucherKind == VoucherKind.SinglePurpose ? line.TreatmentId : null,
                    Units = line.VoucherUnits,
                    UnitsLeft = line.VoucherUnits,
                    CustomerId = line.VoucherUnits is null ? null : bill.CustomerId,
                    ValidUntil = line.VoucherValidUntil,
                    SoldOnReceiptId = receiptId,
                    CreatedAt = now,
                };
                newVouchers.Add(voucher);
                voucherId = voucher.Id;
            }

            line.PaidAmount += amount;
            lines.Add(new ReceiptLine
            {
                ReceiptId = receiptId,
                Position = ++position,
                Description = amount == line.Amount ? line.Description : $"{line.Description} (Teilbetrag)",
                Quantity = line.Quantity,
                Amount = amount,
                // Rabatt nur bei voll bezahlter Position ausweisen; ein Teilbetrag hat keinen eigenen Listenpreis.
                Discount = amount == line.Amount ? line.Discount : 0,
                DiscountNote = amount == line.Amount && line.Discount != 0
                    ? line.DiscountNote ?? ManualNote(line.Discount, line.UnitPrice * line.Quantity, null)
                    : null,
                TaxCategory = line.TaxCategory,
                TaxPercent = line.TaxPercent,
                RevenueAccountId = line.RevenueAccountId,
                BillLineId = line.Id,
                AppointmentId = line.AppointmentId,
                VoucherId = voucherId,
            });
        }

        // Bezahlte Anzahlungen auf die kassierten Termine: als negative Zeile mit dem Steuersatz des Anzahlungsbelegs abgezogen,
        // damit die Behandlung nur einmal versteuert wird und der Beleg den Rest ausweist.
        foreach (var treated in lines.Where(l => l.AppointmentId is not null && l.Amount > 0
                     && bill.Lines.Any(b => b.Id == l.BillLineId && b.Kind == BillLineKind.Appointment)).ToList())
        {
            var deposits = await lookups.OpenDepositsAsync(treated.AppointmentId!.Value, ct);
            foreach (var deposit in deposits)
            {
                if (deposit.Amount > treated.Amount)
                {
                    throw PosFailure.Invalid("lines",
                        $"{treated.Description}: die Anzahlung von {Money(deposit.Amount)} übersteigt den Betrag; bitte den vollen Preis ohne Rabatt zuordnen oder den Anzahlungsbeleg stornieren.");
                }

                var (depositNumber, code) = await lookups.DepositReceiptAsync(deposit.ReceiptId, register, ct);
                deposit.SettledOnReceiptId = receiptId;
                lines.Add(new ReceiptLine
                {
                    ReceiptId = receiptId,
                    Position = ++position,
                    Description = AppointmentDepositQueries.SettledDescription(code, depositNumber),
                    Quantity = 1,
                    Amount = -deposit.Amount,
                    TaxCategory = deposit.TaxCategory,
                    TaxPercent = deposit.TaxPercent,
                    RevenueAccountId = deposit.RevenueAccountId,
                    BillLineId = treated.BillLineId,
                    AppointmentId = treated.AppointmentId,
                    DepositId = deposit.Id,
                });
            }
        }

        // Gutscheine: Einzweckgutscheine mindern die passende Behandlung (schon beim Verkauf versteuert), Wertgutscheine sind ein Zahlungsmittel.
        var payments = new List<ReceiptPayment>();
        foreach (var input in request.Payments ?? [])
        {
            if (input.Method != PaymentMethod.Voucher)
            {
                continue;
            }

            var code = NormalizeCode(input.VoucherCode);
            var voucher = await lookups.FindVoucherAsync(code, ct) ?? throw PosFailure.NotFound("Gutschein");
            if (voucher.Status != VoucherStatus.Active || (voucher.Units is null ? voucher.Balance <= 0 : voucher.UnitsLeft <= 0))
            {
                throw PosFailure.Invalid("payments", $"Gutschein {voucher.Code} ist nicht mehr gültig (Restwert {Money(voucher.Balance)}).");
            }

            if (voucher.ValidUntil is { } until && until < today)
            {
                throw PosFailure.Invalid("payments", $"Gutschein {voucher.Code} ist am {until:dd.MM.yyyy} abgelaufen.");
            }

            if (voucher.Units is not null)
            {
                RedeemPackage(voucher, bill, lines, receiptId, ref position);
            }
            else if (voucher.Kind == VoucherKind.SinglePurpose)
            {
                var matching = RedeemableLines(bill, voucher, lines).FirstOrDefault();
                if (matching is null)
                {
                    throw PosFailure.Invalid("payments", $"Gutschein {voucher.Code} gilt nur für eine bestimmte Behandlung, die nicht auf diesem Beleg steht.");
                }

                var credit = Math.Min(voucher.Balance, matching.Amount);
                voucher.Balance -= credit;
                lines.Add(new ReceiptLine
                {
                    ReceiptId = receiptId,
                    Position = ++position,
                    Description = $"Einzweckgutschein {voucher.Code} eingelöst",
                    Quantity = 1,
                    Amount = -credit,
                    TaxCategory = matching.TaxCategory,
                    TaxPercent = matching.TaxPercent,
                    RevenueAccountId = matching.RevenueAccountId,
                    BillLineId = matching.BillLineId,
                    VoucherId = voucher.Id,
                });
            }
            else
            {
                if (input.Amount <= 0 || input.Amount > voucher.Balance)
                {
                    throw PosFailure.Invalid("payments", $"Gutschein {voucher.Code}: höchstens {Money(voucher.Balance)} einlösbar.");
                }

                voucher.Balance -= input.Amount;
                payments.Add(new ReceiptPayment
                {
                    ReceiptId = receiptId,
                    Method = PaymentMethod.Voucher,
                    Amount = input.Amount,
                    VoucherId = voucher.Id,
                });
            }

            if (voucher.Units is null ? voucher.Balance == 0 : voucher.UnitsLeft == 0)
            {
                voucher.Status = VoucherStatus.Redeemed;
            }
        }

        EnsureRedemptionLeavesDeposit(lines);

        // Barzahlungsrabatt: nur wenn der ganze Beleg bar bezahlt wird; eigene Zeile je Steuersatz und Erlöskonto.
        if (request.Payments is { Count: > 0 } paying && paying.All(p => p.Method == PaymentMethod.Cash)
            && await lookups.CashDiscountPercentAsync(register.Id, ct) is var cashPercent and > 0)
        {
            // Verrechnete Anzahlungen sind schon bezahlt; der Rabatt gilt nur für das, was jetzt bar bezahlt wird.
            var settled = lines.Where(l => l.DepositId is not null && l.BillLineId is not null).GroupBy(l => l.BillLineId!.Value)
                .ToDictionary(g => g.Key, g => g.Sum(l => l.Amount));
            var sold = allocations.Select(a => (a.Line.Kind, a.Line.TaxCategory, a.Line.TaxPercent, a.Line.RevenueAccountId,
                a.Amount + settled.GetValueOrDefault(a.Line.Id)));
            foreach (var part in CashDiscountParts(sold, cashPercent))
            {
                lines.Add(new ReceiptLine
                {
                    ReceiptId = receiptId,
                    Position = ++position,
                    Description = $"Barzahlungsrabatt {PercentText(cashPercent)} %",
                    Quantity = 1,
                    Amount = -part.Discount,
                    TaxCategory = part.TaxCategory,
                    TaxPercent = part.TaxPercent,
                    RevenueAccountId = part.RevenueAccountId,
                });
            }
        }

        var total = lines.Sum(l => l.Amount);
        foreach (var input in (request.Payments ?? []).Where(p => PaymentMethods.IsElectronic(p.Method)))
        {
            if (input.Amount <= 0 || decimal.Round(input.Amount, 2) != input.Amount)
            {
                throw PosFailure.Invalid("payments", "Zahlbeträge müssen größer als 0 sein.");
            }

            var reference = Blank(input.Reference);
            if (input.Method == PaymentMethod.Treatwell)
            {
                // Nur für das, was der Gast vorab über Treatwell bezahlt hat; der Rest wird wie sonst kassiert.
                var (prepaid, prepaidReference) = await lookups.PlatformPrepaidAsync(allocations.Select(a => (a.Line.Kind, a.Line.AppointmentId, a.Amount)), ct);
                if (input.Amount > prepaid)
                {
                    throw PosFailure.Invalid("payments",
                        prepaid > 0
                            ? $"Über Treatwell vorab bezahlt sind für diese Termine {Money(prepaid)}."
                            : "Für diese Termine gibt es keine Vorauszahlung über Treatwell (mehr).");
                }

                reference ??= prepaidReference is null ? null : $"Treatwell {prepaidReference}";
            }

            if (input.CardPaymentId is { } cardPaymentId)
            {
                // Zahlung vom angebundenen Terminal: genau einmal, in voller Höhe, für diese Rechnung.
                var card = await lookups.FindCardPaymentAsync(cardPaymentId, bill.Id, ct)
                    ?? throw PosFailure.NotFound("Kartenzahlung");
                if (input.Method != PaymentMethod.Card || card.Status != CardPaymentStatus.Approved || card.ReceiptId is not null || card.Amount != input.Amount)
                {
                    throw PosFailure.Invalid("payments", $"Die Kartenzahlung über {Money(card.Amount)} ist nicht genehmigt oder schon verbucht.");
                }

                card.ReceiptId = receiptId;
                reference = card.Reference ?? card.Id.ToString();
            }

            payments.Add(new ReceiptPayment
            {
                ReceiptId = receiptId,
                Method = input.Method,
                Amount = input.Amount,
                Reference = reference,
            });
        }

        // Trinkgeld (ADR 0095): kommt zum Rechnungsbetrag dazu, ist keine Zeile und kein Umsatz.
        var tip = request.Tip;
        if (tip < 0 || decimal.Round(tip, 2) != tip)
        {
            throw PosFailure.Invalid("tip", "Trinkgeld als Betrag ab 0 mit höchstens zwei Nachkommastellen.");
        }

        if (tip > 0 && total <= 0)
        {
            throw PosFailure.Invalid("tip", "Trinkgeld gibt es nur zusammen mit einem Betrag, der bezahlt wird.");
        }

        var nonCash = payments.Sum(p => p.Amount);
        if (nonCash > total + tip)
        {
            throw PosFailure.Invalid("payments", tip > 0
                ? $"Zu viel bezahlt: offen sind {Money(total)} und {Money(tip)} Trinkgeld, bezahlt {Money(nonCash)}. Rückgeld gibt es nur bar."
                : $"Zu viel bezahlt: offen sind {Money(total)}, bezahlt {Money(nonCash)}. Rückgeld gibt es nur bar. Soll der Rest Trinkgeld sein, das Trinkgeld eintragen.");
        }

        // Schweiz: Barzahlungen werden auf 5 Rappen gerundet; die Differenz steht als eigene, steuerfreie Zeile auf dem Beleg.
        if (register.Country == FiscalCountry.CH && CashRounding(total + tip - nonCash) is var rounding and not 0)
        {
            lines.Add(new ReceiptLine
            {
                ReceiptId = receiptId,
                Position = ++position,
                Description = PosModel.CashRoundingDescription,
                Quantity = 1,
                Amount = rounding,
                TaxCategory = TaxCategory.Zero,
                TaxPercent = 0,
                RevenueAccountId = PosModel.Treatments.Id,
            });
            total += rounding;
        }

        var cashGiven = (request.Payments ?? []).Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount);
        var cashDue = total + tip - nonCash;
        if (cashGiven < 0 || cashGiven < cashDue)
        {
            throw PosFailure.Invalid("payments", $"Es fehlen {Money(cashDue - cashGiven)}.");
        }

        if (cashDue > 0)
        {
            payments.Add(new ReceiptPayment { ReceiptId = receiptId, Method = PaymentMethod.Cash, Amount = cashDue });
        }

        if (bill.Lines.All(l => l.PaidAmount == l.Amount))
        {
            bill.Status = BillStatus.Settled;
        }

        return new CheckoutDraft(receiptId, lines, payments, total, cashGiven - cashDue, newVouchers, newDeposits, tip);
    }


    /// <summary>
    /// Einzweckgutschein und Paket mindern den Termin um ihren Betrag, auch wenn nur Termine mit verrechneter Anzahlung übrig sind. Würde eine Position dadurch
    /// negativ und damit eine andere mindern, muss die Anzahlung zuerst zurück (T-236).
    /// </summary>
    private static void EnsureRedemptionLeavesDeposit(List<ReceiptLine> lines)
    {
        var redeemed = lines.Where(l => l.VoucherId is not null && l.Amount < 0).Select(l => l.BillLineId).ToHashSet();
        var overdrawn = redeemed.Where(id => lines.Where(l => l.BillLineId == id).Sum(l => l.Amount) < 0).ToHashSet();
        var deposit = -lines.Where(l => l.DepositId is not null && overdrawn.Contains(l.BillLineId)).Sum(l => l.Amount);
        if (deposit > 0)
        {
            throw PosFailure.Invalid("payments",
                $"Auf dem Termin liegt eine Anzahlung von {Money(deposit)}; zuerst retournieren („Anzahlung retournieren …“ im Termin). "
                + "Das dürfen nur Inhaber und Manager.");
        }
    }

    /// <summary>Differenz zum nächsten Vielfachen von 5 Rappen, z. B. 12,47 → 12,45 (−0,02) und 12,48 → 12,50 (+0,02).</summary>
    internal static decimal CashRounding(decimal cashDue) =>
        cashDue <= 0 ? 0 : (Math.Round(cashDue * 20m, MidpointRounding.AwayFromZero) / 20m) - cashDue;

    // ---------- Storno ----------

    /// <summary>So lange darf die Rezeption einen eigenen Beleg selbst stornieren (Fehlgriff beim Kassieren); danach nur die Kassenaufsicht.</summary>
    public static readonly TimeSpan OwnVoidWindow = TimeSpan.FromMinutes(15);

    /// <param name="removeDepositLines">
    /// Die Anzahlung geht an den Gast zurück (<see cref="DepositReturns"/>): ihre Positionen fallen im selben Speichervorgang von der Rechnung,
    /// statt zum Neukassieren offen zu bleiben. Ist danach nichts mehr offen, ist die Rechnung abgeschlossen.
    /// </param>
    public async Task<PosResult<ReceiptDto>> VoidAsync(Guid receiptId, string? reason, string? userId, bool supervisor, CancellationToken ct,
        bool removeDepositLines = false, Announce? announce = null)
    {
        var registerId = await db.Receipts.Where(r => r.Id == receiptId).Select(r => (Guid?)r.RegisterId).FirstOrDefaultAsync(ct);
        if (registerId is null)
        {
            return new PosError(PosErrorKind.NotFound, "receiptId", "Beleg nicht gefunden.");
        }

        return await ReceiptTransactionAsync(registerId.Value, async register =>
        {
            EnsureActive(register);
            if (string.IsNullOrWhiteSpace(reason))
            {
                throw PosFailure.Invalid(nameof(reason), "Für ein Storno ist ein Grund Pflicht.");
            }

            var original = await db.Receipts.Include(r => r.Lines).Include(r => r.Payments).AsSplitQuery().FirstAsync(r => r.Id == receiptId, ct);
            var lookups = new DbVoidLookups(db);
            var build = await BuildVoidAsync(original, reason, userId, supervisor, time.GetUtcNow(), lookups, ct);
            if (removeDepositLines && original.BillId is { } billId)
            {
                RemoveReturnedDepositLines(await lookups.BillAsync(billId, ct), original);
            }

            return await IssueAsync(register, ReceiptKind.Void, ct, build);
        }, ct, announce);
    }

    /// <summary>Nimmt die Anzahlungspositionen des stornierten Belegs von der Rechnung; alle anderen Positionen bleiben.</summary>
    private void RemoveReturnedDepositLines(Bill bill, Receipt voided)
    {
        var onReceipt = voided.Lines.Select(l => l.BillLineId).ToHashSet();
        foreach (var line in bill.Lines.Where(l => l.Kind == BillLineKind.Deposit && l.PaidAmount == 0 && onReceipt.Contains(l.Id)).ToList())
        {
            bill.Lines.Remove(line);
            db.BillLines.Remove(line);
        }

        if (bill.Lines.All(l => l.PaidAmount >= l.Amount))
        {
            bill.Status = BillStatus.Settled;
        }
    }

    /// <summary>Was das Stornieren aus der Datenbank (oder dem Speicher beim Einspielen der Beispieldaten) braucht.</summary>
    internal interface IVoidLookups
    {
        Task<bool> IsVoidedAsync(Guid receiptId, CancellationToken ct);

        Task<List<Voucher>> VouchersSoldOnAsync(Guid receiptId, CancellationToken ct);

        /// <summary>Anzahlungen mit diesem Anzahlungsbeleg, die nicht storniert sind.</summary>
        Task<List<AppointmentDeposit>> OpenDepositsOfAsync(Guid receiptId, CancellationToken ct);

        Task<List<AppointmentDeposit>> DepositsSettledOnAsync(Guid receiptId, CancellationToken ct);

        Task<Voucher> VoucherAsync(Guid id, CancellationToken ct);

        Task<Bill> BillAsync(Guid id, CancellationToken ct);
    }

    /// <summary>
    /// Prüft das Storno und setzt zurück, was der Verkaufsbeleg bewirkt hat (Gutscheine, Anzahlungen, Rechnung). Liefert den Aufbau des
    /// Stornobelegs, der danach nummeriert und signiert wird; speichert nichts.
    /// </summary>
    internal static async Task<Func<long, DateTimeOffset, Receipt>> BuildVoidAsync(Receipt original, string reason, string? userId, bool supervisor,
        DateTimeOffset now, IVoidLookups lookups, CancellationToken ct)
    {
        if (original.Kind != ReceiptKind.Sale)
        {
            throw PosFailure.Invalid(nameof(original.Id), "Nur Verkaufsbelege können storniert werden.");
        }

        if (!supervisor && (userId is null || original.CreatedByUserId != userId || now - original.IssuedAt > OwnVoidWindow))
        {
            throw PosFailure.Forbidden(
                $"Stornieren darf die Standortleitung. Eigene Belege kann die Rezeption bis {OwnVoidWindow.TotalMinutes:0} Minuten nach dem Kassieren selbst stornieren.");
        }

        if (await lookups.IsVoidedAsync(original.Id, ct))
        {
            throw PosFailure.Conflict("Dieser Beleg ist schon storniert.");
        }

        // Verkaufte Gutscheine: nur stornierbar, solange nichts davon eingelöst ist.
        foreach (var voucher in await lookups.VouchersSoldOnAsync(original.Id, ct))
        {
            if (voucher.Balance != voucher.InitialValue || voucher.UnitsLeft != voucher.Units || voucher.Status != VoucherStatus.Active)
            {
                throw PosFailure.Invalid(nameof(original.Id), $"Gutschein {voucher.Code} wurde schon eingelöst; der Beleg kann nicht storniert werden.");
            }

            voucher.Status = VoucherStatus.Voided;
            voucher.Balance = 0;
        }

        // Anzahlungsbelege: nur stornierbar, solange die Anzahlung nicht verrechnet ist; danach zuerst den Beleg der Behandlung stornieren.
        foreach (var deposit in await lookups.OpenDepositsOfAsync(original.Id, ct))
        {
            if (deposit.SettledOnReceiptId is not null)
            {
                throw PosFailure.Invalid(nameof(original.Id), "Die Anzahlung wurde schon beim Beleg der Behandlung verrechnet; zuerst diesen Beleg stornieren.");
            }

            deposit.VoidedAt = now;
        }

        // Verrechnete Anzahlungen stehen nach dem Storno des Behandlungsbelegs wieder zur Verrechnung bereit.
        foreach (var deposit in await lookups.DepositsSettledOnAsync(original.Id, ct))
        {
            deposit.SettledOnReceiptId = null;
        }

        // Eingelöste Gutscheine bekommen ihren Wert zurück, Pakete je Einlösung eine Behandlung.
        var credits = original.Payments.Where(p => p.VoucherId is not null).Select(p => (Id: p.VoucherId!.Value, p.Amount))
            .Concat(original.Lines.Where(l => l.VoucherId is not null && l.Amount < 0).Select(l => (Id: l.VoucherId!.Value, Amount: -l.Amount)));
        foreach (var (voucherId, amount) in credits)
        {
            var voucher = await lookups.VoucherAsync(voucherId, ct);
            if (voucher.Units is { } units)
            {
                voucher.UnitsLeft = Math.Min(units, (voucher.UnitsLeft ?? 0) + 1);
                voucher.Balance = voucher.UnitsLeft == units
                    ? voucher.InitialValue
                    : Math.Min(voucher.InitialValue, voucher.Balance + decimal.Round(voucher.InitialValue / units, 2, MidpointRounding.AwayFromZero));
            }
            else
            {
                voucher.Balance += amount;
            }

            voucher.Status = VoucherStatus.Active;
        }

        // Die Rechnung ist wieder offen; die Positionen können neu bezahlt oder entfernt werden.
        if (original.BillId is { } billId)
        {
            var bill = await lookups.BillAsync(billId, ct);
            foreach (var line in original.Lines.Where(l => l.BillLineId is not null && l.Amount > 0))
            {
                bill.Lines.First(b => b.Id == line.BillLineId).PaidAmount -= line.Amount;
            }

            bill.Status = BillStatus.Open;
        }

        var voidId = Guid.CreateVersion7();
        var lines = original.Lines.OrderBy(l => l.Position).Select(l => new ReceiptLine
        {
            ReceiptId = voidId,
            Position = l.Position,
            Description = l.Description,
            Quantity = l.Quantity,
            Amount = -l.Amount,
            Discount = -l.Discount,
            DiscountNote = l.DiscountNote,
            TaxCategory = l.TaxCategory,
            TaxPercent = l.TaxPercent,
            RevenueAccountId = l.RevenueAccountId,
            BillLineId = l.BillLineId,
            AppointmentId = l.AppointmentId,
            VoucherId = l.VoucherId,
            DepositId = l.DepositId,
        }).ToList();
        var payments = original.Payments.Select(p => new ReceiptPayment
        {
            ReceiptId = voidId,
            Method = p.Method,
            Amount = -p.Amount,
            VoucherId = p.VoucherId,
            Reference = p.Reference,
        }).ToList();

        return (number, at) => new Receipt
        {
            Id = voidId,
            RegisterId = original.RegisterId,
            Number = number,
            Kind = ReceiptKind.Void,
            IssuedAt = at,
            BillId = original.BillId,
            CustomerId = original.CustomerId,
            Total = -original.Total,
            Tip = -original.Tip,
            TipEmployeeId = original.TipEmployeeId,
            VoidsReceiptId = original.Id,
            VoidReason = reason.Trim(),
            CreatedByUserId = userId,
            Lines = lines,
            Payments = payments,
        };
    }

    /// <summary>Die Abfragen des Stornierens gegen die Datenbank.</summary>
    private sealed class DbVoidLookups(AispaDbContext db) : IVoidLookups
    {
        public Task<bool> IsVoidedAsync(Guid receiptId, CancellationToken ct) => db.Receipts.AnyAsync(r => r.VoidsReceiptId == receiptId, ct);

        public Task<List<Voucher>> VouchersSoldOnAsync(Guid receiptId, CancellationToken ct) =>
            db.Vouchers.Where(v => v.SoldOnReceiptId == receiptId).ToListAsync(ct);

        public Task<List<AppointmentDeposit>> OpenDepositsOfAsync(Guid receiptId, CancellationToken ct) =>
            db.AppointmentDeposits.Where(d => d.ReceiptId == receiptId && d.VoidedAt == null).ToListAsync(ct);

        public Task<List<AppointmentDeposit>> DepositsSettledOnAsync(Guid receiptId, CancellationToken ct) =>
            db.AppointmentDeposits.Where(d => d.SettledOnReceiptId == receiptId).ToListAsync(ct);

        public Task<Voucher> VoucherAsync(Guid id, CancellationToken ct) => db.Vouchers.FirstAsync(v => v.Id == id, ct);

        public Task<Bill> BillAsync(Guid id, CancellationToken ct) => db.Bills.Include(b => b.Lines).FirstAsync(b => b.Id == id, ct);
    }

    // ---------- Kassenlade und Tagesabschluss ----------

    public async Task<PosResult<CashMovementDto>> AddCashMovementAsync(
        Guid registerId, CashMovementInput input, string? userId, bool supervisor, CancellationToken ct)
    {
        if (input.Kind == CashMovementKind.Withdrawal && !supervisor)
        {
            return new PosError(PosErrorKind.Forbidden, "", "Bargeld entnehmen darf die Standortleitung; Einlagen darf auch die Rezeption buchen.");
        }

        if (input.Amount <= 0 || decimal.Round(input.Amount, 2) != input.Amount)
        {
            return new PosError(PosErrorKind.Invalid, nameof(input.Amount), "Betrag muss größer als 0 sein.");
        }

        if (string.IsNullOrWhiteSpace(input.Reason))
        {
            return new PosError(PosErrorKind.Invalid, nameof(input.Reason), "Pflichtfeld.");
        }

        // Unter der Sperre der Kasse, mit der Zeit von dort: ein gleichzeitiger Tagesabschluss zählt die Bewegung mit oder sie fällt in den nächsten.
        CashMovementDto? booked = null;
        var (_, error) = await InRegisterAsync(registerId, _ =>
        {
            var movement = new CashMovement
            {
                RegisterId = registerId,
                Kind = input.Kind,
                Amount = input.Amount,
                Reason = input.Reason.Trim(),
                At = time.GetUtcNow(),
                UserId = userId,
            };
            db.CashMovements.Add(movement);
            booked = new(movement.Id, movement.Kind, movement.Amount, movement.Reason, movement.At);
            return Task.FromResult(movement.Id);
        }, ct);
        return error ?? new PosResult<CashMovementDto>(booked, null);
    }

    /// <summary>Bericht seit dem letzten Abschluss; mit <paramref name="close"/> wird er festgeschrieben (Z-Bericht), sonst nur angezeigt (X-Bericht).</summary>
    public async Task<PosResult<DayClosingDto>> DayReportAsync(Guid registerId, DayClosingInput? close, string? userId, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        (string Transaction, DayClosingDto Report)? committing = null;
        try
        {
            return await strategy.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                var register = await LockRegisterAsync(registerId, ct);
                if (committing is { } previous && await CommittedAsync(previous.Transaction, ct))
                {
                    return new PosResult<DayClosingDto>(previous.Report, null);
                }

                if (close is not null)
                {
                    ClaimForThisSite(register);
                }

                var last = await db.DayClosings.AsNoTracking().Where(c => c.RegisterId == registerId).OrderByDescending(c => c.Until).FirstOrDefaultAsync(ct);
                var from = last?.Until ?? register.CreatedAt;
                var until = time.GetUtcNow();
                var opening = last?.CountedCash ?? 0;

                var receipts = await db.Receipts.AsNoTracking().Include(r => r.Lines).Include(r => r.Payments)
                    .Where(r => r.RegisterId == registerId && r.IssuedAt >= from && r.IssuedAt < until)
                    .Where(r => r.Kind == ReceiptKind.Sale || r.Kind == ReceiptKind.Void)
                    .AsSplitQuery()
                    .ToListAsync(ct);
                var movements = await db.CashMovements.AsNoTracking()
                    .Where(m => m.RegisterId == registerId && m.At >= from && m.At < until).ToListAsync(ct);
                var accounts = await db.RevenueAccounts.AsNoTracking().ToDictionaryAsync(a => a.Id, ct);

                var tipped = receipts.Where(r => r.TipEmployeeId is not null).Select(r => r.TipEmployeeId!.Value).Distinct().ToList();
                var tipNames = (await db.Employees.AsNoTracking().Where(e => tipped.Contains(e.Id)).ToListAsync(ct)).ToDictionary(e => e.Id, e => e.InHouseName);
                var report = BuildDayReport(registerId, await IssuerAsync(register, ct), from, until, opening, receipts, movements, accounts, close, tipNames)
                    with
                { IsPractice = register.IsPractice };

                if (close is not null)
                {
                    if (close.CountedCash < 0)
                    {
                        throw PosFailure.Invalid(nameof(close.CountedCash), "Gezählter Bestand kann nicht negativ sein.");
                    }

                    // Genehmigte Kartenzahlung ohne Beleg: Geld ist geflossen, also erst kassieren oder am Terminal stornieren.
                    if (await OpenCards(registerId).Where(c => c.Status == CardPaymentStatus.Approved).Select(c => c.Amount)
                            .ToListAsync(ct) is { Count: > 0 } open)
                    {
                        throw PosFailure.Conflict(
                            $"Kartenzahlung über {Money(open.Sum())} ist genehmigt, aber noch keinem Beleg zugeordnet: zuerst kassieren oder am Terminal stornieren.");
                    }

                    db.DayClosings.Add(NewDayClosing(report, userId));
                    await db.SaveChangesAsync(ct);
                    committing = (await TransactionIdAsync(ct), report);
                }

                await tx.CommitAsync(ct);
                return new PosResult<DayClosingDto>(report, null);
            });
        }
        catch (PosFailure f)
        {
            db.ChangeTracker.Clear();
            return f.Error;
        }
    }

    /// <summary>
    /// Der Bericht einer Kasse für die Zeit seit dem letzten Abschluss aus Belegen (mit Zeilen und Zahlungen) und Kassenbewegungen; mit
    /// <paramref name="close"/> trägt er den gezählten Bestand (Z-Bericht). Reine Rechnung ohne Datenbank.
    /// </summary>
    internal static DayClosingDto BuildDayReport(Guid registerId, ReceiptIssuer issuer, DateTimeOffset from, DateTimeOffset until, decimal opening,
        IReadOnlyList<Receipt> receipts, IReadOnlyList<CashMovement> movements, IReadOnlyDictionary<Guid, RevenueAccount> accounts, DayClosingInput? close,
        IReadOnlyDictionary<Guid, string>? employeeNames = null)
    {
        // Trinkgeld je Person (ADR 0095): Stornos ziehen ab; wer nach dem Storno bei 0 steht, fällt weg; das Team steht zuletzt.
        var tips = receipts.Where(r => r.Tip != 0).GroupBy(r => r.TipEmployeeId)
            .Select(g => new TipTotal(g.Key, g.Key is { } id ? employeeNames?.GetValueOrDefault(id) ?? "Person" : "Team", g.Sum(r => r.Tip)))
            .Where(t => t.Amount != 0).OrderBy(t => t.EmployeeId is null).ThenBy(t => t.Name, StringComparer.CurrentCulture).ToList();
        var lines = receipts.SelectMany(r => r.Lines).ToList();
        var payments = receipts.SelectMany(r => r.Payments).GroupBy(p => p.Method).OrderBy(g => g.Key)
            .Select(g => new PaymentTotal(g.Key, g.Sum(p => p.Amount))).ToList();
        var cash = payments.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount);
        var deposits = movements.Where(m => m.Kind == CashMovementKind.Deposit).Sum(m => m.Amount);
        var withdrawals = movements.Where(m => m.Kind == CashMovementKind.Withdrawal).Sum(m => m.Amount);
        var expected = opening + cash + deposits - withdrawals;
        var counted = close?.CountedCash ?? expected;

        var report = new DayClosingDto(
            Guid.CreateVersion7(),
            registerId,
            from,
            until,
            receipts.Count(r => r.Kind == ReceiptKind.Sale),
            receipts.Count(r => r.Kind == ReceiptKind.Void),
            receipts.Sum(r => r.Total),
            payments,
            TaxRates.Summarize(lines.Select(l => (l.TaxCategory, l.TaxPercent, l.Amount))),
            [.. lines.GroupBy(l => l.RevenueAccountId)
                .Select(g => new AccountTotal(g.Key, accounts[g.Key].Code, accounts[g.Key].Name, accounts[g.Key].CostCenter,
                    g.Sum(l => l.Amount), g.Sum(l => TaxRates.Net(l.Amount, l.TaxPercent))))
                .OrderBy(a => a.Code, StringComparer.Ordinal)],
            opening,
            deposits,
            withdrawals,
            expected,
            counted,
            counted - expected,
            Blank(close?.Note),
            receipts.Sum(r => r.Tip),
            tips,
            Company: issuer.Company,
            SpaName: issuer.SpaName);

        return report;
    }

    /// <summary>Der festgeschriebene Tagesabschluss zu einem Bericht.</summary>
    internal static DayClosing NewDayClosing(DayClosingDto report, string? userId) => new()
    {
        Id = report.Id,
        RegisterId = report.RegisterId,
        From = report.From,
        Until = report.Until,
        CountedCash = report.CountedCash,
        UserId = userId,
        Report = JsonSerializer.Serialize(report, PosJson.Options),
    };

    // ---------- Belege ----------

    public async Task<ReceiptDto?> GetReceiptAsync(Guid receiptId, CancellationToken ct) =>
        (await GetReceiptsAsync([receiptId], ct)).SingleOrDefault();

    /// <summary>
    /// Mehrere Belege mit einer festen Zahl von Abfragen, egal wie viele es sind (Belegliste der Kassa lud früher jeden einzeln, über 300 Abfragen
    /// bei 100 Belegen). Reihenfolge wie <paramref name="receiptIds"/>; unbekannte Ids fehlen im Ergebnis.
    /// </summary>
    public async Task<List<ReceiptDto>> GetReceiptsAsync(IReadOnlyList<Guid> receiptIds, CancellationToken ct)
    {
        var receipts = await db.Receipts.AsNoTracking().Include(r => r.Lines).Include(r => r.Payments).AsSplitQuery()
            .Where(r => receiptIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
        if (receipts.Count == 0)
        {
            return [];
        }

        var ids = receipts.Keys.ToList();
        var registerIds = receipts.Values.Select(r => r.RegisterId).Distinct().ToList();
        var registers = await db.CashRegisters.AsNoTracking().Where(r => registerIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
        var accountIds = receipts.Values.SelectMany(r => r.Lines).Select(l => l.RevenueAccountId).Distinct().ToList();
        var accounts = await db.RevenueAccounts.AsNoTracking().Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Code, ct);
        var voucherIds = receipts.Values.SelectMany(VoucherIdsOf).Distinct().ToList();
        var vouchers = await db.Vouchers.AsNoTracking().Where(v => voucherIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, ct);
        var voidedBy = (await db.Receipts.AsNoTracking().Where(r => r.VoidsReceiptId != null && ids.Contains(r.VoidsReceiptId.Value))
                .Select(r => new { Voided = r.VoidsReceiptId!.Value, r.Id }).ToListAsync(ct))
            .GroupBy(r => r.Voided).ToDictionary(g => g.Key, g => g.First().Id);
        var recipients = (await db.ReceiptRecipients.AsNoTracking().Where(r => ids.Contains(r.ReceiptId))
                .Select(r => new { r.ReceiptId, Recipient = new InvoiceRecipient(r.Name, r.Address, r.VatId, r.VatIdCheckId) }).ToListAsync(ct))
            .GroupBy(r => r.ReceiptId).ToDictionary(g => g.Key, g => g.First().Recipient);
        var checkIds = recipients.Values.Select(r => r.VatIdCheckId).OfType<Guid>().ToList();
        var vatChecks = await db.VatIdChecks.AsNoTracking().Where(c => checkIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => new RecipientVatCheck(c.CheckedAt, c.Status, c.Name, c.ConsultationNumber), ct);
        var deposits = (await db.AppointmentDeposits.Where(d => ids.Contains(d.ReceiptId)).Select(d => d.ReceiptId).Distinct().ToListAsync(ct)).ToHashSet();
        var sentMails = await SentDocuments.ListAsync(db, SentDocument.ReceiptKind, ids, ct);

        return [.. receiptIds.Where(receipts.ContainsKey).Select(id => Build(receipts[id]))];

        ReceiptDto Build(Receipt receipt)
        {
            var register = registers[receipt.RegisterId];
            var own = VoucherIdsOf(receipt).ToHashSet();
            var lines = receipt.Lines.OrderBy(l => l.Position).ToList();
            return new ReceiptDto(
                receipt.Id,
                register.Id,
                register.Code,
                receipt.Number,
                receipt.Kind,
                receipt.IssuedAt,
                register.ReceiptHeader,
                receipt.BillId,
                receipt.CustomerId,
                [.. lines.Select(l => new ReceiptLineDto(l.Description, l.Quantity, l.Amount, l.TaxCategory, l.TaxPercent, l.RevenueAccountId,
                    accounts[l.RevenueAccountId], l.AppointmentId, l.Discount, l.DiscountNote))],
                TaxRates.Summarize(lines.Select(l => (l.TaxCategory, l.TaxPercent, l.Amount))),
                [.. receipt.Payments.OrderBy(p => p.Method).Select(p => new PaymentDto(p.Method, p.Amount,
                    p.VoucherId is { } v ? vouchers[v].Code : null, p.Reference))],
                receipt.Total,
                receipt.Change,
                receipt.VoidsReceiptId,
                voidedBy.TryGetValue(receipt.Id, out var voidId) ? voidId : null,
                receipt.VoidReason,
                receipt.FiscalCode,
                receipt.SignatureDeviceFailed,
                receipt.Kind == ReceiptKind.Sale
                    ? [.. vouchers.Values.Where(v => v.SoldOnReceiptId == receipt.Id && own.Contains(v.Id)).Select(ToDto)]
                    : [],
                recipients.GetValueOrDefault(receipt.Id),
                CompanyOf(receipt),
                SmallInvoiceLimit(register.Country),
                deposits.Contains(receipt.Id),
                sentMails.GetValueOrDefault(receipt.Id),
                receipt.Tip,
                receipt.SubstituteNumber,
                receipt.SubstituteIssuedAt,
                register.IsPractice,
                recipients.GetValueOrDefault(receipt.Id)?.VatIdCheckId is { } checkId ? vatChecks.GetValueOrDefault(checkId) : null,
                receipt.SpaName,
                register.FiscalId);
        }

        static IEnumerable<Guid> VoucherIdsOf(Receipt receipt) =>
            receipt.Payments.Select(p => p.VoucherId).Concat(receipt.Lines.Select(l => l.VoucherId)).OfType<Guid>();
    }

    /// <summary>
    /// Ist der Beleg die Einzahlung einer Anzahlung? Ihn hebt das allgemeine Storno an der Kassa nur für Inhaber und Manager auf (ADR 0073, Ä51); die Rückzahlung geht über
    /// <see cref="DepositReturns"/>.
    /// </summary>
    public Task<bool> IsDepositReceiptAsync(Guid receiptId, CancellationToken ct) => db.AppointmentDeposits.AnyAsync(d => d.ReceiptId == receiptId, ct);

    /// <summary>Kleinbetragsrechnung: AT § 11 Abs. 6 UStG 400 €, DE § 33 UStDV 250 €, CH vereinfachte Quittung bis 400 CHF.</summary>
    public static decimal SmallInvoiceLimit(FiscalCountry country) => country == FiscalCountry.DE ? 250m : 400m;

    /// <summary>
    /// Rechnungsempfänger zu einem Verkaufsbeleg ergänzen (Firmenkunde verlangt eine Rechnung). Einmal je Beleg; nicht für stornierte Belege.
    /// In Österreich braucht eine Rechnung über 10.000 € die UID-Nummer des Empfängers.
    /// </summary>
    public async Task<PosResult<ReceiptDto>> AddRecipientAsync(Guid receiptId, InvoiceRecipient input, string? userId, CancellationToken ct)
    {
        var receipt = await db.Receipts.AsNoTracking().FirstOrDefaultAsync(r => r.Id == receiptId, ct);
        if (receipt is null)
        {
            return new PosError(PosErrorKind.NotFound, "receiptId", "Beleg nicht gefunden.");
        }

        var country = await db.CashRegisters.Where(r => r.Id == receipt.RegisterId).Select(r => r.Country).FirstAsync(ct);
        var name = input.Name?.Trim() ?? "";
        var address = input.Address?.Trim() ?? "";
        var vatId = string.IsNullOrWhiteSpace(input.VatId) ? null : input.VatId.Trim().ToUpperInvariant();
        if (receipt.Kind != ReceiptKind.Sale)
        {
            return new PosError(PosErrorKind.Invalid, "receiptId", "Eine Rechnung gibt es nur zu einem Verkaufsbeleg.");
        }

        if (await db.Receipts.AnyAsync(r => r.VoidsReceiptId == receiptId, ct))
        {
            return new PosError(PosErrorKind.Invalid, "receiptId", "Der Beleg ist storniert.");
        }

        if (name.Length is 0 or > 200)
        {
            return new PosError(PosErrorKind.Invalid, nameof(input.Name), "Name oder Firma des Empfängers (höchstens 200 Zeichen).");
        }

        if (address.Length is 0 or > 300)
        {
            return new PosError(PosErrorKind.Invalid, nameof(input.Address), "Anschrift des Empfängers (höchstens 300 Zeichen).");
        }

        if (vatId is { Length: > 20 })
        {
            return new PosError(PosErrorKind.Invalid, nameof(input.VatId), "UID-Nummer höchstens 20 Zeichen.");
        }

        if (country == FiscalCountry.AT && receipt.Total > 10_000m && vatId is null)
        {
            return new PosError(PosErrorKind.Invalid, nameof(input.VatId), "Über 10.000 € braucht die Rechnung die UID-Nummer des Empfängers.");
        }

        if (input.VatIdCheckId is { } checkId && !await db.VatIdChecks.AnyAsync(c => c.Id == checkId && c.Status == VatIdCheckStatus.Valid
                && c.VatId == (VatIdChecks.Normalize(vatId) ?? vatId), ct))
        {
            return new PosError(PosErrorKind.Invalid, nameof(input.VatIdCheckId), "Die UID-Prüfung passt nicht zu dieser UID-Nummer oder war nicht gültig.");
        }

        db.ReceiptRecipients.Add(new ReceiptRecipient
        {
            ReceiptId = receiptId,
            Name = name,
            Address = address,
            VatId = vatId,
            VatIdCheckId = input.VatIdCheckId,
            AddedAt = time.GetUtcNow(),
            UserId = userId,
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return new PosError(PosErrorKind.Conflict, "", "Zu diesem Beleg gibt es schon eine Rechnung.");
        }

        return new PosResult<ReceiptDto>(await GetReceiptAsync(receiptId, ct), null);
    }

    public static VoucherDto ToDto(Voucher v) =>
        new(v.Id, v.Code, v.Kind, v.InitialValue, v.Balance, v.TreatmentId, v.Status, v.ValidUntil, v.Units, v.UnitsLeft, v.CustomerId);

    /// <summary>Einlösbare Positionen, Termine ohne verrechnete Anzahlung zuerst; sonst in der Reihenfolge des Belegs.</summary>
    private static IEnumerable<ReceiptLine> RedeemableLines(Bill bill, Voucher voucher, List<ReceiptLine> lines) =>
        lines.Where(l => Redeemable(l, bill, voucher, lines))
            .OrderBy(l => lines.Any(d => d.DepositId is not null && d.BillLineId == l.BillLineId));

    /// <summary>Termin-Position dieses Belegs für die Behandlung des Gutscheins, die noch kein Gutschein mindert.</summary>
    private static bool Redeemable(ReceiptLine line, Bill bill, Voucher voucher, List<ReceiptLine> lines) =>
        line.Amount > 0 && line.VoucherId is null &&
        bill.Lines.Any(b => b.Id == line.BillLineId && b.Kind == BillLineKind.Appointment && b.TreatmentId == voucher.TreatmentId) &&
        !lines.Any(o => o.VoucherId is not null && o.Amount < 0 && o.BillLineId == line.BillLineId);

    /// <summary>
    /// Paket einlösen: je passendem Termin auf dem Beleg eine Behandlung, solange welche offen sind. Der Termin ist schon bezahlt
    /// (beim Verkauf versteuert), daher mindert die Einlösung ihn ganz; der Restwert sinkt um den Anteil einer Behandlung.
    /// </summary>
    private static void RedeemPackage(Voucher voucher, Bill bill, List<ReceiptLine> lines, Guid receiptId, ref int position)
    {
        var matching = RedeemableLines(bill, voucher, lines).Take(voucher.UnitsLeft ?? 0).ToList();
        if (matching.Count == 0)
        {
            throw PosFailure.Invalid("payments", $"Paket {voucher.Code} gilt nur für eine bestimmte Behandlung, die nicht auf diesem Beleg steht.");
        }

        foreach (var line in matching)
        {
            var left = voucher.UnitsLeft!.Value - 1;
            var share = left == 0 ? voucher.Balance : decimal.Round(voucher.InitialValue / voucher.Units!.Value, 2, MidpointRounding.AwayFromZero);
            voucher.UnitsLeft = left;
            voucher.Balance = Math.Max(0, voucher.Balance - share);
            lines.Add(new ReceiptLine
            {
                ReceiptId = receiptId,
                Position = ++position,
                Description = $"Paket {voucher.Code} eingelöst ({voucher.Units - left}/{voucher.Units})",
                Quantity = 1,
                Amount = -line.Amount,
                TaxCategory = line.TaxCategory,
                TaxPercent = line.TaxPercent,
                RevenueAccountId = line.RevenueAccountId,
                BillLineId = line.BillLineId,
                VoucherId = voucher.Id,
            });
        }

        if (voucher.UnitsLeft == 0)
        {
            voucher.Balance = 0;
        }
    }

    public static string NormalizeCode(string? code) =>
        (code ?? "").Trim().ToUpperInvariant().Replace(" ", "", StringComparison.Ordinal);

    /// <summary>
    /// Nummeriert, signiert und speichert einen Beleg. Vorher, wenn nötig, automatisch:
    /// Monats- bzw. Jahresbeleg beim ersten Beleg eines neuen Monats und Nullbeleg, sobald die Signatureinrichtung nach einem Ausfall wieder geht.
    /// </summary>
    private async Task<Receipt> IssueAsync(
        CashRegister register,
        ReceiptKind kind,
        CancellationToken ct,
        Func<long, DateTimeOffset, Receipt>? build = null,
        bool automatic = true)
    {
        var zone = await ZoneAsync(register, ct);
        var now = time.GetUtcNow();
        var issuer = await IssuerAsync(register, ct);
        DateOnly? previousFiscalDate = null;
        if (automatic && register.Country == FiscalCountry.AT && register.LastReceiptNumber > 0)
        {
            previousFiscalDate = await PrepareYearsAsync(register, issuer, now, zone, ct);
        }
        return await IssueCoreAsync(register, issuer, kind, fiscal.For(register.Country), zone, now, build, automatic,
            receipt => db.Receipts.Add(receipt), ct, previousFiscalDate);
    }

    /// <summary>Wie <see cref="IssueAsync"/>, aber ohne Datenbank: Nummer, Signatur und Kassenstand; <paramref name="add"/> nimmt jeden fertigen Beleg entgegen.</summary>
    internal static async Task<Receipt> IssueCoreAsync(CashRegister register, ReceiptIssuer issuer, ReceiptKind kind, IFiscalization fiscalization, TimeZoneInfo zone,
        DateTimeOffset now, Func<long, DateTimeOffset, Receipt>? build, bool automatic, Action<Receipt> add, CancellationToken ct,
        DateOnly? previousFiscalDate = null)
    {
        if (automatic)
        {
            var previousDate = register.Country == FiscalCountry.AT ? previousFiscalDate
                : register.LastReceiptAt is { } last ? LocalTime.LocalDate(last, zone) : (DateOnly?)null;
            if (previousDate is { } previous)
            {
                var current = LocalTime.LocalDate(now, zone);
                if (previous.Year != current.Year)
                {
                    if (register.Country != FiscalCountry.AT)
                    {
                        await IssueCoreAsync(register, issuer, ReceiptKind.Yearly, fiscalization, zone, now, null, false, add, ct);
                    }
                }
                else if (previous.Month != current.Month)
                {
                    await IssueCoreAsync(register, issuer, ReceiptKind.Monthly, fiscalization, zone, now, null, false, add, ct);
                }
            }

            if (register.SignatureDeviceFailedSince is not null && kind != ReceiptKind.Null
                && await fiscalization.IsDeviceAvailableAsync(register, ct))
            {
                await IssueCoreAsync(register, issuer, ReceiptKind.Null, fiscalization, zone, now, null, false, add, ct);
            }
        }

        var number = ++register.LastReceiptNumber;
        var result = build?.Invoke(number, now) ?? new Receipt { RegisterId = register.Id, Number = number, Kind = kind, IssuedAt = now };

        var signed = await fiscalization.SignAsync(register, new FiscalInput(
            kind, number, now, zone, [.. result.Lines.Select(l => (l.TaxCategory, l.Amount))], [.. result.Payments.Select(p => (p.Method, p.Amount))], result.Tip), ct);
        result.FiscalCode = signed.Code;
        result.FiscalSignature = signed.Signature;
        result.SignatureDeviceFailed = signed.DeviceFailed;
        result.SpaName = issuer.SpaName;
        result.CompanyLegalName = issuer.Company.LegalName;
        result.CompanyVatId = issuer.Company.VatId;
        result.CompanyRegisterNumber = issuer.Company.CompanyRegisterNumber;
        result.CompanyRegisterCourt = issuer.Company.CompanyRegisterCourt;
        if (signed.DeviceFailed)
        {
            register.SignatureDeviceFailedSince ??= now;
        }
        else if (kind is ReceiptKind.Null or ReceiptKind.Start)
        {
            register.SignatureDeviceFailedSince = null;
        }

        register.LastReceiptAt = now;
        add(result);
        return result;
    }

    // ---------- Hilfen ----------

    /// <summary>Nachrichten an die Queue zu einem Beleg; sie werden mit ihm gespeichert oder gar nicht.</summary>
    internal delegate ValueTask Announce(IMessageBus bus, Guid receiptId);

    private async Task<PosResult<ReceiptDto>> ReceiptTransactionAsync(Guid registerId, Func<CashRegister, Task<Receipt>> work, CancellationToken ct,
        Announce? announce = null)
    {
        var result = await InRegisterAsync(registerId, async r => (await work(r)).Id, ct, announce);
        return result.Error ?? new PosResult<ReceiptDto>(await GetReceiptAsync(result.Value, ct), null);
    }

    private async Task<PosResult<BillDto>> BillTransactionAsync(Guid registerId, Func<CashRegister, Task<Guid>> work, CancellationToken ct,
        bool loadAfter = true)
    {
        var result = await InRegisterAsync(registerId, work, ct);
        return result.Error ?? new PosResult<BillDto>(loadAfter ? await GetBillAsync(result.Value, ct) : null, null);
    }

    /// <summary>
    /// Arbeit unter der Sperre der Kasse in einer Transaktion. Geht nur die Bestätigung des Speicherns verloren, wiederholt die Ausführungsstrategie den
    /// Lauf; er erkennt an der Transaktionsnummer, dass schon gespeichert ist, und bucht Beleg, Bewegung oder Position nicht ein zweites Mal
    /// (Muster OrderCompletion). Die Nachrichten gehen erst nach dem wiederholten Block ab.
    /// </summary>
    private async Task<(Guid Value, PosError? Error)> InRegisterAsync(Guid registerId, Func<CashRegister, Task<Guid>> work, CancellationToken ct,
        Announce? announce = null, bool claimSite = true)
    {
        if (registerId == Guid.Empty)
        {
            return (Guid.Empty, new PosError(PosErrorKind.NotFound, "registerId", "Kassa oder Rechnung nicht gefunden."));
        }

        var strategy = db.Database.CreateExecutionStrategy();
        (string Transaction, Guid Value, MessageContext? Outbox)? committing = null;
        try
        {
            var (saved, pending) = await strategy.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                var register = await LockRegisterAsync(registerId, ct);
                // Erst unter der Sperre fragen: dann ist der vorige Versuch sicher zu Ende.
                if (committing is { } previous && await CommittedAsync(previous.Transaction, ct))
                {
                    return (previous.Value, previous.Outbox);
                }

                if (claimSite)
                {
                    ClaimForThisSite(register);
                }

                // Wie bei OrderCompletion: Die Nachrichten liegen in derselben Transaktion (Outbox), ein Abbruch danach verliert sie nicht.
                MessageContext? outbox = null;
                if (announce is not null)
                {
                    outbox = new MessageContext(runtime!);
                    await outbox.EnlistInOutboxAsync(new DatabaseEnvelopeTransaction((IMessageDatabase)runtime!.Storage, tx.GetDbTransaction()));
                }

                var value = await work(register);
                await db.SaveChangesAsync(ct);
                if (outbox is not null)
                {
                    await announce!(outbox, value);
                }

                committing = (await TransactionIdAsync(ct), value, outbox);
                // Ohne Abbruchmarke: ein Zeitlimit darf Speichern und Versand nicht trennen.
                await tx.CommitAsync(outbox is null ? ct : CancellationToken.None);
                return (value, outbox);
            });
            await SendAsync(pending);
            return (saved, null);
        }
        catch (PosFailure f)
        {
            db.ChangeTracker.Clear();
            return (Guid.Empty, f.Error);
        }
        catch (Exception ex) when (IsConcurrencyConflict(ex))
        {
            db.ChangeTracker.Clear();
            return (Guid.Empty, new PosError(PosErrorKind.Conflict, "",
                "Gleichzeitig wurde an einer anderen Kassa dasselbe geändert (Termin oder Gutschein). Bitte neu laden."));
        }
    }

    private Task<string> TransactionIdAsync(CancellationToken ct) =>
        db.Database.SqlQueryRaw<string>("SELECT pg_current_xact_id()::text AS \"Value\"").SingleAsync(ct);

    private async Task<bool> CommittedAsync(string transaction, CancellationToken ct) =>
        await db.Database.SqlQuery<string>($"SELECT pg_xact_status({transaction}::xid8) AS \"Value\"").SingleAsync(ct) == "committed";

    private async Task SendAsync(MessageContext? outbox)
    {
        if (outbox is null)
        {
            return;
        }

        try
        {
            await outbox.FlushOutgoingMessagesAsync();
        }
        catch (Exception ex)
        {
            // Gespeichert ist gespeichert, der Aufruf darf deshalb nicht als Fehler enden. Die Nachrichten liegen in der Outbox, gehen aber nicht von
            // selbst nach, solange der Dienst läuft; die Abholung nach einem Neustart ist nicht geprüft.
            LogNotSent(logger ?? (ILogger)NullLogger.Instance, ex);
        }
    }

    [LoggerMessage(LogLevel.Error, "Gespeichert, aber die Nachrichten an die Queue noch nicht abgeschickt.")]
    private static partial void LogNotSent(ILogger logger, Exception exception);

    private async Task<CashRegister> LockRegisterAsync(Guid registerId, CancellationToken ct) =>
        (await db.CashRegisters.FromSql($"""SELECT * FROM aispa."CashRegisters" WHERE "Id" = {registerId} FOR UPDATE""").ToListAsync(ct))
        .FirstOrDefault() ?? throw PosFailure.NotFound("Kassa");

    private async Task<Guid> RegisterOfBillAsync(Guid billId, CancellationToken ct) =>
        await db.Bills.Where(b => b.Id == billId).Select(b => b.RegisterId).FirstOrDefaultAsync(ct);

    private async Task<Bill> LoadOpenBillAsync(CashRegister register, Guid billId, CancellationToken ct)
    {
        var bill = await LoadBillAsync(register, billId, ct);
        return bill.Status == BillStatus.Open ? bill : throw PosFailure.Invalid("billId", "Die Rechnung ist schon bezahlt.");
    }

    private async Task<Bill> LoadBillAsync(CashRegister register, Guid billId, CancellationToken ct) =>
        await db.Bills.Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == billId && b.RegisterId == register.Id, ct)
        ?? throw PosFailure.NotFound("Rechnung");

    private async Task<ReceiptIssuer> IssuerAsync(CashRegister register, CancellationToken ct) => ReceiptIssuer.Of(
        await db.Locations.AsNoTracking().FirstAsync(l => l.Id == register.LocationId, ct),
        await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == db.CurrentTenantId, ct));

    internal static LocationCompany CompanyOf(Receipt receipt) =>
        new(receipt.CompanyLegalName, receipt.CompanyVatId, receipt.CompanyRegisterNumber, receipt.CompanyRegisterCourt);

    private async Task<TimeZoneInfo> ZoneAsync(CashRegister register, CancellationToken ct) =>
        LocalTime.Zone(await db.Locations.Where(l => l.Id == register.LocationId).Select(l => l.TimeZone).FirstAsync(ct));

    private const string OtherSiteMessage =
        "Diese Kassa kassiert an einer anderen Stelle (an einem anderen PC). Hier nur ansehen; zum Kassieren hier eine eigene Kassa anlegen.";

    private bool IsOtherSite(CashRegister register) => register.SiteId is { } owner && site.Get(db) is { } here && owner != here;

    /// <summary>
    /// Belege, Kassenlade und Abschluss nur an der Stelle der Kasse (ADR 0041): sonst entstünden beim Abgleich zwei Signaturketten.
    /// Ältere Kassen ohne Stelle gehören ab jetzt der, die sie zuerst benutzt.
    /// </summary>
    private void ClaimForThisSite(CashRegister register)
    {
        if (IsOtherSite(register))
        {
            throw new PosFailure(new PosError(PosErrorKind.Conflict, "registerId", OtherSiteMessage));
        }

        register.SiteId ??= site.Get(db);
    }

    private static void EnsureActive(CashRegister register)
    {
        if (!register.IsActive)
        {
            throw PosFailure.Invalid("registerId", "Die Kassa ist außer Betrieb.");
        }
    }

    private async Task<string> NewVoucherCodeAsync(CancellationToken ct)
    {
        // Ohne leicht verwechselbare Zeichen (0/O, 1/I/L); 31^12 Möglichkeiten, Codes sind nicht erratbar.
        // Mindestens eine Ziffer: der Assistent erkennt einen Gutscheincode in einer Frage nur daran, reine Buchstabencodes
        // (rund 3 % der Züge) fände er nicht.
        const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
        while (true)
        {
            var chars = RandomNumberGenerator.GetItems<char>(Alphabet, 12);
            if (!chars.Any(char.IsDigit))
            {
                continue;
            }

            var code = $"{new string(chars, 0, 4)}-{new string(chars, 4, 4)}-{new string(chars, 8, 4)}";
            if (!await db.Vouchers.AnyAsync(v => v.Code == code, ct))
            {
                return code;
            }
        }
    }

    private static string Money(decimal amount) => amount.ToString("C", German);

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool IsConcurrencyConflict(Exception ex) => ex switch
    {
        DbUpdateConcurrencyException => true,
        PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } => true,
        { InnerException: { } inner } => IsConcurrencyConflict(inner),
        _ => false,
    };

    /// <summary>IBAN-Prüfsumme nach ISO 13616 (Modulo 97).</summary>
    public static bool IsValidIban(string iban)
    {
        if (iban.Length is < 15 or > 34 || !IbanFormat().IsMatch(iban))
        {
            return false;
        }

        var rearranged = iban[4..] + iban[..4];
        var remainder = 0;
        foreach (var c in rearranged)
        {
            var value = char.IsDigit(c) ? c - '0' : c - 'A' + 10;
            remainder = value >= 10 ? ((remainder * 100) + value) % 97 : ((remainder * 10) + value) % 97;
        }

        return remainder == 1;
    }

    [GeneratedRegex("^[A-Za-z0-9-]{1,50}$")]
    private static partial Regex RegisterCode();

    [GeneratedRegex("^[A-Z]{2}[0-9]{2}[A-Z0-9]+$")]
    private static partial Regex IbanFormat();
}

internal static class PosJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
