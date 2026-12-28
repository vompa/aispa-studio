using System.Globalization;
using System.Text.RegularExpressions;
using AispaStudio.Api.Stock;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Importing;

/// <summary>Der Anfangsbestand einer neuen Zeile, der als Wareneingang gebucht wird; <c>PlaceId</c> ist leer für das Hauptlager.</summary>
internal sealed record StockImportOpening(decimal Quantity, Guid? PlaceId, string? Batch, DateOnly? ExpiresOn);

/// <summary>
/// Eine geprüfte Zeile der Lagerartikel-Datei; <c>Input</c> ist bei „Invalid“ leer, <c>ExistingId</c> nur bei „Update“ und „Unchanged“,
/// <c>Opening</c> nur bei „New“ mit einem Anfangsbestand größer als 0.
/// </summary>
internal sealed record StockImportRow(StockImportLine Line, StockImportRowStatus Status, string? Code, string Name, StockItemInput? Input, Guid? ExistingId,
    IReadOnlyList<StockImportProblem> Problems, IReadOnlyList<string> Warnings, StockImportOpening? Opening = null);

/// <summary>Ergebnis der Analyse: <c>FileError</c> ist gesetzt, wenn die Datei als Ganzes nicht passt (Pflichtspalte fehlt); sonst Hinweise zur Datei und die Zeilen.</summary>
internal sealed record StockImportAnalysis(string? FileError, IReadOnlyList<string> FileWarnings, IReadOnlyList<StockImportRow> Rows);

/// <summary>Die Spalten der Datei: genau die Köpfe des Exports „Lagerartikel“.</summary>
internal static class StockImportColumns
{
    public const string Code = "Code";
    public const string Name = "Bezeichnung";
    public const string Unit = "Einheit";
    public const string UnitCost = "Einkaufspreis";
    public const string MinimumQuantity = "Mindestbestand";
    public const string Supplier = "Lieferant";
    public const string SupplierArticleNumber = "Lieferanten-Artikelnummer";
    public const string PackUnit = "Packung";
    public const string PackSize = "Menge je Packung";
    public const string CaseUnit = "Gebinde";
    public const string PacksPerCase = "Packungen je Gebinde";
    public const string TreatmentDose = "Menge je Behandlung";
    public const string ExpiryWarningDays = "Ablaufwarnung (Tage)";
    public const string OpeningQuantity = "Anfangsbestand";
    public const string Place = "Lagerort";
    public const string Batch = "Charge";
    public const string ExpiresOn = "Ablaufdatum";

    /// <summary>Kopf der Spalte <see cref="UnitCost"/> in Dateien aus früheren Exporten; der Import liest ihn weiter.</summary>
    private const string FormerUnitCost = "Einstandspreis";

    /// <summary>Werden gelesen, aber ignoriert: der Import legt nur Material an und deaktiviert nichts.</summary>
    public static readonly string[] Ignored = ["Aktiv", "Kassa-Artikel"];

    public static readonly string[] All =
    [
        Code, Name, Unit, UnitCost, MinimumQuantity, Supplier, SupplierArticleNumber, PackUnit, PackSize, CaseUnit, PacksPerCase, TreatmentDose, ExpiryWarningDays, OpeningQuantity, Place, Batch, ExpiresOn, .. Ignored,
    ];

    /// <summary>Der heutige Name eines Spaltenkopfs; ein früherer Name wird übersetzt, alles andere bleibt.</summary>
    public static string Current(string header) => header.Equals(FormerUnitCost, StringComparison.OrdinalIgnoreCase) ? UnitCost : header;

    /// <summary>Der Spaltenkopf zu einem Feld der Eingabe (Name wie in <see cref="StockItemInput"/>, klein beginnend).</summary>
    public static string ForField(string field) => field switch
    {
        "name" => Name,
        "unit" => Unit,
        "unitCost" => UnitCost,
        "minimumQuantity" => MinimumQuantity,
        "supplier" or "supplierId" => Supplier,
        "supplierArticleNumber" => SupplierArticleNumber,
        "packUnit" => PackUnit,
        "packSize" => PackSize,
        "caseUnit" => CaseUnit,
        "packsPerCase" => PacksPerCase,
        "treatmentDose" => TreatmentDose,
        "expiryWarningDays" => ExpiryWarningDays,
        "quantity" => OpeningQuantity,
        "storagePlaceId" => Place,
        "batch" => Batch,
        _ => Code,
    };
}

