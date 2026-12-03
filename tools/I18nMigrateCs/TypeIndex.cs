using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace I18nMigrateCs;

/// <summary>
/// Basisklassen und string-Member aller Klassen der Windows-App, nur aus dem Syntaxbaum (ohne Kompilierung). Partielle Klassen werden
/// zusammengeführt; Namen gelten ohne Namensraum und ohne Typparameter.
/// </summary>
internal sealed class TypeIndex
{
    public const string Localized = "LocalizedViewModel";
    public const string ViewModelBase = "ViewModelBase";

    private readonly Dictionary<string, HashSet<string>> _bases = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _stringMembers = new(StringComparer.Ordinal);
    private readonly HashSet<string> _anyStringMember = new(StringComparer.Ordinal);

    public TypeIndex(IEnumerable<SyntaxTree> trees)
    {
        foreach (var type in trees.SelectMany(t => t.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()))
        {
            var name = type.Identifier.ValueText;
            var bases = Get(_bases, name);
            foreach (var baseType in type.BaseList?.Types ?? default)
            {
                bases.Add(SimpleName(baseType.Type));
            }

            var members = Get(_stringMembers, name);
            foreach (var member in StringMembers(type))
            {
                members.Add(member);
                _anyStringMember.Add(member);
            }
        }
    }

    /// <summary>Ob die Klasse über beliebig viele Stufen von <paramref name="baseName"/> erbt.</summary>
    public bool Inherits(string className, string baseName)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var open = new Stack<string>([className]);
        while (open.TryPop(out var current))
        {
            if (!seen.Add(current) || !_bases.TryGetValue(current, out var bases))
            {
                continue;
            }

            if (bases.Contains(baseName))
            {
                return true;
            }

            foreach (var next in bases)
            {
                open.Push(next);
            }
        }

        return false;
    }

    /// <summary>Ob <paramref name="member"/> in der Klasse oder einer ihrer Basisklassen als string deklariert ist.</summary>
    public bool IsStringMemberOf(string className, string member)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var open = new Stack<string>([className]);
        while (open.TryPop(out var current))
        {
            if (!seen.Add(current))
            {
                continue;
            }

            if (_stringMembers.TryGetValue(current, out var members) && members.Contains(member))
            {
                return true;
            }

            foreach (var next in _bases.GetValueOrDefault(current) ?? [])
            {
                open.Push(next);
            }
        }

        return false;
    }

    /// <summary>Ob irgendeine Klasse ein string-Member dieses Namens hat (Ziel auf einem anderen Objekt oder im Objektinitialisierer).</summary>
    public bool IsAnyStringMember(string member) => _anyStringMember.Contains(member);

    public static string SimpleName(TypeSyntax type) => type switch
    {
        QualifiedNameSyntax qualified => SimpleName(qualified.Right),
        GenericNameSyntax generic => generic.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => type.ToString(),
    };

    private static HashSet<string> Get(Dictionary<string, HashSet<string>> map, string key)
    {
        if (!map.TryGetValue(key, out var set))
        {
            set = new HashSet<string>(StringComparer.Ordinal);
            map[key] = set;
        }

        return set;
    }

    // Eigenschaften und Felder vom Typ string; Felder mit [ObservableProperty] ergeben eine Eigenschaft mit großem Anfangsbuchstaben.
    private static IEnumerable<string> StringMembers(ClassDeclarationSyntax type)
    {
        foreach (var member in type.Members)
        {
            switch (member)
            {
                case PropertyDeclarationSyntax property when IsString(property.Type):
                    yield return property.Identifier.ValueText;
                    break;
                case FieldDeclarationSyntax field when IsString(field.Declaration.Type):
                    var observable = field.AttributeLists.SelectMany(l => l.Attributes)
                        .Any(a => SimpleName(a.Name) is "ObservableProperty" or "ObservablePropertyAttribute");
                    foreach (var variable in field.Declaration.Variables)
                    {
                        var name = variable.Identifier.ValueText;
                        yield return name;
                        if (observable)
                        {
                            var trimmed = name.TrimStart('_');
                            yield return char.ToUpperInvariant(trimmed[0]) + trimmed[1..];
                        }
                    }

                    break;
            }
        }
    }

    private static bool IsString(TypeSyntax type) =>
        (type is NullableTypeSyntax nullable ? nullable.ElementType : type) is PredefinedTypeSyntax predefined
        && predefined.Keyword.IsKind(SyntaxKind.StringKeyword);
}
