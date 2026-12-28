using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels.Pos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Frühere Tagesabschlüsse (T-351) ----------
public partial class PosViewModel
{
    /// <summary>Seitenleiste „Frühere Abschlüsse“; null, solange sie zu ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPastClosingsOpen))]
    public partial PastClosingsViewModel? PastClosings { get; private set; }

    public bool IsPastClosingsOpen
    {
        get => PastClosings is not null;
        set
        {
            if (!value)
            {
                PastClosings = null;
            }
        }
    }

    /// <summary>Warum „Frühere Abschlüsse“ gesperrt ist; null, wenn der Knopf geht.</summary>
    public string? PastClosingsHint => MaySeeAmountReports ? null : T(TextKeys.Keys.Pos.Daily.NeedsAmountRight);

    /// <summary>Der Bericht links: der gewählte frühere Abschluss, sonst <see cref="Report"/>. Abgeschlossen wird immer nur mit <see cref="Report"/>.</summary>
    private DayClosingDto? ShownReport => PastClosings?.Selected?.Closing ?? Report;

    /// <summary>Links steht ein gespeicherter Abschluss, der eben gespeicherte oder ein früherer.</summary>
    public bool IsShownReportClosed => IsClosed || PastClosings?.Selected is not null;

    public string ShownDifferenceText => IsShownReportClosed && ShownReport is { } shown ? StoredDifferenceText(shown) : "";

    private string StoredDifferenceText(DayClosingDto closing) =>
        closing.Difference == 0 ? T(TextKeys.Keys.Pos.View.DifferenceText) : T(TextKeys.Keys.Pos.Day.Difference, new { amount = Signed(closing.Difference) });

    [RelayCommand(CanExecute = nameof(MaySeeAmountReports))]
    private async Task OpenPastClosingsAsync()
    {
        if (Register is not { } register || !await ConfirmDiscardArticleInputAsync().ConfigureAwait(true))
        {
            return;
        }

        var closings = new PastClosingsViewModel(_api, register.Id, PastClosingRowFor, ClosingDocumentFor, NotifyShownReport, Translator);
        PastClosings = closings;
        await closings.LoadCommand.ExecuteAsync(null).ConfigureAwait(true);
    }

    private PastClosingRow PastClosingRowFor(DayClosingDto closing)
    {
        var until = DayLayout.Local(closing.Until, Zone);
        var day = $"{LocationFormats.Date(until)}, {LocationFormats.Time(until)}";
        var revenue = ClosingAmount(closing.Revenue);
        var difference = StoredDifferenceText(closing);
        return new(closing, day, revenue, difference, T(TextKeys.Keys.Pos.PastClosings.RowName, new { day, revenue, difference }));
    }

    private DocumentActionsViewModel ClosingDocumentFor(DayClosingDto closing) =>
        new(ClosingDocumentSource(closing, MaySeeAmountReports, Translator), _api, Dialogs, translator: Translator) { ShowToast = ShowToast };

    partial void OnPastClosingsChanged(PastClosingsViewModel? value) => NotifyShownReport();

    private void NotifyShownReport()
    {
        foreach (var name in (string[])[nameof(HasReport), nameof(IsPracticeReport), nameof(ReportRevenue), nameof(ReportPayments), nameof(ReportTaxes), nameof(ReportAccounts),
            nameof(ReportCash), nameof(ReportTitle), nameof(ReportPeriod), nameof(ExpectedCashText), nameof(IsShownReportClosed), nameof(ShownDifferenceText)])
        {
            OnPropertyChanged(name);
        }
    }
}
