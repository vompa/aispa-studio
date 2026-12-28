using System.Text.Json;
using System.Text.Json.Serialization;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Sammlung erfundener roher Mails mit Erwartungen (<c>Fixtures/mails</c>, je <c>synthetic-*.eml</c> mit <c>*.expected.json</c>).
/// Die Mails setzen ein <see cref="TestSpa"/> voraus (Standort „Wien“, Behandlung „Massage“, Person „Anna“).
/// </summary>
public static class MailCorpus
{
    public static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Fixtures", "mails");

    /// <summary>Eingang aller Mails: ein Donnerstag vor dem Testmontag.</summary>
    public static readonly DateTimeOffset ReceivedAt = new(2027, 2, 25, 8, 0, 0, TimeSpan.FromHours(1));

    // Ein vertippter Feldname soll auffallen und nicht still die Prüfung abschalten.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() },
    };

    public static IReadOnlyList<CorpusMail> Load() =>
        [.. Directory.EnumerateFiles(Folder, "*.eml").Order(StringComparer.Ordinal).Select(path => Load(Path.GetFileName(path)))];

    public static CorpusMail Load(string name)
    {
        var path = Path.Combine(Folder, name);
        var expected = File.ReadAllText(Path.ChangeExtension(path, ".expected.json"));
        return new CorpusMail(name, path, JsonSerializer.Deserialize<MailExpectation>(expected, Json)
            ?? throw new InvalidOperationException($"Leere Erwartung zu {name}."));
    }
}

public sealed record CorpusMail(string Name, string Path, MailExpectation Expected);

/// <summary>Was eine Mail ergeben soll; fehlende Felder werden nicht geprüft.</summary>
/// <param name="PrecededBy">Diese Mail der Sammlung muss vorher im selben Spa verarbeitet sein.</param>
/// <param name="SubstituteId">Ohne Message-Id bekommt die Mail eine Ersatz-Kennung.</param>
public sealed record MailExpectation(
    InboundMailStatus Status,
    BookingChannel Channel,
    InboundMailKind Kind,
    bool Automated,
    bool SenderVerified,
    string? PrecededBy = null,
    string? From = null,
    string? FromName = null,
    string? Subject = null,
    string? BodyStartsWith = null,
    IReadOnlyList<string>? BodyContains = null,
    IReadOnlyList<string>? BodyNotContains = null,
    int? BodyLength = null,
    bool SubstituteId = false,
    string? Language = null,
    string? ReplyTo = null,
    string? NoteContains = null,
    bool NoAppointment = false,
    int AttachmentCount = 0,
    IReadOnlyList<string>? AttachmentNames = null,
    string? ForwardedFrom = null,
    TreatwellExpectation? Treatwell = null);

/// <summary>Aus einer Treatwell-Mail gezogene Felder; Datum und Uhrzeit so, wie die Zusammenfassung sie nennt.</summary>
public sealed record TreatwellExpectation(
    string Reference, string Guest, string Date, string Time, string Treatment, decimal PrepaidAmount, DateTimeOffset AppointmentStart);
