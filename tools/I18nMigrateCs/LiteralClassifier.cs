using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace I18nMigrateCs;

/// <summary>Wie eine Fundstelle behandelt wird.</summary>
internal enum Verdict
{
    /// <summary>Wird ersetzt.</summary>
    Replace,

    /// <summary>Ort und Text sind sicher, aber die Klasse erbt erst von <c>ViewModelBase</c>: ersetzbar nach dem Wechsel auf <c>LocalizedViewModel</c>.</summary>
    AfterBaseSwitch,

    /// <summary>Bleibt stehen, mit Grund.</summary>
    Skip,
}

/// <summary>Ein Platzhalter eines <c>$"…"</c>: Name für i18next und der C#-Ausdruck, der den Wert liefert.</summary>
internal sealed record Placeholder(string Name, string Expression);

/// <summary>Ein deutsches Literal, wie die Sperre es zählt, mit dem Urteil des Werkzeugs.</summary>
internal sealed record Finding(
    TextSpan Span,
    string CatalogText,
    string ClassName,
    string Purpose,
    string Place,
    Verdict Verdict,
    string? Reason,
    IReadOnlyList<Placeholder> Placeholders,
    int Line,
    string SampleRender)
{
    /// <summary>Ort „Argument eines Aufrufs, dessen Parameter nachweislich Anzeigetext ist“.</summary>
    public const string DisplayArgument = "Anzeige-Argument";

    /// <summary>Eigenschaft mit Ausdruckskörper, die den Text liefert und deshalb in die translated-Liste gehört.</summary>
    public string? TranslatedProperty { get; init; }
}

/// <summary>
/// Findet die deutschen Literale einer Datei und entscheidet je Stelle, ob sie sicher durch <c>T(key)</c> ersetzt werden kann.
/// Erlaubt ist nur eine Positivliste von Orten (return, Ausdruckskörper, Zuweisung an eine string-Eigenschaft, rechte Seite von ??,
/// Argument einer Fehler- oder Statusmeldung oder eines Parameters, der im Quelltext als Anzeigetext erkennbar ist), durch Klammern, ?:-Zweige und Arme eines switch-Ausdrucks hindurch.
/// </summary>
internal sealed partial class LiteralClassifier(GermanText german, TypeIndex types)
{
    public IReadOnlyList<Finding> Find(SyntaxNode root)
    {
        var findings = new List<Finding>();
        foreach (var node in root.DescendantNodes())
        {
            var finding = node switch
            {
                LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression)
                    || literal.IsKind(SyntaxKind.Utf8StringLiteralExpression) => Classify(literal, literal.Token.ValueText, [],
                        literal.Token.ValueText.Contains("{{", StringComparison.Ordinal) ? "enthält {{" : null),
                InterpolatedStringExpressionSyntax interpolated => ClassifyInterpolated(interpolated),
                _ => null,
            };
            if (finding is not null)
            {
                findings.Add(finding);
            }
        }

