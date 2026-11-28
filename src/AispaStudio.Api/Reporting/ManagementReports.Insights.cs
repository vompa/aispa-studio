using AispaStudio.Contracts;

namespace AispaStudio.Api.Reporting;

/// <summary>„Das fällt auf“ im Management-Bericht: feste Grenzwerte, höchstens fünf Funde, die schwerste Auffälligkeit zuerst (Beschluss 0107).</summary>
internal sealed partial class ManagementReports
{
    /// <summary>Höchstens so viele Auffälligkeiten stehen im Bericht.</summary>
    private const int MaxInsights = 5;

    /// <summary>Umsatz ohne Gutscheinverkauf (netto): Rückgang gegenüber dem Vergleichszeitraum in Prozent, ab dem der Fund entsteht.</summary>
    private const decimal RevenueDropPercent = 10m;

    private const decimal NoShowRatePercent = 5m;

    /// <summary>Storno-Quote ohne Absagen durch den Betrieb, ab der der Fund entsteht.</summary>
    private const decimal CancellationRatePercent = 10m;

    /// <summary>Deckungsbeitrag in Prozent: darunter entsteht ein Fund.</summary>
    private const decimal MarginRateFloorPercent = 30m;

    /// <summary>Deckungsbeitrag: so viele Prozentpunkte unter dem Vergleichszeitraum ergeben einen Fund.</summary>
    private const decimal MarginDropPoints = 3m;

    private const decimal StaffUtilizationFloorPercent = 55m;
    private const decimal StaffUtilizationCeilingPercent = 90m;
    private const decimal RoomUtilizationFloorPercent = 35m;

    /// <summary>Eine Person liegt auffällig, wenn ihre Auslastung um mehr als so viele Punkte unter dem gewichteten Mittel liegt.</summary>
    private const decimal EmployeeGapPoints = 20m;

    /// <summary>Personen mit weniger Dienststunden im Zeitraum bleiben außen vor: ihre Auslastung sagt zu wenig.</summary>
    private const decimal EmployeeMinShiftHours = 20m;

    private const int MaxEmployeeInsights = 2;
    private const int MaxTreatmentInsights = 2;

    /// <summary>
    /// Die Werte, aus denen die Auffälligkeiten entstehen: schlichte Zahlen ohne Datenbank, ohne Vergleichswerte anderer Spas.
    /// <c>MarginRate</c> ist leer, wenn keine Termine mit Vollkosten vorliegen.
    /// </summary>
    internal sealed record InsightFacts
    {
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

        var drop = f.ServiceNetPrevious > 0 ? (f.ServiceNetPrevious - f.ServiceNet) * 100 / f.ServiceNetPrevious : 0;
        if (!f.ComparisonIncomplete && f.ServiceNetPrevious > 0 && drop >= RevenueDropPercent)
        {
            yield return new("serviceRevenueDrop",
                $"Umsatz ohne Gutscheinverkauf {Number(drop, "0")} % unter dem Vergleichszeitraum (Grenzwert {Number(RevenueDropPercent, "0")} %).",
                ReportSections.Revenue, true);
        }

        var noShowRate = InsightRate(f.NoShows, f.AllAppointments);
        if (noShowRate >= NoShowRatePercent)
        {
            yield return new("noShowRate", $"No-Show-Quote {Number(noShowRate, "0.0")} %, über dem Grenzwert von {Number(NoShowRatePercent, "0")} %.", ReportSections.Losses, false);
        }

        var cancellationRate = InsightRate(f.Cancellations - f.CancelledByBusiness, f.AllAppointments);
        if (cancellationRate >= CancellationRatePercent)
        {
            yield return new("cancellationRate",
                $"Storno-Quote ohne Absagen durch den Betrieb {Number(cancellationRate, "0.0")} %, über dem Grenzwert von {Number(CancellationRatePercent, "0")} %.", ReportSections.Losses, false);
        }

        if (MarginInsight(f) is { } margin)
        {
            yield return margin;
        }

