using System.Linq.Expressions;
using AispaStudio.Contracts;

namespace AispaStudio.Api.MailIntake;

/// <summary>Gemeinsame Bedingung für offene Nachrichten der Terminannahme.</summary>
internal static class OpenMail
{
    private static readonly InboundMailStatus[] OpenStatuses = [InboundMailStatus.NeedsReview, InboundMailStatus.Proposed, InboundMailStatus.Failed, InboundMailStatus.AwaitingAi];

    /// <summary>Abgeschlossen, aber offen, solange der Antwortentwurf nicht gesendet ist; „Erledigt“ und „Aussortiert“ zählen nie.</summary>
    public static readonly InboundMailStatus[] ClosedStatuses = [InboundMailStatus.Booked, InboundMailStatus.Cancelled];

    /// <summary>Was „offen“ heißt, für Liste, Filter „Nur offene“ und Zähler des Posteingangs, die Postfach-Karte und den Bericht der Leitung.</summary>
    public static readonly Expression<Func<InboundMail, bool>> IsOpen = m => OpenStatuses.Contains(m.Status)
        || (m.ReplyStatus == ReplyStatus.Draft && ClosedStatuses.Contains(m.Status));

    public static readonly Expression<Func<InboundMail, bool>> IsNotOpen =
        Expression.Lambda<Func<InboundMail, bool>>(Expression.Not(IsOpen.Body), IsOpen.Parameters);
}
