using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

/// <summary>Applies mechanical layout and result-local refactorings without inventing branch explanations.</summary>
internal sealed class CSharpStyleRewriter : CSharpSyntaxRewriter
{
    private readonly HashSet<string> names;
    private readonly HashSet<string> builders;
    private TypeSyntax? returnType;

    /// <summary>Initializes the refactoring with all existing identifiers reserved.</summary>
    /// <param name="root">Maintained syntax tree.</param>
    internal CSharpStyleRewriter(SyntaxNode root)
    {
        names = root.DescendantTokens()
            .Where(token => token.IsKind(SyntaxKind.IdentifierToken))
            .Select(token => token.ValueText)
            .ToHashSet(StringComparer.Ordinal);
        builders = root.DescendantNodes().OfType<VariableDeclaratorSyntax>()
            .Where(variable => variable.Initializer?.Value is ObjectCreationExpressionSyntax creation &&
                creation.Type.ToString() is "StringBuilder" or "System.Text.StringBuilder")
            .Select(variable => variable.Identifier.ValueText)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Converts expression-bodied methods and preserves the declared return conversion.</summary>
    /// <param name="node">Method declaration.</param>
    /// <returns>The structurally refactored method.</returns>
    public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
    {
        var previous = returnType;
        returnType = node.ReturnType;

        // Async methods return their task result from the body, not the task wrapper.
        if (node.Modifiers.Any(SyntaxKind.AsyncKeyword) && returnType is GenericNameSyntax task)
        {
            returnType = task.TypeArgumentList.Arguments.Single();
        }

        var visited = (MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!;

        // Moving the expression into a body keeps evaluation at the same call site.
        if (visited.ExpressionBody is { } arrow)
        {
            visited = visited.WithBody(Body(arrow.Expression))
                .WithExpressionBody(null)
                .WithSemicolonToken(default)
                .WithTrailingTrivia(node.GetTrailingTrivia());
        }

        returnType = previous;
        return visited;
    }

    /// <summary>Converts operator bodies using the operator's declared result type.</summary>
    /// <param name="node">Operator declaration.</param>
    /// <returns>The structurally refactored operator.</returns>
    public override SyntaxNode? VisitOperatorDeclaration(OperatorDeclarationSyntax node)
    {
        var previous = returnType;
        returnType = node.ReturnType;
        var visited = (OperatorDeclarationSyntax)base.VisitOperatorDeclaration(node)!;

        // Operators require the same target-typed return conversion as ordinary methods.
        if (visited.ExpressionBody is { } arrow)
        {
            visited = visited.WithBody(Body(arrow.Expression))
                .WithExpressionBody(null)
                .WithSemicolonToken(default)
                .WithTrailingTrivia(node.GetTrailingTrivia());
        }

        returnType = previous;
        return visited;
    }

    /// <summary>Preserves the destination type when expanding conversion operator bodies.</summary>
    /// <param name="node">Conversion declaration.</param>
    /// <returns>The structurally refactored conversion.</returns>
    public override SyntaxNode? VisitConversionOperatorDeclaration(ConversionOperatorDeclarationSyntax node)
    {
        var previous = returnType;
        returnType = node.Type;
        var visited = (ConversionOperatorDeclarationSyntax)base.VisitConversionOperatorDeclaration(node)!;

        // A conversion's result type is its destination, not its input parameter's type.
        if (visited.ExpressionBody is { } arrow)
        {
            visited = visited.WithBody(Body(arrow.Expression))
                .WithExpressionBody(null)
                .WithSemicolonToken(default)
                .WithTrailingTrivia(node.GetTrailingTrivia());
        }

        returnType = previous;
        return visited;
    }

    /// <summary>Converts computed properties to getter bodies without changing property metadata.</summary>
    /// <param name="node">Property declaration.</param>
    /// <returns>The refactored property.</returns>
    public override SyntaxNode? VisitPropertyDeclaration(PropertyDeclarationSyntax node)
    {
        var previous = returnType;
        returnType = node.Type;
        var visited = (PropertyDeclarationSyntax)base.VisitPropertyDeclaration(node)!;

        // Keep a property a property; making it static or replacing it with a field changes serialization.
        if (visited.ExpressionBody is { } arrow)
        {
            var getter = SyntaxFactory.AccessorDeclaration(SyntaxKind.GetAccessorDeclaration)
                .WithBody(Body(arrow.Expression));
            visited = visited.WithAccessorList(SyntaxFactory.AccessorList(SyntaxFactory.SingletonList(getter)))
                .WithExpressionBody(null)
                .WithSemicolonToken(default)
                .WithTrailingTrivia(node.GetTrailingTrivia());
        }

        returnType = previous;
        return visited;
    }

    /// <summary>Keeps indexer getter return conversions tied to the indexer's declared type.</summary>
    /// <param name="node">Indexer declaration.</param>
    /// <returns>The structurally refactored indexer.</returns>
    public override SyntaxNode? VisitIndexerDeclaration(IndexerDeclarationSyntax node)
    {
        var previous = returnType;
        returnType = node.Type;
        var visited = (IndexerDeclarationSyntax)base.VisitIndexerDeclaration(node)!;

        // Indexers retain their parameter and getter metadata rather than becoming methods.
        if (visited.ExpressionBody is { } arrow)
        {
            var getter = SyntaxFactory.AccessorDeclaration(SyntaxKind.GetAccessorDeclaration)
                .WithBody(Body(arrow.Expression));
            visited = visited.WithAccessorList(SyntaxFactory.AccessorList(SyntaxFactory.SingletonList(getter)))
                .WithExpressionBody(null)
                .WithSemicolonToken(default)
                .WithTrailingTrivia(node.GetTrailingTrivia());
        }

        returnType = previous;
        return visited;
    }

    /// <summary>Converts expression-bodied accessors using the enclosing property's type.</summary>
    /// <param name="node">Accessor declaration.</param>
    /// <returns>The refactored accessor.</returns>
    public override SyntaxNode? VisitAccessorDeclaration(AccessorDeclarationSyntax node)
    {
        var visited = (AccessorDeclarationSyntax)base.VisitAccessorDeclaration(node)!;

        // Setters perform an action, while getters materialize the property's result.
        if (visited.ExpressionBody is { } arrow)
        {
            var body = visited.IsKind(SyntaxKind.GetAccessorDeclaration)
                ? Body(arrow.Expression)
                : SyntaxFactory.Block(SyntaxFactory.ExpressionStatement(arrow.Expression));
            visited = visited.WithBody(body)
                .WithExpressionBody(null)
                .WithSemicolonToken(default);
        }

        return visited;
    }

    /// <summary>Splits computed returns inside a block into a typed local and a value return.</summary>
    /// <param name="node">Statement block.</param>
    /// <returns>The refactored block.</returns>
    public override SyntaxNode? VisitBlock(BlockSyntax node)
    {
        var statements = new List<StatementSyntax>();
        foreach (var statement in node.Statements)
        {
            // Expanding here avoids introducing a redundant nested scope for ordinary returns.
            if (statement is ReturnStatementSyntax { Expression: { } expression } returned &&
                !CSharpStyleAudit.IsValue(expression) && returnType is not null)
            {
                var visitedExpression = (ExpressionSyntax)Visit(expression)!;
                var replacement = ResultStatements(visitedExpression);
                replacement[0] = replacement[0].WithLeadingTrivia(returned.GetLeadingTrivia());
                replacement[^1] = replacement[^1].WithTrailingTrivia(returned.GetTrailingTrivia());
                statements.AddRange(replacement);
                continue;
            }

            var visited = (StatementSyntax)Visit(statement)!;
            var expanded = ExpandBuilderCalls(visited);

            // StringBuilder chains return the same receiver; split their actions without reevaluating it.
            if (expanded is not null)
            {
                statements.AddRange(expanded);
            }
            else
            {
                // Other fluent APIs may return different objects and must not be mechanically unrolled.
                statements.Add(visited);
            }
        }

        var result = node.WithStatements(SyntaxFactory.List(statements));
        return result;
    }

    /// <summary>Unrolls only known StringBuilder append chains rooted in a named local.</summary>
    /// <param name="statement">Visited statement.</param>
    /// <returns>Separate append actions, or null for other expressions.</returns>
    private StatementSyntax[]? ExpandBuilderCalls(StatementSyntax statement)
    {
        var calls = new List<InvocationExpressionSyntax>();
        var expression = (statement as ExpressionStatementSyntax)?.Expression;
        while (expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } call &&
            access.Name.Identifier.ValueText is "Append" or "AppendLine")
        {
            calls.Add(call);
            expression = access.Expression;
        }

        // Do not assume receiver identity for arbitrary fluent APIs or computed receivers.
        if (calls.Count < 2 || expression is not IdentifierNameSyntax receiver ||
            !builders.Contains(receiver.Identifier.ValueText))
        {
            return null;
        }

        calls.Reverse();
        var receiverName = "appendReceiver";
        var suffix = 0;
        while (!names.Add(receiverName))
        {
            suffix++;
            receiverName = "appendReceiver" + suffix;
        }

        // Arguments may reassign the original local; every link still targets the receiver captured before the first argument.
        var captured = SyntaxFactory.IdentifierName(receiverName);
        StatementSyntax capture = SyntaxFactory.LocalDeclarationStatement(
            SyntaxFactory.VariableDeclaration(
                SyntaxFactory.IdentifierName("var").WithTrailingTrivia(SyntaxFactory.Space))
                .WithVariables(SyntaxFactory.SingletonSeparatedList(
                    SyntaxFactory.VariableDeclarator(receiverName)
                        .WithInitializer(SyntaxFactory.EqualsValueClause(receiver.WithoutTrivia())))));
        var actions = new[] { capture }.Concat(calls.Select(call =>
        {
            var member = (MemberAccessExpressionSyntax)call.Expression;
            var access = member.WithExpression(captured);
            StatementSyntax action = SyntaxFactory.ExpressionStatement(call.WithExpression(access));
            return action;
        })).ToArray();
        actions[0] = actions[0].WithLeadingTrivia(statement.GetLeadingTrivia());
        for (var index = 1; index < actions.Length; index++)
        {
            actions[index] = actions[index].WithLeadingTrivia(SyntaxFactory.EndOfLine("\n"));
        }

        actions[^1] = actions[^1].WithTrailingTrivia(statement.GetTrailingTrivia());
        return actions;
    }

    /// <summary>Braces embedded calculated returns without changing which branch owns them.</summary>
    /// <param name="node">Return statement.</param>
    /// <returns>A value return or an equivalent block with a result local.</returns>
    public override SyntaxNode? VisitReturnStatement(ReturnStatementSyntax node)
    {
        // Block-level returns are handled separately so their surrounding scope stays intact.
        if (node.Expression is { } expression && !CSharpStyleAudit.IsValue(expression) && returnType is not null)
        {
            var visitedExpression = (ExpressionSyntax)Visit(expression)!;
            var result = SyntaxFactory.Block(ResultStatements(visitedExpression)).WithTriviaFrom(node);
            return result;
        }

        var visited = base.VisitReturnStatement(node);
        return visited;
    }

    /// <summary>Places each argument in a multi-argument call on its own line.</summary>
    /// <param name="node">Argument list.</param>
    /// <returns>The layout-only argument list.</returns>
    public override SyntaxNode? VisitArgumentList(ArgumentListSyntax node)
    {
        var visited = (ArgumentListSyntax)base.VisitArgumentList(node)!;

        // Single arguments need no artificial wrapping.
        if (visited.Arguments.Count < 2)
        {
            return visited;
        }

        var arguments = visited.Arguments.Select((
                argument,
                index) => argument.WithLeadingTrivia(
            OnOwnLine(
                    argument.GetLeadingTrivia(),
                    index == 0 ? visited.OpenParenToken : visited.Arguments.GetSeparator(index - 1),
                    ListIndentation(node))));
        var result = visited.WithArguments(SyntaxFactory.SeparatedList(
                arguments,
                visited.Arguments.GetSeparators()));
        return result;
    }

    /// <summary>Places multiple declaration parameters on separate lines.</summary>
    /// <param name="node">Parameter list.</param>
    /// <returns>The layout-only parameter list.</returns>
    public override SyntaxNode? VisitParameterList(ParameterListSyntax node)
    {
        var visited = (ParameterListSyntax)base.VisitParameterList(node)!;

        // Preserve compact declarations that have only one input.
        if (visited.Parameters.Count < 2)
        {
            return visited;
        }

        var parameters = visited.Parameters.Select((
                parameter,
                index) => parameter.WithLeadingTrivia(
            OnOwnLine(
                    parameter.GetLeadingTrivia(),
                    index == 0 ? visited.OpenParenToken : visited.Parameters.GetSeparator(index - 1),
                    ListIndentation(node))));
        var result = visited.WithParameters(SyntaxFactory.SeparatedList(
                parameters,
                visited.Parameters.GetSeparators()));
        return result;
    }

    /// <summary>Keeps local-function conversions separate from the enclosing method.</summary>
    /// <param name="node">Local function declaration.</param>
    /// <returns>The refactored local function.</returns>
    public override SyntaxNode? VisitLocalFunctionStatement(LocalFunctionStatementSyntax node)
    {
        var previous = returnType;
        returnType = node.ReturnType;
        var visited = (LocalFunctionStatementSyntax)base.VisitLocalFunctionStatement(node)!;

        // A local function has its own result type and evaluation scope.
        if (visited.ExpressionBody is { } arrow)
        {
            visited = visited.WithBody(Body(arrow.Expression))
                .WithExpressionBody(null)
                .WithSemicolonToken(default);
        }

        returnType = previous;
        return visited;
    }

    /// <summary>Leaves anonymous-delegate conversions for their own declared delegate signature.</summary>
    /// <param name="node">Lambda expression.</param>
    /// <returns>The layout-only lambda expression.</returns>
    public override SyntaxNode? VisitParenthesizedLambdaExpression(ParenthesizedLambdaExpressionSyntax node)
    {
        var previous = returnType;
        returnType = null;
        var visited = base.VisitParenthesizedLambdaExpression(node);
        returnType = previous;
        return visited;
    }

    /// <summary>Separates single-argument delegate bodies from the enclosing method's return type.</summary>
    /// <param name="node">Lambda expression.</param>
    /// <returns>The layout-only lambda expression.</returns>
    public override SyntaxNode? VisitSimpleLambdaExpression(SimpleLambdaExpressionSyntax node)
    {
        var previous = returnType;
        returnType = null;
        var visited = base.VisitSimpleLambdaExpression(node);
        returnType = previous;
        return visited;
    }

    /// <summary>Inserts a line break only when neither the argument nor its delimiter already owns one.</summary>
    /// <param name="leading">Argument or parameter trivia.</param>
    /// <param name="delimiter">Its opening parenthesis or preceding comma.</param>
    /// <param name="indentation">Whitespace for a newly wrapped continuation line.</param>
    /// <returns>Idempotent own-line trivia.</returns>
    private static SyntaxTriviaList OnOwnLine(
        SyntaxTriviaList leading,
        SyntaxToken delimiter,
        string indentation)
    {
        // Existing comments and directives must stay attached to their argument.
        if (leading.Any(trivia => !trivia.IsKind(SyntaxKind.EndOfLineTrivia) && !trivia.IsKind(SyntaxKind.WhitespaceTrivia)))
        {
            return leading;
        }

        var result = delimiter.TrailingTrivia.Any(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            ? SyntaxFactory.TriviaList(SyntaxFactory.Whitespace(indentation))
            : SyntaxFactory.TriviaList(
            SyntaxFactory.EndOfLine("\n"),
            SyntaxFactory.Whitespace(indentation));
        return result;
    }

    /// <summary>Calculates continuation indentation from syntax rather than the original text column.</summary>
    /// <param name="list">Parameter or argument list.</param>
    /// <returns>Four-space indentation for the list's items.</returns>
    private static string ListIndentation(SyntaxNode list)
    {
        var scopes = list.Ancestors().Count(node => node is BlockSyntax or TypeDeclarationSyntax or
            NamespaceDeclarationSyntax or BaseArgumentListSyntax or ParameterListSyntax or
            InitializerExpressionSyntax or SwitchSectionSyntax);

        // A primary constructor is in the type header, not inside the type's body.
        if (list.Parent is TypeDeclarationSyntax)
        {
            scopes--;
        }

        var indentation = new string(
            ' ',
            (scopes + 1) * 4);
        return indentation;
    }
    /// <summary>Builds a method or getter body from its original expression.</summary>
    /// <param name="expression">Expression evaluated by the original body.</param>
    /// <returns>A block preserving the original return conversion or action.</returns>
    private BlockSyntax Body(ExpressionSyntax expression)
    {
        // Moving conditional expression trivia can strand directives inside a new local initializer.
        if (expression.ContainsDirectives)
        {
            throw new NotSupportedException(
                "Rewrite conditional expression bodies manually, retaining a complete statement in each #if branch.");
        }

        // Void methods have no result to materialize.
        if (returnType is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword })
        {
            var action = SyntaxFactory.Block(SyntaxFactory.ExpressionStatement(expression));
            return action;
        }

        var body = SyntaxFactory.Block(ResultStatements(expression));
        return body;
    }

    /// <summary>Creates a value return, retaining target typing and constant conversions.</summary>
    /// <param name="expression">The original return expression.</param>
    /// <returns>The equivalent statements.</returns>
    private StatementSyntax[] ResultStatements(ExpressionSyntax expression)
    {
        // Throwing expression bodies are control flow, not values that can initialize a local.
        if (expression is ThrowExpressionSyntax thrown)
        {
            StatementSyntax[] throwing = [SyntaxFactory.ThrowStatement(thrown.Expression)];
            return throwing;
        }

        // Literal and identifier returns already satisfy the rule and need no extra storage.
        if (CSharpStyleAudit.IsValue(expression))
        {
            StatementSyntax[] returned = [ReturnValue(expression)];
            return returned;
        }

        var name = "result";
        var suffix = 0;
        while (!names.Add(name))
        {
            suffix++;
            name = "result" + suffix;
        }

        var variable = SyntaxFactory.VariableDeclarator(name)
            .WithInitializer(SyntaxFactory.EqualsValueClause(expression));
        var declaration = SyntaxFactory.LocalDeclarationStatement(
            SyntaxFactory.VariableDeclaration(returnType!.WithoutTrivia().WithTrailingTrivia(SyntaxFactory.Space))
                .WithVariables(SyntaxFactory.SingletonSeparatedList(variable)));
        var returnedValue = ReturnValue(SyntaxFactory.IdentifierName(name))
            .WithLeadingTrivia(SyntaxFactory.EndOfLine("\n"));
        StatementSyntax[] statements = [declaration, returnedValue];
        return statements;
    }

    /// <summary>Separates the return keyword from its value in serialized syntax.</summary>
    /// <param name="expression">The value expression.</param>
    /// <returns>A lexically valid return statement.</returns>
    private static ReturnStatementSyntax ReturnValue(ExpressionSyntax expression)
    {
        var keyword = SyntaxFactory.Token(SyntaxKind.ReturnKeyword).WithTrailingTrivia(SyntaxFactory.Space);
        var statement = SyntaxFactory.ReturnStatement(expression).WithReturnKeyword(keyword);
        return statement;
    }

    /// <summary>Checks target-typed conversions and getter identity after syntax is written and reparsed.</summary>
    internal static void SelfTest()
    {
        var source = """
            using System.Text;
            public class Fixture
            {
                private int reads;
                public byte Constant() => 1 + 2;
                public int[] Values() => [1, 2];
                public object Instance() => new();
                public static Fixture operator +(Fixture left, Fixture right) => new();
                public static implicit operator long(Fixture value) => value.reads + 1;
                public int Value => Compute(1, 2);
                private static int Compute(int left, int right) => left + right;
                private int Read() => ++reads;
                public string AppendInOrder()
                {
                    var builder = new StringBuilder();
                    builder.Append(Read()).Append(Read());
                    return builder.ToString();
                }
                private string Replace(ref StringBuilder builder)
                {
                    builder = new StringBuilder();
                    return "head";
                }
                public string ReassignedReceiver()
                {
                    var builder = new StringBuilder();
                    builder.Append(Replace(ref builder)).Append("tail");
                    return builder.ToString();
                }
            }
            """;
        var syntax = CSharpSyntaxTree.ParseText(source).GetRoot();
        var rewritten = new CSharpStyleRewriter(syntax).Visit(syntax)!.ToFullString();
        var reparsed = CSharpSyntaxTree.ParseText(rewritten);
        var reference = MetadataReference.CreateFromFile(typeof(object).Assembly.Location);
        var compilation = CSharpCompilation.Create(
            "StyleFixture",
            [reparsed],
            [reference],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();

        // Constant conversions, collection expressions, and target-typed new all require the original result type.
        if (errors.Length != 0)
        {
            throw new InvalidOperationException("Style refactoring changed return typing: " + string.Join(
                    "; ",
                    errors.Select(error => error.ToString())));
        }

        var property = reparsed.GetRoot().DescendantNodes().OfType<PropertyDeclarationSyntax>().Single();

        // Serializer-visible getters must retain instance property metadata.
        if (property.Modifiers.Any(SyntaxKind.StaticKeyword) || property.AccessorList is null)
        {
            throw new InvalidOperationException("Style refactoring changed an instance property's shape.");
        }

        using var assembly = new MemoryStream();
        var emitted = compilation.Emit(assembly);

        // The append arguments mutate instance state, so reversed or duplicated evaluation changes the result.
        if (!emitted.Success)
        {
            throw new InvalidOperationException("Cannot execute the style refactoring fixture.");
        }

        var fixture = System.Reflection.Assembly.Load(assembly.ToArray()).GetType("Fixture")
            ?? throw new InvalidOperationException("The style fixture type was not emitted.");
        var method = fixture.GetMethod("AppendInOrder")
            ?? throw new InvalidOperationException("The append fixture method was not emitted.");
        var instance = Activator.CreateInstance(fixture)
            ?? throw new InvalidOperationException("The style fixture could not be constructed.");
        var appended = method.Invoke(
            instance,
            null);

        // Separate append statements must preserve both argument order and the single receiver instance.
        if (!Equals(
            appended,
            "12"))
        {
            throw new InvalidOperationException("Style refactoring changed StringBuilder argument evaluation.");
        }

        var reassignment = fixture.GetMethod("ReassignedReceiver")
            ?? throw new InvalidOperationException("The receiver-reassignment fixture method was not emitted.");
        var replacementText = reassignment.Invoke(
            instance,
            null);

        // Reassignment changes the local but not the receiver retained by the original fluent chain.
        if (!Equals(
            replacementText,
            ""))
        {
            throw new InvalidOperationException("Style refactoring changed a StringBuilder receiver after argument reassignment.");
        }

        var conditionalSource = """
            public class ConditionalFixture
            {
                public int Read() =>
            #if NETSTANDARD2_0
                    1 + 2;
            #else
                    3 + 4;
            #endif
            }
            """;
        var conditional = CSharpSyntaxTree.ParseText(conditionalSource).GetRoot();
        var rejected = false;
        try
        {
            new CSharpStyleRewriter(conditional).Visit(conditional);
        }
        catch (NotSupportedException)
        {
            rejected = true;
        }

        // Unsupported conditional layouts must fail explicitly before a source file is written.
        if (!rejected)
        {
            throw new InvalidOperationException("Style refactoring accepted an unsafe conditional expression body.");
        }
    }
}
