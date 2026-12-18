using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Api.System;
using AispaStudio.Api.Tenancy;

namespace AispaStudio.Api.Assistant;

/// <summary>Ob es für das Spa der Anfrage freie Fragen gibt: Modul (auch laut Abo-Stufe) und eine eingerichtete KI.</summary>
internal interface IAssistantAvailability
{
    Task<bool> ModuleOnAsync(CancellationToken ct);

    /// <summary>Eingerichtet heißt: es gibt Schlüssel oder lokales Modell; ob der Anbieter antwortet, prüft das nicht.</summary>
    Task<bool> AiConfiguredAsync(CancellationToken ct);
}

internal sealed class AssistantAvailability(ModuleSwitches modules, TenantContext tenant, TenantLocks locks, IServiceProvider services) : IAssistantAvailability
{
    public async Task<bool> ModuleOnAsync(CancellationToken ct) =>
        modules.IsOn(AppModule.Assistant) && (tenant.TenantId is not { } id || Plans.Includes(await locks.PlanAsync(id, ct), AppModule.Assistant));

    // IAiJson ist ohne Schlüssel und ohne lokales Modell als „nichts“ eingetragen.
    public async Task<bool> AiConfiguredAsync(CancellationToken ct) => await ModuleOnAsync(ct) && services.GetService<IAiJson>() is not null;
}
