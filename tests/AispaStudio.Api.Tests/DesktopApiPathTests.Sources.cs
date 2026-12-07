using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AispaStudio.Api.Tests;

public sealed partial class DesktopApiPathTests
{
    /// <summary>Ein Pfad als Text im Quelltext (Literal oder interpolierte Zeichenkette), Löcher als <see cref="Hole"/>.</summary>
    private sealed record ApiLiteral(string File, int Line, string Path);

    /// <summary>
    /// Ein Aufruf <c>Api.&lt;Methode&gt;Async(pfad, …)</c>. <see cref="Paths"/> sind die Pfade, die der Aufruf senden kann; <c>null</c>, wenn der Test sie nicht
    /// auflösen kann. <see cref="Composed"/>: das erste Argument ist kein Pfad-Literal, sondern eine Variable, ein Feld, ein Parameter oder ein Ausdruck daraus.
    /// </summary>
    private sealed record ApiCall(string File, int Line, string Name, string? TypeArgument, string Argument, IReadOnlyList<string>? Paths, bool Composed,
        IReadOnlySet<string> TypeParameters, bool IsRoute)
    {
        public string Key => $"{Path.GetFileName(File)}: {Name}({Argument})";
    }

    /// <summary>
    /// Liest den Quelltext nur als Syntaxbaum (Roslyn ohne semantisches Modell) und rechnet für jeden Aufruf aus, welche Pfade er senden kann:
    /// Literale, interpolierte Zeichenketten, <c>+</c>, <c>?:</c>, <c>??</c>, lokale Variablen (auch aus Tupeln und <c>is { } x</c>), Felder, Eigenschaften
    /// und Konstanten der Klasse (auch anderer Klassen über <c>Typ.Name</c>), Parameter über alle Aufrufstellen und kleine Hilfsmethoden wie <c>Path("x")</c>.
    /// </summary>
    private sealed partial class Sources
    {
        private const int MaxDepth = 8;
        private const int MaxTemplates = 64;

        /// <summary>Ein Loch wird nur durch Werte ersetzt, die wie ein Pfadteil aussehen, und nur bei höchstens zwölf Möglichkeiten.</summary>
        private const int MaxHoleValues = 12;

        private readonly List<(SyntaxTree Tree, string File)> _trees = [];
        private readonly Dictionary<string, List<TypeDeclarationSyntax>> _types = new(StringComparer.Ordinal);
        private readonly List<InvocationExpressionSyntax> _invocations = [];
        private readonly List<ObjectCreationExpressionSyntax> _creations = [];
        private readonly HashSet<(SyntaxNode, string)> _resolving = [];

        public Sources(IEnumerable<(string File, string Text)> files)
        {
            foreach (var (file, text) in files)
            {
                var tree = CSharpSyntaxTree.ParseText(text, path: file);
                _trees.Add((tree, file));
                var root = tree.GetRoot();
                foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (!_types.TryGetValue(type.Identifier.ValueText, out var list))
                    {
                        _types[type.Identifier.ValueText] = list = [];
                    }

                    list.Add(type);
                }

                _invocations.AddRange(root.DescendantNodes().OfType<InvocationExpressionSyntax>());
                _creations.AddRange(root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>());
            }
        }

        /// <summary>Jede Zeichenkette, die mit <c>api/</c> oder <c>/api/</c> beginnt; Kommentare sind keine Zeichenketten und fallen weg.</summary>
        public IEnumerable<ApiLiteral> Literals()
        {
            foreach (var (tree, file) in _trees)
            {
                foreach (var node in tree.GetRoot().DescendantNodes())
                {
                    var text = node switch
                    {
                        LiteralExpressionSyntax literal when literal.Token.Value is string value => value,
                        InterpolatedStringExpressionSyntax interpolated => Template(interpolated),
                        _ => null,
                    };
                    if (text is not null && Normalized(text) is { } path)
                    {
                        yield return new(file, Line(node), path);
                    }
                }
            }
        }

        /// <summary>Alle HTTP-Aufrufe an die API mit dem ersten Argument und den daraus aufgelösten Pfaden.</summary>
        public IEnumerable<ApiCall> Calls()
        {
            foreach (var invocation in _invocations)
            {
                if (ApiMethod(invocation) is not { } name || invocation.ArgumentList.Arguments.Count == 0)
                {
                    continue;
                }

                var argument = invocation.ArgumentList.Arguments[0].Expression;
                if (IsRoute(argument))
                {
                    yield return new(File(invocation), Line(invocation), name, TypeArgument(invocation), argument.ToString(), null, false, TypeParameters(invocation), true);
                    continue;
                }

                var paths = Eval(argument, Scope.Empty, 0);
                var resolved = paths is { Count: > 0 } && paths.All(p => Normalized(p) is not null)
                    ? paths.Select(p => Normalized(p)!).Distinct(StringComparer.Ordinal).ToList()
                    : null;
                var literal = argument switch
                {
                    LiteralExpressionSyntax text => text.Token.ValueText,
                    InterpolatedStringExpressionSyntax interpolated => Template(interpolated),
                    _ => null,
                };
                var composed = literal is null || Normalized(literal) is null;
                yield return new(File(invocation), Line(invocation), name, TypeArgument(invocation), argument.ToString(), resolved, composed,
                    TypeParameters(invocation), false);
            }
        }