/// <summary>
/// Prüft die Zeilen einer Lagerartikel-Datei gegen den Bestand, ohne Datenbank und ohne etwas zu ändern. Schlüssel ist allein der Code:
/// bekannter Code ändert (nur nicht-leere Zellen überschreiben, leer heißt „unverändert“), unbekannter legt neu an, ohne Code legt neu an mit vergebenem Code
/// (außer es gibt schon ein Material mit gleicher Bezeichnung und Einheit). Die Prüfungen des Formulars folgen im Dienst <see cref="StockItemImport"/>.
/// </summary>
internal static partial class StockItemImportAnalyzer
{
    public const int MaxRows = 5_000;

    private static readonly string[] FormulaStarts = ["=", "+", "-", "@"];

    [GeneratedRegex(@"^[+-]?\d+(,\d+)?$")]
    private static partial Regex GermanNumber();

    /// <param name="places">Die Lagerorte des gewählten Standorts; <c>null</c>, wenn kein Standort gewählt ist (dann ist ein Anfangsbestand ein Fehler der Zeile).</param>
    /// <param name="primary">Die Preise der ersten Währung des Betriebs: Für sie gilt die Preisspalte.</param>
    public static StockImportAnalysis Analyze(StockImportSheet sheet, IReadOnlyList<StockItem> known, bool allowDuplicateNames, IReadOnlyList<StoragePlaceDto>? places = null,
        StockPriceBook? primary = null)
    {
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var warnings = new List<string>();
        for (var i = 0; i < sheet.Headers.Count; i++)
        {
            var header = StockImportColumns.Current(sheet.Headers[i].Trim());
            if (header.Length == 0)
            {
                continue;
            }

            if (!StockImportColumns.All.Contains(header, StringComparer.OrdinalIgnoreCase))
            {
                warnings.Add($"Die Spalte „{header}“ ist unbekannt und wird ignoriert.");
            }
            else if (!columns.TryAdd(header, i))
            {
                warnings.Add($"Die Spalte „{header}“ steht mehrmals in der Datei; nur die erste wird gelesen.");
            }
        }

        var missing = new[] { StockImportColumns.Name, StockImportColumns.Unit }.Where(c => !columns.ContainsKey(c)).ToList();
        if (missing.Count > 0)
        {
            return new StockImportAnalysis($"In der Datei fehlt die Spalte {string.Join(" und ", missing.Select(m => $"„{m}“"))}. Die Köpfe müssen wie im Export „Lagerartikel“ heißen.", warnings, []);
        }

        var byCode = known.Where(i => i.Barcode is not null).GroupBy(i => i.Barcode!, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var names = new Dictionary<string, int?>(StringComparer.Ordinal);
        foreach (var item in known)
        {
            names.TryAdd(NameKey(item.Name, item.Unit), null);
        }

        var codeLines = sheet.Lines
            .Select(l => (l.Number, Code: CleanCode(Get(l, columns, StockImportColumns.Code).Text)))
            .Where(x => x.Code.Length > 0)
            .GroupBy(x => x.Code, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Number).ToList(), StringComparer.Ordinal);

        var rows = new List<StockImportRow>(sheet.Lines.Count);
        foreach (var line in sheet.Lines)
        {
            rows.Add(AnalyzeLine(line, columns, byCode, names, codeLines, allowDuplicateNames, places, primary));
        }

        return new StockImportAnalysis(null, warnings, rows);
    }

