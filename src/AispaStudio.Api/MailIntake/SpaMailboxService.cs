using System.Globalization;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake.Channels;
using AispaStudio.Api.MailIntake.Mailboxes;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.Options;
using MimeKit;
using Wolverine;

namespace AispaStudio.Api.MailIntake;

/// <summary>Ergebnis des Speicherns: das Postfach oder die Fehler; beides leer, wenn das Spa das Postfach nicht hat.</summary>
internal sealed record SpaMailboxSaveResult(SpaMailboxDto? Box = null, Errors? Errors = null);

/// <summary>Postfächer des aktuellen Spas verwalten.</summary>
internal interface ISpaMailboxService
{
    Task<List<SpaMailboxDto>> ListAsync(CancellationToken ct);

    Task<SpaMailboxSaveResult> CreateAsync(SpaMailboxInput input, CancellationToken ct);

    Task<SpaMailboxSaveResult> UpdateAsync(Guid id, SpaMailboxInput input, CancellationToken ct);

    Task<bool> DeleteAsync(Guid id, CancellationToken ct);

    /// <summary>„Jetzt prüfen“ für ein Postfach (auch ausgeschaltet) oder alle eingeschalteten; false, wenn es keines gibt.</summary>
    Task<bool> RequestCheckAsync(Guid? id, CancellationToken ct);

    /// <summary>Testmail anfordern, auch ausgeschaltet; false, wenn das Spa kein Postfach mit dieser Id hat.</summary>
    Task<bool> RequestTestMailAsync(Guid id, CancellationToken ct);

    /// <summary>Nur den Abruf schalten; null, wenn das Spa das Postfach nicht hat.</summary>
    Task<SpaMailboxDto?> SetEnabledAsync(Guid id, bool enabled, CancellationToken ct);

    /// <summary>Meldungen zu eingeschalteten Postfächern: länger nicht abgerufen, Versand gescheitert oder auffällig still.</summary>
    Task<List<MailboxAlertDto>> AlertsAsync(CancellationToken ct);

    /// <summary>Dieselben Störungen für alle ohne Recht „Firmendaten pflegen“: je ein Satz ohne Aktion, keine Hinweise.</summary>
    Task<List<MailboxAlertDto>> PlainAlertsAsync(CancellationToken ct);
}

