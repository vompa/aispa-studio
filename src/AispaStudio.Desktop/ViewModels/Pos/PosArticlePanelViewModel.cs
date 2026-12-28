using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels.Pos;

/// <summary>Reiter der Verkaufsspalte der Kassa.</summary>
public enum PosArticleTab
{
    Articles,
    Vouchers,
}

/// <summary>Was die Artikelspalte gerade zeigt; daraus folgt, welche der Sammlungen gefüllt sind.</summary>
public enum PosArticleMode
{
    /// <summary>Bis zwölf Artikel: eine einfache Liste (<see cref="PosArticlePanelViewModel.ArticleRows"/>).</summary>
    Simple,

    /// <summary>Häufig verkauft und Warengruppen mit Anzahl.</summary>
    Overview,

    /// <summary>Artikel einer Warengruppe, alphabetisch.</summary>
    Group,

    /// <summary>Alle Artikel mit Buchstabenköpfen (<see cref="PosArticlePanelViewModel.LetterSections"/>).</summary>
    Alphabetical,

    /// <summary>Treffer der Suche nach Rang.</summary>
    Search,
}

/// <summary>Warengruppe in der Übersicht. <c>Key</c> ist die Warengruppe, bei „Ohne Warengruppe“ leer; <c>AccessibleName</c> nennt für den Screenreader Gruppe und Anzahl.</summary>
public sealed record PosArticleGroupRow(string? Key, string Title, int Count, string AccessibleName);

/// <summary>Buchstabenkopf mit seinen Artikeln in „Alle Artikel von A bis Z“.</summary>
public sealed record PosArticleLetterSection(string Letter, IReadOnlyList<PosArticleRow> Rows);

/// <summary>
/// Ein Artikel der Spalte. Die Zeile bleibt für den Artikel dieselbe, auch wenn sich Suche oder Rechnung ändern, damit die Auswahl stehen bleibt.
/// </summary>
public sealed partial class PosArticleRow(PosCatalogArticleDto article, string priceText, string? stockText, Func<PosArticleRow, Task> add) : ObservableObject
{
    public PosCatalogArticleDto Article { get; } = article;

    /// <summary>Artikel auf die Rechnung legen; die Auswahl in der Liste bleibt stehen.</summary>
    /// <summary>Auch während der erste Klick noch läuft: Jeder Klick ist ein Stück (T-508).</summary>
    public IAsyncRelayCommand AddCommand => field ??= new AsyncRelayCommand(() => add(this), AsyncRelayCommandOptions.AllowConcurrentExecutions);

    /// <summary>Name für den Screenreader wie angezeigt: „Serum Hyaluron 30 ml, 49,00 €, noch 3, 2 auf der Rechnung“.</summary>
    public string AccessibleName => AccessibleNames.Join(Name, PriceText, StockText, BillQuantityAccessible);

    public Guid Id => Article.Id;

    public string Name => Article.Name;

    public string PriceText { get; } = priceText;

    /// <summary>„Bestand 0“ oder „noch 3“; leer, wenn der Bestand ausreicht oder das Material fehlt.</summary>
    public string? StockText { get; } = stockText;

    public bool HasStockText => StockText is not null;

    /// <summary>Der Name in Stücken; bei der Suche ist der passende Teil <c>IsMatch</c> (halbfett).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TextSegment> Segments { get; set; } = [new TextSegment(article.Name, false)];

    /// <summary>Zweite Zeile bei Suchtreffern: die Warengruppe.</summary>
    [ObservableProperty]
    public partial string? SecondLine { get; set; }

    /// <summary>Menge dieses Artikels auf der Rechnung; 0 = nicht drauf.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBillQuantity))]
    public partial int BillQuantity { get; set; }

    public bool HasBillQuantity => BillQuantity > 0;

    /// <summary>„2 ×“ neben dem Artikel.</summary>
    [ObservableProperty]
    public partial string? BillQuantityText { get; set; }

    /// <summary>Für den Screenreader: „2 auf der Rechnung“.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial string? BillQuantityAccessible { get; set; }
}

/// <summary>
/// Artikelspalte der Kassa: Reiter, Suche, Warengruppen und die Artikelliste, ohne Gestaltung. Sie bekommt den Katalog und die Rechnung von der Kassa
/// und legt Artikel über <c>add</c> auf die Rechnung; der Zustand (Reiter, Suche, Gruppe) liegt hier, nicht in der Ansicht.
/// </summary>
public sealed partial class PosArticlePanelViewModel : LocalizedViewModel
{
    /// <summary>Bis zu dieser Zahl an Artikeln gibt es nur die einfache Liste.</summary>
    public const int SimpleListMax = 12;

