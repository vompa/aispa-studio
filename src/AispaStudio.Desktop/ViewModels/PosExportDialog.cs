using System.Windows.Input;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Womit das Fenster „Kassa-Listen exportieren“ aufgeht: Standort, seine Kassen, die Wahl vom letzten Mal, der vorbelegte Tag und heute am Standort.</summary>
public sealed record PosExportStart(string LocationName, Guid LocationId, IReadOnlyList<CashRegisterDto> Registers, string List, bool Excel, DateOnly Day, DateOnly Today);

/// <summary>Was das Fenster braucht, um die Datei zu holen und zu speichern. <paramref name="NotLogged"/> meldet, was erst nach dem Speichern schiefging.</summary>
public sealed record PosExportTarget(IAispaApi Api, IFileSaver? Files, Action<string> Saved, Action<string> NotLogged);

/// <summary>
/// Fenster „Kassa-Listen exportieren“ (T-529): sechs Listen des Standorts, Zeitraum mit Schnellknöpfen, Dateityp. Anders als im Lager bleibt es offen, bis die Datei gespeichert ist:
/// Ein Fehler steht im Fenster (beim Zeitraum am Feld „Bis“, mit dem Text des Servers), und ein Abbruch des Speicherdialogs verliert die Eingaben nicht.
/// </summary>
public sealed partial class PosExportDialogViewModel : ListExportDialogViewModel
{
    private const string Receipts = "receipts";
    private const string Vouchers = "vouchers";

    private static readonly string[] RevenueLists = ["revenue-days", "revenue-payments", "revenue-treatments"];

    private readonly PosExportStart _start;
    private readonly PosExportTarget _target;

    public PosExportDialogViewModel(PosExportStart start, PosExportTarget target, Action<ConfirmResult> answer, ITranslator? translator = null)
        : base(RequestFor(start, translator ?? Translations.German), answer, translator ?? Translations.German)
    {
        _start = start;
        _target = target;
        var practice = start.Registers.Where(r => r.IsPractice).Select(r => r.Code).ToList();
        ExportHint = practice.Count == 0
            ? null
            : Translator.Translate(practice.Count == 1 ? TextKeys.Keys.Pos.ExportDialog.PracticeHint : TextKeys.Keys.Pos.ExportDialog.PracticeHintMany, new { registers = string.Join(", ", practice) });
        IsExcel = start.Excel;
        From = start.Day;
        Until = start.Day;
        Offer(
        [
            Choice(Receipts, TextKeys.Keys.Pos.Export.ReceiptList, TextKeys.Keys.Pos.ExportDialog.ReceiptsText),
            Choice("revenue-days", TextKeys.Keys.Pos.ExportDialog.RevenueDays, TextKeys.Keys.Pos.ExportDialog.RevenueDaysText),
            Choice("revenue-payments", TextKeys.Keys.Pos.ExportDialog.RevenuePayments, TextKeys.Keys.Pos.ExportDialog.RevenuePaymentsText),
            Choice("revenue-treatments", TextKeys.Keys.Pos.ExportDialog.RevenueTreatments, TextKeys.Keys.Pos.ExportDialog.RevenueTreatmentsText),
            Choice("day-closings", TextKeys.Keys.Pos.ExportDialog.DayClosings, TextKeys.Keys.Pos.ExportDialog.DayClosingsText),
            Choice(Vouchers, TextKeys.Keys.Pos.Export.VoucherStock, TextKeys.Keys.Pos.ExportDialog.VouchersText),
        ], start.List);
    }

    private ExportChoice Choice(string list, string title, string description) => new(list, Translator.Translate(title), Translator.Translate(description), Translator);

    private static ConfirmRequest RequestFor(PosExportStart start, ITranslator translator)
    {
        var registers = start.Registers.Select(r => r.IsPractice ? translator.Translate(TextKeys.Keys.Pos.ExportDialog.PracticeRegister, new { code = r.Code }) : r.Code);
        return new ConfirmRequest(translator.Translate(TextKeys.Keys.Pos.ExportDialog.Title),
            translator.Translate(TextKeys.Keys.Pos.ExportDialog.Message, new { location = start.LocationName, registers = string.Join(", ", registers) }),
            translator.Translate(TextKeys.Keys.Pos.ExportDialog.Confirm), IsDestructive: false);
    }

    public override string ListLabel => Translator.Translate(TextKeys.Keys.Pos.ExportDialog.ListLabel);

    public override bool ShowRange => Selected != Vouchers;

    public override bool KeepsRangeSlot => true;

    public override bool HasQuickRanges => true;

    public override ICommand? RangeCommand => ChooseRangeCommand;

    public override bool IsWide => true;

    public override string? ExportHint { get; }

    /// <summary>Nur die Umsatzlisten haben die Spalte „Hinweis“; die anderen nennen die Übungskassa in der Spalte „Kasse“.</summary>
    public override bool ShowsNotice => ExportHint is not null && RevenueLists.Contains(Selected);

    /// <summary>Die Schnellknöpfe füllen nur die Felder.</summary>
    [RelayCommand]
    private void ChooseRange(string range)
    {
        var today = _start.Today;
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        (From, Until) = range switch
        {
            "yesterday" => (today.AddDays(-1), today.AddDays(-1)),
            "week" => (today.AddDays(-(((int)today.DayOfWeek + 6) % 7)), today),
            "month" => (firstOfMonth, today),
            "lastMonth" => (firstOfMonth.AddMonths(-1), firstOfMonth.AddDays(-1)),
            _ => ((DateOnly?)today, (DateOnly?)today),
        };
    }

    protected override async Task CreateAsync()
    {
        Error = null;
        Failure = null;
        if (ShowRange && (From is null || Until is null))
        {
            RejectRange(AppointmentListDialogViewModel.RangeError(From, Until, Translator)!);
            return;
        }

        var range = ShowRange ? $"&from={ListExportOptions.Day(From!.Value)}&until={ListExportOptions.Day(Until!.Value)}" : "";
        var path = $"api/pos/locations/{_start.LocationId}/export?list={Selected}{range}&format={Format}";
        var option = ExportOption.For(IsExcel ? ExportFormat.Xlsx : ExportFormat.Csv, () => path, translator: Translator);
        var saved = false;
        var export = new ExportViewModel(_target.Api, [option], Translator)
        {
            Files = _target.Files,
            Saved = text =>
            {
                saved = true;
                Answer(new ConfirmResult(ConfirmChoice.Confirmed));
                _target.Saved(text);
            },
            Rejected = text =>
            {
                if (ShowRange)
                {
                    RejectRange(text);
                }
                else
                {
                    Failure = text;
                }
            },
            Failed = text =>
            {
                if (saved)
                {
                    _target.NotLogged(text);
                }
                else
                {
                    Failure = text;
                }
            },
        };

        IsBusy = true;
        try
        {
            await export.ExportCommand.ExecuteAsync(option).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RejectRange(string message)
    {
        Error = message;
        RequestFocus("ExportUntilField");
    }
}
