using System.Globalization;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Online gebuchte Termine ohne Karte oder Anzahlung nach Ablauf der Frist (T-467): Ohne Mailversand bleibt der Termin gebucht, und das Team spricht den Gast an.</summary>
public partial class CalendarViewModel
{
    /// <summary>Eine Warnung je Termin, gleich welcher Tag gezeigt wird; „Termin öffnen“ springt zu seinem Tag.</summary>
    private void AddUnsecured(MessageState state, List<MessageItem> all)
    {
        foreach (var item in _day?.UnsecuredDue ?? [])
        {
            var title = T(item.Deposit ? TextKeys.Keys.Calendar.Messages.Unsecured.DepositTitle : TextKeys.Keys.Calendar.Messages.Unsecured.CardTitle);
            var day = DateOnly.FromDateTime(DayLayout.Local(item.Start, _zone));
            all.Add(Message(state, $"unsecured:{item.AppointmentId}", MessageKind.Unsecured, MessageSeverity.Warning, title,
                T(TextKeys.Keys.Calendar.Messages.Unsecured.Text, new { customerName = item.CustomerName, treatmentName = item.TreatmentName, when = DayLayout.ShortDayTime(item.Start, _zone) }), title,
                trigger: item.HoldUntil.ToString("O", CultureInfo.InvariantCulture), since: item.HoldUntil,
                lines: [T(TextKeys.Keys.Calendar.Messages.Unsecured.Line, new { when = DayLayout.ShortDayTime(item.HoldUntil, _zone) })],
                actionLabel: T(TextKeys.Keys.Calendar.Messages.NowDue.Open), action: () => OpenSearchHit(new CalendarSearchHit("", "", day, item.AppointmentId)), needsConnection: false));
        }
    }
}
