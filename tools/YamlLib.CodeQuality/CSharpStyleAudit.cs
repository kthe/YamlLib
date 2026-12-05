using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

/// <summary>Checks the repository's structural C# rules without changing program behavior.</summary>
internal static class CSharpStyleAudit
{
    /// <summary>Checks file length and all supported conditional source configurations.</summary>
    /// <param name="text">Maintained C# source.</param>
    /// <param name="path">Display path for diagnostics.</param>
    /// <returns>Distinct structural style diagnostics.</returns>
    internal static IEnumerable<string> Check(
        string text,
        string path)
    {
        var errors = new HashSet<string>(StringComparer.Ordinal);
        var lineCount = text.Split('\n').Length;

        // A final newline terminates the last physical line rather than creating an extra one.
        if (text.EndsWith('\n'))
        {
            lineCount--;
        }

        // Count documentation and disabled branches too, so a target-specific file cannot bypass the limit.
        if (lineCount > 800)
        {
            errors.Add($"{path}: contains {lineCount} physical lines; maximum is 800.");
        }

        foreach (var symbols in Configurations)
        {
            var options = new CSharpParseOptions(
                LanguageVersion.Preview,
                preprocessorSymbols: symbols);
            var tree = CSharpSyntaxTree.ParseText(
                text,
                options);
            var root = tree.GetRoot();

            foreach (var statement in root.DescendantNodes().OfType<ReturnStatementSyntax>())
            {
                // Bare returns and already materialized values do not need another local.
                if (statement.Expression is { } expression && !IsValue(expression))
                {
                    Add(
                        tree,
                        statement,
                        path,
                        "calculate the result in a named local before returning it.",
                        errors);
                }
            }

            foreach (var branch in root.DescendantNodes().OfType<IfStatementSyntax>())
            {
                var precedingElse = branch.Parent as ElseClauseSyntax;

                // Allow the explanation before the decision or at the beginning of its selected path.
                if (!HasComment(branch.GetLeadingTrivia()) &&
                    !(precedingElse is not null && HasComment(precedingElse.GetLeadingTrivia())) &&
                    !HasBodyComment(branch.Statement))
                {
                    Add(
                        tree,
                        branch,
                        path,
                        "explain the purpose of this if/else-if decision with an inline comment.",
                        errors);
                }
            }

            foreach (var branch in root.DescendantNodes().OfType<ElseClauseSyntax>())
            {
                // Else-if decisions are checked as if statements, avoiding duplicate diagnostics.
                if (branch.Statement is not IfStatementSyntax &&
                    !HasComment(branch.GetLeadingTrivia()) &&
                    !HasBodyComment(branch.Statement))
                {
                    Add(
                        tree,
                        branch,
                        path,
                        "explain the purpose of this else path with an inline comment.",
                        errors);
                }
            }

            foreach (var list in root.DescendantNodes().OfType<BaseArgumentListSyntax>())
            {
                CheckLines(
                    tree,
                    list.Arguments,
                    path,
                    errors);
            }

            foreach (var list in root.DescendantNodes().OfType<ParameterListSyntax>())
            {
                CheckLines(
                    tree,
                    list.Parameters,
                    path,
                    errors);
            }

            foreach (var declaration in root.DescendantNodes().OfType<VariableDeclarationSyntax>())
            {
                // Separate named storage actions even when C# permits a comma-separated declaration.
                if (declaration.Variables.Count > 1)
                {
                    Add(
                        tree,
                        declaration,
                        path,
                        "put each variable declaration in its own statement.",
                        errors);
                }
            }

            foreach (var expression in root.DescendantNodes().OfType<ExpressionSyntax>())
            {
                var mutates = expression is AssignmentExpressionSyntax ||
                    expression.IsKind(SyntaxKind.PreIncrementExpression) ||
                    expression.IsKind(SyntaxKind.PreDecrementExpression) ||
                    expression.IsKind(SyntaxKind.PostIncrementExpression) ||
                    expression.IsKind(SyntaxKind.PostDecrementExpression);
                var standalone = expression.Parent is ExpressionStatementSyntax or ForStatementSyntax or
                    LambdaExpressionSyntax or ArrowExpressionClauseSyntax or InitializerExpressionSyntax;

                // Initializers and standalone loop/lambda actions are distinct from hidden mutations in arguments or conditions.
                if (mutates && !standalone)
                {
                    Add(
                        tree,
                        expression,
                        path,
                        "separate this mutation from the surrounding calculation or condition.",
                        errors);
                }
            }

            foreach (var block in root.DescendantNodes().OfType<BlockSyntax>())
            {
                for (var index = 1; index < block.Statements.Count; index++)
                {
                    var previous = tree.GetLineSpan(block.Statements[index - 1].Span).EndLinePosition.Line;
                    var current = tree.GetLineSpan(block.Statements[index].Span).StartLinePosition.Line;

                    // Independent C# statements must not share a physical line.
                    if (previous == current)
                    {
                        Add(
                            tree,
                            block.Statements[index],
                            path,
                            "put each statement on its own line.",
                            errors);
                    }
                }
            }
        }

        return errors;
    }

    internal static readonly string[][] Configurations =
    [
        ["NET", "NET10_0", "NET10_0_OR_GREATER"],
        ["NET", "NET11_0", "NET10_0_OR_GREATER", "NET11_0_OR_GREATER"],
        ["NETSTANDARD", "NETSTANDARD2_0"],
        ["NETSTANDARD", "NETSTANDARD2_1"]
    ];

