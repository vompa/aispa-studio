using System.Globalization;
using System.Reflection;
using System.Text.Json.Serialization;
using AispaStudio.Api.Access;
using AispaStudio.Api.Accounting;
using AispaStudio.Api.Assistant;
using AispaStudio.Api.Assistant.Answers;
using AispaStudio.Api.Auth;
using AispaStudio.Api.Branding;
using AispaStudio.Api.BusinessInfo;
using AispaStudio.Api.CalendarSubscriptions;
using AispaStudio.Api.Closures;
using AispaStudio.Api.Costs;
using AispaStudio.Api.Data;
using AispaStudio.Api.Demo;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Exports;
using AispaStudio.Api.HrFile;
using AispaStudio.Api.Importing;
using AispaStudio.Api.Live;
using AispaStudio.Api.LocalAi;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Online;
using AispaStudio.Api.Operations;
using AispaStudio.Api.Payroll;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Pos.Fiscal;
using AispaStudio.Api.Pos.Fiscal.Rksv;
using AispaStudio.Api.Pos.Terminals;
using AispaStudio.Api.Pos.VatIds;
using AispaStudio.Api.Promotions;
using AispaStudio.Api.Reminders;
using AispaStudio.Api.Reporting;
using AispaStudio.Api.Retention;
using AispaStudio.Api.Roster;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Staff;
using AispaStudio.Api.Stock;
using AispaStudio.Api.Sync;
using AispaStudio.Api.System;
using AispaStudio.Api.Tenancy;
using AispaStudio.Api.TimeTracking;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Postgresql;

// Die API rechnet ohne die Region des Rechners, wie im Container (T-504): Im Einzelplatz erbte sie sonst den Kalender von Windows in Exporten, Belegnummern,
// Dateinamen und Links. Deutsche Texte nennen ihre Kultur selbst; die Windows-App ist ein eigener Prozess und folgt weiter Windows.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);

// Vor den Standardeinstellungen: Die Kennungen müssen am Eintrag hängen, bevor ihn der dort registrierte Exporter sieht.
builder.Services.AddRequestLogFields();
builder.AddServiceDefaults();
// Zusätzlich JSON-Protokolldateien, nur mit Logs:Directory (Einzelplatz); Konsole und OpenTelemetry bleiben.
builder.Logging.AddFileLogging(builder.Configuration);

const string DatabaseName = "aispadb";

// Beim Build erzeugt "GetDocument.Insider" das OpenAPI-Dokument; dabei gibt es keine Datenbank.
var isOpenApiGeneration = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
if (isOpenApiGeneration)
{
    builder.Configuration[$"ConnectionStrings:{DatabaseName}"] = "Host=localhost;Database=openapi";
    // Das Dokument beschreibt immer alle Endpunkte, auch wenn Hosting__Role in der Umgebung des Builds steht (ADR 0087).
    builder.Configuration["Hosting:Role"] = nameof(HostingRole.All);
    // Der Build fasst die Datenbank nicht an, auch wenn DataProtection__Store=Database in der Umgebung steht.
    builder.Configuration["DataProtection:Store"] = nameof(DataProtectionStore.FileSystem);
    // Der Build verbindet sich nicht mit Redis und kennt keine Verbindungszeichenfolge, auch wenn Live__Backplane=Redis in der Umgebung des Builds steht.
    builder.Configuration["Live:Backplane"] = nameof(LiveBackplaneMode.None);
}

// Ohne Verbindung scheitert sonst erst Wolverine mit einer englischen Meldung, die den Weg nicht zeigt.
if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString(DatabaseName)))
{
    throw new InvalidOperationException(
        $"Keine Datenbankverbindung (ConnectionStrings:{DatabaseName}). In Visual Studio oder Rider als Startprojekt "
        + "„AispaStudio.AppHost“ wählen bzw. „dotnet run --project src/AispaStudio.AppHost“; Aspire startet PostgreSQL mit. "
        + "Die API allein braucht eine eigene Datenbank, z. B. dotnet user-secrets set \"ConnectionStrings:aispadb\" "
        + "\"Host=localhost;Database=aispadb;Username=postgres;Password=…\" --project src/AispaStudio.Api.");
}

