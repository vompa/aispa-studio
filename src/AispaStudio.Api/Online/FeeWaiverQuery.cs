using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

internal interface IFeeWaiverQuery
{
    /// <summary>
    /// Ob der Gast als Stammgast von Ausfallgebühr und Anzahlung befreit ist, wenn der Standort beides nur von neuen Gästen verlangt: mindestens
    /// eine eigene abgeschlossene Behandlung im Spa und nicht wiederholt nicht erschienen (<see cref="NoShowHistory"/>).
    /// </summary>
    Task<bool> AppliesToAsync(Guid customerId, DateTimeOffset now, CancellationToken ct);
}

/// <summary>
/// Der Besuch eines Gastes ohne Namen macht die buchende Person nicht zum Stammgast, sein No-Show zählt aber bei ihr (Auftraggeber, 16.12.2026).
/// Nach dem Nachtragen des Namens zählt der Besuch beim Gast selbst.
/// </summary>
internal sealed class FeeWaiverQuery(AispaDbContext db) : IFeeWaiverQuery
{
    public async Task<bool> AppliesToAsync(Guid customerId, DateTimeOffset now, CancellationToken ct) =>
        await db.Appointments.OwnVisits().AnyAsync(a => a.CustomerId == customerId && a.Status == AppointmentStatus.Completed, ct)
        && !await NoShowHistory.IsRepeatAsync(db, customerId, now, ct);
}
