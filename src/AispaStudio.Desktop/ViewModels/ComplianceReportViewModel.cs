using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

public sealed record WorkingTimeRow(string Name, string Hours, string WorkDays, string VacationDays, string SickDays, string Warnings);

/// <summary>Reiter „Pflichtberichte“ nach web/src/reports/ComplianceView.tsx: Kassen mit ihren Pflichten, Gutscheine, Arbeitszeit. Exporte kommen unverändert von der API.</summary>
public sealed partial class ComplianceReportViewModel(IWorkstationApi api, TimeProvider time, ITranslator? translator = null) : ReportTabViewModel(api, time, translator, nameof(Vouchers), nameof(VoucherAmountText), nameof(PackageUnitsText))
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAmountsHint), nameof(ShowsSickDays), nameof(Reminders), nameof(Vouchers), nameof(NoRegisters), nameof(WorkingTime),
        nameof(HasReport), nameof(WorkingTimeMonth), nameof(OpenVoucherText), nameof(VoucherAmountText), nameof(OpenPackageText), nameof(PackageUnitsText), nameof(HasOpenVouchersOrPackages))]
    public partial ComplianceReportDto? Report { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<RegisterComplianceRow> Registers { get; private set; } = [];

    public bool ShowAmountsHint => Report?.AmountsHidden == true;

    /// <summary>Der Krankenstand je Person steht nur da, wenn der Server ihn freigibt.</summary>
    public bool ShowsSickDays => Report?.SickLeaveHidden != true;



    public IReadOnlyList<string> Reminders => Report?.Reminders ?? [];

    public bool NoRegisters => Report is { Registers.Count: 0 };

    /// <summary>Währung des Standorts, zu dem der angezeigte Bericht gehört.</summary>
    private string? _currency;

    public string Vouchers
    {
        get
        {
            if (Report is not { } report)
            {
                return "";
            }

            var vouchers = report.VoucherLiabilities is { } amount
                ? T(TextKeys.Keys.Compliance.Report.OpenVouchersWithAmount, new { count = report.OpenVouchers, amount = Money.Format(amount, _currency) })
                : T(TextKeys.Keys.Compliance.Report.OpenVouchers, new { count = report.OpenVouchers });
            if (report.MixedCurrencies)
            {
                vouchers = $"{vouchers} · {T(TextKeys.Keys.Common.NoSumDifferentCurrencies)}";
            }

            if (report.OpenPackages <= 0)
            {
                return T(TextKeys.Keys.Compliance.Report.VouchersSentence, new { vouchers });
            }

            var packages = T(TextKeys.Keys.Compliance.Report.OpenPackages, new { count = report.OpenPackages });
            var units = T(TextKeys.Keys.Compliance.Report.PackageUnits, new { count = report.PackageUnitsLeft });
            return T(TextKeys.Keys.Compliance.Report.VouchersWithPackages, new { vouchers, packages, units });
        }
    }

    public bool HasReport => Report is not null;

    /// <summary>Der Monat der Arbeitszeitaufzeichnung (der Dienstplan wird je Monat des Datums gelesen).</summary>
    public string WorkingTimeMonth => Report is { } report ? report.Date.ToString("MMMM yyyy", DisplayFormats.Names) : "";

    public string OpenVoucherText => (Report?.OpenVouchers ?? 0).ToString(DisplayFormats.Current.ThreadCulture);

    /// <summary>Verbindlichkeit der offenen Gutscheine; fehlt ohne das Recht auf Beträge.</summary>
    public string? VoucherAmountText => Report?.VoucherLiabilities is { } amount ? T(TextKeys.Keys.Compliance.Report.LiabilityAmount, new { amount = Money.Format(amount, _currency) })
        : Report?.MixedCurrencies == true ? T(TextKeys.Keys.Common.NoSumDifferentCurrencies) : null;

    public string? OpenPackageText => Report is { OpenPackages: > 0 } report ? report.OpenPackages.ToString(DisplayFormats.Current.ThreadCulture) : null;

    public string? PackageUnitsText => Report is { OpenPackages: > 0 } report ? T(TextKeys.Keys.Compliance.Report.PackageUnitsOpen, new { count = report.PackageUnitsLeft }) : null;

    public bool HasOpenVouchersOrPackages => Report is { } report && (report.OpenVouchers > 0 || report.OpenPackages > 0);

    public IReadOnlyList<WorkingTimeRow> WorkingTime => [.. (Report?.WorkingTime ?? []).Select(w => new WorkingTimeRow(
        w.Name, Number(w.PlannedHours, 1), Number(w.WorkDays), Number(w.VacationDays), Number(w.SickDays), string.Join(' ', w.Warnings)))];

    protected override async Task ReloadAsync()
    {
        if (Location is not { } location)
        {
            return;
        }

        var version = NextVersion();
        LoadError = null;
        var result = await Api.GetAsync<ComplianceReportDto>($"api/reports/locations/{location.Id}/compliance?date={Iso(Date)}").ConfigureAwait(true);
        if (version != Version)
        {
            return;
        }

        if (result.Value is not { } report)
        {
            LoadError = result.Error ?? T(TextKeys.Keys.Compliance.Report.LoadError);
            Registers = [];
            Report = null;
            return;
        }

        Registers = [.. report.Registers.Select(r => new RegisterComplianceRow(r, !report.AmountsHidden, Day, Save, RequestTseAsync, Translator))];
        _currency = location.Currency;
        Report = report;
        IsLoaded = true;
        foreach (var register in Registers.Where(r => r.ShowTse))
        {
            _ = LoadTseExportsAsync(register, version);
        }
    }

    private Task Save(string path, string name, string type, string pattern) => SaveFileAsync(path, name, type, pattern);

    private async Task RequestTseAsync(RegisterComplianceRow register)
    {
        Error = Message = null;
        var input = new TseExportInput(new DateOnly(Date.Year, 1, 1), Date);
        var result = await Api.PostAsync<TseExportDto>($"api/pos/registers/{register.RegisterId}/tse-exports", input).ConfigureAwait(true);
        if (result.Value is null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Compliance.Report.Error);
            return;
        }

        Message = T(TextKeys.Keys.Compliance.Report.Message);
        _ = LoadTseExportsAsync(register, Version);
    }

    /// <summary>Eine Cloud-TSE braucht länger: Solange ein Export läuft, fragt der Reiter nach, bis er verlassen wird.</summary>
    private async Task LoadTseExportsAsync(RegisterComplianceRow register, int version)
    {
        while (version == Version)
        {
            var result = await Api.GetAsync<List<TseExportDto>>($"api/pos/registers/{register.RegisterId}/tse-exports").ConfigureAwait(true);
            if (version != Version)
            {
                return;
            }

            var exports = result.Value ?? [];
            register.SetExports(exports);
            if (!exports.Exists(e => e.Status == TseExportStatus.Pending))
            {
                return;
            }

            await Task.Delay(PollInterval, Time).ConfigureAwait(true);
        }
    }
}

