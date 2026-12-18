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
    private readonly Dictionary<(string Type, string Method), List<ParameterListSyntax>> _methods = [];
    private readonly Dictionary<string, List<ParameterListSyntax>> _constructors = new(StringComparer.Ordinal);
    private readonly HashSet<string> _types = new(StringComparer.Ordinal);

    public TypeIndex(IEnumerable<SyntaxTree> trees)
    {
        var declared = trees.SelectMany(t => t.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()).ToList();
        foreach (var type in declared)
        {
            AddSignatures(type);
        }

        foreach (var type in declared.OfType<ClassDeclarationSyntax>())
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

    /// <summary>
    /// Name des string-Parameters, den das Argument trifft, nur aus dem Quelltext: bei <c>new T(…)</c> die Konstruktoren von T, bei einem
    /// Aufruf ohne Empfänger die lokalen Funktionen und die Methoden der eigenen Klassen samt Basisklassen, bei <c>Typ.M(…)</c> die des
    /// Typs; mit anderem Empfänger nur für Meldungsaufrufe (<paramref name="anyReceiver"/>). Passen mehrere Deklarationen, müssen alle
    /// denselben string-Parameter treffen; sonst und bei fremden Aufrufen null.
    /// </summary>
    public string? TargetParameter(ArgumentSyntax argument, bool anyReceiver)
    {
        var list = (ArgumentListSyntax)argument.Parent!;
        var candidates = list.Parent switch
        {
            ObjectCreationExpressionSyntax creation => _constructors.GetValueOrDefault(SimpleName(creation.Type)) ?? [],
            InvocationExpressionSyntax { Expression: SimpleNameSyntax name } => Own(name, name.Identifier.ValueText),
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax } access } =>
                Own(access, access.Name.Identifier.ValueText),
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } access }
                when _types.Contains(receiver.Identifier.ValueText) =>
                _methods.GetValueOrDefault((receiver.Identifier.ValueText, access.Name.Identifier.ValueText)) ?? [],
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } when anyReceiver =>
                [.. _methods.Where(m => m.Key.Method == access.Name.Identifier.ValueText).SelectMany(m => m.Value)],
            _ => [],
        };
        var hits = candidates.Where(c => Accepts(c, list)).Select(c => StringParameter(c, list, argument)).Distinct().ToList();
        return hits.Count == 1 ? hits[0] : null;
    }

    private List<ParameterListSyntax> Own(SyntaxNode call, string method)
    {
        var local = call.Ancestors().SelectMany(a => a.ChildNodes().OfType<LocalFunctionStatementSyntax>())
            .FirstOrDefault(f => f.Identifier.ValueText == method);
        if (local is not null)
        {
            return [local.ParameterList];
        }

        foreach (var type in call.Ancestors().OfType<TypeDeclarationSyntax>())
        {
            var found = new List<ParameterListSyntax>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var open = new Stack<string>([type.Identifier.ValueText]);
            while (open.TryPop(out var current))
            {
                if (!seen.Add(current))
                {
                    continue;
                }

                found.AddRange(_methods.GetValueOrDefault((current, method)) ?? []);
                foreach (var next in _bases.GetValueOrDefault(current) ?? [])
                {
                    open.Push(next);
                }
            }

            if (found.Count > 0)
            {
                return found;
            }
        }

        return [];
    }

    private static bool Accepts(ParameterListSyntax parameters, ArgumentListSyntax arguments)
    {
        var all = parameters.Parameters;
        var isParams = all.Count > 0 && all[^1].Modifiers.Any(SyntaxKind.ParamsKeyword);
        var required = all.Count(p => p.Default is null && !p.Modifiers.Any(SyntaxKind.ParamsKeyword));
        return (isParams || arguments.Arguments.Count <= all.Count) && arguments.Arguments.Count >= required
            && arguments.Arguments.All(a => a.NameColon is null || all.Any(p => p.Identifier.ValueText == a.NameColon.Name.Identifier.ValueText));
    }

    private static string? StringParameter(ParameterListSyntax parameters, ArgumentListSyntax arguments, ArgumentSyntax argument)
    {
        var all = parameters.Parameters;
        var parameter = argument.NameColon is { } named
            ? all.First(p => p.Identifier.ValueText == named.Name.Identifier.ValueText)
            : all[Math.Min(arguments.Arguments.IndexOf(argument), all.Count - 1)];
        var type = parameter.Modifiers.Any(SyntaxKind.ParamsKeyword) && parameter.Type is ArrayTypeSyntax array ? array.ElementType : parameter.Type;
        return type is not null && IsString(type) ? parameter.Identifier.ValueText : null;
    }

    // Methoden, Konstruktoren und primäre Konstruktoren aller Typen, auch der Records.
    private void AddSignatures(TypeDeclarationSyntax type)
    {
        var name = type.Identifier.ValueText;
        _types.Add(name);
        if (type.ParameterList is { } primary)
        {
            Signatures(_constructors, name).Add(primary);
        }

        foreach (var member in type.Members)
        {
            switch (member)
            {
                case ConstructorDeclarationSyntax constructor when !constructor.Modifiers.Any(SyntaxKind.StaticKeyword):
                    Signatures(_constructors, name).Add(constructor.ParameterList);
                    break;
                case MethodDeclarationSyntax method:
                    Signatures(_methods, (name, method.Identifier.ValueText)).Add(method.ParameterList);
                    break;
            }
        }
    }

    private static List<ParameterListSyntax> Signatures<TKey>(Dictionary<TKey, List<ParameterListSyntax>> map, TKey key)
        where TKey : notnull
    {
        if (!map.TryGetValue(key, out var list))
        {
            map[key] = list = [];
        }

        return list;
    }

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
