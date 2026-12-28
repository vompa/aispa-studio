using System.Collections.ObjectModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Offene Kartenzahlung in der Liste beim Tagesabschluss: Betrag, Zeit und Terminal, darunter der Stand.</summary>
public sealed record OpenCardItem(Guid Id, string Title, string State, bool CanRetry, string RetryName, string MarkName);

// ---------- Kartenzahlungen ohne Beleg beim Tagesabschluss (T-235) ----------
public partial class PosViewModel
{
    private const int ReversalPolls = 10;

    public ObservableCollection<OpenCardItem> OpenCards { get; } = [];

    public bool HasOpenCards => OpenCards.Count > 0;

    private async Task LoadOpenCardsAsync()
    {
        if (Register is not { } register)
        {
            return;
        }

        var result = await _api.GetAsync<List<OpenCardPaymentDto>>($"api/pos/registers/{register.Id}/open-card-payments").ConfigureAwait(true);
        // Ohne Antwort bleibt der bisherige Stand; den Ausfall meldet der Bericht daneben.
        if (register.Id != Register?.Id || result.Value is not { } payments)
        {
            return;
        }

        ShowOpenCards(payments.Select(p =>
        {
            var title = $"{Money.Format(p.Amount, p.Currency)} · {LocationFormats.DateTime(DayLayout.Local(p.CreatedAt, Zone))} · {p.TerminalName}";
            var state = T(p.Status switch
            {
                CardPaymentStatus.Approved => TextKeys.Keys.Pos.OpenCards.Approved,
                CardPaymentStatus.ReversalPending => TextKeys.Keys.Pos.OpenCards.Running,
                CardPaymentStatus.RefundPending => TextKeys.Keys.Pos.OpenCards.Refunding,
                CardPaymentStatus.RefundFailed => TextKeys.Keys.Pos.OpenCards.RefundFailed,
                _ => TextKeys.Keys.Pos.OpenCards.Unknown,
            });
            return new OpenCardItem(p.Id, title, p.Message is { } message ? $"{state}. {message}" : state, p.Status == CardPaymentStatus.Approved,
                AccessibleNames.Join(T(TextKeys.Keys.Pos.OpenCards.Retry), title), AccessibleNames.Join(T(TextKeys.Keys.Pos.OpenCards.Mark), title));
        }));
    }

    private void ShowOpenCards(IEnumerable<OpenCardItem> items)
    {
        OpenCards.Clear();
        foreach (var item in items)
        {
            OpenCards.Add(item);
        }

        OnPropertyChanged(nameof(HasOpenCards));
    }

    /// <summary>Schickt das Storno noch einmal an das Terminal und zeigt danach, was das Gerät gemeldet hat.</summary>
    [RelayCommand]
    private async Task RetryReversalAsync(OpenCardItem item)
    {
        Error = null;
        var version = _registerVersion;
        var result = await _api.PostAsync<CardPaymentDto>($"api/pos/card-payments/{item.Id}/cancel", null).ConfigureAwait(true);
        if (version != _registerVersion)
        {
            return;
        }

        if (result.Value is null)
        {
            Error = result.Error;
        }

        await LoadOpenCardsAsync().ConfigureAwait(true);
        for (var i = 0; i < ReversalPolls && version == _registerVersion && OpenCards.Any(c => c.Id == item.Id && !c.CanRetry); i++)
        {
            await Task.Delay(_cardPoll).ConfigureAwait(true);
            await LoadOpenCardsAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Am Gerät erledigt oder vom Terminal endgültig abgelehnt: mit Rückfrage und Grund vermerken (nur Kassenaufsicht).</summary>
    [RelayCommand]
    private async Task MarkReversedAsync(OpenCardItem item)
    {
        var version = _registerVersion;
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Pos.OpenCards.ConfirmTitle),
            T(TextKeys.Keys.Pos.OpenCards.ConfirmMessage, new { payment = item.Title }), T(TextKeys.Keys.Pos.OpenCards.Confirm),
            InputLabel: T(TextKeys.Keys.Pos.OpenCards.Reason))).ConfigureAwait(true);
        if (!answer.IsConfirmed || version != _registerVersion)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(answer.Input))
        {
            Error = T(TextKeys.Keys.Pos.OpenCards.ReasonMissing);
            return;
        }

        Error = null;
        var result = await _api.PostAsync<CardPaymentDto>($"api/pos/card-payments/{item.Id}/manual-reversal",
            new ManualCardReversalInput(answer.Input.Trim())).ConfigureAwait(true);
        if (result.Value is null)
        {
            Error = result.Error;
        }

        await RefreshCardAsync(item.Id).ConfigureAwait(true);
        await LoadOpenCardsAsync().ConfigureAwait(true);
    }
}
