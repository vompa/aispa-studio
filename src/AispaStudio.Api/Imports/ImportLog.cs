using AispaStudio.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Importing;

/// <summary>
/// Eine Zeile je Import (Export/Import, Aufgabe E): Art, Datei und Zähler. Wer und wann steht im Verlauf (<c>sync.history</c>), der daraus den Satz
/// „Import Kunden: 240 neu, 12 ergänzt, 3 übersprungen (kunden.xlsx, 255 Zeilen) von Lena“ bildet. Probeläufe schreiben keine Zeile.
/// </summary>
public sealed class ImportEntry
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>Was importiert wurde, wie es im Verlauf heißt: „Kunden“.</summary>
    public required string Kind { get; init; }

    public required string FileName { get; init; }

    public int RowCount { get; init; }

    public int Created { get; init; }

    public int Merged { get; init; }

    public int Skipped { get; init; }

    public int Failed { get; init; }

    /// <summary>SHA-256 der Datei als Hex (64 Zeichen), damit dieselbe Datei nicht zweimal importiert wird; nur der Import der Lagerartikel setzt ihn.</summary>
    public string? FileHash { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}

internal static class ImportModel
{
    public static void Configure(ModelBuilder builder) => builder.Entity<ImportEntry>(e =>
    {
        e.ToTable("Imports");
        e.Property(x => x.Id).ValueGeneratedNever();
        e.Property(x => x.Kind).HasMaxLength(60);
        e.Property(x => x.FileName).HasMaxLength(200);
        e.Property(x => x.FileHash).HasMaxLength(64);
        e.HasIndex(x => x.CreatedAt);
        e.HasIndex(x => new { x.Kind, x.FileHash });
    });
}

/// <summary>Datenzugriff auf das Import-Protokoll für Importe, die ihre Datei per Prüfsumme wiedererkennen.</summary>
internal interface IImportLogRepository
{
    /// <summary>Ob es für diese Art schon einen echten Lauf mit dieser Datei (SHA-256 als Hex) gibt.</summary>
    Task<bool> HasRunAsync(string kind, string fileHash, CancellationToken ct);

    /// <summary>Schreibt die Zeile ins Protokoll und speichert.</summary>
    Task AddAsync(ImportEntry entry, CancellationToken ct);
}

internal sealed class ImportLogRepository(AispaDbContext db) : IImportLogRepository
{
    public Task<bool> HasRunAsync(string kind, string fileHash, CancellationToken ct) =>
        db.Imports.AsNoTracking().AnyAsync(i => i.Kind == kind && i.FileHash == fileHash, ct);

    public async Task AddAsync(ImportEntry entry, CancellationToken ct)
    {
        db.Imports.Add(entry);
        await db.SaveChangesAsync(ct);
    }
}
