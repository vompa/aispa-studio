using System.Text;
using System.Text.RegularExpressions;

namespace AispaStudio.Api.MailIntake.Mailboxes;

/// <summary>
/// Liest die Kopfzeile „Authentication-Results“ (RFC 8601), die der empfangende Mailserver nach SPF-, DKIM- und
/// DMARC-Prüfung einträgt. Bestätigt ist ein Absender nur, wenn DMARC bestanden hat oder DKIM bzw. SPF für die
/// Domain im „From“ bestanden haben. Kopfzeilen fremder Server zählen nicht, denn jeder Absender kann sie selbst mitschicken.
/// </summary>
public static partial class MailAuthentication
{
    /// <param name="headers">Alle Authentication-Results-Kopfzeilen, die oberste (zuletzt eingetragene) zuerst.</param>
    /// <param name="fromAddress">Absenderadresse aus „From“.</param>
    /// <param name="trustedServers">
    /// Kennungen (authserv-id) der eigenen Empfangsserver, z. B. „mx.example.at“ oder „spf.protection.outlook.com“.
    /// Leer: niemand ist bestätigt, denn auch die oberste Zeile kann vom Absender stammen.
    /// </param>
    public static bool IsVerified(IEnumerable<string> headers, string fromAddress, IReadOnlyCollection<string> trustedServers)
    {
        var at = fromAddress.LastIndexOf('@');
        if (at < 0)
        {
            return false;
        }

        var fromDomain = fromAddress[(at + 1)..].Trim().TrimEnd('>').ToLowerInvariant();
        // Es zählt nur die oberste Zeile: darunter kann der Absender eine mit der Kennung des eigenen Servers mitschicken.
        return headers.FirstOrDefault() is { } top && Split(top) is { } parts
            && trustedServers.Contains(ServerId(parts), StringComparer.OrdinalIgnoreCase)
            && Passes(parts, fromDomain);
    }

    /// <summary>
    /// Kennung des Servers in der obersten Kopfzeile, wenn sie wie ein Servername aussieht und die Zeile ein SPF-, DKIM- oder
    /// DMARC-Ergebnis trägt. Exchange Online beginnt ohne Kennung gleich mit „spf=pass“; dann gibt es nichts zu lernen.
    /// </summary>
    public static string? TopServerId(IEnumerable<string> headers) =>
        headers.FirstOrDefault() is { } top && Split(top) is { } parts && ServerId(parts) is { Length: <= 255 } id && ServerName().IsMatch(id)
            && parts.Skip(1).Any(part => Result().Match(part) is { Success: true } m && m.Groups["method"].Value.ToLowerInvariant() is "spf" or "dkim" or "dmarc")
            ? id.ToLowerInvariant()
            : null;

    private static string ServerId(List<string> parts) => parts[0].Trim().Split(' ', 2)[0];

    /// <summary>
    /// Zerlegt die Zeile an „;“. Zeichen in "…" trennen nicht, Kommentare in (…) fallen weg; <c>null</c>, wenn ein
    /// Anführungszeichen oder eine Klammer offen bleibt.
    /// </summary>
    private static List<string>? Split(string header)
    {
        var parts = new List<string>();
        var part = new StringBuilder();
        var (quoted, depth) = (false, 0);
        for (var i = 0; i < header.Length; i++)
        {
            var c = header[i];
            if (c == '\\' && (quoted || depth > 0) && i + 1 < header.Length)
            {
                if (depth == 0)
                {
                    part.Append(c).Append(header[i + 1]);
                }

                i++;
            }
            else if (depth > 0)
            {
                depth += c == '(' ? 1 : c == ')' ? -1 : 0;
            }
            else if (c == '"')
            {
                quoted = !quoted;
                part.Append(c);
            }
            else if (!quoted && c == '(')
            {
                depth++;
                part.Append(' ');
            }
            else if (!quoted && c == ';')
            {
                parts.Add(part.ToString());
                part.Clear();
            }
            else
            {
                part.Append(c);
            }
        }

        parts.Add(part.ToString());
        return quoted || depth > 0 ? null : parts;
    }

    private static bool Passes(List<string> parts, string fromDomain)
    {
        foreach (var part in parts.Skip(1))
        {
            if (Result().Match(part) is not { Success: true } m || !m.Groups["result"].Value.Equals("pass", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // DMARC prüft die Übereinstimmung mit „From“ selbst; header.from nennt die geprüfte Domain und muss dazu passen.
            var property = m.Groups["method"].Value.ToLowerInvariant() switch
            {
                "dmarc" => "header.from",
                "dkim" => "header.d",
                "spf" => "smtp.mailfrom",
                _ => null,
            };
            if (property is not null && Property(part, property) is { } value && Aligned(value, fromDomain))
            {
                return true;
            }
        }

        return false;
    }

    // Alle Angaben der Reihe nach lesen: so steht eine „Angabe“ innerhalb von "…" nie für sich.
    private static string? Property(string part, string name) =>
        Assignment().Matches(part).FirstOrDefault(m => m.Groups["key"].Value.Equals(name, StringComparison.OrdinalIgnoreCase))?.Groups["value"].Value;

    /// <summary>Gleiche Domain oder Subdomain (entspannte Übereinstimmung wie bei DMARC).</summary>
    private static bool Aligned(string value, string fromDomain)
    {
        var domain = value[(value.LastIndexOf('@') + 1)..].Trim('"').ToLowerInvariant();
        return domain.Contains('.', StringComparison.Ordinal)
            && (domain == fromDomain || domain.EndsWith($".{fromDomain}", StringComparison.Ordinal)
                || fromDomain.EndsWith($".{domain}", StringComparison.Ordinal));
    }

    [GeneratedRegex(@"^\s*(?<method>[a-z0-9-]+)\s*=\s*(?<result>[a-z]+)", RegexOptions.IgnoreCase)]
    private static partial Regex Result();

    [GeneratedRegex(@"(?<key>[a-z0-9.\-]+)\s*=\s*(?<value>(""(\\.|[^""\\])*""|[^\s""])+)", RegexOptions.IgnoreCase)]
    private static partial Regex Assignment();

    [GeneratedRegex(@"^[a-z0-9-]+(\.[a-z0-9-]+)+$", RegexOptions.IgnoreCase)]
    private static partial Regex ServerName();
}
