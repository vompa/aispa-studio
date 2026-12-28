using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Branding;

/// <summary>
/// Das Logo des Betriebs (<see cref="LocationId"/> leer) oder eines Standorts (ADR 0120): die hochgeladene Datei unverändert und die beim Hochladen
/// erzeugten Varianten. Je Betrieb und je Standort höchstens eine Zeile. Mandantenspalte und Filter kommen vom <c>TenantModel</c>.
/// </summary>
public sealed class BusinessLogo
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>Standort mit eigenem Logo; leer beim Logo des Betriebs.</summary>
    public Guid? LocationId { get; init; }

    /// <summary>Art der hochgeladenen Datei: <c>image/png</c> oder <c>image/jpeg</c>.</summary>
    public required string ContentType { get; set; }

    public required byte[] Original { get; set; }

    /// <summary>Farbe, PNG mit Transparenz, höchstens 600 Punkte breit.</summary>
    public required byte[] Color { get; set; }

    /// <summary>Graustufen, PNG auf weißem Grund.</summary>
    public required byte[] Grayscale { get; set; }

    /// <summary>Schwarzweiß-Raster (1-Bit-PNG) für Bondrucker mit 384 Punkten Breite.</summary>
    public required byte[] Mono384 { get; set; }

    /// <summary>Schwarzweiß-Raster (1-Bit-PNG) für Bondrucker mit 576 Punkten Breite.</summary>
    public required byte[] Mono576 { get; set; }

    /// <summary>Breite und Höhe der Farb-Variante in Punkten.</summary>
    public int Width { get; set; }

    public int Height { get; set; }

    /// <summary>SHA-256 der hochgeladenen Datei als Hex (64 Zeichen); Cache-Schlüssel und ETag der Varianten.</summary>
    public required string Version { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

internal static class BusinessLogoModel
{
    public static void Configure(ModelBuilder builder) => builder.Entity<BusinessLogo>(e =>
    {
        e.ToTable("BusinessLogos");
        e.Property(l => l.Id).ValueGeneratedNever();
        e.Property(l => l.ContentType).HasMaxLength(20);
        e.Property(l => l.Version).HasMaxLength(64);
        e.HasOne<Scheduling.Location>().WithMany().HasForeignKey(l => l.LocationId).OnDelete(DeleteBehavior.Cascade);
    });
}
