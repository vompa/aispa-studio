using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Handscanner im Lager (R05 Slice 114, E13): Der Scanner tippt den Code wie eine Tastatur und schließt mit Enter ab. Der Code findet das Material über die API; der Reiter bestimmt die Wirkung:
/// in der Inventur springt der Fokus ins Feld „Gezählt“ seiner Zeile, sonst wählt die Sicht „Material“ im Bestand die Zeile des Materials und, mit dem Recht zu buchen, öffnet sich die Leiste „Bewegung buchen“ (Wareneingang). Ein unbekannter Code fragt, ob ein Material
/// angelegt oder einem vorhandenen zugeordnet wird.
/// </summary>
public sealed partial class StockViewModel
{
    private string? _barcodeToAssign;

    /// <summary>
    /// Das Feld „Material suchen oder scannen“: Tippen filtert den Bestand, der Scanner tippt den Code hinein, und Enter löst die Suche über die API aus.
    /// </summary>
    [ObservableProperty]
    public partial string ScanText { get; set; } = "";

    /// <summary>Gescannt wird, wo gebucht oder gezählt wird.</summary>
    public bool CanScan => CanBook || CanManage;

    partial void OnScanTextChanged(string value)
    {
        Overview.Search = value;
        if (value.Length > 0 && Tab == StockTab.Overview)
        {
            // Die Übersicht zeigt keine Liste: wer dort tippt, will den Bestand sehen.
            SetTab(StockTab.Stock);
        }
    }

    private ScanQueue<(string Code, bool TypedName)>? _scans;

    /// <summary>Enter im Suchfeld; der nächste Scan wartet nicht auf den vorigen (<see cref="ScanQueue{T}"/>).</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ScanAsync()
    {
        if (!CanScan)
        {
            return;
        }

        var code = ScanText.Trim();
        // Ein Name, den die Liste kennt, oder ein angefangener Code. Viele Ziffern sind ein Scan, auch wenn sie in einem längeren Code vorkommen.
        var typedName = Overview.Rows.Any(r => r.Name.Contains(code, StringComparison.CurrentCultureIgnoreCase)) || (!StockFormat.LooksScanned(code) && Overview.Rows.Count > 0);
        ScanText = "";
        if (code.Length == 0)
        {
            _barcodeToAssign = null;
            return;
        }

        await QueueScanAsync(code, typedName).ConfigureAwait(true);
    }

    private Task QueueScanAsync(string code, bool typedName)
    {
        _scans ??= new(FindScannedAsync, problem => Error = problem);
        return _scans.AddAsync((code, typedName));
    }

    /// <summary>
    /// Der Scanner hat in „Menge“ oder „Gezählt“ getippt: Das Suchfeld wird geleert und der Code wie ein Scan behandelt.
    /// </summary>
    internal Task ScanFromFieldAsync(string code)
    {
        if (!CanScan)
        {
            return Task.CompletedTask;
        }

        ScanText = "";
        return QueueScanAsync(code, typedName: false);
    }

    /// <summary>
    /// Trennt, was schon im Feld stand, vom Code dahinter: der längste bekannte Code am Ende; bei einem unbekannten der Text nach <paramref name="typed"/>, dem Stand vor dem Scan.
    /// Passt beides nicht, ist alles der Code.
    /// </summary>
    internal (string Before, string Code) SplitScan(string text, string typed)
    {
        var code = _codes.Values.Where(c => StockFormat.LooksScanned(c) && text.EndsWith(c, StringComparison.Ordinal)).MaxBy(c => c.Length)
            ?? (text.StartsWith(typed.Trim(), StringComparison.Ordinal) && StockFormat.LooksScanned(text[typed.Trim().Length..]) ? text[typed.Trim().Length..] : text);
        return (text[..^code.Length], code);
    }

    /// <summary>Nach dem Buchen einer gescannten Bewegung gehört der Cursor wieder ins Suchfeld.</summary>
    public event Action? ScanFocusRequested;

    internal void RequestScanFocus() => ScanFocusRequested?.Invoke();

