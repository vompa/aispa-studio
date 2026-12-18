using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels.Pos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Artikel anlegen (T-373) ----------
public partial class PosViewModel
{
    /// <summary>Recht auf den Katalog (ManageCatalog); ohne es fehlt „Artikel anlegen“. Geprüft wird in der API.</summary>
    [ObservableProperty]
    public partial bool MayManageCatalog { get; set; }

    /// <summary>Seitenleiste „Artikel anlegen“; null, solange sie zu ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsArticleFormOpen), nameof(IsSidePanelOpen))]
    public partial PosArticleFormViewModel? ArticleForm { get; private set; }

    public bool IsArticleFormOpen
    {
        get => ArticleForm is not null;
        set
        {
            if (!value)
            {
                _ = CloseArticleFormAsync();
            }
        }
    }

    [RelayCommand]
    private Task OpenArticleFormAsync() => OpenArticleSidePanelAsync(editing: false);

    /// <summary>„Artikel bearbeiten“ (T-377): dieselbe Seitenleiste, zuerst mit der Auswahl des Artikels.</summary>
    [RelayCommand]
    private Task OpenArticleEditorAsync() => OpenArticleSidePanelAsync(editing: true);

    private async Task OpenArticleSidePanelAsync(bool editing)
    {
        if (IsArticleFormOpen || !await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            return;
        }

        CancelInvoice();
        VoucherSearch = null;
        PastClosings = null;
        PosArticleFormViewModel? form = null;
        form = new PosArticleFormViewModel(_api, Register?.Country ?? FiscalCountry.AT, article => ArticleSavedAsync(form!, article), Translator, editing);
        form.FocusTarget = editing ? PosArticleFormViewModel.ArticleChoiceField : PosArticleFormViewModel.NameField;
        ArticleForm = form;
        await form.LoadAsync().ConfigureAwait(true);
    }

    /// <summary>Kreuz und Esc: bei Eingaben fragt vorher „Eingaben verwerfen?“; „Weiter bearbeiten“ öffnet die Leiste wieder.</summary>
    private async Task CloseArticleFormAsync()
    {
        if (!await ConfirmDiscardArticleInputAsync().ConfigureAwait(true))
        {
            OnPropertyChanged(nameof(IsArticleFormOpen));
            OnPropertyChanged(nameof(IsSidePanelOpen));
        }
    }

    /// <summary>Schließt „Artikel anlegen“, bei Eingaben erst nach „Verwerfen“; falsch, wenn die Leiste offen bleibt.</summary>
    private async Task<bool> ConfirmDiscardArticleInputAsync()
    {
        if (ArticleForm is not { } form)
        {
            return true;
        }

        if (form.IsDirty)
        {
            var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Pos.View.Text11), T(form.IsEditing ? TextKeys.Keys.Pos.ArticleForm.EditDiscardMessage : TextKeys.Keys.Pos.ArticleForm.DiscardMessage),
                T(TextKeys.Keys.Common.Action.Discard), CancelText: T(TextKeys.Keys.Pos.View.Text13))).ConfigureAwait(true);
            if (!answer.IsConfirmed || ArticleForm != form)
            {
                return false;
            }
        }

        ArticleForm = null;
        return true;
    }

    private async Task ArticleSavedAsync(PosArticleFormViewModel form, ArticleDto article)
    {
        if (Articles.FirstOrDefault(a => a.Id == article.Id) is { } before)
        {
            Articles.Remove(before);
        }

        if (article.IsActive)
        {
            Articles.Add(article);
        }

        if (ArticleForm == form)
        {
            ArticleForm = null;
        }

        ShowToast(T(form.IsEditing ? TextKeys.Keys.Pos.ArticleForm.Updated : TextKeys.Keys.Pos.ArticleForm.Created, new { name = article.Name }));
        await LoadCatalogAsync(Register).ConfigureAwait(true);
    }
}
