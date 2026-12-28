using AispaStudio.Api.Data;
using AispaStudio.Api.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

/// <summary>Welche Fassung des Datenschutzhinweises mit dem Häkchen im Kundenbereich gespeichert wird.</summary>
internal static class PrivacyNotice
{
    /// <summary>Ohne eingetragene Datenschutzerklärung konnte der Gast keine Fassung lesen.</summary>
    public const string WithoutPolicy = "no-policy";

    public static async Task<string> VersionAsync(AispaDbContext db, Guid locationId, string version, CancellationToken ct)
    {
        var tenantId = await TenantModel.TenantOfAsync(db.Locations.Where(l => l.Id == locationId), ct);
        return await db.Tenants.AnyAsync(t => t.Id == tenantId && t.PrivacyUrl != null, ct) ? version : WithoutPolicy;
    }
}
