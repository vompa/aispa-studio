using System.Security.Cryptography;
using System.Text.Json;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.DataProtection;

namespace AispaStudio.Api.Exports;

/// <summary>Was ein Export-Beleg trägt: die spätere Zeile im Protokoll, die Person und das Ende der Gültigkeit.</summary>
internal sealed record ExportReceipt(Guid Id, string Kind, ExportFormat Format, int RowCount, string? Filter, Guid? CustomerId, string UserId, DateTimeOffset ValidUntil);

/// <summary>
/// Verschlüsselt den Beleg eines Exports, den die App erst nach dem Speichern bestätigt (T-403). Er gilt nur im Mandanten und für die Person, die die Datei geholt hat;
/// die Id verhindert, dass eine wiederholte Bestätigung eine zweite Zeile schreibt.
/// </summary>
internal sealed class ExportReceipts(IDataProtectionProvider protection, TimeProvider time)
{
    private const string Purpose = "AispaStudio.ExportReceipt";

    private static readonly TimeSpan Validity = TimeSpan.FromHours(24);

    public string Create(Guid tenantId, string userId, string kind, ExportFormat format, int rowCount, string? filter, Guid? customerId) =>
        Protector(tenantId).Protect(JsonSerializer.Serialize(new ExportReceipt(Guid.CreateVersion7(), kind, format, rowCount, filter, customerId, userId, time.GetUtcNow() + Validity)));

    /// <summary><c>null</c>, wenn der Beleg fremd, verändert oder abgelaufen ist.</summary>
    public ExportReceipt? Read(Guid tenantId, string? userId, string? receipt)
    {
        if (string.IsNullOrEmpty(receipt))
        {
            return null;
        }

        try
        {
            var read = JsonSerializer.Deserialize<ExportReceipt>(Protector(tenantId).Unprotect(receipt));
            return read is not null && read.UserId == userId && read.ValidUntil > time.GetUtcNow() ? read : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private IDataProtector Protector(Guid tenantId) => protection.CreateProtector(Purpose, tenantId.ToString());
}