/// <summary>Eine Kasse in den Pflichtberichten.</summary>
public sealed partial class RegisterComplianceRow : LocalizedViewModel
{
    private readonly RegisterCompliance _register;
    private readonly Func<string, string, string, string, Task> _save;
    private readonly Func<RegisterComplianceRow, Task> _requestTse;

    public RegisterComplianceRow(RegisterCompliance register, bool showExports, Func<DateTimeOffset, string> day, Func<string, string, string, string, Task> save, Func<RegisterComplianceRow, Task> requestTse,
        ITranslator? translator = null)
        : base(translator)
    {
        (_register, _save, _requestTse) = (register, save, requestTse);
        Title = register.IsActive
            ? T(TextKeys.Keys.Compliance.RegisterRow.Title, new { code = register.Code, country = register.Country.ToString() })
            : T(TextKeys.Keys.Compliance.RegisterRow.TitleInactive, new { code = register.Code, country = register.Country.ToString() });
        Details = string.Join(" · ", new[]
        {
            register.CertificateSerial is { } serial ? T(TextKeys.Keys.Compliance.RegisterRow.Certificate, new { serial }) : null,
            register.StartedAt is { } started ? T(TextKeys.Keys.Compliance.RegisterRow.StartedAt, new { date = day(started) }) : null,
            register.LastMonthlyReceipt is { } monthly ? T(TextKeys.Keys.Compliance.RegisterRow.LastMonthlyReceipt, new { date = day(monthly) }) : null,
            register.LastYearlyReceipt is { } yearly ? T(TextKeys.Keys.Compliance.RegisterRow.LastYearlyReceipt, new { date = day(yearly) }) : null,
        }.Where(part => part is not null));
        ShowExport = showExports && register.ExportPath is not null;
        ExportText = register.Country == FiscalCountry.DE ? T(TextKeys.Keys.Register.ComplianceRow.ExportText) : T(TextKeys.Keys.Register.ComplianceRow.ExportText2);
        ShowTse = showExports && register.Country == FiscalCountry.DE;
    }

