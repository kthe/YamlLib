using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

if (args is ["--self-test"])
{
    // The two audits cover distinct failures and must both protect the verification gate.
    DocumentationAudit.SelfTest();
    CSharpStyleAudit.SelfTest();
    CSharpStyleRewriter.SelfTest();
    Console.WriteLine("Documentation and C# style audit self-tests passed.");
    return 0;
}

if (args.Length >= 3 && args[0] == "--fix-style")
{
    // Refactor only explicitly selected maintained files; never sweep generated output.
    var repository = Path.GetFullPath(args[1]);
    foreach (var relative in args.Skip(2))
    {
        var file = Path.GetFullPath(Path.Combine(
                repository,
                relative));
        var prefix = repository + Path.DirectorySeparatorChar;
        if (!file.StartsWith(
            prefix,
            StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(file) || !file.EndsWith(
            ".cs",
            StringComparison.Ordinal))
        {
            // A refactoring command must fail visibly instead of modifying a guessed location.
            throw new ArgumentException($"Not an existing C# file in the repository: {relative}");
        }

        var text = File.ReadAllText(file);
        foreach (var symbols in CSharpStyleAudit.Configurations)
        {
            var options = new CSharpParseOptions(
                LanguageVersion.Preview,
                preprocessorSymbols: symbols);
            var syntax = CSharpSyntaxTree.ParseText(
                text,
                options).GetRoot();
            var rewriter = new CSharpStyleRewriter(syntax);
            text = rewriter.Visit(syntax)!.ToFullString();
        }

        File.WriteAllText(
            file,
            text);
        Console.WriteLine($"Refactored {relative}.");
    }

    return 0;
}

if (args.Length >= 7 && args[0] == "--split-type")
{
    // Extract only named private methods; public shape and initializer order remain in the original file.
    var repository = Path.GetFullPath(args[1]);
    var file = Path.GetFullPath(Path.Combine(
            repository,
            args[2]));
    var destination = Path.GetFullPath(Path.Combine(
            repository,
            args[4]));
    var prefix = repository + Path.DirectorySeparatorChar;
    if (!file.StartsWith(
        prefix,
        StringComparison.OrdinalIgnoreCase) ||
        !destination.StartsWith(
        prefix,
        StringComparison.OrdinalIgnoreCase))
    {
        // Both sides of a refactoring must stay in this workspace.
        throw new ArgumentException("Partial extraction paths must stay in the repository.");
    }

    PartialFileRefactoring.Extract(
        file,
        args[3],
        destination,
        args[5],
        [.. args.Skip(6)]);
    return 0;
}

if (args.Length != 1 || !Directory.Exists(Path.Combine(
        args[0],
        "src")))
{
    // A wrong root would otherwise turn an empty audit into a misleading success.
    Console.Error.WriteLine("Usage: YamlLib.CodeQuality <repository-root> | --self-test | --fix-style <root> <files...>");
    return 2;
}

var root = Path.GetFullPath(args[0]);
var sources = new List<(string Text, string Path)>();
foreach (var file in Directory.EnumerateFiles(
    Path.Combine(
        root,
        "src"),
    "*.cs",
    SearchOption.AllDirectories))
{
    var segments = Path.GetRelativePath(
        root,
        file).Split(Path.DirectorySeparatorChar);
    if (segments.Any(segment => segment is "obj" or "bin") ||
        file.EndsWith(
        ".g.cs",
        StringComparison.Ordinal) ||
        file.EndsWith(
        ".generated.cs",
        StringComparison.Ordinal))
    {
        // Generated code and intermediate compilation files are not maintained source.
        continue;
    }

    sources.Add((File.ReadAllText(file), Path.GetRelativePath(
            root,
            file)));
}

var errors = new SortedSet<string>(
    DocumentationAudit.CheckFiles(sources),
    StringComparer.Ordinal);
foreach (var source in sources)
{
    foreach (var error in CSharpStyleAudit.Check(
        source.Text,
        source.Path))
    {
        errors.Add(error);
    }
}

foreach (var error in errors)
{
    Console.Error.WriteLine(error);
}

Console.WriteLine($"Audited {sources.Count} maintained C# files, including modern and .NET Standard branches: {errors.Count} documentation/style errors.");
var exitCode = errors.Count == 0 ? 0 : 1;
return exitCode;

/// <summary>Checks maintained type and method declarations without depending on public visibility.</summary>
internal static class DocumentationAudit
{
    /// <summary>Checks documentation in all supported conditional source configurations.</summary>
    /// <param name="text">C# source text.</param>
    /// <param name="path">Display path for diagnostics.</param>
    /// <returns>Distinct diagnostics for undocumented or inconsistently documented declarations.</returns>
    internal static IEnumerable<string> Check(
        string text,
        string path)
    {
        var errors = CheckFiles([(text, path)]);
        return errors;
    }

    /// <summary>Checks declarations together so generic partial types share one parameter documentation contract.</summary>
    /// <param name="sources">Maintained source texts and their display paths.</param>
    /// <returns>Distinct documentation diagnostics across supported conditional configurations.</returns>
    internal static IEnumerable<string> CheckFiles(IEnumerable<(string Text, string Path)> sources)
    {
        var errors = new HashSet<string>(StringComparer.Ordinal);
        var files = sources.ToArray();
        foreach (var symbols in CSharpStyleAudit.Configurations)
        {
            var options = new CSharpParseOptions(
                LanguageVersion.Preview,
                DocumentationMode.Diagnose,
                preprocessorSymbols: symbols);
            var trees = files.Select(file => CSharpSyntaxTree.ParseText(
                    file.Text,
                    options,
                    file.Path)).ToArray();
            var compilation = CSharpCompilation.Create(
                "DocumentationAudit",
                trees);
            foreach (var tree in trees)
            {
                var model = compilation.GetSemanticModel(tree);
                foreach (var node in tree.GetRoot().DescendantNodes().OfType<MemberDeclarationSyntax>())
                {
                    // Fields and compiler-created accessors have no separately maintained method declaration.
                    if (node is not (BaseTypeDeclarationSyntax or BaseMethodDeclarationSyntax or
                        MethodDeclarationSyntax or DelegateDeclarationSyntax))
                    {
                        continue;
                    }

                    CheckMember(
                        node,
                        tree,
                        tree.FilePath,
                        errors,
                        model);
                }
            }
        }

        return errors;
    }

    /// <summary>Checks a declaration's summary and all explicit signature documentation.</summary>
    /// <param name="node">Declaration to inspect.</param>
    /// <param name="tree">Syntax tree containing the declaration.</param>
    /// <param name="path">Display path for diagnostics.</param>
    /// <param name="errors">Diagnostic collection to populate.</param>
    /// <param name="model">Semantic model joining declarations of the same partial type.</param>
    private static void CheckMember(
        MemberDeclarationSyntax node,
        SyntaxTree tree,
        string path,
        HashSet<string> errors,
        SemanticModel model)
    {
        var location = tree.GetLineSpan(node.Span).StartLinePosition;
        var prefix = $"{path}:{location.Line + 1}:{location.Character + 1}";
        var trivia = node.GetLeadingTrivia().FirstOrDefault(item =>
            item.HasStructure && item.GetStructure() is DocumentationCommentTriviaSyntax);
        var source = string.Join(
            "\n",
            trivia.ToFullString().Split('\n').Select(line =>
        {
            var trimmed = line.TrimStart();
            return trimmed.StartsWith(
                        "///",
                        StringComparison.Ordinal) ? trimmed[3..] : trimmed;
        }));
        XElement documentation;
        try
        {
            documentation = XElement.Parse("<documentation>" + source + "</documentation>");
        }
        catch (XmlException ex)
        {
            errors.Add($"{prefix}: invalid XML documentation: {ex.Message}");
            return;
        }

        if (documentation.Element("inheritdoc") is not null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(documentation.Element("summary")?.Value))
        {
            errors.Add($"{prefix}: missing nonempty XML summary.");
        }

        var parameters = node switch
        {
            BaseMethodDeclarationSyntax method => method.ParameterList.Parameters,
            DelegateDeclarationSyntax declaration => declaration.ParameterList.Parameters,
            TypeDeclarationSyntax declaration => declaration.ParameterList?.Parameters ?? default,
            _ => default
        };
        CheckNames(
            documentation,
            "param",
            parameters.Select(parameter => parameter.Identifier.ValueText),
            prefix,
            errors);

        var typeParameters = node switch
        {
            MethodDeclarationSyntax method => method.TypeParameterList?.Parameters ?? default,
            DelegateDeclarationSyntax declaration => declaration.TypeParameterList?.Parameters ?? default,
            TypeDeclarationSyntax declaration => declaration.TypeParameterList?.Parameters ?? default,
            _ => default
        };
        var typeParameterDocumentation = documentation;

        // C# merges partial-type documentation; repeating typeparam tags causes compiler diagnostic CS1710.
        if (node is TypeDeclarationSyntax partialType && partialType.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            var symbol = model.GetDeclaredSymbol(partialType)
                ?? throw new InvalidOperationException($"Cannot resolve partial type at {prefix}.");
            var combined = symbol.GetDocumentationCommentXml();

            // Undocumented partial types still receive the ordinary missing-summary and parameter errors.
            if (!string.IsNullOrEmpty(combined))
            {
                try
                {
                    typeParameterDocumentation = XElement.Parse(combined);
                }
                catch (XmlException ex)
                {
                    errors.Add($"{prefix}: invalid combined partial-type XML documentation: {ex.Message}");
                }
            }
        }

        CheckNames(
            typeParameterDocumentation,
            "typeparam",
            typeParameters.Select(parameter => parameter.Identifier.ValueText),
            prefix,
            errors);

        var returnType = node switch
        {
            MethodDeclarationSyntax method => method.ReturnType,
            OperatorDeclarationSyntax method => method.ReturnType,
            ConversionOperatorDeclarationSyntax method => method.Type,
            DelegateDeclarationSyntax declaration => declaration.ReturnType,
            _ => null
        };
        if (returnType is not null && returnType is not PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword } &&
            string.IsNullOrWhiteSpace(documentation.Element("returns")?.Value))
        {
            errors.Add($"{prefix}: missing nonempty XML returns documentation.");
        }
    }

    /// <summary>Verifies that signature names are documented exactly once and without stale names.</summary>
    /// <param name="documentation">Parsed documentation.</param>
    /// <param name="element">XML element name to inspect.</param>
    /// <param name="names">Names declared in the signature.</param>
    /// <param name="prefix">Diagnostic location.</param>
    /// <param name="errors">Diagnostic collection to populate.</param>
    private static void CheckNames(
        XElement documentation,
        string element,
        IEnumerable<string> names,
        string prefix,
        HashSet<string> errors)
    {
        var expected = new HashSet<string>(
            names,
            StringComparer.Ordinal);
        var entries = documentation.Elements(element).ToArray();
        foreach (var name in expected)
        {
            var matching = entries.Where(entry => (string?)entry.Attribute("name") == name).ToArray();
            if (matching.Length != 1 || string.IsNullOrWhiteSpace(matching[0].Value))
            {
                errors.Add($"{prefix}: missing or duplicate nonempty XML {element} documentation for '{name}'.");
            }
        }

        foreach (var entry in entries)
        {
            if (!expected.Contains((string?)entry.Attribute("name") ?? ""))
            {
                errors.Add($"{prefix}: stale XML {element} name '{entry.Attribute("name")}'.");
            }
        }
    }

    /// <summary>Exercises private declarations, signature checks, inheritance, and inactive branches.</summary>
    internal static void SelfTest()
    {
        var errors = Check(
            """
            /// <summary>Fixture.</summary>
            internal class Fixture
            {
            #if NETSTANDARD2_0
                private int Missing(int value) => value;
            #else
                /// <summary>Echoes a value.</summary>
                /// <param name="value">Input value.</param>
                /// <returns>The input value.</returns>
                private int Echo(int value) => value;
            #endif
                /// <inheritdoc/>
                public override string ToString() => "";
            }
            """,
            "fixture.cs").ToArray();
        if (errors.Length != 3 || !errors.Any(error => error.Contains(
                "summary",
                StringComparison.Ordinal)) ||
            !errors.Any(error => error.Contains(
                "param",
                StringComparison.Ordinal)) ||
            !errors.Any(error => error.Contains(
                "returns",
                StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("The audit failed to detect undocumented private members in an inactive branch.");
        }

        var stale = Check(
            """
            /// <summary>Echoes a value.</summary>
            /// <typeparam name="T">Value type.</typeparam>
            /// <param name="stale">Incorrect name.</param>
            /// <returns>The value.</returns>
            internal delegate T Echo<T>(T value);
            """,
            "delegate.cs").ToArray();
        if (stale.Length != 2)
        {
            throw new InvalidOperationException("The audit failed to check delegate parameter names.");
        }

        var partials = new (string Text, string Path)[]
        {
            ("""
             /// <summary>Primary declaration.</summary>
             /// <typeparam name="T">Stored value type.</typeparam>
             internal partial class Shared<T> {}
             """, "primary.cs"),
            ("""
             /// <summary>Helper declaration.</summary>
             internal partial class Shared<T> {}
             """, "helpers.cs")
        };

        // A documented generic parameter belongs to the type, not to every physical partial declaration.
        if (CheckFiles(partials).Any())
        {
            throw new InvalidOperationException("The audit required duplicate generic partial-type documentation.");
        }

        partials[1].Text = partials[0].Text;

        // Duplicated documentation must remain an error rather than being hidden by the shared contract.
        if (!CheckFiles(partials).Any(error => error.Contains(
                "duplicate",
                StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("The audit missed duplicate generic partial-type documentation.");
        }

        var undocumented = """
            /// <summary>Undocumented type parameter.</summary>
            internal partial class Shared<T> {}
            """;
        partials[0].Text = undocumented;
        partials[1].Text = undocumented;

        // At least one part must still document every generic parameter.
        if (!CheckFiles(partials).Any(error => error.Contains(
                "typeparam",
                StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("The audit missed an undocumented generic partial-type parameter.");
        }
    }
}
