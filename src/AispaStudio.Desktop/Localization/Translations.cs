using System.Collections.Concurrent;
using System.ComponentModel;
using Avalonia.Utilities;

namespace AispaStudio.Desktop.Localization;

/// <summary>
/// Die Übersetzung der laufenden App für AXAML (<see cref="TExtension"/>). Bewusste Ausnahme von „kein statischer Zustand“:
/// Markup-Erweiterungen entstehen im XAML-Lader und bekommen nichts über den Konstruktor. ViewModels bekommen den Übersetzer
/// über ihren Konstruktor; die App reicht ihnen <see cref="Current"/> weiter.
/// </summary>
public static class Translations
{
    private static readonly ConcurrentDictionary<string, TranslatedText> Texts = new(StringComparer.Ordinal);

    /// <summary>Der Übersetzer der App; die Sprache wechselt über <see cref="ITranslator.ChangeLanguage"/>.</summary>
    public static ITranslator Current { get; } = new I18NextTranslator();

    /// <summary>
    /// Immer Deutsch: für ViewModels ohne übergebenen Übersetzer (Tests). Wechselt nie die Sprache, damit ein Test, der
    /// <see cref="Current"/> umschaltet, keine parallel laufenden Tests stört.
    /// </summary>
    public static ITranslator German { get; } = new I18NextTranslator();

    /// <summary>Meldet den Sprachwechsel schwach weiter, damit ein ViewModel nach der Anmeldung nicht am Übersetzer hängen bleibt.</summary>
    public static readonly WeakEvent<ITranslator, EventArgs> LanguageChanged =
        WeakEvent.Register<ITranslator>((t, h) => t.LanguageChanged += h, (t, h) => t.LanguageChanged -= h);

    /// <summary>Ein Text je Schlüssel, geteilt von allen Bindungen an diesen Schlüssel.</summary>
    internal static TranslatedText Text(string key) => Texts.GetOrAdd(key, k => new TranslatedText(Current, k));
}

/// <summary>Ein übersetzter Text als Quelle einer Bindung; meldet bei einem Sprachwechsel den neuen Wortlaut.</summary>
public sealed class TranslatedText : INotifyPropertyChanged, IWeakEventSubscriber<EventArgs>
{
    private readonly ITranslator _translator;
    private readonly string _key;

    internal TranslatedText(ITranslator translator, string key)
    {
        _translator = translator;
        _key = key;
        Translations.LanguageChanged.Subscribe(translator, this);
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Der Text in der gewählten Sprache.</summary>
    public string Value => _translator.Translate(_key);

    void IWeakEventSubscriber<EventArgs>.OnEvent(object? sender, WeakEvent ev, EventArgs e) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
}
