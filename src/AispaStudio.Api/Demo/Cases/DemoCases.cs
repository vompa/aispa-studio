using AispaStudio.Api.Online;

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
    /// <summary>Die Online-Fälle stehen zuletzt: ihre Belege tragen die echte Uhr und müssen nach denen der Kassafälle kommen.</summary>
    private static IEnumerable<DemoCase> All =>
    [
        .. PlaceholderGuestCases.All, .. CustomerCases.All, .. CalendarCases.All, .. StaffCases.All, .. CashDeskCases.All, .. StockCases.All,
        .. OnlineCases.All,
    ];

    public static async Task AddAsync(IServiceProvider root, Guid tenantId, DateTimeOffset now, DemoDataOptions options, ILogger logger,
        CancellationToken ct)
    {
        var testPayment = await HasTestPaymentAsync(root, tenantId, ct);
        if (!testPayment)
        {
            OnlineOmitted(logger);
        }

        foreach (var demoCase in All.Where(c => testPayment || !OnlineCases.All.Contains(c)))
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

    /// <summary>Gilt für neue Zahlungen die Testzahlung? Mit einem echten Anbieter (oder ohne Anbieter) entsteht keine Online-Zahlung.</summary>
    private static async Task<bool> HasTestPaymentAsync(IServiceProvider root, Guid tenantId, CancellationToken ct)
    {
        await using var scope = DemoSeeder.Open(root, tenantId);
        return scope.ServiceProvider.GetService<PaymentAccounts>() is { } payments
            && await payments.ActiveProviderAsync(ct) is { IsTest: true };
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Beispiel-Fall „{Case}“ übersprungen.")]
    internal static partial void Skipped(ILogger logger, string @case, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Online-Beispiele ausgelassen: Es ist keine Testzahlung eingerichtet.")]
    private static partial void OnlineOmitted(ILogger logger);
}
