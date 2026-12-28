using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Posteingang: Nachrichten, die auf die KI warten, und dringende Anfragen (heute, morgen) ----------
public partial class CalendarViewModel
{
    /// <summary>Kürzer als bei den Vormerkungen: eine Absage für heute soll bald zu sehen sein.</summary>
    private static readonly TimeSpan InboxAlertsRefresh = TimeSpan.FromMinutes(1);

    private InboxAlerts? _inboxAlerts;
    private IReadOnlyList<MailboxAlertDto> _mailboxAlerts = [];
    private DateTimeOffset _inboxAlertsLoadedAt = DateTimeOffset.MinValue;

    private async Task LoadInboxAlertsAsync()
    {
        _inboxAlertsLoadedAt = _time.GetUtcNow();
        await LoadMailboxAlertsAsync().ConfigureAwait(true);
        if (!CanBook)
        {
            _inboxAlerts = null;
            return;
        }

        var result = await _api.GetAsync<InboxAlerts>("api/inbox/alerts").ConfigureAwait(true);
        if (result.Value is { } alerts)
        {
            _inboxAlerts = alerts;
            RefreshMessages();
        }
    }

    // Störungen von Postfach und WhatsApp sieht auch, wer nur bucht: als Satz ohne Aktion (die API entscheidet über CanManage).
    private async Task LoadMailboxAlertsAsync()
    {
        if (!CanBook && !_user.Rights.Contains(AccessRight.ManageOrganization))
        {
            return;
        }

        var result = await _api.GetAsync<List<MailboxAlertDto>>("api/intake/mailboxes/alerts").ConfigureAwait(true);
        if (result.Value is { } alerts)
        {
            _mailboxAlerts = alerts;
            RefreshMessages();
        }
    }

    private void AddMailboxAlerts(MessageState state, List<MessageItem> all)
    {
        foreach (var (alert, index) in _mailboxAlerts.GroupBy(a => a.MailboxId).SelectMany(box => box.Select((alert, index) => (alert, index))))
        {
            var title = T(alert.IsWhatsApp ? TextKeys.Keys.Calendar.Messages.WhatsApp.Title : TextKeys.Keys.Calendar.Messages.Mailbox.Title);
            var open = alert.CanManage && AdminRequested is not null;
            all.Add(Message(state, $"mailbox:{alert.MailboxId}:{index}", alert.IsWhatsApp ? MessageKind.WhatsApp : MessageKind.Mailbox,
                alert.IsError ? MessageSeverity.Error : MessageSeverity.Warning, title, alert.Text, title, trigger: alert.Text,
                actionLabel: open ? T(alert.IsWhatsApp ? TextKeys.Keys.Calendar.Messages.WhatsApp.Open : TextKeys.Keys.Calendar.Messages.Mailbox.Open) : null,
                action: open ? () => AdminRequested?.Invoke("masterData", "intake", alert.MailboxId) : null));
        }
    }

    private void RefreshInboxAlertsIfDue()
    {
        if (Location is not null && _time.GetUtcNow() - _inboxAlertsLoadedAt >= InboxAlertsRefresh)
        {
            _ = LoadInboxAlertsAsync();
        }
    }

    private void AddInboxAlerts(MessageState state, List<MessageItem> all)
    {
        AddMailboxAlerts(state, all);
        if (_inboxAlerts is not { } alerts)
        {
            return;
        }

        if (alerts is { AwaitingAi: > 0, OldestAwaitingAiId: { } oldest })
        {
            var text = T(TextKeys.Keys.Calendar.Messages.AwaitingAi.Text, new { count = alerts.AwaitingAi });
            var title = T(TextKeys.Keys.Calendar.Messages.AwaitingAi.Title);
            all.Add(Message(state, "awaitingai", MessageKind.InboxAwaitingAi, MessageSeverity.Warning, title, text, title,
                trigger: oldest.ToString(), actionLabel: T(TextKeys.Keys.Calendar.View.Message15), action: OpenInbox(oldest)));
        }

        var today = DateOnly.FromDateTime(DayLayout.Local(_time.GetUtcNow(), _zone));
        foreach (var mail in alerts.Urgent)
        {
            var title = T(mail.Date == today ? TextKeys.Keys.Calendar.Messages.Urgent.Today : TextKeys.Keys.Calendar.Messages.Urgent.Tomorrow);
            var what = mail.Kind switch
            {
                InboundMailKind.Cancellation => TextKeys.Keys.Calendar.Messages.Urgent.Cancellation,
                InboundMailKind.Reschedule => TextKeys.Keys.Calendar.Messages.Urgent.Reschedule,
                _ => TextKeys.Keys.Calendar.Messages.Urgent.Request,
            };
            all.Add(Message(state, $"urgent:{mail.MailId}", MessageKind.InboxUrgent, MessageSeverity.Warning, title, T(what, new { sender = mail.Sender }),
                title, trigger: mail.Date.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
                actionLabel: T(TextKeys.Keys.Calendar.View.Message15), action: OpenInbox(mail.MailId)));
        }
    }

    private Action? OpenInbox(Guid mailId) => InboxRequested is { } request ? () => _ = request(mailId) : null;
}
