using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Documents;

/// <summary>
/// Ein gesendetes Dokument (ADR 0092): Art und Ziel (Beleg, Termin, Gutschein, Bestellung), Weg (<see cref="Channel"/>: Mail, Druck, Übergabe), Empfänger, Betreff, Zeitpunkt und wer es
/// ausgelöst hat (Vorname), damit die Rezeption Doppelsendungen sieht. Mandantenspalte und Filter kommen vom <c>TenantModel</c>.
/// </summary>
public sealed class SentDocument
{
    public const string ReceiptKind = "receipt";
    public const string AppointmentConfirmationKind = "appointment-confirmation";
    public const string VoucherKind = "voucher";
    public const string PurchaseOrderKind = "purchase-order";

    /// <summary>Management-Bericht; Ziel ist der Standort.</summary>
    public const string ManagementReportKind = "management-report";

    /// <summary>Datenschutz-Auskunft als PDF; Ziel ist der Gast.</summary>
    public const string CustomerDisclosureKind = "customer-disclosure";

    /// <summary>Persönlicher Dienstplan als PDF und Kalenderdatei per Mail; Ziel ist die Person.</summary>
    public const string PersonalRosterKind = "personal-roster";

    /// <summary>Datenexport nach Art. 20 DSGVO als JSON-Datei; Ziel ist der Gast.</summary>
    public const string CustomerDataExportKind = "customer-data-export";

    /// <summary>Weg des Versands: per Mail (auch alle Vermerke vor dem Zusatz), ausgedruckt oder persönlich übergeben.</summary>
    public const string MailChannel = "mail";
    public const string PrintChannel = "print";
    public const string HandoverChannel = "handover";

    /// <summary>Dokument erstellt, Weg der Übergabe unbekannt.</summary>
    public const string CreatedChannel = "created";

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Kind { get; init; }
    public Guid TargetId { get; init; }
    public string Channel { get; init; } = MailChannel;

    /// <summary>Empfänger-Adresse; bei Druck und Übergabe leer.</summary>
    public required string To { get; init; }
    public required string Subject { get; init; }
    public DateTimeOffset SentAt { get; init; }
    public string? SentBy { get; init; }
    public string? UserId { get; init; }
}

internal static class SentDocumentModel
{
    public static void Configure(ModelBuilder builder) => builder.Entity<SentDocument>(e =>
    {
        e.Property(d => d.Id).ValueGeneratedNever();
        e.Property(d => d.Kind).HasMaxLength(40);
        e.Property(d => d.Channel).HasMaxLength(16).HasDefaultValue(SentDocument.MailChannel);
        e.Property(d => d.To).HasMaxLength(320);
        e.Property(d => d.Subject).HasMaxLength(200);
        e.Property(d => d.SentBy).HasMaxLength(100);
        e.Property(d => d.UserId).HasMaxLength(450);
        e.HasIndex(d => new { d.Kind, d.TargetId });
    });
}
