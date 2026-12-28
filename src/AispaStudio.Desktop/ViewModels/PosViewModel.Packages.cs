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
    [NotifyPropertyChangedFor(nameof(PackagePriceHint))]
    public partial string PackageUnits { get; set; } = "10";

    /// <summary>Paketpreis; leer heißt Einzelpreis mal Anzahl.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PackagePriceHint))]
    public partial string PackagePrice { get; set; } = "";

    /// <summary>Liegt der Paketpreis unter dem Normalpreis (Einzelpreis am Standort der Kasse mal Anzahl)? Nur ein Hinweis, der Verkauf geht ohne Freigabe weiter.</summary>
    public string? PackagePriceHint
    {
        get
        {
            if (VoucherTreatment is not { } treatment || ParsePackageUnits() is not { } units || Money.ParseInput(PackagePrice) is not { } price || price <= 0)
            {
                return null;
            }

            var single = treatment.LocationPrices?.FirstOrDefault(p => p.LocationId == Register?.LocationId)?.Price ?? treatment.Price;
            var normal = single * units;
            return price >= normal
                ? null
                : T(TextKeys.Keys.Pos.View.PackagePriceHint,
                    new { less = Format(normal - price), percent = Math.Floor((normal - price) / normal * 100), normal = Format(normal) });
        }
    }

    public ObservableCollection<PackageHint> PackageHints { get; } = [];

    public bool HasPackageHints => PackageHints.Count > 0;

    /// <summary>Paket für die gewählte Behandlung verkaufen; der Gast der Rechnung bekommt es beim Bezahlen.</summary>
    [RelayCommand]
    private async Task SellPackageAsync()
    {
        var parsedUnits = ParsePackageUnits();
        VoucherTreatmentError = VoucherTreatment is null ? T(TextKeys.Keys.Pos.View.VoucherTreatmentError) : null;
        PackageUnitsError = parsedUnits is not null ? null : T(TextKeys.Keys.Pos.View.PackageUnitsError);
        if (VoucherTreatmentError is not null || PackageUnitsError is not null)
        {
            FocusTarget = VoucherTreatmentError is not null ? VoucherTreatmentField : PackageUnitsField;
            return;
        }

        var (treatment, units) = (VoucherTreatment!, parsedUnits!.Value);

        decimal? price = null;
        if (PackagePrice.Trim().Length > 0)
        {
            if (Money.ParseInput(PackagePrice) is not { } p || p <= 0)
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

        var entry = Entry($"package:{treatment.Id}:{units}", T(TextKeys.Keys.Pos.View.MissedBar.Package, new { treatment = treatment.Name }));
        if (await AddToBillAsync(() => AddLineAsync(line), entry).ConfigureAwait(true))
        {
            VoucherTreatment = null;
            PackagePrice = "";
        }
    }

    private int? ParsePackageUnits() =>
        int.TryParse(PackageUnits.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var units) && units is >= 2 and <= 50 ? units : null;

    partial void OnVoucherTreatmentChanged(TreatmentDto? value) => VoucherTreatmentError = null;

    partial void OnBillChanged(BillDto? value)
    {
        // Jede Änderung an der Rechnung (auch die Wahl aus der aufgeklappten Liste) zeigt wieder die Rechnung statt der Liste (T-506).
        IsDayListOpen = false;
        // Der Knopf der offenen Zahlungen hängt an der gezeigten Rechnung.
        ShowPayments();
        if (value is not null)
        {
            // Nach einem Storno ist kein Beleg mehr da, der mit der nächsten Rechnung zuginge.
            EndPaidSale();
        }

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
                    new { name, left = package.UnitsLeft, units = package.Units, until = package.ValidUntil is { } end ? DisplayFormats.Current.Date(end) : "" }),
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
