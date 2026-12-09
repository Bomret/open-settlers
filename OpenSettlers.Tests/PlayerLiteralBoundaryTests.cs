using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// INV-0019: every player in the game runs by the same rules, so no rule of the domain or the application compares a player value
// with a number literal. The scan parses each file and flags a comparison (==, !=, <, <=, >, >=, or a constant or relational pattern)
// of an expression named for a player (`player`, `Player`, `command.Player`, `settler.Player`, `owner player`) with an integer literal.
// A lower-bound guard (`>= 0`, `< 0`) is no rule: it tells a number that is no player from one. An upper bound is written with
// `Territory.Players` or the storage table's count, never a literal. The scan also reads a parenthesized player, `Equals(literal)`, and the
// literal cases and arms of a `switch` statement or expression on a player.
//
// A named constant stands in for a literal the scan cannot see (`const int HumanPlayer = 0`). The scan accepts any name, so it cannot tell
// a constant that cites the original's own test from one that hides a rule: a reviewer checks that every named player constant cites the
// address of the original's test (INV-0019, "Check").
[TestClass]
public sealed class PlayerLiteralBoundaryTests
{
    static readonly CSharpParseOptions ParseOptions = new(documentationMode: DocumentationMode.None);

    // The name the expression ends in: `player`, `Player`, `command.Player`, `playerIndex` is no player value.
    static bool IsPlayerValue(ExpressionSyntax expression)
    {
        var name = Unwrap(expression) switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            CastExpressionSyntax cast => (Unwrap(cast.Expression) as IdentifierNameSyntax)?.Identifier.ValueText,
            _ => null,
        };