    public Guid RegisterId => _register.RegisterId;

    public string Title { get; }

    public string Details { get; }

    public IReadOnlyList<string> Duties => _register.Duties;

    public bool ShowExport { get; }

    public string ExportText { get; }

    public bool ShowTse { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RequestTseCommand))]
    public partial IReadOnlyList<TseExportRow> TseExports { get; private set; } = [];

    public void SetExports(IReadOnlyList<TseExportDto> exports) => TseExports = [.. exports.Select(e => new TseExportRow(e, _save, Translator))];

    [RelayCommand]
    private Task ExportAsync()
    {
        var isGerman = _register.Country == FiscalCountry.DE;
        return _save(_register.ExportPath!.TrimStart('/'), isGerman ? $"dsfinv-k-{_register.Code}.zip" : $"dep-{_register.Code}.json", isGerman ? T(TextKeys.Keys.Compliance.RegisterRow.ZipType) : T(TextKeys.Keys.Compliance.RegisterRow.JsonType), isGerman ? "*.zip" : "*.json");
    }

    [RelayCommand(CanExecute = nameof(CanRequestTse))]
    private Task RequestTseAsync() => _requestTse(this);

    private bool CanRequestTse() => !TseExports.Any(e => e.IsPending);
}

/// <summary>Ein angeforderter TSE-Export mit Stand und, wenn fertig, seiner Datei.</summary>
public sealed partial class TseExportRow(TseExportDto export, Func<string, string, string, string, Task> save, ITranslator? translator = null) : ViewModelBase
{
    public string Text { get; } = TextOf(export, translator ?? Translations.German);

    public bool IsPending => export.Status == TseExportStatus.Pending;

    public bool IsDone => export.Status == TseExportStatus.Done;

    public string SaveText { get; } = (translator ?? Translations.German).Translate(TextKeys.Keys.Compliance.TseExport.Save, new { file = export.FileName ?? "" });

    [RelayCommand]
    private Task SaveAsync() => save($"api/pos/tse-exports/{export.Id}/file", export.FileName ?? "tse-export.tar", (translator ?? Translations.German).Translate(TextKeys.Keys.Compliance.TseExport.FileType), "*.tar");

    private static string TextOf(TseExportDto export, ITranslator translator)
    {
        var (from, until, status) = (StockFormat.Date(export.From), StockFormat.Date(export.Until), StatusText(export.Status, translator));
        return export.Error is { } error
            ? translator.Translate(TextKeys.Keys.Compliance.TseExport.TextWithError, new { from, until, status, error })
            : translator.Translate(TextKeys.Keys.Compliance.TseExport.Text, new { from, until, status });
    }

    private static string StatusText(TseExportStatus status, ITranslator translator) => translator.Translate(status switch
    {
        TseExportStatus.Pending => TextKeys.Keys.Compliance.TseExport.Status.Pending,
        TseExportStatus.Done => TextKeys.Keys.Compliance.TseExport.Status.Done,
        _ => TextKeys.Keys.Compliance.TseExport.Status.Failed,
    });
}
