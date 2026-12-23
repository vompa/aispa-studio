using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;

using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels.Pos;

/// <summary>Eine Steuerkategorie in der Auswahl; den Prozentsatz bestimmt das Land der Kasse, deshalb steht hier nur der Name.</summary>
public sealed record TaxCategoryChoice(TaxCategory Value, string Name)
{
    public override string ToString() => Name;

    /// <summary>
    /// Die Kategorien, die es in allen genannten Ländern gibt (wie <c>TaxRates</c> der API), in der Reihenfolge der Auswahl; der Normalsatz zuerst.
    /// <paramref name="keep"/> bleibt in jedem Fall wählbar: ein gespeicherter Wert wird nie still ersetzt.
    /// </summary>
    internal static TaxCategoryChoice[] CreateFor(ITranslator texts, IReadOnlyCollection<FiscalCountry> countries, TaxCategory? keep = null) =>
    [.. new TaxCategoryChoice[]
        {
            new(TaxCategory.Normal, texts.Translate(TextKeys.Keys.Pos.ArticleForm.Tax.Normal)),
            new(TaxCategory.Reduced1, texts.Translate(TextKeys.Keys.Pos.ArticleForm.Tax.Reduced1)),
            new(TaxCategory.Reduced2, texts.Translate(TextKeys.Keys.Pos.ArticleForm.Tax.Reduced2)),
            new(TaxCategory.Special, texts.Translate(TextKeys.Keys.Pos.ArticleForm.Tax.Special)),
            new(TaxCategory.Zero, texts.Translate(TextKeys.Keys.Pos.ArticleForm.Tax.Zero)),
        }
        .Where(choice => choice.Value == keep || countries.All(country => ExistsIn(country, choice.Value)))];

    private static bool ExistsIn(FiscalCountry country, TaxCategory category) => category switch
    {
        TaxCategory.Reduced2 => country != FiscalCountry.DE,
        TaxCategory.Special => country == FiscalCountry.AT,
        _ => true,
    };
}