// Beispiel-Spa (ADR 0100): eigene Datenbank im selben PostgreSQL; vor DbContext und Wolverine, damit alle Stellen die umgeschriebene Verbindung nutzen.
if (!isOpenApiGeneration && DemoSpa.IsEnabled(builder.Configuration))
{
    await DemoSpa.ApplyAsync(builder.Configuration, DatabaseName);
}

// Veraltete Beispieldaten (T-091): im Debug und im Beispiel-Spa neu anlegen, sonst nur melden; vor DbContext und Wolverine, weil das
// Neuanlegen die Datenbank löscht.
var staleDemoData = StaleDemoCheck.Fresh;
if (!isOpenApiGeneration && builder.Configuration.GetValue<bool>("Database:SeedDemoData"))
{
    staleDemoData = await StaleDemoData.CheckAsync(builder.Configuration, DatabaseName, MigrateCommand.IsRequested(args));
}

// Ohne Pooling: der Kontext bekommt den Mandanten des Aufrufs in den Konstruktor (Abfragefilter).
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<TenantContext>();
builder.Services.AddScoped<InboxChangeInterceptor>();
// Person und Kanal je Anfrage für den Änderungsverlauf (ADR 0082); Singleton, weil der Online-Kontext gepoolt ist.
builder.Services.AddSingleton<ChangeActorInterceptor>();
// Die Tests schalten „Database:ThrowOnMultipleCollectionInclude“ ein: eine Abfrage mit mehreren Collection-Includes ohne AsSplitQuery() wirft dann,
// statt im Betrieb nur eine Warnung zu protokollieren (Ä73).
void ThrowOnMultipleCollectionInclude(DbContextOptionsBuilder options)
{
    if (builder.Configuration.GetValue<bool>("Database:ThrowOnMultipleCollectionInclude"))
    {
        options.ConfigureWarnings(w => w.Throw(RelationalEventId.MultipleCollectionIncludeWarning));
    }
}

builder.Services.AddDbContext<AispaDbContext>((sp, o) =>
{
    o.UseNpgsql(builder.Configuration.GetConnectionString(DatabaseName)).AddInterceptors(sp.GetRequiredService<InboxChangeInterceptor>(),
        sp.GetRequiredService<ChangeActorInterceptor>());
    ThrowOnMultipleCollectionInclude(o);
});
builder.EnrichNpgsqlDbContext<AispaDbContext>();

// Kundenbereich: eigener Kontext (Kundenkonten, Links, Anamnese) mit eigenen Migrationen in derselben Datenbank.
builder.Services.AddDbContextPool<OnlineDbContext>((sp, o) =>
{
    o.UseNpgsql(builder.Configuration.GetConnectionString(DatabaseName), OnlineDbContextSetup.Configure)
        .AddInterceptors(sp.GetRequiredService<ChangeActorInterceptor>());
    ThrowOnMultipleCollectionInclude(o);
});
builder.EnrichNpgsqlDbContext<OnlineDbContext>();

// Schlüsselring von Data Protection: wie bisher im Dateisystem oder, für mehrere Instanzen, in derselben Datenbank (ADR 0087).
var keyStore = builder.Services.AddKeyStore(builder.Configuration, builder.Configuration.GetConnectionString(DatabaseName)!);

// Betriebsart und Webmodule (ADR 0041): im Einzelplatz-Betrieb sind alle Webmodule aus, jedes lässt sich einzeln zuschalten.
// Vor Wolverine, weil die Rolle die Mail-Queue bestimmt (ADR 0087).
var modules = ModuleSwitches.From(builder.Configuration);
builder.Services.AddSingleton(modules);

