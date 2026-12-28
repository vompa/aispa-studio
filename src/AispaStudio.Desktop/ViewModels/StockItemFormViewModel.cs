using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Verkaufsprodukt der Kassa in der Auswahl; ohne Kennung steht es für „keines“.</summary>
public sealed record ArticleChoice(Guid? Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Ein Lieferant in der Auswahl des Materials; ohne Kennung steht er für „kein Lieferant“.</summary>
public sealed record SupplierChoice(Guid? Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// „Material anlegen“ und „Material ändern“ (R05 Slice 101, Slice 112) nach <c>StockItemForm.tsx</c>: Material oder Verkaufsprodukt, gilt für alle Standorte; den Bestand führt das Lager je Lagerort.
/// Pflicht sind Bezeichnung und Einheit; dazu Lieferant aus dem Stamm, Packung, Gebinde, Richtwert je Behandlung und Ablaufwarnung. Ob die Angaben zusammenpassen, prüft die API. Nur mit dem Recht auf
/// den Katalog (ManageCatalog). Das Formular steht als Seitenleiste im Lager (T-212): Speichern, „Nicht mehr verwenden“ bzw. „Wieder verwenden“ und Verwerfen schließen sie.
/// </summary>
public sealed partial class StockItemFormViewModel : LocalizedViewModel, IFocusTarget, IEditableArea
{
    public const string NameField = "ItemNameField";

    public const string UnitField = "ItemUnitField";

    public const string UnitCostField = "ItemUnitCostField";

    /// <summary>Feld einer weiteren Währung; dahinter steht das Währungskürzel.</summary>
    public const string OtherPriceField = "ItemOtherPrices:";

    public const string MinimumField = "ItemMinimumField";

    public const string PackUnitField = "ItemPackUnitField";

    public const string PackSizeField = "ItemPackSizeField";

    public const string CaseUnitField = "ItemCaseUnitField";

    public const string PacksPerCaseField = "ItemPacksPerCaseField";

    public const string DoseField = "ItemDoseField";

    public const string WarningField = "ItemWarningField";

    private const string DefaultUnit = "Stück";

    private const int DefaultWarningDays = 30;

    private static readonly ArticleChoice NoArticle = new(null, "keines");

    private static readonly string[] Inputs =
    [
        nameof(ItemName), nameof(Unit), nameof(UnitCost), nameof(MinimumQuantity), nameof(SelectedArticle), nameof(ArticleCategory), nameof(SelectedSupplier), nameof(SupplierArticleNumber), nameof(PackUnit),
        nameof(PackSize), nameof(CaseUnit), nameof(PacksPerCase), nameof(TreatmentDose), nameof(ExpiryWarningDays), nameof(Barcode),
    ];

    private SupplierChoice _noSupplier;
    private readonly StockViewModel _owner;
    private readonly IWorkstationApi _api;
    private List<ArticleDto> _articles = [];
    private StockItemDto? _editing;
    private string _editingCostText = "";
    private IReadOnlyList<string> _currencies = [];
    private string _savedSignature;
    private bool _closing;
    private bool _reopening;

    internal StockItemFormViewModel(StockViewModel owner, IWorkstationApi api) : base(owner.PartTranslator, nameof(HeadingText), nameof(ButtonText), nameof(ErrorTitle), nameof(ActiveMenuText), nameof(AssignCodePlaceholder), nameof(UnitCostLabel), nameof(UnitCostHelp))
    {
        _owner = owner;
        _api = api;
        Articles = [NoArticle];
        _noSupplier = new(null, T(TextKeys.Keys.Stock.ItemForm.NoSupplier));
        Suppliers = [_noSupplier];
        SelectedArticle = NoArticle;
        SelectedSupplier = _noSupplier;
        _savedSignature = Signature();
    }

    public string Title => "Material";

    public bool HasUnsavedChanges => IsDirty;

    public Task<bool> SaveChangesAsync() => CreateItemAsync();

    public void Discard() => Clear();

    /// <summary>Die Leiste mit dem Formular steht offen.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    public ObservableCollection<ArticleChoice> Articles { get; }

    public ObservableCollection<SupplierChoice> Suppliers { get; }

    /// <summary>Je weiterer Währung der Standorte ein Preisfeld; bei nur einer Währung leer.</summary>
    public ObservableCollection<CurrencyPriceField> OtherPrices { get; } = [];

    public string UnitCostLabel => _currencies.Count > 1
        ? T(TextKeys.Keys.Stock.ItemForm.PriceLabel, new { currency = _currencies[0] })
        : T(TextKeys.Keys.Stock.ItemForm.FormField3.Label);

    public string UnitCostHelp => _currencies.Count > 0
        ? T(TextKeys.Keys.Stock.ItemForm.PriceHelp, new { currency = _currencies[0] })
        : T(TextKeys.Keys.Stock.ItemForm.FormField.Help);

    /// <summary>Baut die Preisfelder auf; <paramref name="item"/> ist das zu ändernde Material oder null beim Anlegen.</summary>
    private void SetPriceFields(StockItemDto? item)
    {
        _currencies = _owner.OverviewData?.Currencies ?? [];
        OtherPrices.Clear();
        foreach (var currency in _currencies.Skip(1))
        {
            OtherPrices.Add(new(currency, T(TextKeys.Keys.Stock.ItemForm.PriceLabel, new { currency }), T(TextKeys.Keys.Stock.ItemForm.PriceHelp, new { currency }),
                item?.PriceIn(currency) is { } price ? StockFormat.Cost(price) : "", Touch));
        }

        OnPropertyChanged(nameof(UnitCostLabel));
        OnPropertyChanged(nameof(UnitCostHelp));
    }

    /// <summary>Bei mehreren Währungen die geänderten Preise; ein geleertes Feld entfernt den Preis. Null, wenn sich keiner geändert hat.</summary>
    private List<StockPriceDto>? ChangedPrices(decimal? first)
    {
        List<StockPriceDto> changed = [];
        if (_currencies.Count > 1 && UnitCost != _editingCostText)
        {
            changed.Add(new(_currencies[0], first));
        }

        changed.AddRange(OtherPrices.Where(f => f.Value != f.Saved)
            .Select(f => new StockPriceDto(f.Currency, f.Value.Trim().Length == 0 ? null : StockFormat.Parse(f.Value))));
        return changed.Count == 0 ? null : changed;
    }

    private bool CheckOtherPrices()
    {
        foreach (var field in OtherPrices)
        {
            field.Error = field.Value.Trim().Length > 0 && StockFormat.Parse(field.Value) is null or < 0
                ? T(TextKeys.Keys.Stock.ItemForm.UnitCostError, new { example = Money.Input(12.5m) })
                : null;
        }

        return OtherPrices.All(f => f.Error is null);
    }

    [ObservableProperty]
    public partial string ItemName { get; set; } = "";

    [ObservableProperty]
    public partial string Unit { get; set; } = DefaultUnit;

    /// <summary>Einkaufspreis netto je Einheit (bei mehreren Währungen: der ersten); leer heißt unbekannt.</summary>
    [ObservableProperty]
    public partial string UnitCost { get; set; } = "";

    /// <summary>Mindestbestand je Standort; leer zählt als 0.</summary>
    [ObservableProperty]
    public partial string MinimumQuantity { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowArticleCategory))]
    public partial ArticleChoice? SelectedArticle { get; set; }

    /// <summary>Warengruppe des gewählten Kassa-Artikels (T-347); nur mit verknüpftem Artikel.</summary>
    public bool ShowArticleCategory => SelectedArticle?.Id is not null;

    [ObservableProperty]
    public partial string ArticleCategory { get; set; } = "";

    /// <summary>Die Wahl eines anderen Artikels zeigt dessen gespeicherte Warengruppe.</summary>
    partial void OnSelectedArticleChanged(ArticleChoice? value) => ArticleCategory = _articles.FirstOrDefault(a => a.Id == value?.Id)?.Category ?? "";

    /// <summary>Die Warengruppen, die schon an Artikeln stehen, als Vorschläge im Feld.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> ArticleCategorySuggestions { get; private set; } = [];

    [ObservableProperty]
    public partial SupplierChoice? SelectedSupplier { get; set; }

    [ObservableProperty]
    public partial string SupplierArticleNumber { get; set; } = "";

    /// <summary>Code auf der Verpackung; ein Handscanner im Lager oder an der Kassa findet das Material damit.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAssignCodeEnabled))]
    [NotifyPropertyChangedFor(nameof(ShowAssignCodeButton))]
    public partial string Barcode { get; set; } = "";

    /// <summary>Beim Anlegen: die API vergibt den Code beim Speichern. An, solange das Codefeld leer ist; ein eingetippter oder gescannter Code schaltet es aus.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AssignCodePlaceholder))]
    public partial bool AssignCode { get; set; } = true;

    /// <summary>Das Kästchen „Code automatisch vergeben“ gibt es nur beim Anlegen.</summary>
    public bool ShowAssignCode => !IsEditing;

    /// <summary>Mit einem Code im Feld ist das Kästchen aus und gesperrt; das Feld leeren schaltet es wieder an.</summary>
    public bool IsAssignCodeEnabled => Barcode.Trim().Length == 0;

    /// <summary>Platzhalter des Codefelds, solange der Code beim Speichern vergeben wird.</summary>
    public string AssignCodePlaceholder => AssignCode ? T(TextKeys.Keys.Stock.ItemForm.AssignCodePlaceholder) : "";

    /// <summary>Beim Ändern eines Materials ohne Code: „Code vergeben“ steht neben dem Feld.</summary>
    public bool ShowAssignCodeButton => IsEditing && Barcode.Trim().Length == 0;

    /// <summary>Name der Packung, z. B. Flasche.</summary>
    [ObservableProperty]
    public partial string PackUnit { get; set; } = "";

    /// <summary>Menge je Packung in der Einheit des Materials, z. B. 500.</summary>
    [ObservableProperty]
    public partial string PackSize { get; set; } = "";

    /// <summary>Name des Gebindes, z. B. Karton.</summary>
    [ObservableProperty]
    public partial string CaseUnit { get; set; } = "";

    /// <summary>Packungen je Gebinde, z. B. 4.</summary>
    [ObservableProperty]
    public partial string PacksPerCase { get; set; } = "";

    /// <summary>Richtwert je Behandlung in der Einheit des Materials, z. B. 15; bucht nichts ab.</summary>
    [ObservableProperty]
    public partial string TreatmentDose { get; set; } = "";

    /// <summary>Tage vor dem Ablauf, ab denen eine Charge in den Aufgaben steht; leer zählt als 30.</summary>
    [ObservableProperty]
    public partial string ExpiryWarningDays { get; set; } = "30";

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    [ObservableProperty]
    public partial string? UnitError { get; private set; }

    [ObservableProperty]
    public partial string? UnitCostError { get; private set; }

    [ObservableProperty]
    public partial string? MinimumError { get; private set; }

    [ObservableProperty]
    public partial string? PackUnitError { get; private set; }

    [ObservableProperty]
    public partial string? PackSizeError { get; private set; }

    [ObservableProperty]
    public partial string? CaseUnitError { get; private set; }

    [ObservableProperty]
    public partial string? PacksPerCaseError { get; private set; }

    [ObservableProperty]
    public partial string? DoseError { get; private set; }

    [ObservableProperty]
    public partial string? WarningError { get; private set; }

    /// <summary>Das Feld, das nach einem Fehler den Fokus bekommen soll; die Ansicht setzt ihn und leert die Angabe.</summary>
    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyCanExecuteChangedFor(nameof(AssignCodeNowCommand))]
    public partial bool IsSaving { get; private set; }

    public bool IsEditing => _editing is not null;

    public string HeadingText => IsEditing ? T(TextKeys.Keys.Stock.ItemForm.HeadingText) : T(TextKeys.Keys.Stock.ItemForm.HeadingText2);

    /// <summary>Untertitel der Leiste: das gespeicherte Material, das geändert wird; beim Anlegen keiner.</summary>
    public string? EditingName => _editing?.Name;

    public string ButtonText => IsEditing ? "Speichern" : T(TextKeys.Keys.Stock.ItemForm.ButtonText);

    public string ErrorTitle => IsEditing ? T(TextKeys.Keys.Stock.ItemForm.ErrorTitle) : T(TextKeys.Keys.Stock.ItemForm.ErrorTitle2);

    /// <summary>Das geladene Material wird nicht mehr verwendet (ADR 0099): es bleibt im Stamm, erscheint aber nicht mehr in Auswahl und Rezeptur.</summary>
    public bool IsItemInactive => _editing is { IsActive: false };

    /// <summary>Text im Menü „⋯“: „Nicht mehr verwenden“, bei einem nicht mehr verwendeten Material „Wieder verwenden“.</summary>
    public string ActiveMenuText => IsItemInactive ? T(TextKeys.Keys.Stock.ItemForm.ActiveMenuText) : T(TextKeys.Keys.Stock.ItemForm.ActiveMenuText2);

    /// <summary>Eine Eingabe weicht vom leeren Formular oder vom gewählten Material ab.</summary>
    public bool IsDirty => Signature() != _savedSignature;

    /// <summary>Gesperrt, solange gespeichert wird und beim Ändern ohne Änderung; fehlende Bezeichnung oder Einheit meldet <see cref="CreateItemAsync"/> am Feld.</summary>
    public bool CanCreate => !IsSaving && (!IsEditing || IsDirty);

    internal void SetArticles(IEnumerable<ArticleDto> articles)
    {
        var selected = SelectedArticle;
        _articles = [.. articles];
        ArticleCategorySuggestions = [.. _articles.Select(a => a.Category).OfType<string>().Where(c => c.Trim().Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase)
            .Order(StringComparer.CurrentCultureIgnoreCase)];
        Articles.Clear();
        Articles.Add(NoArticle);
        foreach (var article in _articles.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            Articles.Add(new ArticleChoice(article.Id, article.Name));
        }

        SelectedArticle = Keep(Articles, a => a.Id == selected?.Id, selected) ?? NoArticle;
    }

    /// <summary>Die aktiven Lieferanten; ein schon gewählter, inzwischen deaktivierter bleibt in der Auswahl.</summary>
    internal void SetSuppliers(IEnumerable<StockSupplierDto> suppliers)
    {
        var selected = SelectedSupplier;
        Suppliers.Clear();
        Suppliers.Add(_noSupplier);
        foreach (var supplier in suppliers.Where(s => s.IsActive).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            Suppliers.Add(new SupplierChoice(supplier.Id, supplier.Name));
        }

        SelectedSupplier = Keep(Suppliers, s => s.Id == selected?.Id, selected) ?? _noSupplier;
    }

    protected override void RenewChoiceLists()
    {
        var old = _noSupplier;
        var wasSelected = ReferenceEquals(SelectedSupplier, old);
        _noSupplier = new(null, T(TextKeys.Keys.Stock.ItemForm.NoSupplier));
        if (Suppliers.IndexOf(old) is var index and >= 0)
        {
            Suppliers[index] = _noSupplier;
        }

        if (wasSelected)
        {
            SelectedSupplier = _noSupplier;
        }
    }

    /// <summary>Der passende Eintrag der Liste; fehlt er, wird der bisherige ergänzt, damit eine Verknüpfung nicht verloren geht.</summary>
    private static T? Keep<T>(ObservableCollection<T> list, Func<T, bool> same, T? previous)
        where T : class
    {
        if (list.FirstOrDefault(same) is { } found)
        {
            return found;
        }

        if (previous is not null)
        {
            list.Add(previous);
        }

        return previous;
    }

    /// <summary>Öffnet das leere Formular „Material anlegen“; <paramref name="barcode"/> ist ein gescannter, noch unbekannter Code und zählt als ungespeicherte Eingabe.</summary>
    internal void StartNew(string barcode = "")
    {
        Reset();
        Barcode = barcode;
        _owner.ClearItemWarning();
        IsOpen = true;
        FocusTarget = NameField;
    }

    /// <summary>Lädt ein Material zum Ändern ins Formular und öffnet die Leiste.</summary>
    internal void Edit(StockItemDto item)
    {
        _editing = item;
        AssignCode = false;
        _owner.ClearItemWarning();
        ItemName = item.Name;
        Unit = item.Unit;
        // Ändern darf Material nur, wer auch die Einstandspreise sieht (ManageCatalog haben nur Rollen mit ManageLocation).
        SetPriceFields(item);
        // Ein unbekannter Preis bleibt leer; 0 heißt kostenlos.
        var known = _currencies.Count > 1 ? item.PriceIn(_currencies[0]) : item.UnitCost;
        UnitCost = known is { } price ? StockFormat.Cost(price) : "";
        _editingCostText = UnitCost;
        MinimumQuantity = StockFormat.Plain(item.MinimumQuantity);
        SelectedArticle = Keep(Articles, a => a.Id == item.ArticleId, item.ArticleId is { } article ? new ArticleChoice(article, T(TextKeys.Keys.Stock.ItemForm.ArticleDisabled)) : NoArticle);
        SelectedSupplier = Keep(Suppliers, s => s.Id == item.SupplierId, item.SupplierId is { } supplier ? new SupplierChoice(supplier, $"{item.Supplier} (deaktiviert)") : _noSupplier);
        SupplierArticleNumber = item.SupplierArticleNumber ?? "";
        Barcode = item.Barcode ?? "";
        PackUnit = item.PackUnit ?? "";
        PackSize = item.PackSize is { } size ? StockFormat.Plain(size) : "";
        CaseUnit = item.CaseUnit ?? "";
        PacksPerCase = item.PacksPerCase?.ToString(CultureInfo.InvariantCulture) ?? "";
        TreatmentDose = item.TreatmentDose is { } dose ? StockFormat.Plain(dose) : "";
        ExpiryWarningDays = item.ExpiryWarningDays.ToString(CultureInfo.InvariantCulture);
        ResetState();
        IsOpen = true;
        FocusTarget = NameField;
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync() => await CreateItemAsync().ConfigureAwait(true);

    /// <summary>Legt das Material an oder speichert das gewählte; false bei einer ungültigen Eingabe oder einem Fehler der API (die Eingabe bleibt dann stehen).</summary>
    public async Task<bool> CreateItemAsync()
    {
        if (IsSaving)
        {
            return false;
        }

        NameError = ItemName.Trim().Length == 0 ? T(TextKeys.Keys.Stock.ItemForm.NameError) : null;
        UnitError = Unit.Trim().Length == 0 ? T(TextKeys.Keys.Stock.ItemForm.UnitError) : null;
        var unknown = UnitCost.Trim().Length == 0;
        var cost = unknown ? null : StockFormat.Parse(UnitCost);
        var minimum = StockFormat.ParseOrZero(MinimumQuantity);
        UnitCostError = !unknown && cost is null or < 0 ? T(TextKeys.Keys.Stock.ItemForm.UnitCostError, new { example = Money.Input(12.5m) }) : null;
        MinimumError = minimum is null or < 0 ? T(TextKeys.Keys.Stock.ItemForm.MinimumError) : null;
        var packSize = StockFormat.Parse(PackSize);
        var packsPerCase = Whole(PacksPerCase);
        CheckPackaging(packSize, packsPerCase);
        var dose = StockFormat.Parse(TreatmentDose);
        DoseError = TreatmentDose.Trim().Length > 0 && dose is null or <= 0 ? T(TextKeys.Keys.Stock.ItemForm.DoseError) : null;
        var warning = ExpiryWarningDays.Trim().Length == 0 ? DefaultWarningDays : Whole(ExpiryWarningDays);
        WarningError = warning is null or < 1 or > 365 ? T(TextKeys.Keys.Stock.ItemForm.WarningError) : null;
        var pricesValid = CheckOtherPrices();
        if (FirstInvalidField() is { } invalid)
        {
            FocusTarget = invalid;
            return false;
        }

        if (!pricesValid)
        {
            FocusTarget = OtherPriceField + OtherPrices.First(f => f.Error is not null).Currency;
            return false;
        }

        Error = null;
        IsSaving = true;
        if (await SaveArticleCategoryAsync().ConfigureAwait(true) is { } categoryError)
        {
            IsSaving = false;
            Error = categoryError;
            return false;
        }

        var editing = _editing;
        // Unverändert heißt: Der Preis des Lagers gilt, auch wenn ihn ein Wareneingang inzwischen geändert hat.
        // Bei mehreren Währungen gehen die Preise je Währung mit, sonst der eine Preis selbst.
        var unitCost = _currencies.Count > 1 ? null
            : editing is not null && UnitCost == _editingCostText ? (_owner.Items.FirstOrDefault(i => i.Id == editing.Id) ?? editing).UnitCost
            : cost;
        var body = new StockItemInput(ItemName.Trim(), Unit.Trim(), unitCost, minimum!.Value, SelectedArticle?.Id, editing?.IsActive ?? true, null, Blank(SupplierArticleNumber),
            SelectedSupplier?.Id, Blank(PackUnit), packSize, Blank(CaseUnit), packsPerCase, dose, warning!.Value, Blank(Barcode), editing is null && AssignCode && Blank(Barcode) is null, ChangedPrices(cost));
        var result = editing is null
            ? await _api.PostAsync<StockItemDto>("api/stock/items", body).ConfigureAwait(true)
            : await _api.PutAsync<StockItemDto>($"api/stock/items/{editing.Id}", body).ConfigureAwait(true);
        IsSaving = false;
        if (result.Value is not { } saved)
        {
            Error = result.Error ?? (editing is null ? T(TextKeys.Keys.Stock.ItemForm.Error) : T(TextKeys.Keys.Stock.ItemForm.Error2));
            return false;
        }

        await CloseAndReloadAsync(T(editing is null ? TextKeys.Keys.Stock.ItemForm.Created : TextKeys.Keys.Stock.ItemForm.Saved, new { name = saved.Name }), saved.Warnings).ConfigureAwait(true);
        return true;
    }

    /// <summary>Speichert die Warengruppe des verknüpften Artikels, nur wenn sie sich geändert hat; liefert den Fehler der API oder null.</summary>
    private async Task<string?> SaveArticleCategoryAsync()
    {
        if (SelectedArticle?.Id is not { } articleId || Blank(ArticleCategory) == Blank(_articles.FirstOrDefault(a => a.Id == articleId)?.Category ?? ""))
        {
            return null;
        }

        var result = await _api.PutAsync<ArticleDto>($"api/pos/articles/{articleId}/category", new ArticleCategoryInput(Blank(ArticleCategory))).ConfigureAwait(true);
        return result.Value is null ? result.Error ?? T(TextKeys.Keys.Stock.ItemForm.CategoryError) : null;
    }

    private string? FirstInvalidField() =>
        NameError is not null ? NameField
        : UnitError is not null ? UnitField
        : UnitCostError is not null ? UnitCostField
        : MinimumError is not null ? MinimumField
        : PackUnitError is not null ? PackUnitField
        : PackSizeError is not null ? PackSizeField
        : CaseUnitError is not null ? CaseUnitField
        : PacksPerCaseError is not null ? PacksPerCaseField
        : DoseError is not null ? DoseField
        : WarningError is not null ? WarningField
        : null;

    /// <summary>Name und Menge gehören zusammen, ein Gebinde braucht eine Packung; die gleichen Regeln wie in der API, damit der Fehler am Feld steht.</summary>
    private void CheckPackaging(decimal? packSize, int? packsPerCase)
    {
        var hasPack = PackUnit.Trim().Length > 0;
        var hasSize = PackSize.Trim().Length > 0;
        var hasCase = CaseUnit.Trim().Length > 0;
        var hasCount = PacksPerCase.Trim().Length > 0;
        PackUnitError = !hasPack && (hasSize || hasCase) ? T(TextKeys.Keys.Stock.ItemForm.PackUnitError) : null;
        PackSizeError = hasSize && packSize is null or <= 0 ? T(TextKeys.Keys.Stock.ItemForm.PackSizeError)
            : hasPack && !hasSize ? T(TextKeys.Keys.Stock.ItemForm.PackSizeError2)
            : null;
        CaseUnitError = !hasCase && hasCount ? T(TextKeys.Keys.Stock.ItemForm.CaseUnitError) : null;
        PacksPerCaseError = hasCount && packsPerCase is null or < 1 or > 10_000 ? T(TextKeys.Keys.Stock.ItemForm.PacksPerCaseError)
            : hasCase && !hasCount ? T(TextKeys.Keys.Stock.ItemForm.PacksPerCaseError2)
            : null;
    }

    private static int? Whole(string text) => int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static string? Blank(string value) => value.Trim().Length == 0 ? null : value.Trim();

    /// <summary>
    /// „Nicht mehr verwenden“ und „Wieder verwenden“ im Menü „⋯“: setzt nur <c>IsActive</c> des gespeicherten Materials (<c>PUT</c> mit den gespeicherten Werten), nie die noch
    /// ungespeicherten Eingaben des Formulars; die Liste lädt danach neu.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsEditing))]
    private async Task ToggleActiveAsync()
    {
        if (_editing is not { } item || IsSaving)
        {
            return;
        }

        IsSaving = true;
        Error = null;
        // Eine leere Preisliste lässt alle Preise, wie sie sind.
        var body = new StockItemInput(item.Name, item.Unit, item.UnitCost, item.MinimumQuantity, item.ArticleId, !item.IsActive, null, item.SupplierArticleNumber,
            item.SupplierId, item.PackUnit, item.PackSize, item.CaseUnit, item.PacksPerCase, item.TreatmentDose, item.ExpiryWarningDays, item.Barcode, false, []);
        var result = await _api.PutAsync<StockItemDto>($"api/stock/items/{item.Id}", body).ConfigureAwait(true);
        IsSaving = false;
        if (result.Value is not { } saved)
        {
            Error = result.Error ?? T(TextKeys.Keys.Stock.ItemForm.Error3);
            return;
        }

        await CloseAndReloadAsync(body.IsActive ? T(TextKeys.Keys.Stock.ItemForm.Reload, new { name = saved.Name }) : T(TextKeys.Keys.Stock.ItemForm.Reload2, new { name = saved.Name })).ConfigureAwait(true);
    }

    /// <summary>Schließt die Leiste und lädt neu. Das Laden baut die Zeilen neu auf: kam die Leiste aus der Detailleiste, wird die Zeile danach noch einmal verlangt.</summary>
    private async Task CloseAndReloadAsync(string message, IReadOnlyList<string>? warnings = null)
    {
        var fromDetail = _owner.OpenedFromDetail;
        await _owner.WhileBusyAsync(() =>
        {
            Clear();
            _owner.ShowItemWarning(warnings);
            return _owner.ReloadAsync(message);
        }).ConfigureAwait(true);
        if (fromDetail)
        {
            _owner.Overview.RequestRowReturn();
        }
    }

    /// <summary>
    /// „Code vergeben“ beim Ändern eines Materials ohne Code: die API vergibt den hauseigenen Code sofort (nicht erst mit „Speichern“); das Feld zeigt ihn danach.
    /// Andere ungespeicherte Eingaben bleiben stehen.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanAssignCodeNow))]
    private async Task AssignCodeNowAsync()
    {
        if (_editing is not { } item)
        {
            return;
        }

        IsSaving = true;
        Error = null;
        var result = await _api.PostAsync<StockItemDto>($"api/stock/items/{item.Id}/code", null).ConfigureAwait(true);
        IsSaving = false;
        if (result.Value is not { } saved)
        {
            Error = result.Error ?? T(TextKeys.Keys.Stock.ItemForm.AssignCodeError);
            return;
        }

        var wasDirty = IsDirty;
        _editing = saved;
        Barcode = saved.Barcode ?? "";
        if (!wasDirty)
        {
            _savedSignature = Signature();
        }

        _owner.ShowItemWarning(saved.Warnings);
        Touch();
        await _owner.ReloadAsync(T(TextKeys.Keys.Stock.ItemForm.CodeAssigned, new { code = saved.Barcode })).ConfigureAwait(true);
    }

    private bool CanAssignCodeNow() => !IsSaving && ShowAssignCodeButton;

    partial void OnBarcodeChanged(string value)
    {
        if (!IsEditing)
        {
            AssignCode = value.Trim().Length == 0;
        }

        AssignCodeNowCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Schließt die Leiste ohne Rückfrage und setzt das Formular auf leer; die Eingaben sind damit verworfen.</summary>
    public void Clear()
    {
        _closing = true;
        IsOpen = false;
        _closing = false;
        Reset();
    }

    /// <summary>„Abbrechen“ im Fuß der Leiste: schließt wie Kreuz und Esc, mit eigenen Eingaben erst nach der Rückfrage.</summary>
    [RelayCommand]
    private void Cancel() => IsOpen = false;

    partial void OnIsOpenChanged(bool value)
    {
        if (_reopening)
        {
            return;
        }

        if (!value && !_closing && IsDirty)
        {
            // Esc, Kreuz und „Abbrechen“ haben die Leiste schon geschlossen: sie öffnet wieder, dann wird gefragt (wie „Bewegung buchen“). Der Platz rechts bleibt dabei belegt.
            _owner.Revert(() =>
            {
                _reopening = true;
                IsOpen = true;
                _reopening = false;
                _ = CloseAskAsync();
            });
            return;
        }

        _owner.SetRightPanel(StockSidePanel.Item, value);
    }

    private async Task CloseAskAsync()
    {
        if (await _owner.LeaveItemFormAsync().ConfigureAwait(true))
        {
            Clear();
        }
    }

    private void Reset()
    {
        _editing = null;
        ItemName = "";
        Unit = DefaultUnit;
        UnitCost = "";
        _editingCostText = "";
        SetPriceFields(null);
        MinimumQuantity = "";
        SelectedArticle = NoArticle;
        SelectedSupplier = _noSupplier;
        SupplierArticleNumber = "";
        Barcode = "";
        AssignCode = true;
        PackUnit = "";
        PackSize = "";
        CaseUnit = "";
        PacksPerCase = "";
        TreatmentDose = "";
        ExpiryWarningDays = DefaultWarningDays.ToString(CultureInfo.InvariantCulture);
        // Ein beim Ändern ergänzter deaktivierter Eintrag verschwindet wieder aus den Listen.
        SetArticles(_articles);
        SetSuppliers(_owner.Suppliers);
        ResetState();
    }

    /// <summary>Der eben gesetzte Stand gilt als Ausgangsstand; Fehler und Anzeige folgen.</summary>
    private void ResetState()
    {
        _savedSignature = Signature();
        NameError = UnitError = UnitCostError = MinimumError = PackUnitError = PackSizeError = CaseUnitError = PacksPerCaseError = DoseError = WarningError = null;
        Error = null;
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(ShowAssignCode));
        OnPropertyChanged(nameof(ShowAssignCodeButton));
        AssignCodeNowCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(HeadingText));
        OnPropertyChanged(nameof(EditingName));
        OnPropertyChanged(nameof(ButtonText));
        OnPropertyChanged(nameof(ErrorTitle));
        OnPropertyChanged(nameof(IsItemInactive));
        OnPropertyChanged(nameof(ActiveMenuText));
        ToggleActiveCommand.NotifyCanExecuteChanged();
        Touch();
    }

    private void Touch()
    {
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(CanCreate));
        CreateCommand.NotifyCanExecuteChanged();
        _owner.NotifyChanged();
    }

    [RelayCommand]
    private void CloseError() => Error = null;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is not { } name || !Inputs.Contains(name))
        {
            return;
        }

        switch (name)
        {
            case nameof(ItemName):
                NameError = null;
                break;
            case nameof(Unit):
                UnitError = null;
                break;
            case nameof(UnitCost):
                UnitCostError = null;
                break;
            case nameof(MinimumQuantity):
                MinimumError = null;
                break;
            case nameof(PackUnit):
                PackUnitError = null;
                break;
            case nameof(CaseUnit):
                CaseUnitError = null;
                break;
            case nameof(PackSize):
                PackSizeError = null;
                break;
            case nameof(PacksPerCase):
                PacksPerCaseError = null;
                break;
            case nameof(TreatmentDose):
                DoseError = null;
                break;
            case nameof(ExpiryWarningDays):
                WarningError = null;
                break;
        }

        Touch();
    }

    private string Signature() => string.Join('\u001f', ItemName, Unit, UnitCost, MinimumQuantity, SelectedArticle?.Id, SelectedSupplier?.Id, SupplierArticleNumber, PackUnit, PackSize, CaseUnit,
        PacksPerCase, TreatmentDose, ExpiryWarningDays, Barcode, ArticleCategory,
        string.Join(';', OtherPrices.Select(f => f.Value)));
}
