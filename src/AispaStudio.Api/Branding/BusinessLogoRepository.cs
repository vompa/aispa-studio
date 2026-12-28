using AispaStudio.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Branding;

/// <summary>Datenzugriff auf die Logos des Betriebs und der Standorte (ADR 0120); der Mandantenfilter gilt für alle Abfragen.</summary>
internal interface IBusinessLogoRepository
{
    /// <summary>Das eigene Logo des Betriebs (<paramref name="locationId"/> leer) oder des Standorts, ohne Rückgriff auf den Betrieb.</summary>
    Task<BusinessLogo?> FindOwnAsync(Guid? locationId, CancellationToken ct);

    /// <summary>Das Logo, das für den Standort gilt: sein eigenes, sonst das des Betriebs.</summary>
    Task<BusinessLogo?> FindEffectiveAsync(Guid locationId, CancellationToken ct);

    /// <summary>Ob der Standort im Betrieb des Aufrufs existiert.</summary>
    Task<bool> LocationExistsAsync(Guid locationId, CancellationToken ct);

    /// <summary>Legt das Logo an oder ersetzt das vorhandene des Betriebs bzw. Standorts.</summary>
    Task<BusinessLogo> SaveAsync(Guid? locationId, LogoImageSet images, byte[] original, string version, DateTimeOffset now, CancellationToken ct);

    /// <summary>Entfernt das eigene Logo; <c>false</c>, wenn es keines gab.</summary>
    Task<bool> DeleteAsync(Guid? locationId, CancellationToken ct);
}

internal sealed class BusinessLogoRepository(AispaDbContext db) : IBusinessLogoRepository
{
    public Task<BusinessLogo?> FindOwnAsync(Guid? locationId, CancellationToken ct) =>
        db.BusinessLogos.AsNoTracking().FirstOrDefaultAsync(l => l.LocationId == locationId, ct);

    public async Task<BusinessLogo?> FindEffectiveAsync(Guid locationId, CancellationToken ct) =>
        (await db.BusinessLogos.AsNoTracking().Where(l => l.LocationId == locationId || l.LocationId == null).ToListAsync(ct))
            .OrderBy(l => l.LocationId is null).FirstOrDefault();

    public Task<bool> LocationExistsAsync(Guid locationId, CancellationToken ct) => db.Locations.AnyAsync(l => l.Id == locationId, ct);

    public async Task<BusinessLogo> SaveAsync(Guid? locationId, LogoImageSet images, byte[] original, string version, DateTimeOffset now, CancellationToken ct)
    {
        var logo = await db.BusinessLogos.FirstOrDefaultAsync(l => l.LocationId == locationId, ct);
        if (logo is null)
        {
            logo = new BusinessLogo
            {
                LocationId = locationId,
                ContentType = images.ContentType,
                Original = original,
                Color = images.Color,
                Grayscale = images.Grayscale,
                Mono384 = images.Mono384,
                Mono576 = images.Mono576,
                Width = images.Width,
                Height = images.Height,
                Version = version,
                UpdatedAt = now,
            };
            db.BusinessLogos.Add(logo);
        }
        else
        {
            logo.ContentType = images.ContentType;
            logo.Original = original;
            logo.Color = images.Color;
            logo.Grayscale = images.Grayscale;
            logo.Mono384 = images.Mono384;
            logo.Mono576 = images.Mono576;
            logo.Width = images.Width;
            logo.Height = images.Height;
            logo.Version = version;
            logo.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        return logo;
    }

    public async Task<bool> DeleteAsync(Guid? locationId, CancellationToken ct) =>
        await db.BusinessLogos.Where(l => l.LocationId == locationId).ExecuteDeleteAsync(ct) > 0;
}
