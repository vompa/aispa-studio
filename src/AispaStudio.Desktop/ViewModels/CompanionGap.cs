using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Ein Hinweis „Unvollständig“ als Meldung der Leiste „KI und Hilfe“: Satz mit der Maske, in der die Angabe steht, und der Knopf „Jetzt ergänzen“ nur für Personen
/// mit dem Recht; sonst steht „Nur Leitung“ im Satz und es gibt keinen Knopf.
/// </summary>
public sealed record CompanionGap(string Message, string? ActionText, AssistantLink? Link)
{
    public bool HasAction => Link is not null;

    public static CompanionGap Of(AssistantIncomplete gap, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var message = gap.Hint is null
            ? texts.Translate(TextKeys.Keys.Companion.Gap.Message, new { text = gap.Text, where = gap.Where })
            : texts.Translate(TextKeys.Keys.Companion.Gap.MessageWithHint, new { text = gap.Text, where = gap.Where, hint = gap.Hint });
        return new(message, gap.Link?.Label, gap.Link);
    }
}
