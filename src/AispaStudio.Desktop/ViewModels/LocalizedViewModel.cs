using System.Runtime.CompilerServices;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using Avalonia.Utilities;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// ViewModel mit Texten aus dem Katalog (ADR 0112): ab dem ersten Text folgen die berechneten Texte aus <paramref name="translated"/> dem
/// Sprachwechsel. Schon gespeicherte Meldungen bleiben stehen. Ohne Übersetzer gilt <see cref="Translations.German"/>.
/// </summary>
public abstract class LocalizedViewModel(ITranslator? translator, params string[] translated) : ViewModelBase, IWeakEventSubscriber<EventArgs>
{
    private bool _followsLanguage;

    /// <summary>Der Übersetzer, z. B. zum Weiterreichen an Teile des ViewModels.</summary>
    protected ITranslator Translator { get; } = translator ?? Translations.German;

    /// <summary>Text aus dem Katalog zum Schlüssel aus <see cref="TextKeys.Keys"/>.</summary>
    protected string T(string key, object? values = null)
    {
        FollowLanguage();
        return Translator.Translate(key, values);
    }

    /// <summary>
    /// Text der Zählzeile über einer Liste mit Suche (design.md 5.6): ohne Suche und Filter die Gesamtzahl („24 Personen“), sonst „9 von 24 Personen“.
    /// Zahlen mit Tausenderpunkt; Ein- und Mehrzahl richten sich nach der Gesamtzahl. Die Schlüssel tragen die Platzhalter shown und total.
    /// </summary>
    protected string ListCountText(string countKey, string filteredKey, int shown, int total, bool isFiltered)
    {
        string Number(int value) => value.ToString("#,##0", GermanNumbers.Format);
        return isFiltered
            ? T(filteredKey, new { count = total, shown = Number(shown), total = Number(total) })
            : T(countKey, new { count = total, total = Number(total) });
    }

    /// <summary>
    /// Gespeicherte Auswahlliste: entsteht beim ersten Lesen, und ab dann folgt das ViewModel dem Sprachwechsel, auch ohne einen Text über <see cref="T"/>.
    /// </summary>
    protected IReadOnlyList<TChoice> CachedChoices<TChoice>(ref IReadOnlyList<TChoice>? cache, Func<ITranslator, IReadOnlyList<TChoice>> create)
    {
        FollowLanguage();
        return cache ??= create(Translator);
    }

    /// <summary>
    /// Setter einer Auswahl aus einer gespeicherten Liste: beim Tausch der Liste schreibt die ComboBox kurz <c>null</c>; das bleibt ohne Wirkung,
    /// damit niemand eine leere Wahl liest. Liefert, ob sich die Wahl geändert hat.
    /// </summary>
    protected bool SetChoice<TChoice>(ref TChoice field, TChoice value, [CallerMemberName] string? name = null)
        where TChoice : class? => value is not null && SetProperty(ref field, value, name);

    private void FollowLanguage()
    {
        if (!_followsLanguage)
        {
            _followsLanguage = true;
            Translations.LanguageChanged.Subscribe(Translator, this);
        }
    }

    /// <summary>Beim Sprachwechsel, vor den Meldungen aus <c>translated</c>: hier werden gespeicherte Auswahllisten neu aufgebaut.</summary>
    protected virtual void RenewChoiceLists()
    {
    }

    /// <summary>
    /// Stelle der Auswahl in einer gespeicherten Liste, damit nach dem Neuaufbau derselbe Eintrag gewählt wird; ohne Liste gilt
    /// <paramref name="fallback"/>, die Vorgabe. Die ComboBox leert beim Tausch der Liste ihre Auswahl, deshalb erst danach wieder setzen.
    /// </summary>
    protected static int PositionOf<TChoice>(IReadOnlyList<TChoice>? choices, TChoice selected, int fallback = 0)
    {
        for (var i = 0; i < choices?.Count; i++)
        {
            if (Equals(choices[i], selected))
            {
                return i;
            }
        }

        return fallback;
    }

    void IWeakEventSubscriber<EventArgs>.OnEvent(object? sender, WeakEvent ev, EventArgs e)
    {
        RenewChoiceLists();
        foreach (var name in translated)
        {
            OnPropertyChanged(name);
        }
    }
}