    private static StockImportRow AnalyzeLine(StockImportLine line, Dictionary<string, int> columns, Dictionary<string, StockItem> byCode, Dictionary<string, int?> names,
        Dictionary<string, List<int>> codeLines, bool allowDuplicateNames, IReadOnlyList<StoragePlaceDto>? places, StockPriceBook? primary)
    {
        var problems = new List<StockImportProblem>();
        var warnings = new List<string>();

        void Fail(string column, string value, string reason) => problems.Add(new StockImportProblem(line.Number, column, value, reason));

        var codeCell = Get(line, columns, StockImportColumns.Code);
        var code = ReadCode(codeCell, warnings, line.Number, Fail);
        if (code.Length > 0 && codeLines.TryGetValue(code, out var sameCode))
        {
            Fail(StockImportColumns.Code, code, $"Der Code steht in der Datei mehrmals (Zeilen {string.Join(", ", sameCode)}).");
        }

        var name = Text(line, columns, StockImportColumns.Name, formulaCheck: Fail);
        var unit = Text(line, columns, StockImportColumns.Unit);
        var supplier = Text(line, columns, StockImportColumns.Supplier, formulaCheck: Fail);
        var supplierArticle = Text(line, columns, StockImportColumns.SupplierArticleNumber, formulaCheck: Fail);
        var packUnit = Text(line, columns, StockImportColumns.PackUnit);
        var caseUnit = Text(line, columns, StockImportColumns.CaseUnit);
        var unitCost = Number(line, columns, StockImportColumns.UnitCost, Fail);
        var minimum = Number(line, columns, StockImportColumns.MinimumQuantity, Fail);
        var packSize = Number(line, columns, StockImportColumns.PackSize, Fail);
        var packsPerCase = Whole(line, columns, StockImportColumns.PacksPerCase, Fail);
        var dose = Number(line, columns, StockImportColumns.TreatmentDose, Fail);
        var expiry = Whole(line, columns, StockImportColumns.ExpiryWarningDays, Fail);

        StockItem? existing = null;
        if (code.Length > 0)
        {
            byCode.TryGetValue(code, out existing);
        }

        StockItemInput? input = null;
        var status = StockImportRowStatus.New;
        if (existing is not null)
        {
            var current = InputOf(existing);
            var priced = primary is not null && unitCost is { } value && value != primary.Of(existing.Id);
            input = current with
            {
                Name = name.Length > 0 ? name : current.Name,
                Unit = unit.Length > 0 ? unit : current.Unit,
                UnitCost = primary is null ? unitCost : null,
                Prices = priced ? [new StockPriceDto(primary!.Currency, unitCost)] : current.Prices,
                MinimumQuantity = minimum ?? current.MinimumQuantity,
                SupplierArticleNumber = supplierArticle.Length > 0 ? supplierArticle : current.SupplierArticleNumber,
                PackUnit = packUnit.Length > 0 ? packUnit : current.PackUnit,
                PackSize = packSize ?? current.PackSize,
                CaseUnit = caseUnit.Length > 0 ? caseUnit : current.CaseUnit,
                PacksPerCase = packsPerCase ?? current.PacksPerCase,
                TreatmentDose = dose ?? current.TreatmentDose,
                ExpiryWarningDays = expiry ?? current.ExpiryWarningDays,
            };
            if (supplier.Length > 0 && !string.Equals(supplier, existing.Supplier?.Name, StringComparison.OrdinalIgnoreCase))
            {
                input = input with { Supplier = supplier, SupplierId = null };
            }

            status = input == current ? StockImportRowStatus.Unchanged : StockImportRowStatus.Update;
        }
        else
        {
            if (name.Length == 0)
            {
                Fail(StockImportColumns.Name, "", "Bezeichnung fehlt.");
            }

            if (unit.Length == 0)
            {
                Fail(StockImportColumns.Unit, "", "Einheit fehlt.");
            }

            if (code.Length > 0)
            {
                if (code is { Length: 8 or 12 or 13 or 14 } && code.All(char.IsAsciiDigit) && !StockCodes.IsValidCheckDigit(code))
                {
                    warnings.Add($"Zeile {line.Number}: Die Prüfziffer des Codes stimmt nicht. Bitte prüfen, ob er richtig gelesen wurde.");
                }
            }
            else if (name.Length > 0 && unit.Length > 0)
            {
                var key = NameKey(name, unit);
                if (names.TryGetValue(key, out var firstLine) && !allowDuplicateNames)
                {
                    Fail(StockImportColumns.Name, name, firstLine is { } earlier
                        ? $"Gibt es schon: {name} ({unit}) in Zeile {earlier} der Datei."
                        : $"Gibt es schon: {name} ({unit}).");
                }

                names.TryAdd(key, line.Number);
            }

            input = new StockItemInput(name, unit, primary is null ? unitCost : null, minimum ?? 0, null, true, supplier.Length > 0 ? supplier : null,
                supplierArticle.Length > 0 ? supplierArticle : null, null, packUnit.Length > 0 ? packUnit : null, packSize,
                caseUnit.Length > 0 ? caseUnit : null, packsPerCase, dose, expiry ?? StockPackaging.DefaultExpiryWarningDays,
                code.Length > 0 ? code : null, code.Length == 0, primary is not null && unitCost is not null ? [new StockPriceDto(primary.Currency, unitCost)] : []);
        }

        var opening = ReadOpening(line, columns, existing is null, places, warnings, Fail);
        var displayName = input?.Name is { Length: > 0 } n ? n : name;
        return problems.Count > 0
            ? new StockImportRow(line, StockImportRowStatus.Invalid, code.Length > 0 ? code : null, displayName, null, null, problems, warnings)
            : new StockImportRow(line, status, code.Length > 0 ? code : null, displayName, input, existing?.Id, problems, warnings, opening);
    }

