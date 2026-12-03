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
        if (!_followsLanguage)
        {
            _followsLanguage = true;
            Translations.LanguageChanged.Subscribe(Translator, this);
        }

        return Translator.Translate(key, values);
    }

    void IWeakEventSubscriber<EventArgs>.OnEvent(object? sender, WeakEvent ev, EventArgs e)
    {
        foreach (var name in translated)
        {
            OnPropertyChanged(name);
        }
    }
}
