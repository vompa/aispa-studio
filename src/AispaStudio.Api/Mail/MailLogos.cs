using AispaStudio.Api.Branding;

namespace AispaStudio.Api.Mail;

/// <summary>
/// Setzt das wirksame Logo (Standort, sonst Betrieb, ADR 0120) in eine Mail an einen Gast. Läuft im Versand der Queue, nicht im HTTP-Aufruf;
/// ohne Logo bleibt die Mail unverändert.
/// </summary>
internal sealed class MailLogos(IBusinessLogoRepository logos)
{
    public async Task<OutgoingMail> ApplyAsync(OutgoingMail mail, string? spaName, CancellationToken ct)
    {
        if (mail.Logo is not null)
        {
            return mail;
        }

        var logo = mail.LocationId is { } locationId ? await logos.FindEffectiveAsync(locationId, ct) : await logos.FindOwnAsync(null, ct);
        return logo is null ? mail : mail with { Logo = new MailLogo(logo.Color, spaName ?? "") };
    }
}

internal static class MailLocations
{
    /// <summary>Die Mail trägt das Logo dieses Standorts (Standort des Termins oder Verkaufs), sonst das des Betriebs.</summary>
    public static OutgoingMail At(this OutgoingMail mail, Guid locationId) => mail with { LocationId = locationId };
}
