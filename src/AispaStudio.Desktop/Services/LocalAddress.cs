namespace AispaStudio.Desktop.Services;

/// <summary>Adressen, die nur der PC selbst erreicht; ein QR-Code dafür führt am Tablet oder Handy ins Leere.</summary>
public static class LocalAddress
{
    public static bool IsLocal(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var address) && address.IsLoopback;
}