    private static readonly StringComparer ByName = StringComparer.Create(CultureInfo.GetCultureInfo("de"), true);

    private readonly Func<Guid, Task> _add;
    private readonly Func<Guid?, string, string?, Action?, Task> _scan;
    private readonly Func<decimal, string> _format;
    private readonly List<PosArticleRow> _rows = [];
    private readonly List<Guid> _frequent = [];
    private PosArticleGroupRow? _group;
    private bool _showAll;

    public PosArticlePanelViewModel(Func<Guid, Task> add, Func<decimal, string> format, ITranslator? translator = null, Func<Guid?, string, string?, Action?, Task>? scan = null)
        : base(translator, nameof(SearchPlaceholder), nameof(FrequentTitle), nameof(GroupsTitle), nameof(NoHitsText), nameof(HitCountText))
    {
        _add = add;
        _scan = scan ?? ((id, _, _, _) => id is { } known ? add(known) : Task.CompletedTask);
        _format = format;
    }

    public string SearchPlaceholder => T(TextKeys.Keys.Pos.ArticlePanel.SearchPlaceholder);

    public string FrequentTitle => T(TextKeys.Keys.Pos.ArticlePanel.FrequentTitle);

    public string GroupsTitle => T(TextKeys.Keys.Pos.ArticlePanel.GroupsTitle);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsArticlesTab), nameof(IsVouchersTab), nameof(ShowKeyHelp))]
    public partial PosArticleTab SelectedTab { get; set; }

    public bool IsArticlesTab => SelectedTab == PosArticleTab.Articles;

    public bool IsVouchersTab => SelectedTab == PosArticleTab.Vouchers;

    /// <summary>Text im Suchfeld; jedes Wort zählt, die Reihenfolge ist egal.</summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    /// <summary>Hinweis unter dem Suchfeld, zum Beispiel „Mit ↓ wählen, mit Enter hinzufügen.“; leer, sobald sich Suche oder Ansicht ändern.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowKeyHelp))]
    public partial string? StatusText { get; private set; }

    /// <summary>
    /// Fehler am Suchfeld: ein Code, der zu keinem Artikel gehört. Die Rechnung bleibt unverändert; die Meldung endet, sobald jemand Text tippt, die Rechnung oder die Kasse
    /// wechselt oder der nächste Artikel gebucht ist.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchError))]
    public partial string? SearchError { get; private set; }

    public bool HasSearchError => !string.IsNullOrEmpty(SearchError);

    /// <summary>Die Tastenhilfe steht nur im Reiter „Artikel“ und solange keine Meldung dort steht.</summary>
    public bool ShowKeyHelp => IsArticlesTab && string.IsNullOrEmpty(StatusText);

    [ObservableProperty]
    public partial PosArticleMode Mode { get; private set; } = PosArticleMode.Simple;

    /// <summary>Die „Häufig verkauft“ der Übersicht (bis zu acht).</summary>
    public ObservableCollection<PosArticleRow> FrequentRows { get; } = [];

    /// <summary>Warengruppen der Übersicht, alphabetisch, „Ohne Warengruppe“ zuletzt; „Alle Artikel von A bis Z“ ist <see cref="ShowAllCommand"/>.</summary>
    public ObservableCollection<PosArticleGroupRow> GroupRows { get; } = [];

    /// <summary>Artikel der einfachen Liste, einer Warengruppe oder der Suche.</summary>
    public ObservableCollection<PosArticleRow> ArticleRows { get; } = [];

    /// <summary>Artikel von A bis Z, nach Anfangsbuchstaben gruppiert.</summary>
    public ObservableCollection<PosArticleLetterSection> LetterSections { get; } = [];

    public bool HasFrequent => FrequentRows.Count > 0;

    public bool IsOverview => Mode == PosArticleMode.Overview;

    public bool IsAlphabetical => Mode == PosArticleMode.Alphabetical;

    /// <summary>In einer Warengruppe oder in „Alle Artikel“ steht über der Liste der Weg zurück mit Titel und Anzahl.</summary>
    public bool HasBackHeader => Mode is PosArticleMode.Group or PosArticleMode.Alphabetical;

    /// <summary>Eine Liste von Zeilen steht da: einfache Liste, Warengruppe oder Treffer.</summary>
    public bool HasArticleList => Mode is PosArticleMode.Simple or PosArticleMode.Group or PosArticleMode.Search && ArticleRows.Count > 0;

    /// <summary>Die Suche hat Treffer; darüber steht deren Zahl.</summary>
    public bool HasHits => Mode == PosArticleMode.Search && ListCount > 0;

    /// <summary>Titel über der Liste in Gruppe und A bis Z: Warengruppe oder „Alle Artikel“.</summary>
    [ObservableProperty]
    public partial string? ListTitle { get; private set; }

    /// <summary>Zahl der Artikel in der Liste (Gruppe, A bis Z oder Treffer).</summary>
    [ObservableProperty]
    public partial int ListCount { get; private set; }

    /// <summary>„4 von 120 Artikeln“ über den Suchtreffern: Treffer und alle Artikel der Kassa (design.md 5.6). Die Zeile steht nur in der Suche, deshalb gibt es keinen Text ohne „von“.</summary>
    public string HitCountText => ListCountText(TextKeys.Keys.Pos.ArticlePanel.HitCount, TextKeys.Keys.Pos.ArticlePanel.HitCount, ListCount, _rows.Count, isFiltered: true);

    /// <summary>Die Suche hat nichts gefunden: „Kein Artikel zu „xyz“.“.</summary>
    public bool HasNoHits => Mode == PosArticleMode.Search && ListCount == 0;

    public string NoHitsText => T(TextKeys.Keys.Pos.ArticlePanel.NoHits, new { query = SearchText.Trim() });

    /// <summary>Es gibt eine Suche oder Gruppe, die „Zurück“ verlassen kann.</summary>
    public bool CanGoBack => SearchText.Trim().Length > 0 || _group is not null || _showAll;

    /// <summary>Der Katalog ist geladen (auch der Rückfall aus den Artikeln der Kassa).</summary>
    public bool HasCatalog => _rows.Count > 0;

    /// <summary>Treffer der Artikelsuche über die Zeilen der Spalte, nach Rang; dieselbe Quelle wie die Liste der Suche.</summary>
    public IReadOnlyList<ArticleHit> Find(string query) =>
        ArticleSearch.Find(_rows.Select(r => new ArticleSearchItem(r.Id, r.Name, r.Article.Barcode, r.Article.Category)), query);

    /// <summary>
    /// Katalog der Kassa übernehmen (Artikel und die Ids der häufig verkauften); leer räumt die Spalte. Mit <paramref name="keepView"/> bleiben
    /// „A bis Z“ und die geöffnete Warengruppe offen, solange es sie noch gibt.
    /// </summary>
    public void Load(IReadOnlyList<PosCatalogArticleDto> articles, IReadOnlyList<Guid> frequent, bool keepView = false)
    {
        var quantities = _rows.ToDictionary(r => r.Id, r => r.BillQuantity);
        _rows.Clear();
        _rows.AddRange(articles.Select(article => new PosArticleRow(article, _format(article.Price), StockText(article), AddAsync)));
        _frequent.Clear();
        _frequent.AddRange(frequent);
        if (!keepView || (_group is { } group && !_rows.Any(r => GroupOf(r.Article) == (group.Key ?? ""))))
        {
            _group = null;
        }

        _showAll &= keepView;
        foreach (var row in _rows)
        {
            ShowQuantity(row, quantities.GetValueOrDefault(row.Id));
        }

        Refresh();
    }

    /// <summary>Menge je Artikel aus den Zeilen der Rechnung; die Zeilen der Spalte bleiben dieselben, nur „n ×“ ändert sich.</summary>
    public void SetBillLines(IEnumerable<BillLineDto> lines)
    {
        var quantities = lines.Where(l => l is { Kind: BillLineKind.Article, ArticleId: not null }).GroupBy(l => l.ArticleId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
        foreach (var row in _rows)
        {
            ShowQuantity(row, quantities.GetValueOrDefault(row.Id));
        }
    }

    [RelayCommand]
    private void ShowArticles() => SelectedTab = PosArticleTab.Articles;

    [RelayCommand]
    private void ShowVouchers() => SelectedTab = PosArticleTab.Vouchers;

    partial void OnSearchTextChanged(string value)
    {
        StatusText = null;
        // Ein Scanner tippt nur Ziffern: Die Meldung zum unbekannten Code bleibt stehen, bis jemand Text tippt oder der nächste Code unbekannt ist.
        if (!value.All(char.IsAsciiDigit))
        {
            SearchError = null;
        }

        Refresh();
    }

    /// <summary>Die Barcodes des Katalogs; an ihnen erkennt auch das Suchfeld der Kassa einen Scan hinter getipptem Text.</summary>
    internal IEnumerable<string?> Barcodes => _rows.Select(r => r.Article.Barcode);

    internal PosCatalogArticleDto? CatalogArticle(Guid? id, string? barcode) =>
        _rows.FirstOrDefault(r => r.Id == id || (barcode is not null && r.Article.Barcode == barcode))?.Article;

    internal void ClearSearchError() => SearchError = null;

    private bool _keptSearchError;

    /// <summary>Die Reihe ist abgearbeitet: Eine Meldung aus dieser Zeit endet mit der nächsten Eingabe.</summary>
    internal void KeepSearchErrorUntilNextInput() => _keptSearchError = true;

    internal void ClearKeptSearchError()
    {
        if (_keptSearchError)
        {
            SearchError = null;
        }
    }

    /// <summary>Warengruppe öffnen; „Alle Artikel“ ist <see cref="ShowAllCommand"/>.</summary>
    [RelayCommand]
    private void OpenGroup(PosArticleGroupRow group)
    {
        _group = group;
        _showAll = false;
        StatusText = null;
        Refresh();
    }

    /// <summary>„Alle Artikel von A bis Z“ öffnen.</summary>
    [RelayCommand]
    private void ShowAll()
    {
        _group = null;
        _showAll = true;
        StatusText = null;
        Refresh();
    }

    /// <summary>Esc-Stufen: erst die Suche leeren, dann die Gruppe (oder A bis Z) verlassen; sonst nichts. Liefert, ob etwas geschehen ist.</summary>
    public bool GoBack()
    {
        SearchError = null;
        if (SearchText.Length > 0)
        {
            SearchText = "";
            return true;
        }

        if (_group is null && !_showAll)
        {
            return false;
        }

        _group = null;
        _showAll = false;
        StatusText = null;
        Refresh();
        return true;
    }

    [RelayCommand]
    private void Back() => GoBack();

    /// <summary>Artikel auf die Rechnung; die Auswahl in der Liste bleibt stehen.</summary>
    [RelayCommand]
    private Task AddAsync(PosArticleRow row) => _add(row.Id);

    /// <summary>
    /// Enter im Suchfeld: ein genauer Barcode legt den Artikel auf die Rechnung (auch ohne Verbindung); ein Text, der wie ein Code aussieht, aber
    /// unbekannt ist, ändert die Rechnung nicht und meldet sich; alles andere sagt nur, wie man einen Treffer wählt.
    /// Der nächste Scan wartet nicht auf den vorigen, und das Feld ist nach einem Code leer, sonst klebten zwei Codes zusammen (T-508).
    /// </summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SubmitSearchAsync()
    {
        var (text, typed, tail) = ScanInput.Split(SearchText, Barcodes);
        if (text.Length == 0)
        {
            return;
        }

        if (_rows.FirstOrDefault(r => string.Equals(r.Article.Barcode, text, StringComparison.Ordinal)) is { } match)
        {
            SearchText = "";
            await _scan(match.Id, text, null, null).ConfigureAwait(true);
        }
        else if (typed is not null)
        {
            // Ob der ganze Text ein Code ist, weiß nur der Server.
            SearchText = "";
            await _scan(null, text, tail, () => SearchText = typed + SearchText).ConfigureAwait(true);
        }
        else if (text.Length >= ScanInput.CodeMinLength && text.All(char.IsAsciiDigit))
        {
            SearchText = "";
            _keptSearchError = false;
            SearchError = T(TextKeys.Keys.Pos.View.Error15, new { code = text });
        }
        else
        {
            StatusText = T(TextKeys.Keys.Pos.ArticlePanel.EnterHint);
        }
    }

    private void ShowQuantity(PosArticleRow row, int quantity)
    {
        row.BillQuantity = quantity;
        row.BillQuantityText = quantity > 0 ? T(TextKeys.Keys.Pos.ArticlePanel.OnBill, new { count = quantity }) : null;
        row.BillQuantityAccessible = quantity > 0 ? T(TextKeys.Keys.Pos.ArticlePanel.OnBillAccessible, new { count = quantity }) : null;
    }

    private string? StockText(PosCatalogArticleDto article) => article switch
    {
        { Stock: <= 0 } => T(TextKeys.Keys.Pos.ArticlePanel.StockZero),
        { Stock: { } stock, MinimumStock: { } minimum } when stock <= minimum => T(TextKeys.Keys.Pos.ArticlePanel.StockLow, new { count = stock.ToString("0.##", DisplayFormats.Current.ThreadCulture) }),
        _ => null,
    };

    private static string GroupOf(PosCatalogArticleDto article) => article.Category?.Trim() ?? "";

    private void Refresh()
    {
        FrequentRows.Clear();
        GroupRows.Clear();
        ArticleRows.Clear();
        LetterSections.Clear();
        foreach (var row in _rows)
        {
            row.Segments = [new TextSegment(row.Name, false)];
            row.SecondLine = null;
        }

        var query = SearchText.Trim();
        if (query.Length > 0)
        {
            ShowSearch(query);
        }
        else if (_rows.Count <= SimpleListMax)
        {
            Mode = PosArticleMode.Simple;
            ListTitle = null;
            Fill(_rows.OrderBy(r => r.Name, ByName));
        }
        else if (_showAll)
        {
            ShowAlphabetical();
        }
        else if (_group is { } group)
        {
            Mode = PosArticleMode.Group;
            ListTitle = group.Title;
            Fill(_rows.Where(r => GroupOf(r.Article) == (group.Key ?? "")).OrderBy(r => r.Name, ByName));
        }
        else
        {
            ShowOverview();
        }

        OnPropertyChanged(nameof(HasFrequent));
        OnPropertyChanged(nameof(IsOverview));
        OnPropertyChanged(nameof(IsAlphabetical));
        OnPropertyChanged(nameof(HasBackHeader));
        OnPropertyChanged(nameof(HasArticleList));
        OnPropertyChanged(nameof(HasHits));
        OnPropertyChanged(nameof(HasNoHits));
        OnPropertyChanged(nameof(HitCountText));
        OnPropertyChanged(nameof(NoHitsText));
        OnPropertyChanged(nameof(CanGoBack));
    }

    private void Fill(IEnumerable<PosArticleRow> rows)
    {
        foreach (var row in rows)
        {
            ArticleRows.Add(row);
        }

        ListCount = ArticleRows.Count;
    }

    private void ShowSearch(string query)
    {
        Mode = PosArticleMode.Search;
        ListTitle = null;
        var byId = _rows.ToDictionary(r => r.Id);
        foreach (var hit in Find(query))
        {
            var row = byId[hit.Id];
            row.Segments = hit.Segments;
            row.SecondLine = GroupOf(row.Article) is { Length: > 0 } group ? group : null;
            ArticleRows.Add(row);
        }

        ListCount = ArticleRows.Count;
    }

    private void ShowAlphabetical()
    {
        Mode = PosArticleMode.Alphabetical;
        ListTitle = T(TextKeys.Keys.Pos.ArticlePanel.AllArticlesTitle);
        ListCount = _rows.Count;
        foreach (var letter in _rows.OrderBy(r => r.Name, ByName).GroupBy(r => LetterOf(r.Name)))
        {
            LetterSections.Add(new PosArticleLetterSection(letter.Key, [.. letter]));
        }
    }

    private static string LetterOf(string name) =>
        ArticleSearch.Fold(name.TrimStart()) is { Length: > 0 } folded && char.IsLetter(folded[0]) ? char.ToUpperInvariant(folded[0]).ToString() : "#";

    private string GroupName(string title, int count) => T(TextKeys.Keys.Pos.ArticlePanel.GroupName, new { title, count });

    private void ShowOverview()
    {
        Mode = PosArticleMode.Overview;
        ListTitle = null;
        ListCount = _rows.Count;
        var byId = _rows.ToDictionary(r => r.Id);
        foreach (var row in _frequent.Where(byId.ContainsKey).Select(id => byId[id]))
        {
            FrequentRows.Add(row);
        }

        var groups = _rows.GroupBy(r => GroupOf(r.Article)).ToList();
        foreach (var group in groups.Where(g => g.Key.Length > 0).OrderBy(g => g.Key, ByName))
        {
            GroupRows.Add(new PosArticleGroupRow(group.Key, group.Key, group.Count(), GroupName(group.Key, group.Count())));
        }

        if (groups.FirstOrDefault(g => g.Key.Length == 0) is { } none)
        {
            var title = T(TextKeys.Keys.Pos.ArticlePanel.NoGroup);
            GroupRows.Add(new PosArticleGroupRow(null, title, none.Count(), GroupName(title, none.Count())));
        }
    }
}