    /// <summary>Identifies return expressions that are already values rather than calculations.</summary>
    /// <param name="expression">Return expression to inspect.</param>
    /// <returns>Whether the expression needs no result local.</returns>
    internal static bool IsValue(ExpressionSyntax expression)
    {
        var isValue = expression is IdentifierNameSyntax or LiteralExpressionSyntax or
            DefaultExpressionSyntax or ThisExpressionSyntax or RefExpressionSyntax;
        return isValue;
    }

    /// <summary>Checks that multiple parameters or arguments occupy separate lines.</summary>
    /// <typeparam name="T">Parameter or argument syntax.</typeparam>
    /// <param name="tree">Owning syntax tree.</param>
    /// <param name="nodes">The argument or parameter list.</param>
    /// <param name="path">Display path.</param>
    /// <param name="errors">Diagnostic sink.</param>
    private static void CheckLines<T>(
        SyntaxTree tree,
        SeparatedSyntaxList<T> nodes,
        string path,
        HashSet<string> errors)
        where T : SyntaxNode
    {
        var previousEnd = -1;
        foreach (var node in nodes)
        {
            var location = tree.GetLineSpan(node.Span);

            // Multi-line lambdas count through their closing token, not just their opening line.
            if (previousEnd >= location.StartLinePosition.Line)
            {
                Add(
                    tree,
                    node,
                    path,
                    "put multiple arguments or parameters on separate lines.",
                    errors);
            }

            previousEnd = location.EndLinePosition.Line;
        }
    }

    /// <summary>Checks for a decision explanation at the beginning of a branch body.</summary>
    /// <param name="statement">The branch body.</param>
    /// <returns>Whether an adjacent ordinary comment is present.</returns>
    private static bool HasBodyComment(StatementSyntax statement)
    {
        var leading = statement.GetLeadingTrivia();
        var hasComment = HasComment(leading);

        // Braces may own the comment when the body is otherwise empty.
        if (statement is BlockSyntax block)
        {
            hasComment |= HasComment(block.OpenBraceToken.TrailingTrivia);
            hasComment |= block.Statements.Count > 0 && HasComment(block.Statements[0].GetLeadingTrivia());
        }

        return hasComment;
    }

    /// <summary>Finds ordinary comments, excluding XML documentation.</summary>
    /// <param name="trivia">Trivia adjacent to a decision.</param>
    /// <returns>Whether an ordinary comment is present.</returns>
    private static bool HasComment(SyntaxTriviaList trivia)
    {
        var hasComment = trivia.Any(item =>
            item.IsKind(SyntaxKind.SingleLineCommentTrivia) ||
            item.IsKind(SyntaxKind.MultiLineCommentTrivia));
        return hasComment;
    }

    /// <summary>Records a source-located diagnostic.</summary>
    /// <param name="tree">Owning tree.</param>
    /// <param name="node">Offending syntax.</param>
    /// <param name="path">Display path.</param>
    /// <param name="message">Actionable correction.</param>
    /// <param name="errors">Diagnostic sink.</param>
    private static void Add(
        SyntaxTree tree,
        SyntaxNode node,
        string path,
        string message,
        HashSet<string> errors)
    {
        var location = tree.GetLineSpan(node.Span).StartLinePosition;
        errors.Add($"{path}:{location.Line + 1}:{location.Character + 1}: {message}");
    }

    /// <summary>Exercises line counts, branch comments, argument layout, and conditional returns.</summary>
    internal static void SelfTest()
    {
        var source = """
            class Fixture
            {
                int Evaluate(bool enabled)
                {
            #if NETSTANDARD2_0
                    if (enabled) { return 1 + 2; } else { return 0; }
            #else
                    // Disabled callers must not run the calculation.
                    if (!enabled)
                    {
                        return 0;
                    }

                    int result = Calculate(
                        1,
                        2);
                    return result;
            #endif
                }
            }
            """;
        var errors = Check(
            source,
            "fixture.cs").ToArray();

        // All three defects are in the inactive Standard branch and must still be reported.
        if (errors.Length != 3 ||
            !errors.Any(error => error.Contains(
                "named local",
                StringComparison.Ordinal)) ||
            errors.Count(error => error.Contains(
                "inline comment",
                StringComparison.Ordinal)) != 2)
        {
            throw new InvalidOperationException("The style audit missed an inactive branch or produced duplicate diagnostics.");
        }

        var longFile = string.Join(
            '\n',
            Enumerable.Repeat(
                "// comment",
                801));

        // The size limit applies even when a file contains no executable declarations.
        if (!Check(
            longFile,
            "long.cs").Any(error => error.Contains(
                "maximum is 800",
                StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("The style audit ignored the physical file limit.");
        }

        var mutations = Check(
            """
            class Fixture
            {
                void Read()
                {
                    int first = 0, second = 1;
                    Consume(first++);
                }
            }
            """,
            "mutations.cs").ToArray();

        // A single physical line can still hide multiple mutations and must not satisfy the single-action rule.
        if (mutations.Length != 2)
        {
            throw new InvalidOperationException("The style audit missed combined declarations or embedded mutations.");
        }

        var decisions = Check(
            """
            class Fixture
            {
                int Choose(
                    bool enabled,
                    bool fallback)
                {
                    // The primary choice takes precedence.
                    if (enabled)
                    {
                        return 1;
                    }
                    // The fallback applies only after the primary choice fails.
                    else if (fallback)
                    {
                        return 2;
                    }
                    else
                    {
                        // No available choice produces the empty result.
                        return 0;
                    }
                }
            }
            """,
            "decisions.cs").ToArray();

        // A comment immediately before else-if documents that decision, not the preceding branch.
        if (decisions.Length != 0)
        {
            throw new InvalidOperationException("The style audit rejected an adjacent else-if explanation.");
        }
    }
}