        return name is not null && name.EndsWith("player", StringComparison.OrdinalIgnoreCase);
    }

    // The expression inside any parentheses: `(player)` is the player value `player`.
    static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized.Expression;
        }

        return expression;
    }

    static bool IsLiteral(ExpressionSyntax expression) =>
        Unwrap(expression) is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.NumericLiteralExpression)
        || Unwrap(expression) is PrefixUnaryExpressionSyntax { Operand: LiteralExpressionSyntax };

    static bool IsZero(ExpressionSyntax expression) => Unwrap(expression) is LiteralExpressionSyntax { Token.Value: 0 };

    // `player.Equals(n)`, `n.Equals(player)`, `Equals(player, n)`, `Equals(n, player)` (and the static form on a type, `int.Equals(...)`),
    // with `n` a number literal.
    static bool ComparesByEquals(InvocationExpressionSyntax invocation)
    {
        var arguments = invocation.ArgumentList.Arguments;
        bool Pair(ExpressionSyntax a, ExpressionSyntax b) =>
            IsPlayerValue(a) && IsLiteral(b) || IsLiteral(a) && IsPlayerValue(b);

        return (invocation.Expression, arguments) switch
        {
            (MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Equals" } equals, [{ Expression: var only }]) =>
                Pair(equals.Expression, only),
            (
                MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Equals" }
                    or IdentifierNameSyntax { Identifier.ValueText: "Equals" },
                [{ Expression: var first }, { Expression: var second }]
            ) => Pair(first, second),
            _ => false,
        };
    }

    // A relational pattern or a constant pattern whose value is a number literal, as `player is 0` or `player is >= 0 and < 4` hold.
    static IEnumerable<PatternSyntax> LiteralPatterns(PatternSyntax pattern)
    {
        switch (pattern)
        {
            case BinaryPatternSyntax binary:
                foreach (var part in LiteralPatterns(binary.Left).Concat(LiteralPatterns(binary.Right)))
                {
                    yield return part;
                }

                break;
            case ConstantPatternSyntax constant when IsLiteral(constant.Expression):
                yield return pattern;
                break;
            case RelationalPatternSyntax relational when IsLiteral(relational.Expression):
                yield return pattern;
                break;
            case ParenthesizedPatternSyntax parenthesized:
                foreach (var part in LiteralPatterns(parenthesized.Pattern))
                {
                    yield return part;
                }

                break;
        }
    }

    static bool IsLowerBoundGuard(PatternSyntax pattern) =>
        pattern is RelationalPatternSyntax relational
            && IsZero(relational.Expression)
            && relational.OperatorToken.IsKind(SyntaxKind.GreaterThanEqualsToken)
        || pattern is RelationalPatternSyntax lower
            && IsZero(lower.Expression)
            && lower.OperatorToken.IsKind(SyntaxKind.LessThanToken);

    static bool IsRule(PatternSyntax pattern) => !IsLowerBoundGuard(pattern);

    // The comparisons of a player value with a number literal found in one file, as `file:line: text`.
    static List<string> Violations(string file, string text)
    {
        var root = CSharpSyntaxTree.ParseText(text, ParseOptions).GetRoot();
        var found = new List<string>();
        void Add(SyntaxNode node) =>
            found.Add(
                $"{file}:{node.GetLocation().GetLineSpan().StartLinePosition.Line + 1}: {node.ToString().Trim()}"
            );

        foreach (var node in root.DescendantNodes())
        {
            switch (node)
            {
                case BinaryExpressionSyntax binary
                    when binary.Kind()
                        is SyntaxKind.EqualsExpression
                            or SyntaxKind.NotEqualsExpression
                            or SyntaxKind.LessThanExpression
                            or SyntaxKind.LessThanOrEqualExpression
                            or SyntaxKind.GreaterThanExpression
                            or SyntaxKind.GreaterThanOrEqualExpression:
                    var literalOnRight = IsPlayerValue(binary.Left) && IsLiteral(binary.Right);
                    var literalOnLeft = IsLiteral(binary.Left) && IsPlayerValue(binary.Right);
                    var lowerBound =
                        literalOnRight
                        && IsZero(binary.Right)
                        && binary.Kind() is SyntaxKind.GreaterThanOrEqualExpression or SyntaxKind.LessThanExpression;
                    if ((literalOnRight || literalOnLeft) && !lowerBound)
                    {
                        Add(node);
                    }

                    break;
                case IsPatternExpressionSyntax isPattern when IsPlayerValue(isPattern.Expression):
                    if (LiteralPatterns(isPattern.Pattern).Any(IsRule))
                    {
                        Add(node);
                    }

                    break;
                case SwitchExpressionSyntax switchExpression when IsPlayerValue(switchExpression.GoverningExpression):
                    if (switchExpression.Arms.SelectMany(arm => LiteralPatterns(arm.Pattern)).Any(IsRule))
                    {
                        Add(node);
                    }

                    break;
                case SwitchStatementSyntax switchStatement when IsPlayerValue(switchStatement.Expression):
                    if (
                        switchStatement
                            .Sections.SelectMany(section => section.Labels)
                            .Any(label =>
                                label is CaseSwitchLabelSyntax { Value: var value } && IsLiteral(value)
                                || label is CasePatternSwitchLabelSyntax { Pattern: var pattern }
                                    && LiteralPatterns(pattern).Any(IsRule)
                            )
                    )
                    {
                        Add(node);
                    }

                    break;
                case InvocationExpressionSyntax invocation when ComparesByEquals(invocation):
                    Add(node);
                    break;
            }
        }

        return found;
    }

    static string RootOf()
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "tools", "play-run.sh")))
        {
            dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("tools/play-run.sh not found");
        }

        return dir;
    }

    static List<string> HeldFiles(string root) =>
        [
            .. new[] { "src/Domain", "src/Application" }
                .SelectMany(folder =>
                    Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories)
                )
                .Where(file =>
                {
                    var parts = Path.GetRelativePath(root, file).Split('/', '\\');

                    return !parts.Contains("obj") && !parts.Contains("bin");
                })
                .Order(StringComparer.Ordinal),
        ];

    [TestMethod]
    public void NoRuleOfTheDomainOrTheApplicationComparesAPlayerWithANumberLiteral()
    {
        var root = RootOf();
        var files = HeldFiles(root);
        files.Count.Should().BeGreaterThan(50, because: "the scan reaches the domain and the application");
        var violations = files.SelectMany(file =>
            Violations(Path.GetRelativePath(root, file).Replace('\\', '/'), File.ReadAllText(file))
        );

        violations
            .Should()
            .BeEmpty(
                because: "INV-0019: a rule compares a player with a number literal; name the original's test instead"
            );
    }

    [TestMethod]
    [DataRow("var x = player == 0;")]
    [DataRow("var x = command.Player != 1;")]
    [DataRow("var x = 0 == player;")]
    [DataRow("var x = player > 2;")]
    [DataRow("var x = settler.Player <= 3;")]
    [DataRow("var x = player is 0;")]
    [DataRow("var x = player is >= 0 and < 4;")]
    [DataRow("var x = (int)player == 2;")]
    [DataRow("var x = owner.Player is 1 or 2;")]
    [DataRow("var x = (player) == 0;")]
    [DataRow("var x = ((player)) != 1;")]
    [DataRow("var x = 0 == (player);")]
    [DataRow("var x = player switch { 0 => 1, _ => 2 };")]
    [DataRow("var x = (player) switch { >= 2 => 1, _ => 2 };")]
    [DataRow("switch (player) { case 1: break; }")]
    [DataRow("switch (command.Player) { case 0: break; default: break; }")]
    [DataRow("switch (player) { case >= 2: break; }")]
    [DataRow("var x = player.Equals(1);")]
    [DataRow("var x = (player).Equals(0);")]
    [DataRow("var x = 1.Equals(player);")]
    [DataRow("var x = Equals(player, 0);")]
    [DataRow("var x = Equals(2, command.Player);")]
    [DataRow("var x = int.Equals(player, 1);")]
    public void APlantedComparisonOfAPlayerWithALiteralIsReported(string source)
    {
        Violations("src/Application/Planted.cs", $"class C {{ void M() {{ {source} }} }}")
            .Should()
            .ContainSingle(because: "the planted comparison is a violation")
            .Which.Should()
            .StartWith("src/Application/Planted.cs:1: ");
    }

    [TestMethod]
    [DataRow("var x = player >= 0;")]
    [DataRow("var x = player < 0;")]
    [DataRow("var x = (player) >= (0);")]
    [DataRow("var x = ((player)) < ((0));")]
    [DataRow("var x = player.Equals(other);")]
    [DataRow("var x = Equals(player, other);")]
    [DataRow("var x = 1.Equals(count);")]
    [DataRow("var x = player is >= 0 and < Territory.Players;")]
    [DataRow("var x = player == other;")]
    [DataRow("var x = player < Territory.Players;")]
    [DataRow("var x = count == 0;")]
    [DataRow("var x = playerCount == 1;")]
    public void AComparisonThatIsNoRuleOnAPlayerIsNotReported(string source)
    {
        Violations("src/Application/Planted.cs", $"class C {{ void M() {{ {source} }} }}").Should().BeEmpty();
    }
}
