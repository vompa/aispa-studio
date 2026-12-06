using AispaStudio.Api.Access;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Wolverine;

namespace AispaStudio.Api.LocalAi;

internal static class LocalAiSetup
{
    /// <summary>Dienste des lokalen Modells. Ohne <c>Ai:Local:Url</c> bleibt nur der Status „aus“ registriert.</summary>
    public static LocalModelOptions AddLocalAi(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(LocalModelOptions.Section);
        services.Configure<LocalModelOptions>(section);
        var options = section.Get<LocalModelOptions>() ?? new LocalModelOptions();
        services.AddSingleton<LocalModelStatus>();
        if (!options.Enabled)
        {
            return options;
        }

        var baseAddress = new Uri(options.Url!.TrimEnd('/') + "/");
        services.AddHttpClient(LocalModelJson.HttpClientName, c =>
        {
            c.BaseAddress = baseAddress;
            c.Timeout = TimeSpan.FromSeconds(Math.Max(10, options.TimeoutSeconds));
        }).WithoutStandardResilience();
        services.AddHttpClient(LocalModelJson.HttpClientName + "-pull", c =>
        {
            c.BaseAddress = baseAddress;
            c.Timeout = Timeout.InfiniteTimeSpan;
        }).WithoutStandardResilience();
        services.AddSingleton<LocalModelJson>();
        services.AddSingleton<LocalModelProbe>();
        services.AddScoped<LocalModelDownloader>();
        services.AddHostedService<LocalModelMonitor>();
        return options;
    }

    public static IEndpointRouteBuilder MapAiEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/system/ai").WithTags("System");

        group.MapGet("", (LocalModelStatus status, ClaudeAccess claude, IOptions<ClaudeOptions> claudeOptions) =>
            {
                var (local, percent, error, checkedAt) = status.Current;
                return new AiStatus(claude.Available, local, status.Model, percent, error, checkedAt, claudeOptions.Value.Model, claudeOptions.Value.ModelExtract);
            })
            .RequirePermission(AccessRight.ManageOrganization)
            .WithName("GetAiStatus")
            .WithSummary("Zeigt, ob Claude eingeschaltet ist, welche Claude-Modelle gelten und wie es um das optionale lokale KI-Modell steht (ADR 0057).");

        group.MapPost("/local/download", async Task<Results<Accepted, ProblemHttpResult>> (IOptions<LocalModelOptions> options, LocalModelStatus status, IMessageBus bus) =>
            {
                if (!options.Value.Enabled)
                {
                    return TypedResults.Problem("Das lokale KI-Modell ist nicht eingerichtet.", statusCode: StatusCodes.Status409Conflict);
                }

                if (!status.Downloading)
                {
                    await bus.PublishAsync(new LocalModelPullRequested(Guid.CreateVersion7()));
                }

                return TypedResults.Accepted((string?)null);
            })
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequirePermission(AccessRight.ManageOrganization)
            .WithName("DownloadLocalAiModel")
            .WithSummary("Lädt das lokale KI-Modell im Hintergrund herunter; den Fortschritt zeigt GET /api/system/ai.");

        group.MapClaudeKeyEndpoints();
        group.MapAiUsageEndpoints();

        return routes;
    }
}
