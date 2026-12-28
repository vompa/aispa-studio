using AispaStudio.Api.Documents;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Reporting;

/// <summary>„Das fällt auf“ im Management-Bericht: Grenzwerte je Standort (<see cref="InsightThresholdsDto"/>), höchstens fünf Funde, die schwerste Auffälligkeit zuerst (Beschluss 0107).</summary>
internal sealed partial class ManagementReports
{
    /// <summary>Höchstens so viele Auffälligkeiten stehen im Bericht.</summary>
    private const int MaxInsights = 5;

    private const int MaxEmployeeInsights = 2;
    private const int MaxTreatmentInsights = 2;

    private const string MarginInsightKey = "margin";
    private const string TreatmentMarginPrefix = "treatmentMargin:";

    /// <summary>Auffälligkeiten aus den Vollkosten; sie fehlen ohne <see cref="MaySeeFullCosts"/>.</summary>
    private static bool IsFullCostInsight(string key) => key == MarginInsightKey || key.StartsWith(TreatmentMarginPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Die Werte, aus denen die Auffälligkeiten entstehen: schlichte Zahlen ohne Datenbank, ohne Vergleichswerte anderer Spas.
    /// <c>MarginRate</c> ist leer, wenn keine Termine mit Vollkosten vorliegen.
    /// </summary>
    internal sealed record InsightFacts
    {
        public string Currency { get; init; } = "EUR";
        public InsightThresholdsDto Thresholds { get; init; } = InsightThresholdsDto.Default;
        public int AllAppointments { get; init; }
        public int NoShows { get; init; }
        public int Cancellations { get; init; }
        public int CancelledByBusiness { get; init; }
        public decimal StaffUtilization { get; init; }
        public decimal RoomUtilization { get; init; }
        public decimal ServiceNet { get; init; }
        public decimal ServiceNetPrevious { get; init; }
        public bool ComparisonIncomplete { get; init; }
        public decimal? MarginRate { get; init; }
        public decimal? MarginRatePrevious { get; init; }
        public int UncashedAppointments { get; init; }
        public decimal CashDifference { get; init; }
        public bool PracticeRegister { get; init; }
        public IReadOnlyList<EmployeeKpi> Employees { get; init; } = [];
        public IReadOnlyList<TreatmentKpi> Treatments { get; init; } = [];
    }

    /// <summary>Die Auffälligkeiten in fester Rangfolge (Schwere); die ersten <see cref="MaxInsights"/> Treffer bleiben.</summary>
    internal static List<ReportInsight> Insights(InsightFacts facts) =>
        [.. InsightCandidates(facts).Take(MaxInsights)];

    private static IEnumerable<ReportInsight> InsightCandidates(InsightFacts f)
    {
        static string Number(decimal value, string format) => value.ToString(format, German);

        var t = f.Thresholds;
        var drop = f.ServiceNetPrevious > 0 ? (f.ServiceNetPrevious - f.ServiceNet) * 100 / f.ServiceNetPrevious : 0;
        if (!f.ComparisonIncomplete && f.ServiceNetPrevious > 0 && drop >= t.RevenueDropPercent)
        {
            yield return new("serviceRevenueDrop",
                $"Umsatz ohne Gutscheinverkauf {Number(drop, "0")} % unter dem Vergleichszeitraum (Grenzwert: ab {t.RevenueDropPercent} %).",
                ReportSections.Revenue, true);
        }

        var noShowRate = InsightRate(f.NoShows, f.AllAppointments);
        if (noShowRate >= t.NoShowRatePercent)
        {
            yield return new("noShowRate", $"No-Show-Quote {Number(noShowRate, "0.0")} % (Grenzwert: ab {t.NoShowRatePercent} %).", ReportSections.Losses, false);
        }

        var cancellationRate = InsightRate(f.Cancellations - f.CancelledByBusiness, f.AllAppointments);
        if (cancellationRate >= t.CancellationRatePercent)
        {
            yield return new("cancellationRate",
                $"Storno-Quote ohne Absagen durch den Betrieb {Number(cancellationRate, "0.0")} % (Grenzwert: ab {t.CancellationRatePercent} %).", ReportSections.Losses, false);
        }

        if (MarginInsight(f) is { } margin)
        {
            yield return margin;
        }

        if (f.StaffUtilization > 0 && f.StaffUtilization < t.StaffUtilizationFloorPercent)
        {
            yield return new("staffUtilizationLow",
                $"Auslastung Personal {Number(f.StaffUtilization, "0")} % (Grenzwert: unter {t.StaffUtilizationFloorPercent} %).", ReportSections.Utilization, false);
        }
        else if (f.StaffUtilization > t.StaffUtilizationCeilingPercent)
        {
            yield return new("staffUtilizationHigh",
                $"Auslastung Personal {Number(f.StaffUtilization, "0")} % (Grenzwert: über {t.StaffUtilizationCeilingPercent} %).", ReportSections.Utilization, false);
        }

        if (f.RoomUtilization > 0 && f.RoomUtilization < t.RoomUtilizationFloorPercent)
        {
            yield return new("roomUtilization",
                $"Auslastung Räume {Number(f.RoomUtilization, "0")} % (Grenzwert: unter {t.RoomUtilizationFloorPercent} %).", ReportSections.Utilization, false);
        }

        if (f.CashDifference >= CashDifferenceThreshold)
        {
            yield return new("cashDifference",
                $"Kassendifferenzen zusammen {DocumentBuilder.Amount(f.CashDifference, f.Currency)} (Grenzwert: ab {DocumentBuilder.Amount(CashDifferenceThreshold, f.Currency)}).", ReportSections.Revenue, true);
        }

        if (f.UncashedAppointments > 0)
        {
            yield return new("uncashed",
                f.UncashedAppointments == 1 ? "1 Termin noch nicht kassiert." : $"{f.UncashedAppointments} Termine noch nicht kassiert.", ReportSections.Revenue, false);
        }

        foreach (var insight in EmployeeInsights(f.Employees, t))
        {
            yield return insight;
        }

        foreach (var treatment in f.Treatments.Where(t => t.MarginPerAppointment < 0)
            .OrderBy(t => t.MarginPerAppointment).ThenBy(t => t.Name, StringComparer.CurrentCulture).Take(MaxTreatmentInsights))
        {
            yield return new($"{TreatmentMarginPrefix}{treatment.TreatmentId}",
                $"{treatment.Name}: Verlust von {DocumentBuilder.Amount(-treatment.MarginPerAppointment!.Value, f.Currency)} je Termin (Vollkosten).", ReportSections.Revenue, true);
        }

        if (f.PracticeRegister)
        {
            yield return new("practiceRegister", "Zeitraum und Vergleichszeitraum enthalten Umsätze von Übungskassen.", ReportSections.Revenue, false);
        }
    }

    private static decimal InsightRate(int part, int total) => total <= 0 ? 0 : Math.Round(part * 100m / total, 1);

    private static ReportInsight? MarginInsight(InsightFacts f)
    {
        if (f.MarginRate is not { } rate)
        {
            return null;
        }

        var t = f.Thresholds;
        var below = rate < t.MarginRateFloorPercent;
        var points = !f.ComparisonIncomplete && f.MarginRatePrevious is { } previous ? previous - rate : 0;
        var dropped = points >= t.MarginDropPoints;
        if (!below && !dropped)
        {
            return null;
        }

        var text = $"Deckungsbeitrag {rate.ToString("0.0", German)} %";
        if (below)
        {
            text += $" (Grenzwert: unter {t.MarginRateFloorPercent} %)";
        }

        if (dropped)
        {
            text += $", {points.ToString("0.0", German)} Prozentpunkte unter dem Vergleichszeitraum (Grenzwert: ab {t.MarginDropPoints} Prozentpunkte)";
        }

        return new(MarginInsightKey, text + ".", ReportSections.Revenue, true);
    }

    /// <summary>
    /// Personen mit genug Dienststunden (weniger sagen zu wenig), deren Auslastung mehr als den eingestellten Abstand unter dem gewichteten Mittel liegt; die schwächste zuerst.
    /// </summary>
    private static IEnumerable<ReportInsight> EmployeeInsights(IReadOnlyList<EmployeeKpi> employees, InsightThresholdsDto thresholds)
    {
        var rostered = employees.Where(e => e.ShiftHours > 0).ToList();
        if (rostered.Count == 0)
        {
            yield break;
        }

        var mean = rostered.Sum(e => e.TreatmentHours) * 100 / rostered.Sum(e => e.ShiftHours);
        var weak = rostered.Where(e => e.ShiftHours >= thresholds.EmployeeMinShiftHours)
            .Select(e => (Employee: e, Rate: e.TreatmentHours * 100 / e.ShiftHours))
            .Where(e => mean - e.Rate > thresholds.EmployeeGapPoints)
            .OrderBy(e => e.Rate).ThenBy(e => e.Employee.Name, StringComparer.CurrentCulture)
            .Take(MaxEmployeeInsights);
        foreach (var (employee, rate) in weak)
        {
            yield return new($"employeeUtilization:{employee.EmployeeId}",
                $"{employee.Name} zu {rate.ToString("0", German)} % ausgelastet, {(mean - rate).ToString("0", German)} Punkte unter dem Mittel von {mean.ToString("0", German)} %.",
                ReportSections.Staff, false);
        }
    }
}