// Nachrichten-Queue: Aufträge laufen entkoppelt vom HTTP-Aufruf, dauerhaft gespeichert in PostgreSQL (Outbox/Inbox).
builder.UseWolverine(opts =>
{
    if (isOpenApiGeneration)
    {
        opts.Durability.Mode = DurabilityMode.MediatorOnly;
        return;
    }

    var persistence = opts.PersistMessagesWithPostgresql(builder.Configuration.GetConnectionString(DatabaseName)!, "wolverine");
    opts.AddMailIntakeQueue(persistence, modules);
    opts.Policies.UseDurableLocalQueues();

    // Ohne Regel landet eine Nachricht beim ersten Fehler in der Fehlerablage, auch bei einem kurzen Ausfall des Mailservers. Geplant statt
    // mit Wartezeit im Handler, damit die Queue weiterläuft. Ausgenommen sind Handler mit [MoveToErrorQueueOn]: dort schadet ein zweiter Lauf,
    // und die Ketten der MailIntakeFailurePolicy (Api und Worker: die Mail-Queue, sonst die gesendete Antwort).
    var retrySeconds = builder.Configuration.GetSection("Queue:RetrySeconds").Get<int[]>() ?? [60, 300, 900];
    opts.Policies.OnAnyException().ScheduleRetry([.. retrySeconds.Select(s => TimeSpan.FromSeconds(s))]);
});

// Zahlen nur als Zahlen akzeptieren; so beschreibt das OpenAPI-Dokument sie als "integer" statt "integer | string".
// Aufzählungen als Text ("Booked" statt 0), lesbar und stabil gegenüber neuen Werten.
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
// Scheitert die Bindung eines Parameters (Pflichtwert fehlt, Enum unbekannt), antwortet jede Umgebung mit 400 statt einer Ausnahme (sonst 500 in Development),
// und eine Antwort ohne eigenen Text bekommt einen deutschen Satz, den die App anzeigt (HttpApiClient liest detail vor title).
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c =>
{
    var problem = c.ProblemDetails;
    if (problem.Status == StatusCodes.Status400BadRequest && problem.Detail is null && problem is not HttpValidationProblemDetails
        && (problem.Title is null || problem.Title == ReasonPhrases.GetReasonPhrase(StatusCodes.Status400BadRequest)))
    {
        problem.Detail = "Die Anfrage ist unvollständig, oder ein Wert hat das falsche Format.";
    }
});
builder.Services.AddOpenApi(options =>
{
    // Ab .NET 11 wäre 3.2 die Vorgabe; der veröffentlichte Vertrag bleibt bei 3.1 (ADR 0085).
    options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_1;
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "AISPA Studio API";
        document.Info.Version = "v1";
        ApiVersion.VersionPaths(document);
        return Task.CompletedTask;
    });
});
builder.Services.AddJsonResponseCompression();
// ADR 0085: /api/v1/… auf die Endpunkte unter /api/… umschreiben, bevor das Routing und jede Pfadprüfung laufen.
builder.Services.AddApiVersion();
var signalR = builder.Services.AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton(TimeProvider.System);

// SignalR-Backplane für mehrere Instanzen (ADR 0087); die Prüfungen laufen auch beim Befehl migrate.
var liveBackplane = signalR.AddLiveBackplane(builder.Configuration, modules);
// Weitergeleitete Kopfzeilen hinter Proxy und Ingress (ADR 0087); die Prüfungen laufen auch beim Befehl migrate.
var forwardedHeaders = builder.Services.AddForwardedHeaders(builder.Configuration, modules);
builder.Services.AddSingleton<TenantLocks>();
builder.Services.AddSingleton(SignupSwitch.From(builder.Configuration));
builder.Services.AddPasskeyIdentity(builder.Configuration, modules);
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<CustomerAnonymizer>();
builder.Services.AddScoped<AispaStudio.Api.MailIntake.IUnassignedSenderMailQuery, AispaStudio.Api.MailIntake.UnassignedSenderMailQuery>();
builder.Services.AddScoped<AispaStudio.Api.MailIntake.IExpiredMailQuery, AispaStudio.Api.MailIntake.ExpiredMailQuery>();
builder.Services.AddScoped<AispaStudio.Api.MailIntake.IMailContentEraser, AispaStudio.Api.MailIntake.MailContentEraser>();
builder.Services.AddScoped<AppointmentHistory>();
builder.Services.AddScoped<EntityHistory>();
builder.Services.AddScoped<PaymentHistory>();
builder.Services.AddScoped<ActivityFeed>();
builder.Services.AddScoped<ActivityExport>();
builder.Services.AddScoped<DocumentHeaders>();
builder.Services.AddScoped<IRosterMails, RosterMails>();
builder.Services.AddScoped<IPersonalRosterQuery, PersonalRosterQuery>();
builder.Services.AddScoped<SentDocuments>();
builder.Services.AddSingleton<HrFileCleanup>();
builder.Services.AddBackgroundService<HrFileCleanup>(modules);
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<OpeningCache>();
builder.Services.AddScoped<AreaVisitService>();
builder.Services.AddScoped<AbsenceAssistant>();
builder.Services.AddScoped<AccessService>();
builder.Services.AddScoped<RosterService>();
builder.Services.AddScoped<DisplayBoards>();
builder.Services.AddScoped<TimeTrackingService>();
builder.Services.AddMail(builder.Configuration);
builder.Services.AddOnlineBooking(builder.Configuration, modules);
builder.AddMailIntake(modules);
builder.Services.AddReminders(builder.Configuration, modules);
builder.Services.AddRetention(builder.Configuration, modules);
builder.Services.AddAccessExpiry(builder.Configuration, modules);
builder.Services.AddReportMails(builder.Configuration, modules);
builder.Services.AddCalendarSubscriptions(builder.Configuration, modules);