        return findings;
    }

    private Finding? ClassifyInterpolated(InterpolatedStringExpressionSyntax interpolated)
    {
        if (GermanText.IsAddress(string.Concat(interpolated.Contents.OfType<InterpolatedStringTextSyntax>().Select(t => t.TextToken.ValueText))))
        {
            return null;
        }

        var text = new StringBuilder();
        var withoutHoles = new StringBuilder();
        var sample = new StringBuilder();
        var placeholders = new List<Placeholder>();
        string? reason = null;
        foreach (var content in interpolated.Contents)
        {
            if (content is InterpolatedStringTextSyntax part)
            {
                reason ??= part.TextToken.ValueText.IndexOfAny(['{', '}']) >= 0 ? "enthält { oder }" : null;
                text.Append(part.TextToken.ValueText);
                withoutHoles.Append(part.TextToken.ValueText);
                sample.Append(part.TextToken.ValueText);
                continue;
            }

            var hole = (InterpolationSyntax)content;
            withoutHoles.Append(' ');
            sample.Append('<').Append(hole.Expression.ToString()).Append('>');
            var name = PlaceholderName(hole.Expression);
            reason ??= hole.FormatClause is not null || hole.AlignmentClause is not null ? "Formatierung (:N2, :d, Ausrichtung)"
                : name is null ? "Ausdruck als Platzhalter"
                : string.Equals(name, "count", StringComparison.OrdinalIgnoreCase) ? "Mehrzahlfall (count)"
                : placeholders.Any(p => p.Name == name && p.Expression != hole.Expression.ToString()) ? "doppelter Platzhaltername"
                : null;
            if (name is not null)
            {
                text.Append("{{").Append(name).Append("}}");
                if (placeholders.All(p => p.Name != name))
                {
                    placeholders.Add(new Placeholder(name, hole.Expression.ToString()));
                }
            }
        }

        if (!IsCounted(interpolated, withoutHoles.ToString()))
        {
            return null;
        }

        var start = interpolated.StringStartToken;
        if (!start.IsKind(SyntaxKind.InterpolatedStringStartToken))
        {
            reason = "wörtliche oder Rohzeichenfolge";
        }

        return Classify(interpolated, text.ToString(), placeholders, reason, sample.ToString());
    }

    private Finding? Classify(ExpressionSyntax literal, string value, IReadOnlyList<Placeholder> placeholders, string? reason = null, string? sample = null)
    {
        if (sample is null && (GermanText.IsAddress(value) || !IsCounted(literal, value)))
        {
            return null;
        }

        var token = literal is LiteralExpressionSyntax plain ? plain.Token : default;
        if (token.IsKind(SyntaxKind.SingleLineRawStringLiteralToken) || token.IsKind(SyntaxKind.MultiLineRawStringLiteralToken)
            || token.IsKind(SyntaxKind.Utf8StringLiteralToken) || token.Text.StartsWith('@'))
        {
            reason ??= "wörtliche oder Rohzeichenfolge";
        }

        reason ??= TextReason(value) ?? ContextReason(literal);
        var (target, place, positionReason, argumentPurpose) = Position(literal);
        reason ??= positionReason;

        var type = literal.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
        var className = type?.Identifier.ValueText ?? "";
        var verdict = reason is not null ? Verdict.Skip
            : type is ClassDeclarationSyntax && types.Inherits(className, TypeIndex.Localized) ? Verdict.Replace
            : type is ClassDeclarationSyntax && types.Inherits(className, TypeIndex.ViewModelBase) ? Verdict.AfterBaseSwitch
            : Verdict.Skip;
        if (verdict == Verdict.Skip)
        {
            reason ??= "Klasse ohne LocalizedViewModel";
        }

        // Bei einem Aufruf ist die Eigenschaft die umgebende mit Ausdruckskörper.
        var translated = target is ArgumentSyntax or InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax
            ? literal.Ancestors().OfType<PropertyDeclarationSyntax>().FirstOrDefault(p => p.ExpressionBody is not null)
            : target is PropertyDeclarationSyntax { ExpressionBody: not null } own ? own : null;
        return new Finding(literal.Span, value, className, argumentPurpose ?? PurposeOf(target), place, verdict, reason, placeholders,
            literal.GetLocation().GetLineSpan().StartLinePosition.Line + 1, sample ?? value)
        {
            TranslatedProperty = translated?.Identifier.ValueText,
        };
    }

    // Wie die Sperre: deutsche Texte, ohne Literale in throw und Logger-Aufrufen. Ein Literal in einem $"…" zählt dort selbst.
    private bool IsCounted(ExpressionSyntax literal, string textWithoutHoles) =>
        german.IsGerman(textWithoutHoles) && !literal.Ancestors().Any(a => a switch
        {
            ThrowStatementSyntax or ThrowExpressionSyntax => true,
            InvocationExpressionSyntax call => LoggerCall().IsMatch(CalledName(call)),
            AttributeSyntax attribute => TypeIndex.SimpleName(attribute.Name) is "LoggerMessage" or "LoggerMessageAttribute",
            _ => false,
        });

    private static string? TextReason(string value) =>
        value.Contains("$t(", StringComparison.Ordinal) ? "enthält $t("
        : PathLike().IsMatch(value) ? "API-Pfad, URL oder Dateiname"
        : null;

    // Orte ohne Übersetzer oder ohne Ausdruck: static, const, Initialisierer, Attribute, Standardwerte, Argumente an base/this.
    private static string? ContextReason(ExpressionSyntax literal)
    {
        foreach (var ancestor in literal.Ancestors())
        {
            switch (ancestor)
            {
                case AttributeSyntax:
                    return "Attribut";
                case ParameterSyntax:
                    return "Standardwert eines Parameters";
                case ConstructorInitializerSyntax or PrimaryConstructorBaseTypeSyntax:
                    return "Argument an base oder this";
                case FieldDeclarationSyntax field:
                    return field.Modifiers.Any(SyntaxKind.ConstKeyword) ? "const"
                        : field.Modifiers.Any(SyntaxKind.StaticKeyword) ? "static (kein Übersetzer)"
                        : "Feldinitialisierer (kein Übersetzer)";
                case LocalDeclarationStatementSyntax local when local.IsConst:
                    return "const";
                case PropertyDeclarationSyntax property when property.Initializer?.Span.Contains(literal.Span) == true:
                    return "Eigenschaftsinitialisierer (kein Übersetzer)";
                case MemberDeclarationSyntax member when member.Modifiers.Any(SyntaxKind.StaticKeyword):
                    return "static (kein Übersetzer)";
                case AnonymousFunctionExpressionSyntax function when function.Modifiers.Any(SyntaxKind.StaticKeyword):
                case LocalFunctionStatementSyntax localFunction when localFunction.Modifiers.Any(SyntaxKind.StaticKeyword):
                    return "static (kein Übersetzer)";
                case TypeDeclarationSyntax:
                    return null;
            }
        }

        return null;
    }

    // Läuft durch Klammern, ?:-Zweige, die rechte Seite von ?? und Arme eines switch-Ausdrucks bis zum eigentlichen Ort.
    private (SyntaxNode? Target, string Place, string? Reason, string? Purpose) Position(ExpressionSyntax literal)
    {
        SyntaxNode node = literal;
        while (true)
        {
            var parent = node.Parent;
            if (parent is ParenthesizedExpressionSyntax
                || (parent is ConditionalExpressionSyntax conditional && conditional.Condition != node)
                || (parent is BinaryExpressionSyntax coalesce && coalesce.IsKind(SyntaxKind.CoalesceExpression) && coalesce.Right == node))
            {
                node = parent;
                continue;
            }

            if (parent is SwitchExpressionArmSyntax arm && arm.Expression == node)
            {
                node = arm.Parent!;
                continue;
            }

            break;
        }

        if (node.Parent is ArgumentSyntax argument && DisplayArgument(argument) is { } purpose)
        {
            return (argument, Finding.DisplayArgument, null, purpose);
        }

        var (target, place, reason) = node.Parent switch
        {
            ReturnStatementSyntax => EnclosingFunction(node) is { } function ? (function, "return", null) : (null, "", "Lambda (Ziel unklar)"),
            ArrowExpressionClauseSyntax arrow => arrow.Parent is LocalFunctionStatementSyntax or BaseMethodDeclarationSyntax
                or BasePropertyDeclarationSyntax or AccessorDeclarationSyntax
                ? (Named(arrow.Parent), "Ausdruckskörper", null)
                : (null, "", "anderer Ort"),
            AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) && assignment.Right == node =>
                AssignmentTarget(assignment),
            ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax call } }
                when MessageCall().IsMatch(CalledName(call)) || ToastReceiver().IsMatch(call.Expression.ToString()) =>
                (call, "Meldung", null),
            ArgumentSyntax { Parent: ArgumentListSyntax { Parent: BaseObjectCreationExpressionSyntax creation } }
                when creation is ObjectCreationExpressionSyntax { Type: var created } && TypeIndex.SimpleName(created) == "ConfirmRequest" =>
                (creation, "Meldung", null),
            ArgumentSyntax { Parent: BracketedArgumentListSyntax } => (null, "", "Indexer, Auflistung oder Dictionary"),
            ArgumentSyntax or AttributeArgumentSyntax => (null, "", "Methodenargument"),
            BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression) => (null, "", "Verkettung mit + (Satzbaustein)"),
            BinaryExpressionSyntax or IsPatternExpressionSyntax or ConstantPatternSyntax or CaseSwitchLabelSyntax
                => (null, "", "Vergleich mit dem Text (Kennung)"),
            InitializerExpressionSyntax or CollectionExpressionSyntax
                or ExpressionElementSyntax => (null, "", "Indexer, Auflistung oder Dictionary"),
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax } => (null, "", "lokale Variable (Verwendung unklar)"),
            LambdaExpressionSyntax => (null, "", "Lambda (Ziel unklar)"),
            InterpolationSyntax => (null, "", "Teil eines anderen Textes"),
            _ => (null, "", "anderer Ort"),
        };
        return (target, place, reason, null);
    }

    // Meldungen und „ConfirmRequest“ behandelt der Ort „Meldung“. Sonst zählt nur ein Argument, dessen Zielparameter sich im Quelltext
    // eindeutig auflösen lässt und einen Anzeigenamen trägt. Nie: *Async-Aufrufe und *Request/*Dto/*Command (gehen an den Server).
    private string? DisplayArgument(ArgumentSyntax argument)
    {
        if (argument.Parent is not ArgumentListSyntax list)
        {
            return null;
        }

        var callee = list.Parent switch
        {
            InvocationExpressionSyntax call when !MessageCall().IsMatch(CalledName(call)) && !ToastReceiver().IsMatch(call.Expression.ToString()) => CalledName(call),
            ObjectCreationExpressionSyntax creation when TypeIndex.SimpleName(creation.Type) != "ConfirmRequest" => TypeIndex.SimpleName(creation.Type),
            _ => "",
        };
        if (callee.Length == 0 || callee == "Add" || ServerBound().IsMatch(callee))
        {
            return null;
        }

        var isMessage = list.Parent is InvocationExpressionSyntax && NamedMessageCall().IsMatch(callee);
        var parameter = types.TargetParameter(argument, isMessage);
        return parameter is not null && (DisplayName().IsMatch(parameter) || (isMessage && parameter is "error" or "fallback"))
            ? Keys.Camel(callee) + char.ToUpperInvariant(parameter[0]) + parameter[1..]
            : null;
    }

    private (SyntaxNode? Target, string Place, string? Reason) AssignmentTarget(AssignmentExpressionSyntax assignment)
    {
        var className = assignment.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText ?? "";
        var inInitializer = assignment.Parent is InitializerExpressionSyntax;
        var known = assignment.Left switch
        {
            IdentifierNameSyntax name when !inInitializer => types.IsStringMemberOf(className, name.Identifier.ValueText),
            IdentifierNameSyntax name => types.IsAnyStringMember(name.Identifier.ValueText),
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access => types.IsStringMemberOf(className, access.Name.Identifier.ValueText),
            MemberAccessExpressionSyntax access => types.IsAnyStringMember(access.Name.Identifier.ValueText),
            _ => false,
        };
        return known ? (assignment.Left, "Zuweisung", null) : (null, "", "Ziel ist keine bekannte string-Eigenschaft");
    }

    private static SyntaxNode? EnclosingFunction(SyntaxNode node)
    {
        foreach (var ancestor in node.Ancestors())
        {
            switch (ancestor)
            {
                case AnonymousFunctionExpressionSyntax:
                    return null;
                case LocalFunctionStatementSyntax or BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or BasePropertyDeclarationSyntax:
                    return Named(ancestor);
            }
        }

        return null;
    }

    // Accessoren benennt die Eigenschaft, zu der sie gehören.
    private static SyntaxNode Named(SyntaxNode node) => node is AccessorDeclarationSyntax accessor ? accessor.Parent!.Parent! : node;

    private static string PurposeOf(SyntaxNode? target) => target switch
    {
        PropertyDeclarationSyntax property => property.Identifier.ValueText,
        MethodDeclarationSyntax method => method.Identifier.ValueText,
        LocalFunctionStatementSyntax local => local.Identifier.ValueText,
        IdentifierNameSyntax name => name.Identifier.ValueText,
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        InvocationExpressionSyntax call => CalledName(call),
        _ => "text",
    };

    private static string CalledName(InvocationExpressionSyntax call) => call.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        SimpleNameSyntax name => name.Identifier.ValueText,
        _ => "",
    };

    // Nur Bezeichner und Memberzugriffe auf Bezeichner; der Name ist der letzte Bezeichner in camelCase.
    private static string? PlaceholderName(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax name => Keys.Camel(name.Identifier.ValueText),
        MemberAccessExpressionSyntax access when access.IsKind(SyntaxKind.SimpleMemberAccessExpression) && IsPlainChain(access.Expression)
            => Keys.Camel(access.Name.Identifier.ValueText),
        _ => null,
    };

    private static bool IsPlainChain(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax or ThisExpressionSyntax => true,
        MemberAccessExpressionSyntax access when access.IsKind(SyntaxKind.SimpleMemberAccessExpression) => IsPlainChain(access.Expression),
        _ => false,
    };

    [GeneratedRegex(@"^Log(?:Trace|Debug|Information|Warning|Error|Critical)?$")]
    private static partial Regex LoggerCall();

    [GeneratedRegex(@"Error|Status|Message|Hint|Notice|Warning|Toast|^ReloadAsync$")]
    private static partial Regex MessageCall();

    [GeneratedRegex(@"^(?:ShowProblem|Notify|LoadFailure|Failed)$")]
    private static partial Regex NamedMessageCall();

    [GeneratedRegex(@"Async$|(?:Request|Dto|Command)$")]
    private static partial Regex ServerBound();

    // Der Name oder sein letztes Wort: title, emptyText, ActionLabel.
    [GeneratedRegex(@"^(?:title|text|message|label|hint|tip|description|heading)$|(?:Title|Text|Message|Label|Hint|Tip|Description|Heading)$")]
    private static partial Regex DisplayName();

    [GeneratedRegex(@"(?i)toast\w*\.(?:Show|Success|Info|Error|Warn)\w*$")]
    private static partial Regex ToastReceiver();

    [GeneratedRegex(@"^(?:/?api/|\w+://)|^[\w./{}-]*/[\w./{}-]*$|^[\w-]+\.(?:pdf|csv|xlsx|json|txt|png|html?|zip)$")]
    private static partial Regex PathLike();
}
