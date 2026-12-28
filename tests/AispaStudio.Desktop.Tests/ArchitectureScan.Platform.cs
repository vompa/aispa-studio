using System.Text.RegularExpressions;

namespace AispaStudio.Desktop.Tests;

/// <summary>Quelltext-Scan für ADR 0111: Windows-Aufrufe (native Funktionen, Registry, WebView2) tragen <c>[SupportedOSPlatform("windows")]</c>.</summary>
internal static partial class ArchitectureScan
{
    private const string WindowsMark = "SupportedOSPlatform(\"windows\")";
    private const string MemberIndent = "    ";
    private const string TypeIndent = "";

    /// <summary>
    /// Zeilen mit einem Windows-Aufruf ohne Kennzeichnung als „Datei:Zeile: Text“. Gekennzeichnet ist ein Aufruf, wenn das umgebende Mitglied
    /// (Methode, Eigenschaft, <c>extern</c>-Deklaration) oder der umgebende Typ das Attribut trägt. Erkennt die Ebenen an der Einrückung, die
    /// <c>dotnet format</c> vorgibt (Typ in Spalte 0, Mitglied mit vier Leerzeichen, Namespace dateiweit).
    /// </summary>
    public static IReadOnlyList<string> UnmarkedWindowsCalls(string path, string sourceText)
    {
        var lines = sourceText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var found = new List<string>();
        for (var index = 0; index < lines.Length; index++)
        {
            var text = lines[index].Trim();
            if (!text.StartsWith("//", StringComparison.Ordinal) && WindowsCall().IsMatch(text) && !IsMarked(lines, index))
            {
                found.Add($"{path}:{index + 1}: {text}");
            }
        }

        return found;
    }

    /// <summary>Der Name der Windows-API, die eine gefundene Zeile nutzt (für die Ausnahmenliste).</summary>
    public static string WindowsCallName(string line) => WindowsCall().Match(line).Groups["name"].Value;

    private static bool IsMarked(string[] lines, int index) =>
        HasMark(lines, Declaration(lines, index, MemberIndent)) || HasMark(lines, Declaration(lines, index, TypeIndent));

    // Die Zeile der Deklaration auf dieser Einrückung: unter einem Attribut die folgende Deklaration, sonst die nächste darüber.
    private static int Declaration(string[] lines, int index, string indent)
    {
        if (IsAt(lines[index], indent) && lines[index].TrimStart().StartsWith('['))
        {
            for (var next = index + 1; next < lines.Length; next++)
            {
                if (IsAt(lines[next], indent) && !IsDecoration(lines[next]))
                {
                    return next;
                }
            }

            return -1;
        }

        for (var previous = index; previous >= 0; previous--)
        {
            if (IsAt(lines[previous], indent) && !IsDecoration(lines[previous]) && lines[previous].Trim() is not ("{" or "}" or ""))
            {
                return previous;
            }
        }

        return -1;
    }

    // Die Deklaration selbst oder die Attribute direkt darüber (auch zwischen #pragma-Zeilen und Doku-Kommentaren) tragen die Kennzeichnung.
    private static bool HasMark(string[] lines, int declaration)
    {
        if (declaration < 0)
        {
            return false;
        }

        if (lines[declaration].Contains(WindowsMark, StringComparison.Ordinal))
        {
            return true;
        }

        for (var previous = declaration - 1; previous >= 0 && IsDecoration(lines[previous]); previous--)
        {
            if (lines[previous].Contains(WindowsMark, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAt(string line, string indent) => line.StartsWith(indent, StringComparison.Ordinal) && line.Length > indent.Length && line[indent.Length] != ' ';

    private static bool IsDecoration(string line)
    {
        var text = line.TrimStart();
        return text.StartsWith('[') || text.StartsWith('#') || text.StartsWith("//", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"(?<name>\[(?:DllImport|LibraryImport)\(|\bRegistry(?:Key)?\.|\bIWindowsWebView2PlatformHandle\b|\bWindowsWebView2EnvironmentRequestedEventArgs\b)")]
    private static partial Regex WindowsCall();
}