// Fiskaladapter werden anhand des Landes und des beim Anlegen festgelegten Anbieters gewählt.
builder.Services.Configure<PaymentOptions>(builder.Configuration.GetSection("Payments"));
builder.Services.AddScoped<PosService>();
builder.Services.AddSingleton<YearlyReceiptScheduler>();
builder.Services.AddBackgroundService<YearlyReceiptScheduler>(modules);
builder.Services.AddSingleton<SiteIdentity>();
builder.Services.AddScoped<CardTerminalService>();
builder.Services.AddSingleton<ICardTerminal, TestCardTerminal>();
builder.Services.AddSingleton<ICardTerminal, LocalCardTerminal>();
// UID-Prüfung: VIES der EU über die Queue; VatIdCheck:Provider=Test prüft ohne Netz (Entwicklung, Tests).
builder.Services.AddScoped<VatIdChecks>();
if (string.Equals(builder.Configuration["VatIdCheck:Provider"], "Test", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddSingleton<IVatIdValidator, TestVatIdValidator>();
}
else
{
    builder.Services.AddHttpClient(ViesVatIdValidator.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(30));
    builder.Services.AddSingleton<IVatIdValidator, ViesVatIdValidator>();
}
builder.Services.AddScoped<AccountingExport>();
builder.Services.AddSingleton<ExportReceipts>();
builder.Services.AddScoped<ExportLog>();
builder.Services.AddScoped<CustomerImport>();
builder.Services.AddScoped<CostAnalysis>();
builder.Services.AddScoped<StockService>();
builder.Services.AddScoped<StockDemandService>();
builder.Services.AddScoped<StockCountSessions>();
builder.Services.AddScoped<StockUsageReport>();
builder.Services.AddScoped<StoragePlaces>();
builder.Services.AddScoped<StockSuppliers>();
builder.Services.AddScoped<IStockItemRepository, StockItemRepository>();
builder.Services.AddScoped<IStockCodeAllocator, StockCodeAllocator>();
builder.Services.AddScoped<StockItems>();
builder.Services.AddScoped<StockCodeAssignment>();
builder.Services.AddScoped<IImportLogRepository, ImportLogRepository>();
builder.Services.AddScoped<IBusinessLogoRepository, BusinessLogoRepository>();
builder.Services.AddSingleton<ILogoImageProcessor, SkiaLogoImageProcessor>();
builder.Services.AddScoped<ReceiptLogos>();
builder.Services.AddScoped<StockItemImport>();
builder.Services.AddScoped<PromotionService>();
builder.Services.AddScoped<BusinessContactService>();
builder.Services.AddScoped<ClosureService>();
builder.Services.AddScoped<RoomClosureService>();
builder.Services.AddScoped<ClosureOverviewService>();
builder.Services.AddScoped<ClosureCancellations>();
builder.Services.AddScoped<IFailedRestores, FailedRestores>();
builder.Services.AddScoped<ClosureNoticeSender>();
builder.Services.AddScoped<DepositReturns>();
builder.Services.AddScoped<PurchaseOrders>();
// Lieferscheine lesen: Claude, sobald für das Spa ein API-Schlüssel gilt (Konfiguration oder App, ADR 0103), sonst von Hand; Ai:Provider=RuleBased schaltet die KI ganz ab.
builder.Services.Configure<DeliveryNoteReaderOptions>(builder.Configuration.GetSection("Ai:Claude"));
builder.Services.AddClaudeOr<IDeliveryNoteReader, ClaudeDeliveryNoteReader, ManualDeliveryNoteReader>();
builder.Services.AddScoped<TreatmentCards>();
builder.Services.AddScoped<HealthAccessLog>();
builder.Services.AddScoped<DailyReports>();
builder.Services.AddScoped<ServingService>();
builder.Services.AddScoped<RoomRestockService>();
builder.Services.AddScoped<RoomCareService>();
builder.Services.AddScoped<INowDueQuery, NowDueQuery>();
builder.Services.AddScoped<BriefingSummaries>();
builder.Services.AddScoped<ManagementSummaries>();
builder.Services.AddScoped<ManagementAnalyses>();
builder.Services.AddScoped<IReportSettingsRepository, ReportSettingsRepository>();
builder.Services.AddScoped<ICashDifferenceQuery, CashDifferenceQuery>();
builder.Services.AddScoped<ITaxByRateQuery, TaxByRateQuery>();
builder.Services.AddScoped<ILaborCostQuery, LaborCostQuery>();
builder.Services.AddScoped<IOpenVoucherQuery, OpenVoucherQuery>();
builder.Services.AddScoped<IStockPrices, StockPrices>();
builder.Services.AddScoped<IVoucherSearchQuery, VoucherSearchQuery>();
builder.Services.AddScoped<IAppointmentPaymentQuery, AppointmentPaymentQuery>();
builder.Services.AddScoped<ICustomerSearchQuery, CustomerSearchQuery>();
builder.Services.AddScoped<IRecentCustomers, RecentCustomers>();
builder.Services.AddScoped<IReceiptSearchQuery, ReceiptSearchQuery>();
builder.Services.AddScoped<IDayClosingQuery, DayClosingQuery>();
builder.Services.AddScoped<IPosCatalogQuery, PosCatalogQuery>();
builder.Services.AddScoped<IArticleRepository, ArticleRepository>();
builder.Services.AddScoped<IThirdPartyVoucherIssuerRepository, ThirdPartyVoucherIssuerRepository>();
builder.Services.AddScoped<ThirdPartyVoucherIssuers>();
builder.Services.AddScoped<IVoucherOrderListQuery, VoucherOrderListQuery>();
builder.Services.AddScoped<IOnlineRefundListQuery, OnlineRefundListQuery>();
builder.Services.AddScoped<IInboxListQuery, InboxListQuery>();
builder.Services.AddScoped<IStockMovementListQuery, StockMovementListQuery>();
builder.Services.AddScoped<IDispatchLogQuery, DispatchLogQuery>();
builder.Services.AddScoped<ILateCancellationQuery, LateCancellationQuery>();
builder.Services.AddScoped<ISickLeaveQuery, SickLeaveQuery>();
builder.Services.AddScoped<ManagementReports>();
builder.Services.AddScoped<PayrollExport>();
builder.Services.AddScoped<Benchmark>();
builder.Services.AddScoped<ManagementDocumentSources>();
// Prototyp: Beispieldaten. Der zentrale Vergleichsdienst ersetzt nur IBenchmarkPeers.
builder.Services.AddSingleton<IBenchmarkPeers, SampleBenchmarkPeers>();
builder.Services.AddScoped<RoleAssistant>();
builder.Services.AddScoped<IAssistantAvailability, AssistantAvailability>();
builder.Services.AddScoped<AssistantOverviews>();
builder.Services.AddScoped<AssistantOrders>();
builder.Services.AddBusinessAnswers();
builder.Services.AddScoped<CalendarRequestService>();
builder.Services.AddScoped<FiscalizationResolver>();
builder.Services.AddScoped<DsfinvkExport>();
builder.Services.AddScoped<TseExports>();
builder.Services.AddScoped<IFiscalization, RksvFiscalization>();
builder.Services.AddScoped<IFiscalization, KassenSichVFiscalization>();
builder.Services.AddFiscalProviders();
builder.Services.AddScoped<FiscalCredentialStore>();
builder.Services.AddSingleton<TestSignatureDeviceSwitch>();

// Startzustand für Health-Check „startup“ und /api/system/status; ohne Migration und Beispieldaten von Anfang an bereit.
builder.Services.AddSingleton<StartupState>();
builder.Services.AddHealthChecks().AddCheck<StartupHealthCheck>("startup");

var migrateOnStartup = builder.Configuration.GetValue<bool>("Database:MigrateOnStartup");
if (migrateOnStartup)
{
    builder.Services.AddHostedService<DatabaseMigrator>();
}

// Abgleich eines Einzelplatzes mit der zentralen Datenbank (ADR 0041); nach dem Migrator, damit das Protokoll schon steht.
builder.Services.AddSync(builder.Configuration, modules);
// Einzelplatz: die Windows-App beendet die API geordnet über eine Datei statt sie hart abzubrechen.
builder.Services.AddStopFile(builder.Configuration);

if (builder.Configuration.GetValue<bool>("Database:SeedDemoData"))
{
    // Nach dem Migrator registriert, damit die Tabellen schon existieren.
    builder.Services.Configure<DemoDataOptions>(builder.Configuration.GetSection(DemoDataOptions.Section));
    builder.Services.AddHostedService<DemoSeeder>();
}

var app = builder.Build();
// Vor dem Befehl „migrate“, damit auch er veraltete Beispieldaten meldet (er legt sie nie neu an).
app.LogStaleDemoData(staleDemoData);
// Befehl „migrate“ (ADR 0087, Aufgabe D): migrieren und beenden, ohne Host-Start; Exitcode über Environment.ExitCode, damit der normale Pfad unverändert bleibt.
if (MigrateCommand.IsRequested(args))
{
    Environment.ExitCode = await MigrateCommand.RunAsync(app, builder.Configuration.GetConnectionString(DatabaseName)!, keyStore);
    // Entsorgen leert OpenTelemetry; sonst gehen die Protokollzeilen des Befehls (auch ein Fehler) nie an den Collector.
    await app.DisposeAsync();
    return;
}

if (migrateOnStartup)
{
    // Schon vor dem ersten Dienst: Hintergrundjobs, die vor dem Migrator starten, sähen den Start sonst als bereit.
    app.Services.GetRequiredService<StartupState>().Begin(StartupPhase.Migrating);
}
else
{
    await DatabaseMigrations.RejectBeforeBaselineAsync(builder.Configuration.GetConnectionString(DatabaseName)!, CancellationToken.None);
}

app.LogHostingRole(modules);
app.LogLiveBackplane(liveBackplane);
// Vor RunAsync: Data Protection lädt den Schlüsselring beim Start, die übernommenen Schlüssel müssen dann schon in der Tabelle stehen.
await app.PrepareKeyStoreAsync(keyStore);

app.UseConfiguredForwardedHeaders(forwardedHeaders);
app.UseRequestLog();
app.UseJsonResponseCompression();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseClientAbort();

// Der Worker (Hosting:Role=Worker) liefert keine Web-Oberfläche, kein OpenAPI-Dokument und außer Health keine Endpunkte (ADR 0087).
if (modules.ServesRequests)
{
    app.UseTeamWebRoot();
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
    }
}

