namespace AispaStudio.Api.Demo.Cases;

/// <summary>Ein Beispiel-Fall; <paramref name="Name"/> steht in der Warnung, wenn er sich nicht anlegen lässt.</summary>
internal sealed record DemoCase(string Name, Func<DemoCaseContext, CancellationToken, Task> RunAsync);

/// <summary>
/// Sonderfälle des Beispiel-Spas (docs/testdaten.md, „Beispiel-Fälle“), der letzte Schritt nach dem Änderungsverlauf. Sie laufen über die echten
/// Dienste und sind in beiden Wegen des Einspielens gleich. Jeder Fall läuft für sich: scheitert einer, steht er mit Namen als Warnung im Log,
/// und das Beispiel-Spa entsteht trotzdem. Streng sind nur die Tests (<c>DemoCasesTests</c>).
/// </summary>
internal static partial class DemoCases
{
    private static IEnumerable<DemoCase> All =>
    [
        .. PlaceholderGuestCases.All, .. CustomerCases.All, .. CalendarCases.All, .. StaffCases.All, .. CashDeskCases.All, .. StockCases.All,
    ];

    public static async Task AddAsync(IServiceProvider root, Guid tenantId, DateTimeOffset now, DemoDataOptions options, ILogger logger,
        CancellationToken ct)
    {
        foreach (var demoCase in All)
        {
            try
            {
                await using var scope = DemoSeeder.Open(root, tenantId);
                var context = await DemoCaseContext.CreateAsync(scope.ServiceProvider, tenantId, now, options, ct);
                await demoCase.RunAsync(context, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                Skipped(logger, demoCase.Name, ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Beispiel-Fall „{Case}“ übersprungen.")]
    internal static partial void Skipped(ILogger logger, string @case, Exception exception);
}
