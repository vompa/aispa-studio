using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Gekauftes Paket des Gastes, das Termine auf dieser Rechnung abdecken kann.</summary>
public sealed record PackageHint(VoucherDto Voucher, string Text, string ButtonText, decimal Amount);

// ---------- Pakete (z. B. 10er-Block): verkaufen und beim Kassieren abziehen ----------
public partial class PosViewModel
{
    /// <summary>Zahl der Behandlungen im Paket.</summary>
    [ObservableProperty]
    public partial string PackageUnits { get; set; } = "10";

    /// <summary>Paketpreis; leer heißt Einzelpreis mal Anzahl.</summary>
    [ObservableProperty]
    public partial string PackagePrice { get; set; } = "";

    public ObservableCollection<PackageHint> PackageHints { get; } = [];

    public bool HasPackageHints => PackageHints.Count > 0;

    /// <summary>Paket für die gewählte Behandlung verkaufen; der Gast der Rechnung bekommt es beim Bezahlen.</summary>
    [RelayCommand]
    private async Task SellPackageAsync()
    {
        var unitsValid = int.TryParse(PackageUnits.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var units) && units is >= 2 and <= 50;
        VoucherTreatmentError = VoucherTreatment is null ? T(TextKeys.Keys.Pos.View.VoucherTreatmentError) : null;
        PackageUnitsError = unitsValid ? null : T(TextKeys.Keys.Pos.View.PackageUnitsError);
        if (VoucherTreatmentError is not null || PackageUnitsError is not null)
        {
            FocusTarget = VoucherTreatmentError is not null ? VoucherTreatmentField : PackageUnitsField;
            return;
        }

        var treatment = VoucherTreatment!;

        decimal? price = null;
        if (PackagePrice.Trim().Length > 0)
        {
            if (Money.Parse(PackagePrice) is not { } p || p <= 0)
            {
                Error = T(TextKeys.Keys.Pos.View.Error2);
                return;
            }

            price = p;
        }

        if (WithVoucherExpiry(new BillLineInput(BillLineKind.Voucher, null, null, 1, price, 0, null, null, null, VoucherKind.SinglePurpose, treatment.Id,
            Units: units)) is not { } line)
        {
            return;
        }

        await AddLineAsync(line).ConfigureAwait(true);
        if (Error is null)
        {
            VoucherTreatment = null;
            PackagePrice = "";
        }
    }

    partial void OnVoucherTreatmentChanged(TreatmentDto? value) => VoucherTreatmentError = null;

    partial void OnBillChanged(BillDto? value)
    {
        _ = LoadPackagesAsync(value);
        _ = LoadPromotionsAsync(value);
        _ = LoadRecommendationsAsync(value);
    }

    /// <summary>Pakete des Gastes, die zu Terminen auf der Rechnung passen; „Abziehen“ trägt sie als Gutschein-Zahlung ein.</summary>
    private async Task LoadPackagesAsync(BillDto? bill)
    {
        if (bill?.CustomerId is not { } customerId || !bill.Lines.Any(l => l.Kind == BillLineKind.Appointment && l.Amount > l.PaidAmount))
        {
            ShowPackages([]);
            return;
        }

        var result = await _api.GetAsync<List<VoucherDto>>($"api/pos/customers/{customerId}/packages").ConfigureAwait(true);
        if (Bill?.Id != bill.Id)
        {
            return;
        }

        var hints = new List<PackageHint>();
        foreach (var package in result.Value ?? [])
        {
            var lines = bill.Lines.Where(l => l.Kind == BillLineKind.Appointment && l.TreatmentId == package.TreatmentId && l.Amount > l.PaidAmount)
                .Take(package.UnitsLeft ?? 0).ToList();
            if (lines.Count == 0)
            {
                continue;
            }

            var name = Treatments.FirstOrDefault(t => t.Id == package.TreatmentId)?.Name ?? T(TextKeys.Keys.Pos.Packages.Treatment);
            hints.Add(new PackageHint(package,
                T(package.ValidUntil is null ? TextKeys.Keys.Pos.Offer.PackageOpen : TextKeys.Keys.Pos.Offer.PackageOpenUntil,
                    new { name, left = package.UnitsLeft, units = package.Units, until = $"{package.ValidUntil:dd.MM.yyyy}" }),
                T(TextKeys.Keys.Pos.Offer.Deduct, new { count = lines.Count }),
                lines.Sum(l => l.Amount - l.PaidAmount)));
        }

        ShowPackages(hints);
    }

    private void ShowPackages(List<PackageHint> hints)
    {
        PackageHints.Clear();
        foreach (var hint in hints)
        {
            PackageHints.Add(hint);
        }

        OnPropertyChanged(nameof(HasPackageHints));
    }

    /// <summary>Trägt das Paket als Gutschein-Zahlung über den Betrag der passenden Termine ein; der Server zieht je Termin eine Behandlung ab.</summary>
    [RelayCommand]
    private void UsePackage(PackageHint hint)
    {
        if (Payments.FirstOrDefault(p => p.IsVoucher) is not { } entry)
        {
            Error = T(TextKeys.Keys.Pos.View.Error3);
            return;
        }

        entry.VoucherCode = hint.Voucher.Code;
        entry.Amount = Money.Input(hint.Amount, Currency);
    }
}
