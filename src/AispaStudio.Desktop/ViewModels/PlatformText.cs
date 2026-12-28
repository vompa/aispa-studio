using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Texte zu Buchungen über Treatwell (ADR 0062): wie der Gast bezahlt und was die Rezeption noch tun muss.</summary>
public static class PlatformText
{
    /// <summary>„Vorab über Treatwell bezahlt: 35,00 €“ oder „Zahlt vor Ort“; <c>null</c>, wenn der Termin keine Plattformbuchung ist.</summary>
    public static string? Payment(PlatformPayment payment, decimal? prepaid, string? currency = null, ITranslator? translator = null, bool portal = false)
    {
        var text = translator ?? Translations.German;
        return payment switch
        {
            PlatformPayment.Prepaid => prepaid is { } amount
                ? text.Translate(portal ? TextKeys.Keys.Calendar.Platform.PortalPrepaidAmount : TextKeys.Keys.Calendar.Platform.PrepaidAmount,
                    new { amount = Money.Format(amount, currency) })
                : text.Translate(portal ? TextKeys.Keys.Calendar.Platform.PortalPrepaid : TextKeys.Keys.Calendar.Platform.Prepaid),
            PlatformPayment.OnSite => text.Translate(TextKeys.Keys.Calendar.Platform.OnSite),
            _ => null,
        };
    }

    public static string AcceptInPlatform(ITranslator? translator = null) => (translator ?? Translations.German).Translate(TextKeys.Keys.Calendar.Platform.Accept);

    public static string AcceptInPlatformHint(ITranslator? translator = null) => (translator ?? Translations.German).Translate(TextKeys.Keys.Calendar.Platform.AcceptHint);

    public static string MoveInPlatform(ITranslator? translator = null) => (translator ?? Translations.German).Translate(TextKeys.Keys.Calendar.Platform.Move);

    public static string MoveInPortal(ITranslator? translator = null) => (translator ?? Translations.German).Translate(TextKeys.Keys.Calendar.Platform.MovePortal);

    public static string AssignmentOpen(ITranslator? translator = null) => (translator ?? Translations.German).Translate(TextKeys.Keys.Calendar.Platform.AssignmentOpen);
}