    /// <summary>
    /// Liest den Anfangsbestand (nur bei neuen Zeilen; leer oder höchstens 0 heißt keine Buchung). Bei einem bekannten Code wird er nie gebucht, damit ein zweiter Lauf
    /// den Bestand nicht verdoppelt; das steht als Hinweis in der Vorschau.
    /// </summary>
    private static StockImportOpening? ReadOpening(StockImportLine line, Dictionary<string, int> columns, bool isNew, IReadOnlyList<StoragePlaceDto>? places,
        List<string> warnings, Action<string, string, string> fail)
    {
        var quantity = Number(line, columns, StockImportColumns.OpeningQuantity, fail);
        if (quantity is not > 0)
        {
            return null;
        }

        if (!isNew)
        {
            warnings.Add($"Zeile {line.Number}: Der Anfangsbestand wird nicht gebucht, das Material gibt es schon.");
            return null;
        }

        var text = Get(line, columns, StockImportColumns.OpeningQuantity).Text.Trim();
        var valid = true;
        if (places is null)
        {
            fail(StockImportColumns.OpeningQuantity, text, "Für einen Anfangsbestand fehlt der Standort. Bitte den Standort wählen.");
            valid = false;
        }

        if (quantity >= 1_000_000 || decimal.Round(quantity.Value, 3) != quantity)
        {
            fail(StockImportColumns.OpeningQuantity, text, "Menge unter 1 Million und mit höchstens drei Nachkommastellen.");
            valid = false;
        }

        Guid? placeId = null;
        var placeName = Text(line, columns, StockImportColumns.Place);
        if (placeName.Length > 0 && places is not null)
        {
            var place = places.FirstOrDefault(p => p.IsActive && string.Equals(p.Name, placeName, StringComparison.OrdinalIgnoreCase));
            if (place is null)
            {
                fail(StockImportColumns.Place, placeName, "Diesen Lagerort gibt es an diesem Standort nicht (oder er ist deaktiviert).");
                valid = false;
            }

            placeId = place?.Id;
        }

        var batch = Text(line, columns, StockImportColumns.Batch);
        if (batch.Length > 50)
        {
            fail(StockImportColumns.Batch, batch, "Charge mit höchstens 50 Zeichen.");
            valid = false;
        }

        var expiresOn = ReadDate(Get(line, columns, StockImportColumns.ExpiresOn).Text.Trim(), fail);
        valid &= expiresOn.Valid;
        return valid ? new StockImportOpening(quantity.Value, placeId, batch.Length > 0 ? batch : null, expiresOn.Date) : null;
    }

    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd.MM.yyyy", "d.M.yyyy"];

    private static (bool Valid, DateOnly? Date) ReadDate(string text, Action<string, string, string> fail)
    {
        if (text.Length == 0)
        {
            return (true, null);
        }

        if (!DateOnly.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) || date.Year is < 2000 or > 2100)
        {
            fail(StockImportColumns.ExpiresOn, text, "Datum als JJJJ-MM-TT oder TT.MM.JJJJ schreiben (Jahr 2000 bis 2100).");
            return (false, null);
        }

