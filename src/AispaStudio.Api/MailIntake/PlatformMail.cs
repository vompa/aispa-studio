using System.Text.RegularExpressions;

namespace AispaStudio.Api.MailIntake;

/// <summary>Ob eine Mail ohne Absender-Regel nach der Buchung eines Portals aussieht.</summary>
internal static partial class PlatformMail
{
    /// <summary>Absender ist ein Automat (keine Person) und der Text hat die beschrifteten Felder einer Buchung.</summary>
    public static bool LooksLikeBooking(string from, string body) =>
        AutomatedSender().IsMatch(SenderRules.AddressOf(from).Split('@')[0]) && TreatwellMail.HasBookingFields(body);

    [GeneratedRegex(@"(^|[._\-+])(no[._\-]?reply|do[._\-]?not[._\-]?reply|reservierung(en)?|reservations?|buchung(en)?|termine|bookings?|notifications?)($|[._\-+])")]
    private static partial Regex AutomatedSender();
}