        if (f.StaffUtilization is > 0 and < StaffUtilizationFloorPercent)
        {
            yield return new("staffUtilizationLow",
                $"Auslastung Personal {Number(f.StaffUtilization, "0")} %, unter dem Grenzwert von {Number(StaffUtilizationFloorPercent, "0")} %.", ReportSections.Utilization, false);
        }
        else if (f.StaffUtilization > StaffUtilizationCeilingPercent)
        {
            yield return new("staffUtilizationHigh",
                $"Auslastung Personal {Number(f.StaffUtilization, "0")} % über dem Grenzwert von {Number(StaffUtilizationCeilingPercent, "0")} %.", ReportSections.Utilization, false);
        }

        if (f.RoomUtilization is > 0 and < RoomUtilizationFloorPercent)
        {
            yield return new("roomUtilization",
                $"Auslastung Räume {Number(f.RoomUtilization, "0")} %, unter dem Grenzwert von {Number(RoomUtilizationFloorPercent, "0")} %.", ReportSections.Utilization, false);
        }

        if (f.CashDifference >= CashDifferenceThreshold)
        {
            yield return new("cashDifference",
                $"Kassendifferenzen zusammen {Number(f.CashDifference, "0.00")} €, über dem Grenzwert von {Number(CashDifferenceThreshold, "0.00")} €.", ReportSections.Revenue, true);
        }

        if (f.UncashedAppointments > 0)
        {
            yield return new("uncashed",
                f.UncashedAppointments == 1 ? "1 Termin noch nicht kassiert." : $"{f.UncashedAppointments} Termine noch nicht kassiert.", ReportSections.Revenue, false);
        }

        foreach (var insight in EmployeeInsights(f.Employees))
        {
            yield return insight;
        }

        foreach (var treatment in f.Treatments.Where(t => t.MarginPerAppointment < 0)
            .OrderBy(t => t.MarginPerAppointment).ThenBy(t => t.Name, StringComparer.CurrentCulture).Take(MaxTreatmentInsights))
        {
            yield return new($"treatmentMargin:{treatment.TreatmentId}",
                $"{treatment.Name}: Verlust von {Number(-treatment.MarginPerAppointment!.Value, "0.00")} € je Termin (Vollkosten).", ReportSections.Revenue, true);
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

        var below = rate < MarginRateFloorPercent;
        var points = !f.ComparisonIncomplete && f.MarginRatePrevious is { } previous ? previous - rate : 0;
        var dropped = points >= MarginDropPoints;
        if (!below && !dropped)
        {
            return null;
        }

        var text = $"Deckungsbeitrag {rate.ToString("0.0", German)} %";
        if (below)
        {
            text += $", unter dem Grenzwert von {MarginRateFloorPercent.ToString("0", German)} %";
        }

        if (dropped)
        {
            text += $"{(below ? "; " : ", ")}{points.ToString("0.0", German)} Prozentpunkte unter dem Vergleichszeitraum (Grenzwert {MarginDropPoints.ToString("0", German)} Prozentpunkte)";
        }

        return new("margin", text + ".", ReportSections.Revenue, true);
    }

    /// <summary>Personen mit genug Dienststunden, die mehr als <see cref="EmployeeGapPoints"/> Punkte unter dem gewichteten Mittel liegen; die schwächste zuerst.</summary>
    private static IEnumerable<ReportInsight> EmployeeInsights(IReadOnlyList<EmployeeKpi> employees)
    {
        var rostered = employees.Where(e => e.ShiftHours > 0).ToList();
        if (rostered.Count == 0)
        {
            yield break;
        }

        var mean = rostered.Sum(e => e.TreatmentHours) * 100 / rostered.Sum(e => e.ShiftHours);
        var weak = rostered.Where(e => e.ShiftHours >= EmployeeMinShiftHours)
            .Select(e => (Employee: e, Rate: e.TreatmentHours * 100 / e.ShiftHours))
            .Where(e => mean - e.Rate > EmployeeGapPoints)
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