internal sealed class SpaMailboxService(
    ISpaMailboxRepository mailboxes,
    IMailboxCountsQuery counts,
    TenantContext tenants,
    SpaMailboxSecrets secrets,
    TimeProvider time,
    StartupState startup,
    IMessageBus bus,
    IOptions<MailIntakeOptions> options,
    IOptions<ImapOptions> imap,
    IOptions<GraphOptions> graph,
    IWhatsAppAccountRepository whatsAppAccounts) : ISpaMailboxService
{
    private const int MaxName = 80;
    private const int MaxSecretLength = 4000;
    private const string NameTaken = "Die Bezeichnung gibt es schon.";
    private const string AddressTaken = "Diese Adresse ist schon als Postfach eingerichtet.";

    public async Task<List<SpaMailboxDto>> ListAsync(CancellationToken ct)
    {
        var boxes = await mailboxes.AllByNameAsync(ct);
        var activity = await counts.ForAsync(boxes, ct);
        return [.. boxes.Select(b => ToDto(b, activity[b.Id]))];
    }

    public async Task<bool> RequestTestMailAsync(Guid id, CancellationToken ct)
    {
        if (await mailboxes.FindAsync(id, ct) is not { } box)
        {
            return false;
        }

        // Eine noch nicht angekommene Testmail behält ihre Kennung, damit auch sie erkannt wird.
        if (box.TestMailId is null || box.TestMailReceivedAt is not null || box.TestMailError is not null)
        {
            box.TestMailId = Guid.NewGuid();
        }

        box.TestMailSentAt = null;
        box.TestMailReceivedAt = null;
        box.TestMailError = null;
        _ = await mailboxes.SaveAsync(box, ct);
        await bus.PublishAsync(new SendMailboxTestMail(tenants.TenantId!.Value, box.Id));
        return true;
    }

    public async Task<SpaMailboxDto?> SetEnabledAsync(Guid id, bool enabled, CancellationToken ct) =>
        await mailboxes.SetEnabledAsync(id, enabled, time.GetUtcNow(), ct) ? (await ListAsync(ct)).FirstOrDefault(b => b.Id == id) : null;

    public async Task<List<MailboxAlertDto>> AlertsAsync(CancellationToken ct)
    {
        var boxes = (await mailboxes.AllByNameAsync(ct)).Where(b => b.Enabled).ToList();
        var activity = await counts.ForAsync(boxes, ct);
        var alerts = new List<MailboxAlertDto>();
        // Ein gesperrtes Spa oder eines ohne Terminannahme wird absichtlich nicht abgerufen.
        var polled = await mailboxes.IsSpaPolledAsync(ct);
        // Bei einem seltenen Takt erst nach drei ausgefallenen Abrufen.
        var stalledAfter = TimeSpan.FromSeconds(Math.Max(options.Value.MailboxFailureGrace.TotalSeconds, 3 * options.Value.PollSeconds));
        foreach (var box in boxes)
        {
            var receiveFailed = ReceiveFailed(box);
            var stalled = !receiveFailed && polled && MailboxHealth.Stalled(box, time.GetUtcNow(), stalledAfter, startup.Since);
            if (receiveFailed && box.LastError is { } error)
            {
                alerts.Add(new(box.Id, true, $"Postfach „{box.Name}“ wird nicht abgerufen: {Sentence(error)}"));
            }
            else if (stalled)
            {
                alerts.Add(new(box.Id, true,
                    $"Postfach „{box.Name}“ wird nicht abgerufen: Der Server ruft es gerade nicht ab. Bitte an den Betreiber wenden."));
            }

            if (box is { SendFailures: >= MailboxHealth.FailuresBeforeAlert, LastSendError: { } sendError })
            {
                alerts.Add(new(box.Id, true, $"Postfach „{box.Name}“ meldet einen Fehler beim Versand: {Sentence(sendError)}"));
            }

            var (_, quietSince, zone) = activity[box.Id];
            if (!receiveFailed && !stalled && quietSince is { } since)
            {
                var day = LocalTime.LocalDate(since, zone).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
                alerts.Add(new(box.Id, false, $"Postfach „{box.Name}“: seit {day} keine Mail mehr."));
            }
        }

        alerts.AddRange((await ActiveConnectionsAsync(ct)).SelectMany(AlertsOf));
        return alerts;
    }

    public async Task<List<MailboxAlertDto>> PlainAlertsAsync(CancellationToken ct)
    {
        var names = (await mailboxes.AllByNameAsync(ct)).ToDictionary(b => b.Id, b => $"Postfach „{b.Name}“");
        foreach (var account in await ActiveConnectionsAsync(ct))
        {
            names.Add(account.Id, $"WhatsApp „{account.Name}“");
        }

        return [.. (await AlertsAsync(ct)).Where(a => a.IsError).DistinctBy(a => a.MailboxId)
            .Select(a => a with { Text = $"{names[a.MailboxId]} ist gestört. Bitte der Leitung Bescheid geben.", CanManage = false })];
    }

    private async Task<List<WhatsAppAccount>> ActiveConnectionsAsync(CancellationToken ct) =>
        [.. (await whatsAppAccounts.AllByNameAsync(ct)).Where(a => a.Enabled)];

    private static IEnumerable<MailboxAlertDto> AlertsOf(WhatsAppAccount account)
    {
        if (account.LastSendError is { } error)
        {
            yield return new(account.Id, true, $"WhatsApp „{account.Name}“ meldet einen Fehler beim Versand: {Sentence(error)}",
                IsWhatsApp: true);
        }

        // Eine spätere angenommene Nachricht zeigt, dass der Weg wieder geht.
        if (account.LastRejectedAt is { } rejected && !(account.LastReceivedAt >= rejected))
        {
            var fix = account.Provider == WhatsAppProvider.Meta ? "App-Geheimnis prüfen." : "Auth-Token und Webhook-Adresse prüfen.";
            yield return new(account.Id, true,
                $"WhatsApp „{account.Name}“ weist Nachrichten ab: Die Signatur passt nicht. {fix}", IsWhatsApp: true);
        }
    }

    public Task<SpaMailboxSaveResult> CreateAsync(SpaMailboxInput input, CancellationToken ct) =>
        SaveAsync(new SpaMailbox { Name = "", Address = "" }, input, ct);

    public async Task<SpaMailboxSaveResult> UpdateAsync(Guid id, SpaMailboxInput input, CancellationToken ct) =>
        await mailboxes.FindAsync(id, ct) is { } box ? await SaveAsync(box, input, ct) : new SpaMailboxSaveResult();

    public Task<bool> DeleteAsync(Guid id, CancellationToken ct) => mailboxes.DeleteAsync(id, ct);

    public async Task<bool> RequestCheckAsync(Guid? id, CancellationToken ct)
    {
        // Eine Nachricht je Postfach: jede hat ihre eigene Zeitgrenze.
        var boxes = (await mailboxes.AllByNameAsync(ct)).Where(b => id is null ? b.Enabled : b.Id == id).ToList();
        foreach (var box in boxes)
        {
            await bus.PublishAsync(new CheckSpaMailbox(tenants.TenantId!.Value, box.Id));
        }

        return boxes.Count > 0;
    }

    private async Task<SpaMailboxSaveResult> SaveAsync(SpaMailbox box, SpaMailboxInput input, CancellationToken ct)
    {
        var newSecret = string.IsNullOrEmpty(input.Secret) ? null : input.Secret;
        var errors = Validate(input, keepsSecret: box.ProtectedSecret is not null && box.Kind == input.Kind && newSecret is null);
        var name = input.Name?.Trim() ?? "";
        var address = IntakeRoutes.Normalize(BookingChannel.Email, input.Address ?? "");
        errors.Check(!await mailboxes.IsNameTakenAsync(name, box.Id, ct), nameof(input.Name), NameTaken);
        errors.Check(!await mailboxes.IsAddressTakenAsync(address, box.Id, ct), nameof(input.Address), AddressTaken);
        errors.Check(input.LocationId is not { } location || await mailboxes.HasLocationAsync(location, ct), nameof(input.LocationId),
            "Den Standort gibt es nicht.");
        if (errors.Any)
        {
            return new SpaMailboxSaveResult(Errors: errors);
        }

        var wasEnabled = box.Enabled;
        var provider = (box.Kind, box.Host, box.Address, box.UserName);
        var folder = (box.Kind, box.Address, box.Folder);
        Apply(box, input, name, address);
        if (folder != (box.Kind, box.Address, box.Folder))
        {
            box.ReadThrough = null;
        }

        if (provider != (box.Kind, box.Host, box.Address, box.UserName))
        {
            // Anderer Anbieter: sein Server wird mit der nächsten Testmail neu gelernt.
            box.AuthServerId = null;
            box.TestMailId = null;
            box.TestMailSentAt = null;
            box.TestMailReceivedAt = null;
            box.TestMailError = null;
        }

        if (box.Enabled && !wasEnabled)
        {
            box.EnabledAt = time.GetUtcNow();
        }

        if (newSecret is not null)
        {
            box.ProtectedSecret = secrets.Protect(tenants.TenantId!.Value, box.Id, newSecret);
        }

        box.UpdatedAt = time.GetUtcNow();
        box.LastError = null;
        box.LastSendError = null;
        box.LastCheck = null;
        box.Warning = null;
        box.SignInRejected = false;
        box.ConsecutiveFailures = 0;
        box.SendFailures = 0;
        switch (await mailboxes.SaveAsync(box, ct))
        {
            case SpaMailboxConflict.Name:
                errors.Add(nameof(input.Name), NameTaken);
                return new SpaMailboxSaveResult(Errors: errors);
            case SpaMailboxConflict.Address:
                errors.Add(nameof(input.Address), AddressTaken);
                return new SpaMailboxSaveResult(Errors: errors);
            default:
                return new SpaMailboxSaveResult(ToDto(box, (await counts.ForAsync([box], ct))[box.Id]));
        }
    }

    private static void Apply(SpaMailbox box, SpaMailboxInput input, string name, string address)
    {
        var imap = input.Kind == MailboxKind.Imap;
        box.Name = name;
        box.LocationId = input.LocationId;
        box.Kind = input.Kind;
        box.Address = address;
        box.Enabled = input.Enabled;
        box.Host = imap ? input.Host!.Trim() : null;
        box.Port = imap ? input.Port : 0;
        box.Security = input.Security;
        box.UserName = imap ? input.UserName!.Trim() : null;
        box.Folder = string.IsNullOrWhiteSpace(input.Folder) ? (imap ? "INBOX" : "inbox") : input.Folder.Trim();
        box.ProcessedFolder = imap && !string.IsNullOrWhiteSpace(input.ProcessedFolder) ? input.ProcessedFolder.Trim() : null;
        box.DirectoryTenantId = imap ? null : input.DirectoryTenantId!.Trim();
        box.ClientId = imap ? null : input.ClientId!.Trim();
        box.SendReplies = input.SendReplies;
        box.SmtpHost = imap && !string.IsNullOrWhiteSpace(input.SmtpHost) ? input.SmtpHost.Trim() : null;
        box.SmtpPort = imap ? input.SmtpPort : 0;
        box.SmtpSecurity = input.SmtpSecurity;
        box.SaveSentCopy = input.SaveSentCopy;
        box.PatternRecognition = input.PatternRecognition ?? box.PatternRecognition;
        box.PatternModel = input.PatternModel ?? box.PatternModel;
        box.SentFolder = imap && !string.IsNullOrWhiteSpace(input.SentFolder) ? input.SentFolder.Trim() : null;
    }

    private static Errors Validate(SpaMailboxInput input, bool keepsSecret)
    {
        var errors = new Errors();
        errors.Require(nameof(input.Name), input.Name);
        errors.Check(input.Name is null || input.Name.Trim().Length <= MaxName, nameof(input.Name), "Höchstens 80 Zeichen.");
        errors.Check(MailboxAddress.TryParse(input.Address?.Trim() ?? "", out var parsed) && parsed.Address.Contains('@'),
            nameof(input.Address), "Gültige Mailadresse des Postfachs.");
        if (input.Kind == MailboxKind.Imap)
        {
            errors.Require(nameof(input.Host), input.Host);
            errors.Check(input.Port is > 0 and <= 65535, nameof(input.Port), "Port zwischen 1 und 65535.");
            errors.Require(nameof(input.UserName), input.UserName);
            if (input.SendReplies)
            {
                errors.Require(nameof(input.SmtpHost), input.SmtpHost);
                errors.Check(input.SmtpPort is > 0 and <= 65535, nameof(input.SmtpPort), "Port zwischen 1 und 65535.");
            }

            errors.Check(input.SentFolder is not { Length: > 200 }, nameof(input.SentFolder), "Höchstens 200 Zeichen.");
        }
        else
        {
            errors.Require(nameof(input.DirectoryTenantId), input.DirectoryTenantId);
            errors.Require(nameof(input.ClientId), input.ClientId);
        }

        errors.Check(keepsSecret || !string.IsNullOrEmpty(input.Secret), nameof(input.Secret),
            input.Kind == MailboxKind.Imap ? "Passwort fehlt." : "Client-Geheimnis fehlt.");
        errors.Check(input.Secret is null || input.Secret.Length <= MaxSecretLength, nameof(input.Secret), "Zu lang.");
        return errors;
    }

    private static string Sentence(string text) => text.EndsWith('.') ? text : $"{text}.";

    private bool ReceiveFailed(SpaMailbox b) => MailboxHealth.ReceiveFailed(b, time.GetUtcNow(), options.Value.MailboxFailureGrace);

    private MailboxState StateOf(SpaMailbox b, MailboxActivity activity) =>
        !b.Enabled ? MailboxState.Off
        : ReceiveFailed(b) ? MailboxState.ReceiveFailed
        : b.LastSendError is not null ? MailboxState.SendFailed
        : activity.QuietSince is not null ? MailboxState.Quiet
        : MailboxState.Ok;

    private SpaMailboxDto ToDto(SpaMailbox b, MailboxActivity activity) =>
        new(b.Id, b.Name, b.Kind, b.Address, b.Enabled, b.Host, b.Port, b.Security, b.UserName, b.Folder, b.ProcessedFolder, b.DirectoryTenantId,
            b.ClientId, b.ProtectedSecret is not null, b.LastCheckedAt, b.LastError, b.SendReplies, b.SmtpHost, b.SmtpPort, b.SmtpSecurity,
            b.LastSendError, b.SaveSentCopy, b.SentFolder, b.LocationId,
            b.PatternRecognition, b.PatternModel, StateOf(b, activity), b.LastCheck,
            b.TestMailId is null ? null : new MailboxTestMailDto(b.TestMailSentAt, b.TestMailReceivedAt, b.TestMailError),
            b.LastMailAt, b.ConsecutiveFailures, b.SendFailures, activity.Today,
            b.AuthServerId, b.Warning, b.LastSuccessAt,
            SenderCheckReady: b.AuthServerId is not null
                || (b.Kind == MailboxKind.Graph ? graph.Value.TrustedAuthServers : imap.Value.TrustedAuthServers).Length > 0);
}