        /// <summary>Typparameter der umgebenden Methoden, lokalen Funktionen und Klassen: ein Aufruf mit so einem Typ liest, was der Aufrufer bestimmt.</summary>
        private static HashSet<string> TypeParameters(SyntaxNode node) =>
            [.. node.Ancestors().SelectMany(a => a switch
            {
                MethodDeclarationSyntax method => method.TypeParameterList?.Parameters ?? [],
                LocalFunctionStatementSyntax function => function.TypeParameterList?.Parameters ?? [],
                TypeDeclarationSyntax type => type.TypeParameterList?.Parameters ?? [],
                _ => [],
            }).Select(p => p.Identifier.ValueText)];

        /// <summary>Das Argument ist ein Aufruf einer Route: <c>ApiRoutes.Gruppe.Name(…)</c>.</summary>
        private static bool IsRoute(ExpressionSyntax argument)
        {
            ExpressionSyntax current = argument is InvocationExpressionSyntax invocation ? invocation.Expression : argument;
            while (current is MemberAccessExpressionSyntax member)
            {
                current = member.Expression;
            }

            return !ReferenceEquals(current, argument) && current is IdentifierNameSyntax { Identifier.ValueText: "ApiRoutes" };
        }

        /// <summary>
        /// Die Routen aus <c>ApiRoutes.g.cs</c>: Schlüssel <c>Gruppe.Methode</c>, dazu die HTTP-Methode klein geschrieben und der Pfad (Löcher als <see cref="Hole"/>).
        /// Ohne diese Datei im Quelltext ist die Liste leer.
        /// </summary>
        public Dictionary<string, (string Method, string Path)> ApiRoutesOf()
        {
            var routes = new Dictionary<string, (string Method, string Path)>(StringComparer.Ordinal);
            foreach (var (tree, _) in _trees)
            {
                foreach (var outer in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Where(c => c.Identifier.ValueText == "ApiRoutes"))
                {
                    foreach (var group in outer.Members.OfType<ClassDeclarationSyntax>())
                    {
                        foreach (var method in group.Members.OfType<MethodDeclarationSyntax>())
                        {
                            if (method.ExpressionBody?.Expression is not ImplicitObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: >= 2 } creation)
                            {
                                continue;
                            }

                            var http = creation.ArgumentList.Arguments[0].Expression is MemberAccessExpressionSyntax verb ? verb.Name.Identifier.ValueText.ToLowerInvariant() : null;
                            var text = creation.ArgumentList.Arguments[1].Expression switch
                            {
                                LiteralExpressionSyntax literal => literal.Token.ValueText,
                                InterpolatedStringExpressionSyntax interpolated => Template(interpolated),
                                _ => null,
                            };
                            if (http is not null && text is not null && Normalized(text) is { } path)
                            {
                                routes[$"{group.Identifier.ValueText}.{method.Identifier.ValueText}"] = (http, path);
                            }
                        }
                    }
                }
            }