        return (true, date);
    }

    /// <summary>Die Eingabe, die dem gespeicherten Material entspricht; der Lieferant bleibt über seine Id erhalten.</summary>
    public static StockItemInput InputOf(StockItem item) =>
        new(item.Name, item.Unit, null, item.MinimumQuantity, item.ArticleId, item.IsActive, null, item.SupplierArticleNumber, item.SupplierId, item.PackUnit, item.PackSize,
            item.CaseUnit, item.PacksPerCase, item.TreatmentDose, item.ExpiryWarningDays, item.Barcode, false, []);

    private static string NameKey(string name, string unit) => name.Trim().ToLowerInvariant() + "\u001f" + unit.Trim().ToLowerInvariant();

    private static StockImportCell Get(StockImportLine line, Dictionary<string, int> columns, string header) =>
        columns.TryGetValue(header, out var index) ? line.Cell(index) : StockImportCell.Empty;

    private static string Text(StockImportLine line, Dictionary<string, int> columns, string header, Action<string, string, string>? formulaCheck = null)
    {
        var value = Get(line, columns, header).Text.Trim();
        if (formulaCheck is not null && FormulaStarts.Any(s => value.StartsWith(s, StringComparison.Ordinal)))
        {
            formulaCheck(header, value, "Text darf nicht mit =, +, - oder @ beginnen (Excel könnte ihn als Formel lesen).");
        }

        return value;
    }

    /// <summary>Der Code: getrimmt, ohne Leerzeichen und unsichtbare Zeichen (z. B. geschütztes Leerzeichen).</summary>
    private static string CleanCode(string text) =>
        string.Concat(text.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c) && char.GetUnicodeCategory(c) is not UnicodeCategory.Format));

    /// <summary>Liest die Code-Zelle; eine Zahlzelle mit mehr als 15 Ziffern oder Nachkommastellen ist ein Fehler (Excel rundet), mit 8 bis 14 Ziffern ein Hinweis (führende Nullen).</summary>
    private static string ReadCode(StockImportCell cell, List<string> warnings, int row, Action<string, string, string> fail)
    {
        var code = CleanCode(cell.Text);
        if (cell.IsNumber && code.Length > 0)
        {
            var digits = code.TrimStart('-').Length;
            if (code.Contains('.', StringComparison.Ordinal) || code.StartsWith('-') || digits > 15)
            {
                fail(StockImportColumns.Code, cell.Text, "Der Code steht als Zahl in der Zelle und ist dadurch ungenau. Die Spalte „Code“ in Excel als Text formatieren und den Code neu eintragen.");
                return "";
            }

            if (digits is >= 8 and <= 14)
            {
                warnings.Add($"Zeile {row}: Der Code steht als Zahl in der Zelle; führende Nullen können verloren sein. Die Spalte „Code“ besser als Text formatieren.");
            }
        }

        return code;
    }

    private static decimal? Number(StockImportLine line, Dictionary<string, int> columns, string header, Action<string, string, string> fail)
    {
        var cell = Get(line, columns, header);
        var text = cell.Text.Trim();
        if (text.Length == 0)
        {
            return null;
        }

        if (cell.IsNumber)
        {
            return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : Rejected(fail, header, text, "Keine Zahl.");
        }

        if (GermanNumber().IsMatch(text))
        {
            return decimal.Parse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        return Rejected(fail, header, text, text.Contains('.', StringComparison.Ordinal)
            ? "Zahl mit Komma als Dezimalzeichen und ohne Tausenderpunkt schreiben, z. B. 1234,5."
            : "Keine Zahl.");
    }

    private static int? Whole(StockImportLine line, Dictionary<string, int> columns, string header, Action<string, string, string> fail)
    {
        if (Number(line, columns, header, fail) is not { } value)
        {
            return null;
        }

        if (value != decimal.Truncate(value) || value is < int.MinValue or > int.MaxValue)
        {
            fail(header, line.Cell(columns[header]).Text, "Ganze Zahl angeben.");
            return null;
        }

        return (int)value;
    }

    private static decimal? Rejected(Action<string, string, string> fail, string header, string value, string reason)
    {
        fail(header, value, reason);
        return null;
    }
}
