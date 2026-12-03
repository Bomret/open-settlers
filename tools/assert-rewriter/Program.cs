// Rewrites the MSTest assertions of one test project to AwesomeAssertions (ADR 0023).
//
//     dotnet run --project tools/assert-rewriter -- <test.csproj> [--dry]
//
// The rewriter reads each call through the semantic model and maps its arguments by the parameter names of the
// resolved overload. It logs every call it cannot map, with file and line, and leaves that call as it is. Assert.Fail
// and Assert.Inconclusive stay. --dry writes no file and only reports.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.CodeAnalysis.Operations;

var dry = args.Contains("--dry");
var paths = args.Where(arg => arg != "--dry").ToList();
if (paths.Count != 1)
{
    Console.Error.WriteLine("usage: dotnet run --project tools/assert-rewriter -- <test.csproj> [--dry]");
    return 2;
}

using var workspace = MSBuildWorkspace.Create();
var project = await workspace.OpenProjectAsync(Path.GetFullPath(paths[0]));
var mapped = 0;
var files = 0;
var unmapped = new List<string>();
foreach (var document in project.Documents)
{
    var path = document.FilePath;
    if (path is null || path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
    {
        continue;
    }

    var model = await document.GetSemanticModelAsync();
    var root = await document.GetSyntaxRootAsync();
    if (model is null || root is null)
    {
        continue;
    }

    var rewriter = new Rewriter(model, Path.GetRelativePath(Environment.CurrentDirectory, path));
    var rewritten = rewriter.Visit(root);
    mapped += rewriter.Mapped;
    unmapped.AddRange(rewriter.Unmapped);
    if (rewriter.Mapped == 0)
    {
        continue;
    }

    files++;
    if (!dry)
    {
        var text = await document.GetTextAsync();
        File.WriteAllText(path, rewritten.ToFullString(), text.Encoding ?? new UTF8Encoding(false));
    }
}

foreach (var line in unmapped)
{
    Console.Error.WriteLine(line);
}

Console.WriteLine($"{mapped} rewrites in {files} files, {unmapped.Count} left unmapped{(dry ? " (dry run)" : "")}");
return 0;

// One argument of the original call: its rewritten expression and the operation the semantic model bound it to.
sealed record Argument(ExpressionSyntax Expression, IArgumentOperation Operation);

sealed class Rewriter(SemanticModel model, string path) : CSharpSyntaxRewriter
{
    const string Framework = "Microsoft.VisualStudio.TestTools.UnitTesting.";

    public int Mapped { get; private set; }

    public List<string> Unmapped { get; } = [];

    public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax node)
    {
        // The children first, so an assertion inside another one's arguments is rewritten too.
        var rewritten = (InvocationExpressionSyntax)base.VisitInvocationExpression(node)!;
        if (model.GetSymbolInfo(node).Symbol is not IMethodSymbol method)
        {
            return rewritten;
        }

        var type = method.ContainingType.ToDisplayString();
        if (type is not (Framework + "Assert" or Framework + "CollectionAssert" or Framework + "StringAssert"))
        {
            return rewritten;
        }

        var name = $"{method.ContainingType.Name}.{method.Name}";
        if (name is "Assert.Fail" or "Assert.Inconclusive")
        {
            return rewritten;
        }

        var (replacement, reason) = Map(node, rewritten, method, name);
        if (replacement is null)
        {
            var line = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            Unmapped.Add($"{path}:{line}: {name}: {reason}");
            return rewritten;
        }

        Mapped++;
        return SyntaxFactory.ParseExpression(replacement).WithTriviaFrom(rewritten);
    }

    // A subject cast such as ((int)(site.Progress)).Should() loses the parentheses its operand does not need.
    public override SyntaxNode? VisitCastExpression(CastExpressionSyntax node)
    {
        var visited = (CastExpressionSyntax)base.VisitCastExpression(node)!;
        if (
            visited.Expression is ParenthesizedExpressionSyntax inner
            && !NeedsParentheses(inner.Expression)
            && node.Parent
                is ParenthesizedExpressionSyntax
                {
                    Parent: MemberAccessExpressionSyntax { Name.Identifier.Text: "Should" }
                }
        )
        {
            Mapped++;
            return visited.WithExpression(inner.Expression.WithTriviaFrom(inner));
        }

        return visited;
    }

    static bool NeedsParentheses(ExpressionSyntax expression) =>
        expression
            is not (
                IdentifierNameSyntax
                or GenericNameSyntax
                or InvocationExpressionSyntax
                or ElementAccessExpressionSyntax
                or LiteralExpressionSyntax
                or InterpolatedStringExpressionSyntax
                or ParenthesizedExpressionSyntax
                or ThisExpressionSyntax
                or ObjectCreationExpressionSyntax
                or TypeOfExpressionSyntax
                or DefaultExpressionSyntax
                or PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression }
            )
        && expression is not MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression };

    static bool IsNull(ExpressionSyntax expression) => expression.IsKind(SyntaxKind.NullLiteralExpression);

    // A string comparison of the old call as the AwesomeAssertions form: "" for an ordinal comparison, "EquivalentOf"
    // for one that ignores case, null for anything else.
    static string? Comparison(ExpressionSyntax expression) =>
        expression.ToString() switch
        {
            "StringComparison.Ordinal" => "",
            "StringComparison.OrdinalIgnoreCase"
            or "StringComparison.InvariantCultureIgnoreCase"
            or "StringComparison.CurrentCultureIgnoreCase" => "EquivalentOf",
            _ => null,
        };

    (string? Replacement, string Reason) Map(
        InvocationExpressionSyntax node,
        InvocationExpressionSyntax rewritten,
        IMethodSymbol method,
        string name
    )
    {
        if (model.GetOperation(node) is not IInvocationOperation operation)
        {
            return (null, "no operation");
        }

        var arguments = new Dictionary<string, Argument>();
        foreach (var argument in operation.Arguments)
        {
            if (argument.ArgumentKind == ArgumentKind.DefaultValue)
            {
                continue;
            }

            // An argument such as value! or unchecked(...) reports its inner expression as its syntax.
            var syntax = argument.Syntax.FirstAncestorOrSelf<ArgumentSyntax>();
            if (
                argument.ArgumentKind != ArgumentKind.Explicit
                || syntax is null
                || syntax.Parent != node.ArgumentList
                || argument.Parameter is null
            )
            {
                return (null, $"argument kind {argument.ArgumentKind}");
            }

            var index = node.ArgumentList.Arguments.IndexOf(syntax);
            arguments[argument.Parameter.Name] = new Argument(
                rewritten.ArgumentList.Arguments[index].Expression,
                argument
            );
        }

        foreach (var unsupported in new[] { "comparer", "culture", "messageBuilder", "strict", "order" })
        {
            if (arguments.ContainsKey(unsupported))
            {
                return (null, $"parameter {unsupported}");
            }
        }

        string Because() => arguments.TryGetValue("message", out var message) ? $"because: {message.Expression}" : "";

        string With(string first) => string.Join(", ", new[] { first, Because() }.Where(part => part.Length > 0));

        // The subject before .Should(): cast to the type parameter it was converted to, so an implicit widening the
        // generic call made keeps its type, and to object where it is a collection that the old call compared by
        // Equals.
        // A subject the call typed through its parameter, one with no type of its own (a target-typed conditional) or one
        // the call widened (a float to the double of a delta overload), keeps that type through the cast.
        string Subject(string parameter, bool byEquals = false, bool toParameter = false)
        {
            var argument = arguments[parameter];
            var expression = argument.Expression;
            var text = NeedsParentheses(expression) ? $"({expression})" : expression.ToString();
            var declared = method.OriginalDefinition.Parameters.FirstOrDefault(p => p.Name == parameter)?.Type;
            var original = argument.Operation.Syntax.FirstAncestorOrSelf<ArgumentSyntax>()!.Expression;
            var info = model.GetTypeInfo(original);
            ITypeSymbol? cast = null;
            if (
                (declared is ITypeParameterSymbol || toParameter)
                && info.ConvertedType is not null
                && !SymbolEqualityComparer.Default.Equals(info.Type, info.ConvertedType)
            )
            {
                cast = info.ConvertedType;
            }

            var final = cast ?? argument.Operation.Value.Type;
            if (
                byEquals
                && final is not null
                && final.SpecialType != SpecialType.System_String
                && final.SpecialType != SpecialType.System_Object
                && final.AllInterfaces.Any(i => i.SpecialType == SpecialType.System_Collections_IEnumerable)
            )
            {
                return $"((object){text})";
            }

            if (cast is null)
            {
                return text;
            }

            var display = cast.ToMinimalDisplayString(model, node.SpanStart);
            return $"(({display}){text})";
        }

        string Arg(string parameter) => arguments[parameter].Expression.ToString();

        // An expected value the generic call sent through a user-defined conversion (an int constant to a Direction) keeps
        // that conversion through a cast, so the check compares the converted values as the old call did.
        string Expected(string parameter)
        {
            var argument = arguments[parameter];
            var userDefined = argument.Operation.InConversion.IsUserDefined;
            for (
                var value = argument.Operation.Value;
                value is IConversionOperation { IsImplicit: true } step;
                value = step.Operand
            )
            {
                userDefined |= step.Conversion.IsUserDefined;
            }

            if (!userDefined)
            {
                return Arg(parameter);
            }

            var expression = argument.Expression;
            var text = NeedsParentheses(expression) ? $"({expression})" : expression.ToString();
            var display = argument.Operation.Parameter!.Type.ToMinimalDisplayString(model, node.SpanStart);
            var line = node.GetLocation().GetLineSpan();
            Console.Error.WriteLine(
                $"{line.Path}:{line.StartLinePosition.Line + 1}: user-defined conversion to {display}"
            );
            return $"(({display}){text})";
        }

        bool Has(string parameter) => arguments.ContainsKey(parameter);

        var which = !method.ReturnsVoid && ValueUsed(node) ? ".Which" : "";

        switch (name)
        {
            case "Assert.AreEqual":
            case "Assert.AreNotEqual":
            {
                var equal = name == "Assert.AreEqual";
                var expected = equal ? "expected" : "notExpected";
                if (Has("delta"))
                {
                    if (arguments["actual"].Operation.Parameter!.Type.SpecialType == SpecialType.System_Int64)
                    {
                        return (null, "integer delta");
                    }

                    var approximately = equal ? "BeApproximately" : "NotBeApproximately";
                    return (
                        $"{Subject("actual", toParameter: true)}.Should().{approximately}({With($"{Arg(expected)}, {Arg("delta")}")})",
                        ""
                    );
                }

                var be = equal ? "Be" : "NotBe";
                if (Has("ignoreCase"))
                {
                    be = Arg("ignoreCase") switch
                    {
                        "true" => equal ? "BeEquivalentTo" : "NotBeEquivalentTo",
                        "false" => be,
                        _ => "",
                    };
                    if (be.Length == 0)
                    {
                        return (null, "ignoreCase is no literal");
                    }
                }

                // A null on either side checks the other side for null.
                var nullCheck = equal ? "BeNull" : "NotBeNull";
                if (IsNull(arguments[expected].Expression))
                {
                    return ($"{Subject("actual")}.Should().{nullCheck}({Because()})", "");
                }

                if (IsNull(arguments["actual"].Expression))
                {
                    return ($"{Subject(expected)}.Should().{nullCheck}({Because()})", "");
                }

                return ($"{Subject("actual", byEquals: true)}.Should().{be}({With(Expected(expected))})", "");
            }
            case "Assert.IsTrue":
                return ($"{Subject("condition")}.Should().BeTrue({Because()})", "");
            case "Assert.IsFalse":
                return ($"{Subject("condition")}.Should().BeFalse({Because()})", "");
            case "Assert.IsNull":
                return ($"{Subject("value")}.Should().BeNull({Because()})", "");
            case "Assert.IsNotNull":
                return ($"{Subject("value")}.Should().NotBeNull({Because()})", "");
            case "Assert.AreSame":
                return ($"{Subject("actual")}.Should().BeSameAs({With(Arg("expected"))})", "");
            case "Assert.AreNotSame":
                return ($"{Subject("actual")}.Should().NotBeSameAs({With(Arg("notExpected"))})", "");
            case "Assert.IsInstanceOfType":
            case "Assert.IsNotInstanceOfType":
            {
                var assignable = name == "Assert.IsInstanceOfType" ? "BeAssignableTo" : "NotBeAssignableTo";
                var typeParameter = name == "Assert.IsInstanceOfType" ? "expectedType" : "wrongType";
                if (method.IsGenericMethod)
                {
                    var target = method.TypeArguments[0].ToMinimalDisplayString(model, node.SpanStart);
                    return ($"{Subject("value")}.Should().{assignable}<{target}>({Because()}){which}", "");
                }

                return ($"{Subject("value")}.Should().{assignable}({With(Arg(typeParameter))}){which}", "");
            }
            case "Assert.HasCount":
                return ($"{Subject("collection")}.Should().HaveCount({With(Arg("expected"))})", "");
            case "Assert.IsEmpty":
                return ($"{Subject("collection")}.Should().BeEmpty({Because()})", "");
            case "Assert.IsNotEmpty":
                return ($"{Subject("collection")}.Should().NotBeEmpty({Because()})", "");
            case "Assert.IsGreaterThan":
                return ($"{Subject("value")}.Should().BeGreaterThan({With(Arg("lowerBound"))})", "");
            case "Assert.IsGreaterThanOrEqualTo":
                return ($"{Subject("value")}.Should().BeGreaterThanOrEqualTo({With(Arg("lowerBound"))})", "");
            case "Assert.IsLessThan":
                return ($"{Subject("value")}.Should().BeLessThan({With(Arg("upperBound"))})", "");
            case "Assert.IsLessThanOrEqualTo":
                return ($"{Subject("value")}.Should().BeLessThanOrEqualTo({With(Arg("upperBound"))})", "");
            case "Assert.Contains":
            case "Assert.DoesNotContain":
            {
                var contain = name == "Assert.Contains" ? "Contain" : "NotContain";
                if (Has("substring"))
                {
                    var form = Has("comparisonType") ? Comparison(arguments["comparisonType"].Expression) : "";
                    if (form is null)
                    {
                        return (null, "comparison is no known literal");
                    }

                    return ($"{Subject("value")}.Should().{contain}{form}({With(Arg("substring"))})", "");
                }

                var item =
                    Has("predicate") ? "predicate"
                    : name == "Assert.Contains" ? "expected"
                    : "notExpected";
                return ($"{Subject("collection")}.Should().{contain}({With(Arg(item))})", "");
            }
            case "Assert.StartsWith":
            {
                var form = Has("comparisonType") ? Comparison(arguments["comparisonType"].Expression) : "";
                if (form is null)
                {
                    return (null, "comparison is no known literal");
                }

                return ($"{Subject("value")}.Should().StartWith{form}({With(Arg("expectedPrefix"))})", "");
            }
            case "StringAssert.Contains":
            case "StringAssert.StartsWith":
            case "StringAssert.EndsWith":
            {
                var verb = name switch
                {
                    "StringAssert.Contains" => "Contain",
                    "StringAssert.StartsWith" => "StartWith",
                    _ => "EndWith",
                };
                var form = Has("comparisonType") ? Comparison(arguments["comparisonType"].Expression) : "";
                if (form is null)
                {
                    return (null, "comparison is no known literal");
                }

                return ($"{Subject("value")}.Should().{verb}{form}({With(Arg("substring"))})", "");
            }
            case "StringAssert.Matches":
                return ($"{Subject("value")}.Should().MatchRegex({With(Arg("pattern"))})", "");
            case "Assert.ThrowsExactly":
            case "Assert.Throws":
            {
                var verb = name == "Assert.ThrowsExactly" ? "ThrowExactly" : "Throw";
                var exception = method.TypeArguments[0].ToMinimalDisplayString(model, node.SpanStart);
                return (
                    $"FluentActions.Invoking({Arg("action")}).Should().{verb}<{exception}>({Because()}){which}",
                    ""
                );
            }
            case "CollectionAssert.AreEqual":
                return ($"{Subject("actual")}.Should().Equal({With(Arg("expected"))})", "");
            case "CollectionAssert.AreNotEqual":
                return ($"{Subject("actual")}.Should().NotEqual({With(Arg("notExpected"))})", "");
            case "CollectionAssert.AreEquivalent":
            {
                // The type of the argument itself, before the call converted it to ICollection.
                var actual = arguments["actual"].Operation.Value;
                var element = ElementType(
                    actual is IConversionOperation { IsImplicit: true } widened ? widened.Operand.Type : actual.Type
                );
                if (element is null)
                {
                    return (null, "no element type");
                }

                var options = ComparesByMembers(element)
                    ? $", options => options.ComparingByValue<{element.ToMinimalDisplayString(model, node.SpanStart)}>()"
                    : "";
                return ($"{Subject("actual")}.Should().BeEquivalentTo({With(Arg("expected") + options)})", "");
            }
            case "CollectionAssert.Contains":
                return ($"{Subject("collection")}.Should().Contain({With(Arg("element"))})", "");
            case "CollectionAssert.DoesNotContain":
                return ($"{Subject("collection")}.Should().NotContain({With(Arg("element"))})", "");
            case "CollectionAssert.IsSubsetOf":
                return ($"{Subject("subset")}.Should().BeSubsetOf({With(Arg("superset"))})", "");
            case "CollectionAssert.AllItemsAreUnique":
                return ($"{Subject("collection")}.Should().OnlyHaveUniqueItems({Because()})", "");
            default:
                return (null, "no mapping rule");
        }
    }

    // Whether the value the call returns is read: false for a statement and for the body of a lambda, method, or local
    // function that returns nothing.
    bool ValueUsed(InvocationExpressionSyntax node)
    {
        switch (node.Parent)
        {
            case ExpressionStatementSyntax:
                return false;
            case ArrowExpressionClauseSyntax arrow:
                return model.GetDeclaredSymbol(arrow.Parent!) is not IMethodSymbol { ReturnsVoid: true };
            case LambdaExpressionSyntax lambda:
                return model.GetTypeInfo(lambda).ConvertedType
                    is not INamedTypeSymbol { DelegateInvokeMethod.ReturnsVoid: true };
            default:
                return true;
        }
    }

    static ITypeSymbol? ElementType(ITypeSymbol? type) =>
        type is IArrayTypeSymbol array
            ? array.ElementType
            : type
                ?.AllInterfaces.Concat(type is INamedTypeSymbol named ? [named] : [])
                .FirstOrDefault(i =>
                    i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T
                )
                ?.TypeArguments[0];

    // BeEquivalentTo compares the members of a type that does not override Equals, where the old call compared by
    // Equals; such an element type keeps Equals through ComparingByValue.
    static bool ComparesByMembers(ITypeSymbol type)
    {
        if (type.SpecialType != SpecialType.None || type.TypeKind is TypeKind.Enum or TypeKind.TypeParameter)
        {
            return false;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.SpecialType is SpecialType.System_Object or SpecialType.System_ValueType)
            {
                break;
            }

            if (
                current
                    .GetMembers("Equals")
                    .OfType<IMethodSymbol>()
                    .Any(m =>
                        m.IsOverride
                        && m.Parameters.Length == 1
                        && m.Parameters[0].Type.SpecialType == SpecialType.System_Object
                    )
            )
            {
                return false;
            }
        }

        return true;
    }
}