            return routes;
        }

        private string File(SyntaxNode node) => _trees.First(t => t.Tree == node.SyntaxTree).File;

        private static int Line(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

        /// <summary><c>/api/…</c> wie <c>api/…</c>; alles andere ist kein Pfad der API.</summary>
        private static string? Normalized(string text)
        {
            text = text.StartsWith("/api/", StringComparison.Ordinal) ? text[1..] : text;
            return text.StartsWith("api/", StringComparison.Ordinal) ? CollapsedHoles().Replace(text, Hole.ToString()) : null;
        }

        /// <summary>
        /// Name der HTTP-Methode, wenn der Aufruf an die API geht: über einen Empfänger, der <c>api</c> heißt (<c>_api</c>, <c>Api</c>, <c>_context.Api</c>),
        /// oder ohne Empfänger in einer Klasse, die die Methode erbt statt selbst zu deklarieren (<c>ApiClient</c>; nicht <c>SendAsync</c>, das dort die geschützte Fassung mit <c>HttpMethod</c> ist). Eigene Hilfsmethoden gleichen Namens zählen nicht.
        /// </summary>
        private string? ApiMethod(InvocationExpressionSyntax invocation)
        {
            switch (invocation.Expression)
            {
                case MemberAccessExpressionSyntax member when Methods.ContainsKey(member.Name.Identifier.ValueText):
                    var receiver = member.Expression switch
                    {
                        IdentifierNameSyntax id => id.Identifier.ValueText,
                        MemberAccessExpressionSyntax inner => inner.Name.Identifier.ValueText,
                        _ => null,
                    };
                    return receiver is not null && string.Equals(receiver.TrimStart('_'), "api", StringComparison.OrdinalIgnoreCase)
                        ? member.Name.Identifier.ValueText
                        : ForeignReceiver(member.Name.Identifier.ValueText, member.Expression, invocation);
                case MemberBindingExpressionSyntax binding when Methods.ContainsKey(binding.Name.Identifier.ValueText):
                    return ForeignReceiver(binding.Name.Identifier.ValueText, null, invocation);
                case SimpleNameSyntax simple when Methods.ContainsKey(simple.Identifier.ValueText) && simple.Identifier.ValueText is not ("SendAsync" or "SendFileAsync"):
                    var type = invocation.FirstAncestorOrSelf<TypeDeclarationSyntax>();
                    return type is not null && !Parts(type).SelectMany(t => t.Members).OfType<MethodDeclarationSyntax>().Any(m => m.Identifier.ValueText == simple.Identifier.ValueText)
                        ? simple.Identifier.ValueText
                        : null;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Ein schreibender Aufruf oder <c>SendAsync</c> über einen Empfänger, der nicht <c>api</c> heißt (<c>x.</c>, <c>x!.</c>, <c>x?.</c>, Aufrufergebnis), zählt trotzdem,
        /// wenn das erste Argument ein Pfad der API als Text oder eine Route ist. <c>this</c> und <c>base</c> zählen nicht: Dort stehen die Hilfsmethoden, die über
        /// <see cref="ApiMethod"/> ohne Empfänger gezählt werden. <c>StartPost</c> gehört nicht dazu.
        /// </summary>
        private static string? ForeignReceiver(string name, ExpressionSyntax? receiver, InvocationExpressionSyntax invocation)
        {
            if (receiver is ThisExpressionSyntax or BaseExpressionSyntax
                || !(name is "SendAsync" or "SendFileAsync" || TextWriteCalls.Contains(name))
                || invocation.ArgumentList.Arguments.Count == 0)
            {
                return null;
            }

            var argument = invocation.ArgumentList.Arguments[0].Expression;
            var text = argument switch
            {
                LiteralExpressionSyntax literal when literal.Token.Value is string value => value,
                InterpolatedStringExpressionSyntax interpolated => Template(interpolated),
                _ => null,
            };
            return IsRoute(argument) || (text is not null && Normalized(text) is not null) ? name : null;
        }

        private static string? TypeArgument(InvocationExpressionSyntax invocation) =>
            invocation.Expression switch
            {
                MemberAccessExpressionSyntax { Name: GenericNameSyntax generic } => generic.TypeArgumentList.Arguments.ToString(),
                MemberBindingExpressionSyntax { Name: GenericNameSyntax generic } => generic.TypeArgumentList.Arguments.ToString(),
                GenericNameSyntax generic => generic.TypeArgumentList.Arguments.ToString(),
                _ => null,
            };

        /// <summary>Alle Teile einer partiellen Klasse (auch aus anderen Dateien).</summary>
        private List<TypeDeclarationSyntax> Parts(TypeDeclarationSyntax type) =>
            _types.TryGetValue(type.Identifier.ValueText, out var parts) ? parts : [type];

        /// <summary>Teile der Klasse, ihrer äußeren Klassen und ihrer Basisklassen, soweit sie im Quelltext stehen.</summary>
        private IEnumerable<TypeDeclarationSyntax> Lookup(TypeDeclarationSyntax type)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<TypeDeclarationSyntax>(type.AncestorsAndSelf().OfType<TypeDeclarationSyntax>());
            while (queue.TryDequeue(out var next))
            {
                if (!seen.Add(next.Identifier.ValueText))
                {
                    continue;
                }

                foreach (var part in Parts(next))
                {
                    yield return part;
                    foreach (var baseType in part.BaseList?.Types ?? [])
                    {
                        if (SimpleName(baseType.Type) is { } name && _types.TryGetValue(name, out var bases))
                        {
                            bases.ForEach(queue.Enqueue);
                        }
                    }
                }
            }
        }

        private static string? SimpleName(TypeSyntax type) => type switch
        {
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            _ => null,
        };

        /// <summary>Parameter, die eine Hilfsmethode beim Auswerten ihres Rumpfs an Argumente bindet.</summary>
        private sealed record Scope(ImmutableDictionary<string, (ExpressionSyntax Expression, Scope Scope)> Bindings)
        {
            public static readonly Scope Empty = new(ImmutableDictionary<string, (ExpressionSyntax, Scope)>.Empty);
        }

        /// <summary>Alle Zeichenketten, die der Ausdruck annehmen kann (Löcher als <see cref="Hole"/>), oder <c>null</c>, wenn das nicht feststeht.</summary>
        private IReadOnlyList<string>? Eval(ExpressionSyntax expression, Scope scope, int depth)
        {
            if (depth > MaxDepth)
            {
                return null;
            }

            IReadOnlyList<string>? result = expression switch
            {
                LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.NullLiteralExpression) => [],
                LiteralExpressionSyntax literal when literal.Token.Value is string value => [value],
                InterpolatedStringExpressionSyntax interpolated => Interpolated(interpolated, scope, depth),
                BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression) => Product(Part(binary.Left, scope, depth), Part(binary.Right, scope, depth)),
                BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.CoalesceExpression) => Union(Eval(binary.Left, scope, depth + 1), Eval(binary.Right, scope, depth + 1)),
                ConditionalExpressionSyntax conditional => Union(Eval(conditional.WhenTrue, scope, depth + 1), Eval(conditional.WhenFalse, scope, depth + 1)),
                ParenthesizedExpressionSyntax parenthesized => Eval(parenthesized.Expression, scope, depth),
                PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression) => Eval(postfix.Operand, scope, depth),
                IdentifierNameSyntax identifier => Identifier(identifier, scope, depth + 1),
                MemberAccessExpressionSyntax member => Member(member, depth + 1),
                InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: PredefinedTypeSyntax, Name.Identifier.ValueText: "Create" } } create
                    when create.ArgumentList.Arguments.Count == 2 => Eval(create.ArgumentList.Arguments[1].Expression, scope, depth + 1),
                InvocationExpressionSyntax invocation => Helper(invocation, scope, depth + 1),
                _ => null,
            };
            return result is { Count: > MaxTemplates } ? null : result;
        }

        /// <summary>Teil einer Verkettung: was sich nicht auflösen lässt (eine Id, ein Datum), ist ein Loch.</summary>
        private IReadOnlyList<string> Part(ExpressionSyntax expression, Scope scope, int depth) => Eval(expression, scope, depth + 1) ?? [Hole.ToString()];

        private IReadOnlyList<string>? Interpolated(InterpolatedStringExpressionSyntax interpolated, Scope scope, int depth)
        {
            IReadOnlyList<string> result = [string.Empty];
            foreach (var content in interpolated.Contents)
            {
                result = Product(result, content switch
                {
                    InterpolatedStringTextSyntax text => [Text(text)],
                    InterpolationSyntax hole => HoleValues(hole, scope, depth),
                    _ => [Hole.ToString()],
                });
                if (result.Count > MaxTemplates)
                {
                    return null;
                }
            }

            return result;
        }

        /// <summary>Werte eines Lochs, wenn es höchstens zwölf sind und jeder wie ein Pfadteil aussieht; sonst bleibt es ein Loch.</summary>
        private IReadOnlyList<string> HoleValues(InterpolationSyntax hole, Scope scope, int depth) =>
            hole.FormatClause is null && Eval(hole.Expression, scope, depth + 1) is { Count: > 0 and <= MaxHoleValues } values && values.All(v => PathPart().IsMatch(v))
                ? values
                : [Hole.ToString()];

        /// <summary>Die Vorlage einer interpolierten Zeichenkette ohne Auflösung: jedes Loch wird <see cref="Hole"/>, <c>{{</c> wird <c>{</c>.</summary>
        private static string Template(InterpolatedStringExpressionSyntax interpolated) =>
            string.Concat(interpolated.Contents.Select(c => c is InterpolatedStringTextSyntax text ? Text(text) : Hole.ToString()));

        /// <summary>Text einer interpolierten Zeichenkette; <c>{{</c> und <c>}}</c> stehen außer in Rohtext für eine Klammer.</summary>
        private static string Text(InterpolatedStringTextSyntax text) =>
            text.Parent is InterpolatedStringExpressionSyntax interpolated
            && (interpolated.StringStartToken.IsKind(SyntaxKind.InterpolatedSingleLineRawStringStartToken)
                || interpolated.StringStartToken.IsKind(SyntaxKind.InterpolatedMultiLineRawStringStartToken))
                ? text.TextToken.ValueText
                : text.TextToken.ValueText.Replace("{{", "{", StringComparison.Ordinal).Replace("}}", "}", StringComparison.Ordinal);

        private static IReadOnlyList<string>? Union(IReadOnlyList<string>? first, IReadOnlyList<string>? second) =>
            first is null || second is null ? null : [.. first.Concat(second).Distinct(StringComparer.Ordinal)];

        private static IReadOnlyList<string> Product(IReadOnlyList<string> first, IReadOnlyList<string> second) =>
            [.. first.SelectMany(a => second.Select(b => a + b)).Distinct(StringComparer.Ordinal)];

        /// <summary>Ein Name: gebundener Parameter einer Hilfsmethode, lokale Variable, Parameter, Feld, Eigenschaft oder Konstante.</summary>
        private IReadOnlyList<string>? Identifier(IdentifierNameSyntax identifier, Scope scope, int depth)
        {
            var name = identifier.Identifier.ValueText;
            if (scope.Bindings.TryGetValue(name, out var bound))
            {
                return Eval(bound.Expression, bound.Scope, depth);
            }

            foreach (var owner in identifier.Ancestors())
            {
                if (owner is TypeDeclarationSyntax type)
                {
                    if (TypeMember(type, name, depth) is { } member)
                    {
                        return member.Values;
                    }

                    if (type.ParameterList?.Parameters.FirstOrDefault(p => p.Identifier.ValueText == name) is { } primary)
                    {
                        return Parameter(type, primary, depth);
                    }

                    return null;
                }

                if (owner is not (BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax or AccessorDeclarationSyntax
                    or PropertyDeclarationSyntax))
                {
                    continue;
                }

                if (Local(owner, name, scope, depth) is { } local)
                {
                    return local.Values;
                }

                var parameters = owner switch
                {
                    BaseMethodDeclarationSyntax method => method.ParameterList.Parameters,
                    LocalFunctionStatementSyntax function => function.ParameterList.Parameters,
                    ParenthesizedLambdaExpressionSyntax lambda => lambda.ParameterList.Parameters,
                    SimpleLambdaExpressionSyntax lambda => SyntaxFactory.SingletonSeparatedList(lambda.Parameter),
                    _ => default,
                };
                if (parameters.FirstOrDefault(p => p.Identifier.ValueText == name) is { } parameter)
                {
                    return owner is AnonymousFunctionExpressionSyntax ? null : Parameter(owner, parameter, depth);
                }
            }

            return null;
        }

        /// <summary>Lokale Variable im Rumpf: Deklaration, Zuweisung, Tupel (auch aus switch und ?:) und <c>is { } x</c>; <c>null</c>, wenn keine gefunden.</summary>
        private (IReadOnlyList<string>? Values, bool Found)? Local(SyntaxNode owner, string name, Scope scope, int depth)
        {
            if (!DeclaresLocal(owner, name))
            {
                return null;
            }

            var sources = new List<ExpressionSyntax?>();
            foreach (var node in owner.DescendantNodes())
            {
                switch (node)
                {
                    case VariableDeclaratorSyntax declarator when declarator.Identifier.ValueText == name:
                        sources.Add(declarator.Initializer?.Value);
                        break;
                    case AssignmentExpressionSyntax { Left: IdentifierNameSyntax left } assignment when left.Identifier.ValueText == name:
                        sources.Add(assignment.Right);
                        break;
                    case SingleVariableDesignationSyntax designation when designation.Identifier.ValueText == name:
                        sources.AddRange(Designated(designation));
                        break;
                    case AssignmentExpressionSyntax { Left: TupleExpressionSyntax tuple } assignment:
                        var index = tuple.Arguments.IndexOf(a => a.Expression is IdentifierNameSyntax id && id.Identifier.ValueText == name);
                        if (index >= 0)
                        {
                            sources.AddRange(Element(assignment.Right, index));
                        }

                        break;
                    case ForEachStatementSyntax loop when loop.Identifier.ValueText == name:
                        sources.Add(null);
                        break;
                }
            }

            if (sources.Count == 0)
            {
                return null;
            }

            IReadOnlyList<string>? values = [];
            foreach (var source in sources)
            {
                values = source is null ? null : Union(values, Eval(source, scope, depth));
                if (values is null)
                {
                    break;
                }
            }

            return (values, true);
        }

        /// <summary>Im Rumpf als lokale Variable deklariert (sonst ist eine Zuweisung an den Namen eine an ein Feld).</summary>
        private static bool DeclaresLocal(SyntaxNode owner, string name) =>
            owner.DescendantNodes().Any(n => n switch
            {
                VariableDeclaratorSyntax declarator => declarator.Identifier.ValueText == name,
                SingleVariableDesignationSyntax designation => designation.Identifier.ValueText == name,
                ForEachStatementSyntax loop => loop.Identifier.ValueText == name,
                _ => false,
            });

        /// <summary>Woher eine Variable aus einem Muster oder einer Dekonstruktion ihren Wert hat.</summary>
        private static IEnumerable<ExpressionSyntax?> Designated(SingleVariableDesignationSyntax designation)
        {
            if (designation.Parent is ParenthesizedVariableDesignationSyntax tuple
                && tuple.Parent is DeclarationExpressionSyntax { Parent: AssignmentExpressionSyntax assignment })
            {
                return Element(assignment.Right, tuple.Variables.IndexOf(designation));
            }

            if (designation.Parent is DeclarationExpressionSyntax { Parent: ArgumentSyntax { Parent: TupleExpressionSyntax deconstructed } argument }
                && deconstructed.Parent is AssignmentExpressionSyntax target && target.Left == deconstructed)
            {
                return Element(target.Right, deconstructed.Arguments.IndexOf(argument));
            }

            // x is { } name, x is not { } name, x is string name: der Wert ist x.
            if (designation.FirstAncestorOrSelf<IsPatternExpressionSyntax>() is { } pattern
                && designation.Ancestors().TakeWhile(a => a != pattern).All(a => a is PatternSyntax))
            {
                return [pattern.Expression];
            }

            return [null];
        }

        /// <summary>Das n-te Element eines Tupels, auch aus jedem Zweig von switch und ?:.</summary>
        private static IEnumerable<ExpressionSyntax?> Element(ExpressionSyntax expression, int index) => expression switch
        {
            TupleExpressionSyntax tuple when index < tuple.Arguments.Count => [tuple.Arguments[index].Expression],
            ParenthesizedExpressionSyntax parenthesized => Element(parenthesized.Expression, index),
            SwitchExpressionSyntax switched => switched.Arms.SelectMany(a => Element(a.Expression, index)),
            ConditionalExpressionSyntax conditional => Element(conditional.WhenTrue, index).Concat(Element(conditional.WhenFalse, index)),
            _ => [null],
        };

        /// <summary>Feld, Eigenschaft oder Konstante der Klasse samt aller Zuweisungen darauf (z. B. im Konstruktor).</summary>
        private (IReadOnlyList<string>? Values, bool Found)? TypeMember(TypeDeclarationSyntax type, string name, int depth)
        {
            var sources = new List<ExpressionSyntax?>();
            var found = false;
            var parts = Lookup(type).ToList();
            foreach (var part in parts)
            {
                foreach (var member in part.Members)
                {
                    switch (member)
                    {
                        case BaseFieldDeclarationSyntax field when field.Declaration.Variables.FirstOrDefault(v => v.Identifier.ValueText == name) is { } variable:
                            found = true;
                            if (variable.Initializer is { } initializer)
                            {
                                sources.Add(initializer.Value);
                            }

                            break;
                        case PropertyDeclarationSyntax property when property.Identifier.ValueText == name:
                            found = true;
                            var getter = property.AccessorList?.Accessors.FirstOrDefault(a => a.IsKind(SyntaxKind.GetAccessorDeclaration));
                            if (property.ExpressionBody is { } arrow)
                            {
                                sources.Add(arrow.Expression);
                            }
                            else if (getter?.ExpressionBody is { } getterArrow)
                            {
                                sources.Add(getterArrow.Expression);
                            }
                            else if (getter?.Body is not null)
                            {
                                sources.Add(null);
                            }
                            else if (property.Initializer is { } value)
                            {
                                sources.Add(value.Value);
                            }

                            break;
                    }
                }
            }

            if (!found)
            {
                return null;
            }

            foreach (var part in parts)
            {
                foreach (var assignment in part.DescendantNodes().OfType<AssignmentExpressionSyntax>())
                {
                    var target = assignment.Left switch
                    {
                        IdentifierNameSyntax id => id.Identifier.ValueText,
                        MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member => member.Name.Identifier.ValueText,
                        _ => null,
                    };
                    // Eine gleichnamige lokale Variable oder ein Parameter ist nicht das Feld.
                    if (target == name && !DeclaresLocal(assignment.FirstAncestorOrSelf<MemberDeclarationSyntax>()!, name) && !Parameters(assignment).Contains(name))
                    {
                        sources.Add(assignment.Right);
                    }
                }
            }

            IReadOnlyList<string>? values = [];
            foreach (var source in sources)
            {
                values = source is null ? null : Union(values, Eval(source, Scope.Empty, depth));
            }

            return (sources.Count == 0 ? null : values, true);
        }

        private static IEnumerable<string> Parameters(SyntaxNode node) =>
            node.Ancestors().SelectMany(a => a switch
            {
                BaseMethodDeclarationSyntax method => method.ParameterList.Parameters,
                LocalFunctionStatementSyntax function => function.ParameterList.Parameters,
                _ => [],
            }).Select(p => p.Identifier.ValueText);

        /// <summary><c>this.Name</c> und <c>Typ.Name</c> (statische Felder und Konstanten anderer Klassen).</summary>
        private IReadOnlyList<string>? Member(MemberAccessExpressionSyntax member, int depth)
        {
            var name = member.Name.Identifier.ValueText;
            var type = member.Expression switch
            {
                ThisExpressionSyntax => member.FirstAncestorOrSelf<TypeDeclarationSyntax>(),
                IdentifierNameSyntax id when _types.TryGetValue(id.Identifier.ValueText, out var types) => types[0],
                _ => null,
            };
            return type is not null && TypeMember(type, name, depth) is { } found ? found.Values : null;
        }

        /// <summary>Hilfsmethode der Klasse wie <c>Path("x")</c>: ihr Rückgabeausdruck mit den Argumenten an Stelle der Parameter.</summary>
        private IReadOnlyList<string>? Helper(InvocationExpressionSyntax invocation, Scope scope, int depth)
        {
            var (name, type) = invocation.Expression switch
            {
                SimpleNameSyntax simple => (simple.Identifier.ValueText, invocation.FirstAncestorOrSelf<TypeDeclarationSyntax>()),
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member => (member.Name.Identifier.ValueText, invocation.FirstAncestorOrSelf<TypeDeclarationSyntax>()),
                MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax id } member when _types.TryGetValue(id.Identifier.ValueText, out var types)
                    => (member.Name.Identifier.ValueText, types[0]),
                _ => (null, null),
            };
            if (name is null || type is null)
            {
                return null;
            }

            var arguments = invocation.ArgumentList.Arguments;
            var methods = Lookup(type).SelectMany(t => t.Members).OfType<MethodDeclarationSyntax>()
                .Where(m => m.Identifier.ValueText == name && Fits(m.ParameterList, arguments)).ToList();
            if (methods.Count == 0 && invocation.Expression is SimpleNameSyntax)
            {
                // Ohne Empfänger und nicht in der Klasse: eine nicht private statische Methode einer anderen Klasse über „using static“.
                methods = [.. _types.Values.SelectMany(types => types).SelectMany(t => t.Members).OfType<MethodDeclarationSyntax>()
                    .Where(m => m.Identifier.ValueText == name && m.Modifiers.Any(SyntaxKind.StaticKeyword) && !m.Modifiers.Any(SyntaxKind.PrivateKeyword) && Fits(m.ParameterList, arguments))];
            }

            if (methods.Count != 1)
            {
                return null;
            }

            var method = methods[0];
            var bindings = Scope.Empty.Bindings;
            var parameters = method.ParameterList.Parameters;
            for (var i = 0; i < parameters.Count; i++)
            {
                if (Argument(arguments, parameters, i) is { } argument)
                {
                    bindings = bindings.SetItem(parameters[i].Identifier.ValueText, (argument, scope));
                }
                else if (parameters[i].Default?.Value is { } value)
                {
                    bindings = bindings.SetItem(parameters[i].Identifier.ValueText, (value, Scope.Empty));
                }
            }

            var returns = method.ExpressionBody is { } body
                ? [body.Expression]
                : method.Body?.DescendantNodes().OfType<ReturnStatementSyntax>().Select(r => r.Expression).ToList() ?? [];
            IReadOnlyList<string>? values = returns.Count == 0 ? null : [];
            foreach (var expression in returns)
            {
                values = expression is null ? null : Union(values, Eval(expression, new Scope(bindings), depth));
            }

            return values;
        }

        private static bool Fits(ParameterListSyntax parameters, SeparatedSyntaxList<ArgumentSyntax> arguments) =>
            arguments.Count <= parameters.Parameters.Count && parameters.Parameters.Skip(arguments.Count).All(p => p.Default is not null);

        /// <summary>Das Argument für den i-ten Parameter: benannt oder an seiner Stelle.</summary>
        private static ExpressionSyntax? Argument(SeparatedSyntaxList<ArgumentSyntax> arguments, SeparatedSyntaxList<ParameterSyntax> parameters, int index)
        {
            var name = parameters[index].Identifier.ValueText;
            if (arguments.FirstOrDefault(a => a.NameColon?.Name.Identifier.ValueText == name) is { } named)
            {
                return named.Expression;
            }

            return index < arguments.Count && arguments[index].NameColon is null ? arguments[index].Expression : null;
        }

        /// <summary>
        /// Ein Parameter hat die Werte der Argumente an allen Aufrufstellen: private Methoden in der eigenen Klasse, andere in der ganzen App,
        /// lokale Funktionen im eigenen Rumpf, Konstruktoren über <c>new T(…)</c> und <c>: base(…)</c>.
        /// </summary>
        private IReadOnlyList<string>? Parameter(SyntaxNode owner, ParameterSyntax parameter, int depth)
        {
            var key = (owner, parameter.Identifier.ValueText);
            if (!_resolving.Add(key))
            {
                return null;
            }

            try
            {
                var parameters = ((BaseParameterListSyntax)parameter.Parent!).Parameters;
                var index = parameters.IndexOf(parameter);
                var sites = CallSites(owner).ToList();
                if (sites.Count == 0)
                {
                    return null;
                }

                IReadOnlyList<string>? values = [];
                foreach (var arguments in sites)
                {
                    var argument = Argument(arguments, parameters, index) ?? parameter.Default?.Value;
                    if (argument is not null && ForwardsRoute(argument))
                    {
                        continue;
                    }

                    values = argument is null ? null : Union(values, Eval(argument, Scope.Empty, depth));
                    if (values is null)
                    {
                        return null;
                    }
                }

                return values;
            }
            finally
            {
                _resolving.Remove(key);
            }
        }

        /// <summary><c>route.Path</c> in einer Methode, die eine <c>ApiRoute</c> als Parameter nimmt: sie reicht den Pfad einer erzeugten Route weiter und nennt keinen eigenen.</summary>
        private static bool ForwardsRoute(ExpressionSyntax argument) =>
            argument is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Path", Expression: IdentifierNameSyntax route }
            && argument.Ancestors().OfType<BaseMethodDeclarationSyntax>().FirstOrDefault() is { } method
            && method.ParameterList.Parameters.Any(p => p.Identifier.ValueText == route.Identifier.ValueText && p.Type is GenericNameSyntax { Identifier.ValueText: "ApiRoute" });

        private IEnumerable<SeparatedSyntaxList<ArgumentSyntax>> CallSites(SyntaxNode owner)
        {
            switch (owner)
            {
                case MethodDeclarationSyntax method:
                    var name = method.Identifier.ValueText;
                    var type = method.FirstAncestorOrSelf<TypeDeclarationSyntax>()!;
                    var isPrivate = method.Modifiers.Any(SyntaxKind.PrivateKeyword)
                        || !method.Modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword) || m.IsKind(SyntaxKind.InternalKeyword) || m.IsKind(SyntaxKind.ProtectedKeyword));
                    var candidates = isPrivate ? Parts(type).SelectMany(t => t.DescendantNodes().OfType<InvocationExpressionSyntax>()) : _invocations;
                    var isStatic = method.Modifiers.Any(SyntaxKind.StaticKeyword);
                    return candidates.Where(i => Called(i) == name && Fits(method.ParameterList, i.ArgumentList.Arguments) && Reaches(i, type, isStatic))
                        .Select(i => i.ArgumentList.Arguments);
                case LocalFunctionStatementSyntax function:
                    var body = function.Parent!;
                    return body.DescendantNodes().OfType<InvocationExpressionSyntax>()
                        .Where(i => Called(i) == function.Identifier.ValueText).Select(i => i.ArgumentList.Arguments);
                case ConstructorDeclarationSyntax constructor:
                    return Constructed(constructor.FirstAncestorOrSelf<TypeDeclarationSyntax>()!).Where(a => Fits(constructor.ParameterList, a));
                case TypeDeclarationSyntax { ParameterList: { } primary } declared:
                    return Constructed(declared).Where(a => Fits(primary, a));
                default:
                    return [];
            }
        }

        private IEnumerable<SeparatedSyntaxList<ArgumentSyntax>> Constructed(TypeDeclarationSyntax type)
        {
            var name = type.Identifier.ValueText;
            foreach (var creation in _creations.Where(c => SimpleName(c.Type) == name && c.ArgumentList is not null))
            {
                yield return creation.ArgumentList!.Arguments;
            }

            foreach (var types in _types.Values)
            {
                foreach (var derived in types)
                {
                    foreach (var primaryBase in derived.BaseList?.Types.OfType<PrimaryConstructorBaseTypeSyntax>() ?? [])
                    {
                        if (SimpleName(primaryBase.Type) == name)
                        {
                            yield return primaryBase.ArgumentList.Arguments;
                        }
                    }

                    if (derived.BaseList?.Types.Any(t => SimpleName(t.Type) == name) == true)
                    {
                        foreach (var initializer in derived.Members.OfType<ConstructorDeclarationSyntax>().Select(c => c.Initializer)
                                     .Where(i => i?.IsKind(SyntaxKind.BaseConstructorInitializer) == true))
                        {
                            yield return initializer!.ArgumentList.Arguments;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Kann der Aufruf die Methode der Klasse meinen? Ohne Empfänger nur innerhalb der Klasse; über einen Klassennamen nur über ihren eigenen;
        /// eine statische Methode nur über ihren Klassennamen. Über ein Objekt bleibt offen, welche Klasse es ist, das zählt (gleicher Name, passende Argumente).
        /// </summary>
        private bool Reaches(InvocationExpressionSyntax invocation, TypeDeclarationSyntax type, bool isStatic)
        {
            var name = type.Identifier.ValueText;
            return invocation.Expression switch
            {
                SimpleNameSyntax => invocation.Ancestors().OfType<TypeDeclarationSyntax>().Any(t => t.Identifier.ValueText == name),
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } => !isStatic && invocation.Ancestors().OfType<TypeDeclarationSyntax>().Any(t => t.Identifier.ValueText == name),
                MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } when _types.ContainsKey(receiver.Identifier.ValueText) => receiver.Identifier.ValueText == name,
                _ => !isStatic,
            };
        }

        private static string? Called(InvocationExpressionSyntax invocation) => invocation.Expression switch
        {
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            _ => null,
        };
    }

    [GeneratedRegex(@"^[\w\-/.?=&\0]*$")]
    private static partial Regex PathPart();

    [GeneratedRegex("\0+")]
    private static partial Regex CollapsedHoles();
}
