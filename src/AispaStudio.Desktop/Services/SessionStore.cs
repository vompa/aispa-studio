using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace AispaStudio.Desktop.Services;

/// <summary>
/// Unter Windows im Benutzerprofil, verschlüsselt mit DPAPI: nur dasselbe Windows-Konto auf demselben PC kann es lesen.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsSessionStore(string fileName = "anmeldung.bin", string? folder = null) : ISessionStore
{
    private readonly string _filePath = Path.Combine(
        folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AispaStudio"), fileName);

    public string? Load()
    {
        try
        {
            return File.Exists(_filePath) ? LoadStrict() : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public string? LoadStrict()
    {
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(_filePath), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public void Save(string cookie)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        File.WriteAllBytes(_filePath, ProtectedData.Protect(Encoding.UTF8.GetBytes(cookie), null, DataProtectionScope.CurrentUser));
    }

    public void Clear()
    {
        try
        {
            File.Delete(_filePath);
        }
        catch (DirectoryNotFoundException)
        {
            // Kein Profilordner: Es gibt nichts zu löschen.
        }
    }
}
