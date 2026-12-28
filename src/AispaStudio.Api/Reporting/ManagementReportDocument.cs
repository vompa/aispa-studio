using System.Globalization;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Exports;
using AispaStudio.Api.System;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Reporting;

/// <summary>Ein Textblock des Berichts: Überschrift, Zeilen und, bei KI-Text, der Hinweis, der daneben stehen muss.</summary>
internal sealed record ReportTextBlock(string Heading, IReadOnlyList<string> Lines, string? AiNotice = null);

/// <summary>
/// Inhalt des Management-Berichts als Dokument, einmal gebaut und von allen Ausgaben (Excel-Arbeitsmappe, PDF, Word) nur gelesen; keine Ausgabe rechnet selbst.
/// <c>Facts</c> ist der Kopfblock (Betrieb, Standort, Zeitraum, Vergleich, Erstellt), <c>Sections</c> die Tabellen in der Reihenfolge des Berichts
/// (Blattname = Überschrift), <c>Texts</c> die Hinweise (Warnungen, Vergleich mit anderen Spas, KI-Auswertung mit Hinweis).
/// Geldbeträge fehlen schon im <see cref="ManagementReportDto"/> ohne „Berichte mit Beträgen“; dann fehlen hier auch die Spalten und Tabellen, die nur Beträge zeigen.
/// </summary>
internal sealed record ManagementReportDocument(
    DocumentHeader Header,
    string Title,
    string Period,
    string Comparison,
    IReadOnlyList<KeyValuePair<string, string>> Facts,
    IReadOnlyList<ExportTable> Sections,
    IReadOnlyList<ReportTextBlock> Texts,
    string Currency)
{
    public const string OverviewName = "Übersicht";
    public const string GuestsName = "Gäste";
    public const string NotesName = "Hinweise";
    public const string AlertsName = "Warnungen";
    public const string InsightsName = "Das fällt auf";
    public const string ComparisonNoteName = "Hinweis zum Vergleich";
    private const string ComparisonAlertStart = "Vergleich reicht vor den Beginn";
    public const string LaborCostsName = "Lohnkosten";
    public const string OpenVouchersName = "Offene Gutscheine";
    public const string LateCancellationsName = "Stornos unter 24 Stunden";
    public const string SickLeaveName = "Krankenstand";
    public const string TaxByRateName = "Umsatzsteuer je Satz";
    public const string NotTaxableName = "Nicht steuerbar";
    public const string CashDifferencesName = "Kassendifferenz je Tag";
    public const string LossesByEmployeeName = "No-Shows, Stornos je Person";
    public const string LossesByTreatmentName = "No-Shows, Stornos je Behandlung";
    public const string RoomLoadAheadName = "Räume, nächste 14 Tage";
    public const string LostGuestsName = "Gäste mit No-Show oder Storno";
    public const string GuestsWithoutFollowUpName = "Gäste ohne Folgetermin";

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-AT");

    /// <param name="guests">Gästenamen (beste und abwandernde Gäste) nur mit dem Recht der Kundenliste; sonst fehlt das Blatt.</param>
    /// <param name="benchmark">Vergleich mit anderen Spas; null ohne eingeschaltetes Modul oder wenn die Ausgabe ihn nicht verlangt.</param>
    /// <param name="aiSummary">KI-Auswertung, wenn gewählt und vorhanden; steht nur mit <paramref name="aiNotice"/> im Dokument.</param>
    /// <param name="analysis">Die übernommene KI-Auswertung („Mit KI auswerten“, T-096 E2) mit Hinweis, wenn die Person sie in den Bericht übernommen hat.</param>
    /// <param name="dashboard">Ausgabe aus der Maske: dazu „Das fällt auf“ (statt der Warnungen), die Ausfall-Tabellen je Person und Behandlung, die Raumauslastung der nächsten 14 Tage und, mit <paramref name="guests"/>, die Gästetabellen. Die Mail lässt es aus.</param>
    public static ManagementReportDocument Build(ManagementReportDto report, DocumentHeader header, string compare, bool guests,
        BenchmarkReport? benchmark = null, string? aiSummary = null, string? aiNotice = null, ReportTextBlock? analysis = null,
        bool dashboard = false)
    {
        var amounts = !report.AmountsHidden;
        var compareLabel = compare switch
        {
            ManagementReports.CompareModes.Month => "Vormonat",
            ManagementReports.CompareModes.Year => "Vorjahr",
            _ => "Vorperiode",
        };
        var period = $"{Day(report.From)} bis {Day(report.Until)}";
        var comparison = report.CompareFrom is { } cf && report.CompareUntil is { } cu ? $"{compareLabel} {Day(cf)} bis {Day(cu)}" : compareLabel;
        var facts = new List<KeyValuePair<string, string>>
        {
            new("Betrieb", header.SpaName),
            new("Standort", header.LocationLines.Count > 0 ? header.LocationLines[0] : ""),
            new("Zeitraum", period),
            new("Vergleich", comparison),
            new("Erstellt am", DocumentBuilder.DateTime(header.CreatedAt, header.Zone)),
            new("Erstellt von", header.CreatedBy ?? "–"),
        };

        var sections = new List<ExportTable> { Overview(report, compareLabel), Trend(report, amounts) };
        if (amounts)
        {
            sections.Add(new ExportTable("Erlöskonten",
                [new("Erlöskonto", ColumnKind.Text), new("Kostenstelle", ColumnKind.Text), new("Umsatz brutto", ColumnKind.Money, ColumnHint.Bar), new("Umsatz netto", ColumnKind.Money)],
                [.. report.RevenueByAccount.Select(r => new object?[] { r.Label, r.CostCenter, r.Gross, r.Net })]));
            sections.Add(new ExportTable("Zahlungsarten",
                [new("Zahlungsart", ColumnKind.Text), new("Umsatz", ColumnKind.Money, ColumnHint.Bar)],
                [.. report.RevenueByPayment.Select(r => new object?[] { r.Label, r.Gross })]));
        }

        sections.Add(Employees(report, amounts));
        sections.Add(Treatments(report, amounts));
        sections.Add(Promotions(report, amounts));
        sections.Add(new ExportTable("Räume",
            [new("Raum", ColumnKind.Text), new("Auslastung", ColumnKind.Percent, ColumnHint.Bar), new("Termine", ColumnKind.Number)],
            [.. (report.Rooms ?? []).Select(r => new object?[] { r.Name, (decimal)r.Utilization, r.Appointments })]));
        sections.Add(new ExportTable("Wochentage",
            [new("Wochentag", ColumnKind.Text), new("Vormittag", ColumnKind.Percent), new("Mittag", ColumnKind.Percent), new("Nachmittag", ColumnKind.Percent), new("Abend", ColumnKind.Percent)],
            [.. (report.LoadByWeekday ?? []).Select(w => new object?[] { German.DateTimeFormat.GetDayName(w.Day), w.Morning, w.Midday, w.Afternoon, w.Evening })]));
        sections.Add(new ExportTable("Kanäle",
            [new("Kanal", ColumnKind.Text), new("Termine", ColumnKind.Number, ColumnHint.Bar)],
            [.. (report.Channels ?? []).Select(c => new object?[] { c.Label, c.Appointments })]));
        sections.Add(Forecast(report, amounts));
        if (guests)
        {
            sections.Add(Guests(report, amounts));
        }

        if (dashboard)
        {
            sections.AddRange(DashboardSections(report, amounts, guests));
        }

        if (benchmark is { Metrics.Count: > 0 })
        {
            sections.Add(new ExportTable("Vergleich mit Spas",
                [new("Kennzahl", ColumnKind.Text), new("Eigener Wert", ColumnKind.Number), new("Unteres Viertel", ColumnKind.Number), new("Mitte", ColumnKind.Number),
                    new("Oberes Viertel", ColumnKind.Number), new("Einheit", ColumnKind.Text)],
                [.. benchmark.Metrics.Select(m => new object?[] { m.Label, Typed(m.Own, m.Unit), Typed(m.P25, m.Unit), Typed(m.Median, m.Unit), Typed(m.P75, m.Unit), UnitText(m.Unit, report.Currency) })]));
        }

        var texts = new List<ReportTextBlock>();
        var insights = dashboard ? report.Insights ?? [] : [];
        if (insights.Count > 0)
        {
            texts.Add(new ReportTextBlock(InsightsName, [.. insights.Select(i => i.Text)]));
        }

        if (report.Alerts.Count > 0 && insights.Count == 0)
        {
            texts.Add(new ReportTextBlock(AlertsName, report.Alerts));
        }

        if (dashboard && report.ComparisonIncomplete && report.Alerts.Where(alert => alert.StartsWith(ComparisonAlertStart, StringComparison.Ordinal)).ToList() is { Count: > 0 } comparisonLines)
        {
            texts.Add(new ReportTextBlock(ComparisonNoteName, comparisonLines));
        }

        if (benchmark is not null)
        {
            texts.Add(new ReportTextBlock($"Vergleich mit anderen Spas: {benchmark.PeerGroup}", benchmark.Notes));
        }

        if (!string.IsNullOrWhiteSpace(aiSummary) && !string.IsNullOrWhiteSpace(aiNotice))
        {
            texts.Add(new ReportTextBlock("KI-Auswertung", [aiSummary], aiNotice));
        }

        if (analysis is { AiNotice: not null })
        {
            texts.Add(analysis);
        }

        return new ManagementReportDocument(header, "Management-Bericht", period, comparison, facts, sections, texts, report.Currency);
    }

    /// <summary>
    /// Die Abschnitte in der Reihenfolge von PDF und Word: die langen Listen je Gast und Gutschein stehen am Ende (T-254, B2). Die Arbeitsmappe behält <see cref="Sections"/>.
    /// </summary>
    public IEnumerable<ExportTable> PrintSections() =>
        Sections.OrderBy(s => s.Name is GuestsName or OpenVouchersName or LostGuestsName or GuestsWithoutFollowUpName);

    /// <summary>Die Hinweise als Tabelle (Art, Text) für die Arbeitsmappe; der KI-Hinweis steht als eigene Zeile direkt unter dem KI-Text.</summary>
    public ExportTable NotesTable() => new(NotesName,
        [new("Art", ColumnKind.Text), new("Text", ColumnKind.Text)],
        [.. Texts.SelectMany(t => t.Lines.Select(line => new object?[] { t.Heading, line })
            .Concat(t.AiNotice is { } notice ? [new object?[] { t.Heading, notice }] : []))]);

    /// <summary>
    /// Kennzahlen: die ersten vier Spalten wie der bisherige Export (Kennzahl, Wert, Vergleich, Einheit), dazu Veränderung absolut (bei Quoten in Prozentpunkten)
    /// und in Prozent (nur bei Werten, die keine Quoten sind, und nur mit einem Vergleichswert ungleich 0) und die Gruppe.
    /// </summary>
    private static ExportTable Overview(ManagementReportDto report, string compareLabel) => new(OverviewName,
        [
            new("Kennzahl", ColumnKind.Text), new("Wert", ColumnKind.Number), new(compareLabel, ColumnKind.Number), new("Einheit", ColumnKind.Text),
            new("Veränderung (bei % in Prozentpunkten)", ColumnKind.Number, ColumnHint.Change), new("Veränderung in %", ColumnKind.Percent), new("Gruppe", ColumnKind.Text),
        ],
        [.. report.Kpis.Select(k => new object?[]
        {
            k.LabelWithNote(), Typed(k.Value, k.Unit), Typed(k.Previous, k.Unit), UnitText(k.Unit, report.Currency),
            k.Previous is { } previous ? Typed(k.Value - previous, k.Unit == "%" ? "" : k.Unit) : null,
            k.Value is { } now && k.Previous is { } p && p != 0 && k.Unit != "%" ? Math.Round((now - p) / Math.Abs(p) * 100m, 1) : null,
            k.Group,
        })]);

    private static ExportTable Trend(ManagementReportDto report, bool amounts)
    {
        var columns = new List<ExportColumn> { new("Von", ColumnKind.Date), new("Bis", ColumnKind.Date) };
        if (amounts)
        {
            columns.Add(new("Umsatz netto ohne Gutscheinverkauf", ColumnKind.Money, ColumnHint.Bar));
        }

        columns.AddRange([new("Behandlungen", ColumnKind.Number), new("Auslastung Personal", ColumnKind.Percent, ColumnHint.Bar)]);
        return new ExportTable("Verlauf", columns, [.. (report.Trend ?? []).Select(t => Row(amounts,
            [t.From, t.Until], [t.RevenueNet], [t.Appointments, t.StaffUtilization]))]);
    }

    private static ExportTable Employees(ManagementReportDto report, bool amounts)
    {
        var columns = new List<ExportColumn>
        {
            new("Name", ColumnKind.Text), new("Dienststunden", ColumnKind.Number), new("Behandlungsstunden", ColumnKind.Number),
            new("Auslastung", ColumnKind.Percent, ColumnHint.Bar), new("Termine", ColumnKind.Number),
        };
        if (amounts)
        {
            columns.Add(new("Umsatz je Behandlungsstunde netto", ColumnKind.Money));
        }

        return new ExportTable("Personal", columns, [.. report.Employees.Select(e => Row(amounts,
            [e.Name, e.ShiftHours, e.TreatmentHours, (decimal)e.Utilization, e.Appointments], [e.RevenuePerHour], []))]);
    }

    private static ExportTable Treatments(ManagementReportDto report, bool amounts)
    {
        var columns = new List<ExportColumn> { new("Behandlung", ColumnKind.Text), new("Termine", ColumnKind.Number, amounts ? ColumnHint.None : ColumnHint.Bar) };
        // Ohne das Recht auf die Vollkosten fehlt auch der Deckungsbeitrag; dann entfällt die Spalte statt leer zu bleiben.
        var margins = amounts && (report.Kpis.Any(k => k.Key == "contributionMargin") || report.Treatments.Any(t => t.MarginPerAppointment is not null));
        if (amounts)
        {
            columns.Add(new("Umsatz netto", ColumnKind.Money, ColumnHint.Bar));
        }

        if (margins)
        {
            columns.Add(new("Marge je Termin", ColumnKind.Money));
        }

        return new ExportTable("Behandlungen", columns, [.. report.Treatments.Select(t => Row(amounts,
            [t.Name, t.Appointments], [t.NetRevenue], margins ? [t.MarginPerAppointment] : []))]);
    }

    private static ExportTable Promotions(ManagementReportDto report, bool amounts)
    {
        var columns = new List<ExportColumn> { new("Aktion", ColumnKind.Text), new("Positionen", ColumnKind.Number), new("Gäste", ColumnKind.Number), new("Davon neu", ColumnKind.Number) };
        if (amounts)
        {
            columns.AddRange([new("Rabatt", ColumnKind.Money), new("Umsatz brutto", ColumnKind.Money, ColumnHint.Bar)]);
        }

        return new ExportTable("Aktionen", columns, [.. (report.Promotions ?? []).Select(p => Row(amounts,
            [p.Name, p.Positions, p.Guests, p.NewGuests], [p.Discount, p.Revenue], []))]);
    }

    private static ExportTable Forecast(ManagementReportDto report, bool amounts)
    {
        var columns = new List<ExportColumn> { new("Von", ColumnKind.Date), new("Bis", ColumnKind.Date), new("Termine", ColumnKind.Number) };
        if (amounts)
        {
            columns.Add(new("Gebuchter Umsatz brutto", ColumnKind.Money, ColumnHint.Bar));
        }

        columns.Add(new("Gebuchte Auslastung Personal", ColumnKind.Percent, ColumnHint.Bar));
        return new ExportTable("Vorschau", columns, [.. (report.Forecast ?? []).Select(w => Row(amounts,
            [w.From, w.Until, w.Appointments], [w.BookedRevenue], [w.StaffUtilization]))]);
    }

    /// <summary>Beste und abwandernde Gäste in einer Tabelle, unterschieden in der ersten Spalte, damit der Autofilter beide trennt.</summary>
    private static ExportTable Guests(ManagementReportDto report, bool amounts)
    {
        var columns = new List<ExportColumn> { new("Liste", ColumnKind.Text), new("Name", ColumnKind.Text), new("Besuche", ColumnKind.Number), new("Letzter Besuch", ColumnKind.Date) };
        if (amounts)
        {
            columns.Add(new("Umsatz brutto", ColumnKind.Money, ColumnHint.Bar));
        }

        var top = (report.TopGuests ?? []).Select(g => Row(amounts, ["Beste Gäste", g.Name, g.Visits, g.LastVisit], [g.Spent], []));
        var lapsing = (report.LapsingGuests ?? []).Select(g => Row(amounts, ["Abwandernde Stammgäste", g.Name, g.Visits, g.LastVisit], [null], []));
        return new ExportTable(GuestsName, columns, [.. top, .. lapsing]);
    }

    /// <summary>Die Tabellen der Maske: Ausfälle je Person und Behandlung, Raumauslastung voraus, mit dem Recht der Kundenliste die Gäste.</summary>
    private static IEnumerable<ExportTable> DashboardSections(ManagementReportDto report, bool amounts, bool guests)
    {
        yield return Losses(LossesByEmployeeName, "Name", report.LossesByEmployee, amounts);
        yield return Losses(LossesByTreatmentName, "Behandlung", report.LossesByTreatment, amounts);
        if (report.LaborCosts is { Count: > 0 } wages)
        {
            yield return new ExportTable(LaborCostsName,
                [new("Name", ColumnKind.Text), new("Eingetragene Stunden", ColumnKind.Number), new("Arbeitgeberkosten je Stunde", ColumnKind.Money), new("Lohnkosten", ColumnKind.Money)],
                [.. wages.Select(w => new object?[] { w.Name, w.Hours, w.HourlyCost, w.Cost })]);
        }

        if (report.TaxByRate is { Count: > 0 } taxes)
        {
            yield return new ExportTable(TaxByRateName,
                [new("Steuersatz", ColumnKind.Percent), new("Netto", ColumnKind.Money), new("Umsatzsteuer", ColumnKind.Money), new("Brutto", ColumnKind.Money)],
                [.. taxes.Select(t => new object?[] { t.Percent, t.Net, t.Tax, t.Gross })]);
        }

        if (report.NotTaxable is { Count: > 0 } notTaxable)
        {
            yield return new ExportTable(NotTaxableName,
                [new("Art", ColumnKind.Text), new("Betrag", ColumnKind.Money)],
                [.. notTaxable.Select(n => new object?[] { n.Label, n.Amount })]);
        }

        if (report.CashDifferences is { Count: > 0 } differences)
        {
            yield return new ExportTable(CashDifferencesName,
                [new("Tag", ColumnKind.Date), new("Abschlüsse", ColumnKind.Number), new("Überschuss", ColumnKind.Money), new("Fehlbetrag", ColumnKind.Money), new("Saldo", ColumnKind.Money)],
                [.. differences.Select(d => new object?[] { d.Date, d.Closings, d.Surplus, d.Shortfall, d.Balance })]);
        }

        if (report.OpenVouchers is { Rows.Count: > 0 } open)
        {
            var rows = open.Rows.Select(v => new object?[] { v.MaskedCode, v.Kind, v.SoldOn, v.ValidUntil, v.Expired ? "abgelaufen" : "offen", v.UnitsLeft, Balance(v, report.Currency) }).ToList();
            if (open.Count > open.Rows.Count)
            {
                rows.Add([$"und {open.Count - open.Rows.Count} weitere", null, null, null, null, null, open.Balance - open.Rows.Sum(v => v.Balance)]);
            }

            if (open.Balance is null)
            {
                rows.Add(["Summe", MixedCurrencies.Hint, null, null, null, null, null]);
            }

            yield return new ExportTable(OpenVouchersName,
                [new("Code", ColumnKind.Text), new("Art", ColumnKind.Text), new("Verkauft am", ColumnKind.Date), new("Gültig bis", ColumnKind.Date), new("Status", ColumnKind.Text),
                    new("Offene Behandlungen", ColumnKind.Number), new("Restwert", ColumnKind.Money)],
                rows);
        }

        if (report.LateCancellations is { } notice && notice.Late + notice.Earlier + notice.AfterStart + notice.Unknown + notice.Automatic > 0)
        {
            yield return new ExportTable(LateCancellationsName,
                [new("Zeitpunkt der Absage", ColumnKind.Text), new("Termine", ColumnKind.Number)],
                [["Unter 24 Stunden vor Beginn", notice.Late], ["24 Stunden oder früher", notice.Earlier], ["Erst nach Beginn eingetragen", notice.AfterStart], ["Zeitpunkt unbekannt", notice.Unknown], ["Automatisch oder durch das Team freigegeben (kein Storno durch den Gast)", notice.Automatic]]);
        }

        if (report.SickLeave is { } sick)
        {
            yield return new ExportTable(SickLeaveName,
                [new("Zeitraum", ColumnKind.Text), new("Krankenstandstage aller Personen", ColumnKind.Number)],
                [["Im Zeitraum", sick.Days], ["Im Vergleichszeitraum", sick.PreviousDays]]);
        }

        yield return new ExportTable(RoomLoadAheadName,
            [new("Datum", ColumnKind.Date), new("Auslastung", ColumnKind.Percent, ColumnHint.Bar), new("Termine", ColumnKind.Number)],
            [.. (report.RoomLoadAhead ?? []).Select(r => new object?[] { r.Date, (decimal)r.Utilization, r.Appointments })]);
        if (!guests)
        {
            yield break;
        }

        yield return new ExportTable(LostGuestsName,
            [new("Datum", ColumnKind.Date), new("Name", ColumnKind.Text), new("Behandlung", ColumnKind.Text), new("Art", ColumnKind.Text)],
            [.. (report.LostGuests ?? []).Select(g => new object?[] { g.Date, g.Name, g.Treatment, g.NoShow ? "No-Show" : "Storno" })]);
        yield return new ExportTable(GuestsWithoutFollowUpName,
            [new("Name", ColumnKind.Text), new("Letzter Besuch", ColumnKind.Date), new("Behandlung", ColumnKind.Text)],
            [.. (report.GuestsWithoutFollowUp ?? []).Select(g => new object?[] { g.Name, g.LastVisit, g.Treatment })]);
    }

    private static ExportTable Losses(string name, string label, IReadOnlyList<LossBreakdown>? rows, bool amounts)
    {
        var columns = new List<ExportColumn>
        {
            new(label, ColumnKind.Text), new("No-Shows", ColumnKind.Number), new("Stornos durch Gäste", ColumnKind.Number), new("Absagen durch den Betrieb", ColumnKind.Number),
        };
        if (amounts)
        {
            columns.Add(new("Entgangener Umsatz", ColumnKind.Money));
        }

        return new ExportTable(name, columns, [.. (rows ?? []).Select(r => Row(amounts, [r.Name, r.NoShows, r.Cancellations, r.CancelledByBusiness], [r.LostRevenue], []))]);
    }

    /// <summary>Eine Zeile: Werte vor den Beträgen, die Beträge nur mit dem Recht „Berichte mit Beträgen“, Werte danach.</summary>
    private static object?[] Row(bool amounts, object?[] before, object?[] money, object?[] after) => [.. before, .. amounts ? money : [], .. after];

    /// <summary>Die Einheit „€“ steht für „Betrag“; in der Spalte Einheit erscheint sonst das Kürzel der Währung des Standorts.</summary>
    internal static string UnitText(string unit, string currency) => unit == "€" && currency != "EUR" ? currency : unit;

    /// <summary>Euro als Betrag, Prozent als Prozent, alles andere als Zahl; die Einheit kommt aus der Kennzahl.</summary>
    /// <summary>Restwert einer Zeile; in fremder Währung als Text mit ihrem Kürzel, weil die Spalte die Währung des Berichts trägt.</summary>
    private static object Balance(OpenVoucherRow voucher, string currency) =>
        voucher.Currency is null || voucher.Currency == currency ? voucher.Balance : $"{voucher.Currency} {DocumentBuilder.Money(voucher.Balance, voucher.Currency)}";

    private static object? Typed(decimal? value, string unit) => value is not { } number ? null : unit switch
    {
        "€" => new ExportCell(number, ColumnKind.Money),
        "%" => new ExportCell(number, ColumnKind.Percent),
        _ => number,
    };

    private static string Day(DateOnly date) => date.ToString("dd.MM.yyyy", German);
}

/// <summary>Was die Ausgaben des Berichts außer den Zahlen brauchen: Kopf des Dokuments und, wenn das Modul eingeschaltet ist, den Vergleich mit anderen Spas.</summary>
internal sealed class ManagementDocumentSources(DocumentHeaders headers, Benchmark benchmark, ModuleSwitches modules, TenantContext tenants, TenantLocks locks)
{
    public DocumentHeaders Headers => headers;

    /// <summary>Vergleich für denselben Zeitraum; null, wenn das Modul aus ist oder die Abo-Stufe es nicht enthält.</summary>
    public async Task<BenchmarkReport?> BenchmarkAsync(ManagementReportDto report, bool amounts, CancellationToken ct)
    {
        var plan = tenants.TenantId is { } tenantId ? await locks.PlanAsync(tenantId, ct) : (SubscriptionPlan?)null;
        return modules.IsOn(AppModule.Benchmark, plan) ? await benchmark.CompareAsync(report.LocationId, report.From, report.Until, amounts, ct) : null;
    }
}
