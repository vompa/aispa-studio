using System.Diagnostics;
using I18Next.Net;
using I18Next.Net.Backends;
using I18Next.Net.Plugins;

namespace AispaStudio.Desktop.Localization;

/// <summary>
/// <see cref="ITranslator"/> mit I18Next.Net (ADR 0112): ein verkettetes Backend, heute nur mit dem eingebetteten Deutsch aus
/// <c>i18n/de/{namensraum}.json</c>; die Sprachen über die API kommen später als weiteres Glied dazu.
/// </summary>
public sealed class I18NextTranslator : ITranslator
{
    /// <summary>Standard und Rückfall je Schlüssel.</summary>
    public const string DefaultLanguage = "de";

    /// <summary>Pseudosprache für Tests auf abgeschnittenen Text: der deutsche Text, verlängert und mit Akzenten.</summary>
    public const string PseudoLanguage = "pseudo";

    /// <summary>Steht da, wenn ein Schlüssel auch im Deutschen fehlt; das verhindern Katalogtest und Analyzer schon beim Bauen.</summary>
    internal const string MissingText = "⚠";

    private readonly I18NextNet _i18n;

    /// <summary>Liest die in die App eingebetteten deutschen Wörterbücher.</summary>
    public I18NextTranslator()
        : this(new ChainedBackend(FuncBackend.FromStream(OpenEmbedded)))
    {
    }

    /// <summary>Mit einem eigenen Backend, z. B. für Tests mit Texten außerhalb des Katalogs.</summary>
    internal I18NextTranslator(ITranslationBackend backend)
    {
        var logger = new TraceLogger();
        var translator = new DefaultTranslator(backend, logger, new DefaultPluralResolver { JsonFormatVersion = JsonFormat.Version4 },
            new DefaultInterpolator(logger) { EscapeValues = false })
        {
            ReturnEmptyString = false,
        };
        var pseudo = new PseudoLocalizationOptions();
        pseudo.LanguagesToPseudo.Clear();
        pseudo.LanguagesToPseudo.Add(PseudoLanguage);
        translator.PostProcessors.Add(new PseudoLocalizationPostProcessor(pseudo));
        _i18n = new I18NextNet(backend, translator, null!) { Language = DefaultLanguage };
        _i18n.SetFallbackLanguages(DefaultLanguage);
        _i18n.LanguageChanged += (_, _) => LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public string Language => _i18n.Language;

    /// <inheritdoc />
    public event EventHandler? LanguageChanged;

    /// <inheritdoc />
    public void ChangeLanguage(string language) => _i18n.Language = language;

    /// <inheritdoc />
    public string Translate(string key, object? values = null)
    {
        var name = ToI18NextKey(key);
        if (!_i18n.Exists(name, values))
        {
            Trace.TraceWarning($"Text {key} fehlt im Wörterbuch.");
            return MissingText;
        }

        var text = _i18n.T(name, WithPseudo(values));
        return string.IsNullOrEmpty(text) ? MissingText : text;
    }

    /// <summary>Aus der Schreibweise des Katalogs (<c>login.setup.title</c>) wird die von i18next (<c>login:setup.title</c>).</summary>
    internal static string ToI18NextKey(string key)
    {
        if (key.Contains(':', StringComparison.Ordinal))
        {
            return key;
        }

        var dot = key.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? key : $"{key[..dot]}:{key[(dot + 1)..]}";
    }

    /// <summary>Die Pseudosprache greift in I18Next.Net nur mit <c>postProcess</c> in den Werten, nicht schon durch die Sprache.</summary>
    private object? WithPseudo(object? values)
    {
        if (Language != PseudoLanguage)
        {
            return values;
        }

        var merged = values switch
        {
            null => [],
            IDictionary<string, object> dictionary => new Dictionary<string, object>(dictionary),
            _ => values.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(values)!),
        };
        merged["postProcess"] = PseudoLanguage;
        return merged;
    }

    /// <summary>
    /// Die Pseudosprache liest das Deutsch; andere Sprachen kommen nicht aus der App. Ohne Datei erwartet I18Next.Net <c>null</c>
    /// (ein leerer Datenstrom wäre ungültiges JSON) und fällt dann auf Deutsch zurück.
    /// </summary>
    private static Stream OpenEmbedded(string language, string ns)
    {
        var source = language == PseudoLanguage ? DefaultLanguage : language;
        return typeof(I18NextTranslator).Assembly.GetManifestResourceStream($"i18n.{source}.{ns}.json")!;
    }
}
