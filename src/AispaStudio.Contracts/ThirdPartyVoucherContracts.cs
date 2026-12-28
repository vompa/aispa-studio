namespace AispaStudio.Contracts;

/// <summary>Aussteller fremder Gutscheine (Portale, Stadtgutscheine, Wellness-Karten), gilt für das ganze Haus.</summary>
/// <param name="ReceptionNote">Hinweissatz für die Rezeption.</param>
/// <param name="NumberRequired">Die Gutscheinnummer ist Pflicht.</param>
/// <param name="BalanceStaysWithIssuer">Teilbeträge: Das Restguthaben bleibt beim Aussteller.</param>
/// <param name="IsServiceVoucher">Leistungsgutschein, der Betrag ist vorläufig.</param>
/// <param name="IsOther">Der feste Eintrag „Sonstiger Aussteller“: nicht umbenennbar, abschaltbar.</param>
public sealed record ThirdPartyVoucherIssuerDto(
    Guid Id, string Name, string? ReceptionNote, bool NumberRequired, bool BalanceStaysWithIssuer, bool IsServiceVoucher, bool IsActive, bool IsOther);

/// <summary>Eingabe zum Anlegen und Ändern; <paramref name="IsActive"/> <c>false</c> legt den Aussteller still.</summary>
public sealed record ThirdPartyVoucherIssuerInput(
    string Name, string? ReceptionNote = null, bool NumberRequired = false, bool BalanceStaysWithIssuer = false, bool IsServiceVoucher = false, bool IsActive = true);
