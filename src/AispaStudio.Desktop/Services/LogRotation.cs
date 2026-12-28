namespace AispaStudio.Desktop.Services;

/// <summary>
/// Dateiwechsel für die Protokolle, die nicht über Serilog laufen: ab der Höchstgröße wird aus <c>name.log</c> <c>name.1.log</c>,
/// ältere Stände rücken auf, der älteste fällt weg. Nur aufrufen, wenn niemand die Datei offen hält.
/// </summary>
public static class LogRotation
{
    public static void RotateIfTooLarge(string file, LogLimits? limits = null)
    {
        limits ??= new();
        try
        {
            var current = new FileInfo(file);
            if (!current.Exists || current.Length < limits.MaxSupportLogBytes)
            {
                return;
            }

            for (var number = limits.RetainedSupportLogs; number > 0; number--)
            {
                var source = number == 1 ? file : Numbered(file, number - 1);
                if (File.Exists(source))
                {
                    File.Move(source, Numbered(file, number), overwrite: true);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Gesperrt oder nicht beschreibbar: die Datei wächst weiter, Start und Sicherung gehen vor.
        }
    }

    private static string Numbered(string file, int number) => Path.ChangeExtension(file, $".{number}{Path.GetExtension(file)}");
}