app.UseAuthentication();
app.UseDisplaySignIn();
app.UseAuthorization();
app.UseChannelGate();
app.UseRateLimiter();
app.UseOnlineTenant();
app.UseRequestLogIdentity();
app.UseTenantLock();

app.MapDefaultEndpoints();
if (modules.ServesRequests)
{
    MapApplicationEndpoints(app);
}

await app.RunAsync();

// Alle Endpunkte außer Health, dazu der Live-Hub; nur in den Rollen All und Api.
static void MapApplicationEndpoints(WebApplication app)
{
    app.MapSystemEndpoints();
    app.MapAiEndpoints();
    app.MapSyncEndpoints();
    app.MapAuthEndpoints(app.Environment);
    app.MapStandaloneAuthEndpoints();
    app.MapMasterDataEndpoints();
    app.MapPriceRuleEndpoints();
    app.MapCustomerEndpoints();
    app.MapCustomerFlagEndpoints();
    app.MapCustomerEmailEndpoints();
    app.MapExportEndpoints();
    app.MapCustomerExportEndpoints();
    app.MapAppointmentExportEndpoints();
    app.MapPosExportEndpoints();
    app.MapStockExportEndpoints();
    app.MapStaffExportEndpoints();
    app.MapReportExportEndpoints();
    app.MapManagementReportPdfEndpoints();
    app.MapManagementAnalysisEndpoints();
    app.MapCustomerImportEndpoints();
    app.MapStockItemImportEndpoints();
    app.MapCalendarEndpoints();
    app.MapAppointmentConfirmationEndpoints();
    app.MapCustomerDisclosureEndpoints();
    app.MapCustomerCardEndpoints();
    app.MapDayPlanDocumentEndpoints();
    app.MapAbsenceEndpoints();
    app.MapStaffEndpoints();
    app.MapHistoryEndpoints();
    app.MapActivityEndpoints();
    app.MapActivityExportEndpoints();
    app.MapDeviceSignIn();
    app.MapDisplayEndpoints();
    app.MapAccessChannelEndpoints();
    app.MapQuickSwitch();
    app.MapPosEndpoints();
    app.MapThirdPartyVoucherIssuerEndpoints();
    app.MapVoucherDocumentEndpoints();
    app.MapVoucherListEndpoints();
    app.MapVoucherSearchEndpoints();
    app.MapPromotionEndpoints();
    app.MapCalendarSubscriptionEndpoints();
    app.MapBusinessContactEndpoints();
    app.MapClosureEndpoints();
    app.MapRoomClosureEndpoints();
    app.MapClosureOverviewEndpoints();
    app.MapTerminalEndpoints();
    app.MapRosterEndpoints();
    app.MapAbsenceRequestEndpoints();
    app.MapLeaveAccountEndpoints();
    app.MapEmployeeOverviewEndpoints();
    app.MapTimeTrackingEndpoints();
    app.MapTimesheetDocumentEndpoints();
    app.MapRosterDocumentEndpoints();
    app.MapRosterMailEndpoints();
    app.ForModule(AppModule.OnlineBooking).MapOnlineEndpoints();
    // Anamnese am Tablet und auf Papier gehört zum Kern, auch ohne Kundenbereich.
    app.MapAnamnesisEndpoints();
    app.MapAnamnesisStaffEndpoints();
    app.MapTenantEndpoints();
    app.MapBusinessLogoEndpoints();
    app.ForModule(AppModule.BookingIntake).MapMailIntakeEndpoints(app.Environment);
    app.ForModule(AppModule.BookingIntake).MapChannelEndpoints();
    app.MapAccountingEndpoints();
    app.MapCostEndpoints();
    app.MapStockEndpoints();
    app.MapStockCountDocumentEndpoints();
    app.MapPurchaseOrderDocumentEndpoints();
    app.MapExpiringStockDocumentEndpoints();
    app.MapProductRecommendationEndpoints();
    app.MapReportEndpoints();
    app.MapOperationsEndpoints();
    app.MapRoomCareEndpoints();
    app.MapPayrollEndpoints();
    app.MapHrFileEndpoints();
    app.MapStaffRegulationEndpoints();
    app.MapStaffDutyEndpoints();
    app.MapAssistantEndpoints();
    app.ForModule(AppModule.Reminders).MapReminderEndpoints();
    app.ForModule(AppModule.Reminders).MapDispatchLogEndpoints();
    app.ForModule(AppModule.Rebooking).MapRetentionEndpoints();
    app.MapHub<LiveHub>(LiveHubContract.Path).AllowChannel(AccessChannel.Display);
}

public partial class Program;
