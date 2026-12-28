using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Pos;

/// <summary>Wer einen Beleg oder Tagesabschluss ausstellt: Name des Spas und Unternehmensangaben (ADR 0052), festgehalten im Moment des Ausstellens.</summary>
internal sealed record ReceiptIssuer(string? SpaName, LocationCompany Company)
{
    public static ReceiptIssuer Of(Location location, Tenant? tenant) => new(tenant?.Name, CompanyProfiles.CompanyFor(location, tenant));
}