/// <summary>Ein Erlöskonto in der Auswahl: Nummer und Name.</summary>
public sealed record RevenueAccountChoice(Guid Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Ein Artikel in der Auswahl von „Artikel bearbeiten“; nicht mehr verkaufte tragen den Zusatz.</summary>
public sealed record ArticleChoice(ArticleDto Article, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// „Artikel anlegen“ (T-373) und „Artikel bearbeiten“ (T-377; dort mit Auswahl des Artikels, Erlöskonto gesperrt, ohne Warengruppe) an der Kassa: Name, Bruttopreis, Steuerkategorie, Erlöskonto und freiwillig die Warengruppe. Nur mit dem Recht auf den Katalog
/// (ManageCatalog). Die Erlöskonten lädt das Formular beim Öffnen; nach dem Anlegen übernimmt <c>created</c> (Kassa) den Artikel.
/// </summary>
public sealed partial class PosArticleFormViewModel : LocalizedViewModel, IFocusTarget
{
    public const string NameField = "ArticleNameField";

    public const string ArticleChoiceField = "ArticleChoiceField";

    public const string PriceField = "ArticlePriceField";

    public const string AccountField = "ArticleAccountField";

    private const string DefaultAccountCode = "4100";

    private static readonly string[] Inputs = [nameof(ArticleName), nameof(Price), nameof(SelectedTax), nameof(SelectedAccount), nameof(Category), nameof(StopSelling)];

    private readonly IWorkstationApi _api;
    private readonly Func<ArticleDto, Task> _saved;
    private IReadOnlyList<TaxCategoryChoice>? _taxChoices;
    private FiscalCountry _country;
    private TaxCategoryChoice _tax;
    private string _savedSignature;

    /// <param name="saved">Übernimmt den angelegten oder geänderten Artikel.</param>
    public PosArticleFormViewModel(IWorkstationApi api, FiscalCountry country, Func<ArticleDto, Task> saved, ITranslator? translator = null, bool editing = false)
        : base(translator)
    {
        IsEditing = editing;
        _api = api;
        _country = country;
        _saved = saved;
        _tax = TaxChoices[0];
        _savedSignature = Signature();
    }

    public bool IsEditing { get; }

    public string Title => T(IsEditing ? TextKeys.Keys.Pos.ArticleForm.EditTitle : TextKeys.Keys.Pos.ArticleForm.Title);

    public string ErrorTitle => T(IsEditing ? TextKeys.Keys.Pos.ArticleForm.EditErrorTitle : TextKeys.Keys.Pos.ArticleForm.ErrorTitle);

    public bool ShowFields => !IsEditing || SelectedArticle is not null;

    [ObservableProperty]
    public partial IReadOnlyList<ArticleChoice> ArticleChoices { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowFields))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial ArticleChoice? SelectedArticle { get; set; }

    [ObservableProperty]
    public partial bool StopSelling { get; set; }

    partial void OnSelectedArticleChanged(ArticleChoice? value)
    {
        if (value is null)
        {
            return;
        }

        _taxChoices = null;
        OnPropertyChanged(nameof(TaxChoices));
        Fill(value.Article);
    }

    private void Fill(ArticleDto article)
    {
        ArticleName = article.Name;
        Price = MoneyInputParser.Format(article.Price);
        SelectedTax = TaxChoices.First(c => c.Value == article.TaxCategory);
        SelectedAccount = Accounts.FirstOrDefault(a => a.Id == article.RevenueAccountId);
        StopSelling = !article.IsActive;
        NameError = PriceError = AccountError = Error = null;
        _savedSignature = Signature();
        OnPropertyChanged(nameof(IsDirty));
    }

    public IReadOnlyList<TaxCategoryChoice> TaxChoices =>
        CachedChoices(ref _taxChoices, texts => TaxCategoryChoice.CreateFor(texts, [_country], SelectedArticle?.Article.TaxCategory));

    public TaxCategoryChoice SelectedTax
    {
        get => _tax;
        set => SetChoice(ref _tax, value);
    }

    [ObservableProperty]
    public partial IReadOnlyList<RevenueAccountChoice> Accounts { get; private set; } = [];

    [ObservableProperty]
    public partial RevenueAccountChoice? SelectedAccount { get; set; }

    [ObservableProperty]
    public partial string ArticleName { get; set; } = "";

    /// <summary>Text des Betragsfelds; gelesen wird er beim Speichern.</summary>
    [ObservableProperty]
    public partial string Price { get; set; } = "";

    [ObservableProperty]
    public partial string Category { get; set; } = "";

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    [ObservableProperty]
    public partial string? PriceError { get; private set; }

    [ObservableProperty]
    public partial string? AccountError { get; private set; }

    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [RelayCommand]
    private Task ReloadAsync() => LoadAsync();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSaving { get; private set; }

    public bool IsDirty => Signature() != _savedSignature;

    /// <summary>Die Kassa hat gewechselt: es gelten die Steuerkategorien ihres Landes.</summary>
    public void UseCountry(FiscalCountry country)
    {
        _country = country;
        _taxChoices = null;
        OnPropertyChanged(nameof(TaxChoices));
        _tax = TaxChoices.FirstOrDefault(c => c.Value == _tax.Value) ?? TaxChoices[0];
        OnPropertyChanged(nameof(SelectedTax));
    }

    public async Task LoadAsync()
    {
        LoadError = null;
        var result = await _api.GetAsync<List<RevenueAccountDto>>("api/pos/revenue-accounts").ConfigureAwait(true);
        if (result.Value is not { } accounts)
        {
            LoadError = result.Error ?? T(TextKeys.Keys.Pos.ArticleForm.LoadErrorMessage);
            return;
        }

        if (IsEditing)
        {
            var articles = await _api.GetAsync<List<ArticleDto>>("api/pos/articles?includeInactive=true").ConfigureAwait(true);
            if (articles.Value is not { } list)
            {
                LoadError = articles.Error ?? T(TextKeys.Keys.Pos.ArticleForm.LoadErrorMessage);
                return;
            }

            Accounts = [.. accounts.Select(a => new RevenueAccountChoice(a.Id, $"{a.Code} {a.Name}"))];
            ArticleChoices = [.. list.Select(a => new ArticleChoice(a, a.IsActive ? a.Name : T(TextKeys.Keys.Pos.ArticleForm.StoppedChoice, new { name = a.Name })))];
            return;
        }

        var wasDirty = IsDirty;
        Accounts = [.. accounts.Select(a => new RevenueAccountChoice(a.Id, $"{a.Code} {a.Name}"))];
        SelectedAccount = DefaultAccount();
        if (!wasDirty)
        {
            _savedSignature = Signature();
            OnPropertyChanged(nameof(IsDirty));
        }
    }

    // Ein bestehender Artikel lässt sich erst nach einer Änderung speichern; ein neuer sofort, fehlende Angaben meldet das Feld.
    private bool CanSave() => !IsSaving && ShowFields && (!IsEditing || IsDirty);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (IsSaving)
        {
            return;
        }

        var price = MoneyInputParser.TryParse(Price);
        NameError = ArticleName.Trim().Length == 0 ? T(TextKeys.Keys.Pos.ArticleForm.NameError) : null;
        PriceError = price is null or <= 0 ? T(TextKeys.Keys.Pos.ArticleForm.PriceError) : null;
        AccountError = !IsEditing && SelectedAccount is null ? T(TextKeys.Keys.Pos.ArticleForm.AccountError) : null;
        if ((NameError, PriceError, AccountError) != (null, null, null))
        {
            FocusTarget = NameError is not null ? NameField : PriceError is not null ? PriceField : AccountField;
            return;
        }

        Error = null;
        IsSaving = true;
        var result = SelectedArticle is { } edited
            ? await _api.PutAsync<ArticleDto>($"api/pos/articles/{edited.Article.Id}", new ArticleUpdateInput(ArticleName.Trim(), price!.Value, _tax.Value, !StopSelling)).ConfigureAwait(true)
            : await _api.PostAsync<ArticleDto>("api/pos/articles",
                new ArticleInput(ArticleName.Trim(), price!.Value, _tax.Value, SelectedAccount!.Id, Category.Trim() is { Length: > 0 } category ? category : null)).ConfigureAwait(true);
        IsSaving = false;
        if (result.Value is not { } article)
        {
            Error = result.Error ?? T(TextKeys.Keys.Pos.ArticleForm.SaveError);
            return;
        }

        await _saved(article).ConfigureAwait(true);
    }

    [RelayCommand]
    private void Discard()
    {
        if (SelectedArticle is { } edited)
        {
            Fill(edited.Article);
            return;
        }

        ArticleName = "";
        Price = "";
        Category = "";
        SelectedTax = TaxChoices[0];
        SelectedAccount = DefaultAccount();
        NameError = PriceError = AccountError = Error = null;
    }

    [RelayCommand]
    private void CloseError() => Error = null;

    protected override void RenewChoiceLists()
    {
        var tax = _tax.Value;
        _taxChoices = null;
        OnPropertyChanged(nameof(TaxChoices));
        _tax = TaxChoices.First(c => c.Value == tax);
        OnPropertyChanged(nameof(SelectedTax));
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IsDirty))
        {
            SaveCommand.NotifyCanExecuteChanged();
        }

        if (e.PropertyName is not { } name || !Inputs.Contains(name))
        {
            return;
        }

        switch (name)
        {
            case nameof(ArticleName):
                NameError = null;
                break;
            case nameof(Price):
                PriceError = null;
                break;
            case nameof(SelectedAccount):
                AccountError = null;
                break;
        }

        OnPropertyChanged(nameof(IsDirty));
    }

    private RevenueAccountChoice? DefaultAccount() =>
        Accounts.FirstOrDefault(a => a.Name.StartsWith(DefaultAccountCode + " ", StringComparison.Ordinal)) ?? (Accounts.Count > 0 ? Accounts[0] : null);

    private string Signature() => string.Join('\u001f', ArticleName, Price, _tax.Value, SelectedAccount?.Id, Category, StopSelling);
}
