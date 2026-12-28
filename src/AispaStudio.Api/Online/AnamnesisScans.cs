using System.Text.Json;
using AispaStudio.Api.Data;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

/// <summary>Nachricht in der Queue: dieses Foto eines Papierbogens lesen. Das Hochladen wartet nicht auf die KI.</summary>
public sealed record ReadAnamnesisScan(Guid ScanId);

/// <summary>Vorschlag der KI, so wie er verschlüsselt beim Foto liegt.</summary>
internal sealed record StoredReading(
    IReadOnlyList<ExtractedAnswer> Answers, string? Signature, bool SignatureUncertain, bool? ConsentChecked, string? Note);

internal static class AnamnesisScanData
{
    public const string ImageContext = "image";
    public const string ReadingContext = "reading";
    public const string ManualReader = "Manuell";

    /// <summary>Legt den Vorschlag verschlüsselt beim Foto ab; ab jetzt prüft das Team den Bogen.</summary>
    public static void Store(AnamnesisScan scan, AnamnesisReading reading, string reader, HealthDataProtector protector, DateTimeOffset now)
    {
        var stored = new StoredReading(
            AnamnesisReadings.ForReview(reading, AnamnesisForm.Definition(scan.Language, namesAiService: true)),
            reading.Signature,
            reading.Signature is null || reading.SignatureConfidence < AnamnesisReadings.ConfidentFrom,
            reading.ConsentChecked,
            reading.Note);
        scan.Reading = protector.Protect(JsonSerializer.Serialize(stored, JsonSerializerOptions.Web), scan.Id, ReadingContext);
        scan.Reader = reader;
        scan.ReadAt = now;
        scan.Status = AnamnesisScanStatus.ReadyForReview;
    }

    /// <summary>Ohne bestätigte Einwilligung geht das Foto nicht an die KI: alle Felder leer und gelb, das Team überträgt von Hand.</summary>
    public static void StoreWithoutConsent(AnamnesisScan scan, HealthDataProtector protector, DateTimeOffset now) =>
        Store(scan, new AnamnesisReading([], null, 0, null,
            "Einwilligung beim Hochladen nicht bestätigt, die KI hat den Bogen nicht gelesen: die Antworten vom Foto übertragen."), ManualReader, protector, now);

    public static StoredReading? Reading(AnamnesisScan scan, HealthDataProtector protector) =>
        scan.Reading is null
            ? null
            : JsonSerializer.Deserialize<StoredReading>(protector.Unprotect(scan.Reading, scan.Id, ReadingContext), JsonSerializerOptions.Web);

    public static AnamnesisScanDto ToDto(AnamnesisScan scan, HealthDataProtector protector)
    {
        var reading = Reading(scan, protector);
        return new AnamnesisScanDto(scan.Id, scan.CustomerId, scan.AppointmentId, scan.Status, scan.UploadedAt, scan.Reader,
            reading?.Answers ?? [], reading?.Signature, reading?.SignatureUncertain ?? true, reading?.ConsentChecked, reading?.Note, scan.RecordId);
    }
}

/// <summary>
/// Liest ein hochgeladenes Foto mit dem eingerichteten <see cref="IAnamnesisReader"/>. Kann die KI das Foto nicht lesen, bleibt
/// der Bogen trotzdem prüfbar: alle Felder leer und gelb, das Team überträgt von Hand. Dasselbe gilt für ein Foto ohne bestätigte
/// Einwilligung; es geht nie an die KI.
/// </summary>
public static partial class ReadAnamnesisScanHandler
{
    // Die Dienste kommen aus einem eigenen Scope: der DbContext ist gepoolt (Fabrik-Registrierung), das kann Wolverine nicht selbst
    // einsetzen.
    public static async Task Handle(ReadAnamnesisScan message, IServiceScopeFactory scopes, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<OnlineDbContext>();
        var protector = services.GetRequiredService<HealthDataProtector>();
        var logger = services.GetRequiredService<ILogger<AnamnesisScan>>();
        var time = services.GetRequiredService<TimeProvider>();

        var scan = await store.AnamnesisScans.FirstOrDefaultAsync(s => s.Id == message.ScanId, ct);
        if (scan is null || scan.Status != AnamnesisScanStatus.Reading)
        {
            return;
        }

        // Der Claude-Schlüssel gilt je Spa (ADR 0103): erst das Spa der Kundin festlegen, dann den Leser holen.
        var customers = services.GetRequiredService<AispaDbContext>().Customers.Where(c => c.Id == scan.CustomerId);
        if (await TenantModel.TenantOfAsync(customers, ct) is { } tenantId)
        {
            services.GetRequiredService<TenantContext>().Use(tenantId);
        }

        if (!scan.ConsentConfirmed)
        {
            AnamnesisScanData.StoreWithoutConsent(scan, protector, time.GetUtcNow());
            await store.SaveChangesAsync(ct);
            return;
        }

        var reader = services.GetRequiredService<IAnamnesisReader>();

        var form = AnamnesisForm.Definition(scan.Language, namesAiService: true);
        var image = new AnamnesisImage(protector.UnprotectBytes(scan.Image, scan.Id, AnamnesisScanData.ImageContext), scan.ContentType);
        AnamnesisReading reading;
        var readerName = reader.Name;
        try
        {
            reading = await reader.ReadAsync(image, form, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            ReadFailed(logger, scan.Id, e);
            readerName = AnamnesisScanData.ManualReader;
            reading = new AnamnesisReading([], null, 0, null, e is MailIntake.Assistant.AiLimitException ? $"{e.Message} Bitte die Antworten vom Foto übertragen."
                : "Die KI konnte das Foto nicht lesen: bitte die Antworten vom Foto übertragen.");
        }

        AnamnesisScanData.Store(scan, reading, readerName, protector, time.GetUtcNow());
        await store.SaveChangesAsync(ct);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Papierbogen {ScanId} konnte nicht gelesen werden; Übertragung von Hand.")]
    private static partial void ReadFailed(ILogger logger, Guid scanId, Exception exception);
}
