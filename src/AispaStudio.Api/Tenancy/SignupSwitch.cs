namespace AispaStudio.Api.Tenancy;

/// <summary>
/// Schalter des Betreibers <c>Tenancy:AllowSignup</c>: ob sich ohne Anmeldung weitere Spas registrieren lassen. Standard aus.
/// Das erste Spa einer leeren Datenbank geht immer, sonst käme ein neuer Server zu keiner Inhaberin.
/// </summary>
internal sealed record SignupSwitch(bool AllowsFurtherSpas)
{
    private const string Key = "Tenancy:AllowSignup";

    /// <summary>Leer oder fehlend gilt als aus (Compose setzt unbelegte Werte als leeren Text), sonst nur <c>true</c> oder <c>false</c>.</summary>
    public static SignupSwitch From(IConfiguration configuration)
    {
        var value = configuration[Key];
        if (string.IsNullOrWhiteSpace(value))
        {
            return new(false);
        }

        return bool.TryParse(value.Trim(), out var allowed)
            ? new(allowed)
            : throw new InvalidOperationException($"{Key} „{value}“ ist ungültig; erlaubt sind true und false.");
    }
}