    private async Task<string?> FindScannedAsync((string Code, bool TypedName) scan)
    {
        var assign = _barcodeToAssign;
        _barcodeToAssign = null;
        Error = null;
        var result = await Api.GetAsync<StockItemDto>($"api/stock/items/by-barcode?code={Uri.EscapeDataString(scan.Code)}").ConfigureAwait(true);
        if (result.Value is { } item)
        {
            await ApplyScannedAsync(item).ConfigureAwait(true);
        }
        else if (result.Status == System.Net.HttpStatusCode.NotFound && scan.TypedName)
        {
            // Kein Code, sondern ein Name, den die Liste kennt: Enter lässt die Suche stehen, es fragt nichts und verwirft kein „Zuordnen“.
            _barcodeToAssign = assign;
            if (ScanText.Length == 0)
            {
                ScanText = scan.Code;
            }
        }
        else if (result.Status == System.Net.HttpStatusCode.NotFound)
        {
            await AskUnknownCodeAsync(scan.Code).ConfigureAwait(true);
        }
        else
        {
            ShowError(result.Error ?? T(TextKeys.Keys.Stock.View.ShowError));
        }

        return Error;
    }

    private async Task ApplyScannedAsync(StockItemDto item)
    {
        if (ScanText.Length > 0)
        {
            // Der nächste Scan wird schon getippt und ersetzt diesen: Text und Fokus bleiben im Suchfeld, sonst landete der Rest des Codes als Zahl im Mengenfeld.
            Message = T(TextKeys.Keys.Stock.View.Found, new { name = item.Name });
            return;
        }

        if (Tab == StockTab.Count)
        {
            if (Count.FocusRow(item.Id))
            {
                Message = T(TextKeys.Keys.Stock.View.Message, new { name = item.Name });
            }
            else
            {
                ShowError(Count.IsCounting ? T(TextKeys.Keys.Stock.View.ShowError2, new { name = item.Name }) : T(TextKeys.Keys.Stock.View.ShowError3));
            }

            return;
        }

        // Der Scan belegt die Buchung neu: eigene Eingaben darin werden vorher gefragt.
        if (Booking.HasUnsavedChanges)
        {
            if (!await LeaveBookingAsync().ConfigureAwait(true))
            {
                return;
            }

            Booking.Close();
        }

        // Ebenso ein angefangenes Material: Buchung oder Details nehmen gleich seinen Platz.
        if (!await LeaveItemFormAsync().ConfigureAwait(true))
        {
            return;
        }

        if (Tab != StockTab.Stock)
        {
            SetTab(StockTab.Stock);
        }

        // Mit dem Recht zu buchen belegt gleich „Bewegung buchen“ den Platz rechts.
        Overview.Select(item.Id, openDetail: !CanBook, scanned: true);
        if (!CanBook)
        {
            Message = T(TextKeys.Keys.Stock.View.Found, new { name = item.Name });
            return;
        }

        OpenBooking(new MovementPreset(StockMovementKind.GoodsReceipt, item.Id, PlaceFilterId ?? MainPlace?.Id, FromScan: true));
        Booking.FocusTarget = MovementBookingViewModel.AmountField;
        Message = T(TextKeys.Keys.Stock.View.Message2, new { name = item.Name });
    }

    private async Task AskUnknownCodeAsync(string code)
    {
        if (!CanCatalog)
        {
            ShowError(T(TextKeys.Keys.Stock.View.ShowError4, new { code }));
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Stock.View.Text), T(TextKeys.Keys.Stock.View.Text2, new { code }), T(TextKeys.Keys.Stock.View.Text3),
            IsDestructive: false, AlternativeText: T(TextKeys.Keys.Stock.View.Text4))).ConfigureAwait(true);
        // „Anlegen“ belegt die rechte Seite neu; „Zuordnen“ braucht nur ein freies Formular, eine Buchung bleibt bis zur Wahl der Zeile.
        var create = answer.Choice == ConfirmChoice.Confirmed;
        if (answer.Choice == ConfirmChoice.Cancelled || !await (create ? LeaveSidePanelAsync() : LeaveItemFormAsync()).ConfigureAwait(true))
        {
            return;
        }

        SetTab(StockTab.Stock);
        if (create)
        {
            ItemForm.StartNew(code);
            return;
        }

        _barcodeToAssign = code;
        Error = null;
        Message = T(TextKeys.Keys.Stock.View.Message3, new { code });
    }

    /// <summary>Der Code, den das nächste „Material ändern“ übernimmt (nach „Einem Material zuordnen“); danach ist er verbraucht.</summary>
    internal string? TakeBarcodeToAssign()
    {
        var code = _barcodeToAssign;
        _barcodeToAssign = null;
        return code;
    }
}
