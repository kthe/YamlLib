using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

/// <summary>Moves explicitly selected private methods into a cohesive partial declaration.</summary>
internal static class PartialFileRefactoring
{
    /// <summary>Extracts methods without moving fields, properties, constructors, or type identities.</summary>
    /// <param name="file">Original maintained source.</param>
    /// <param name="typeName">Owning type name.</param>
    /// <param name="destination">New partial source path.</param>
    /// <param name="summary">Human-written purpose of the extracted part.</param>
    /// <param name="methods">Private method names to move.</param>
    internal static void Extract(
        string file,
        string typeName,
        string destination,
        string summary,
        string[] methods)
    {
        var text = File.ReadAllText(file);
        var root = CSharpSyntaxTree.ParseText(text).GetCompilationUnitRoot();
        var owner = root.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Single(type => type.Identifier.ValueText == typeName);
        var selected = owner.Members.OfType<MethodDeclarationSyntax>()
            .Where(method => methods.Contains(
                method.Identifier.ValueText,
                StringComparer.Ordinal)).ToArray();

        // Reject incomplete selections before writing either side of the extraction.
        if (owner is not ClassDeclarationSyntax ||
            owner.Parent is not BaseNamespaceDeclarationSyntax ||
            owner.Modifiers.Any(SyntaxKind.FileKeyword) ||
            owner.TypeParameterList is not null ||
            methods.Any(name => !selected.Any(method => method.Identifier.ValueText == name)) ||
            selected.Any(method => !method.Modifiers.Any(SyntaxKind.PrivateKeyword)) ||
            File.Exists(destination))
        {
            throw new ArgumentException(
                "Partial extraction requires a non-generic, namespace-level class, existing private methods, and a new destination.");
        }

        var removed = root.RemoveNodes(
            selected,
            SyntaxRemoveOptions.KeepNoTrivia)!;
        var retainedOwner = removed.DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Single(type => type.Identifier.ValueText == typeName);
        var modifiers = owner.Modifiers;

        // A type becomes partial only once, regardless of how many cohesive parts are extracted.
        if (!modifiers.Any(SyntaxKind.PartialKeyword))
        {
            modifiers = modifiers.Add(SyntaxFactory.Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(SyntaxFactory.Space));
        }

        removed = removed.ReplaceNode(
            retainedOwner,
            retainedOwner.WithModifiers(modifiers));
        var namespaceName = root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>().Single().Name.ToString();
        var usings = string.Concat(root.Usings.Select(item => item.ToFullString()));
        var declaration = string.Join(
            " ",
            modifiers.Select(token => token.Text));
        var members = string.Concat(selected.Select(method => method.ToFullString()));
        var extracted = usings + "\nnamespace " + namespaceName + ";\n\n" +
            "/// <summary>" + summary + "</summary>\n" +
            declaration + " " + owner.Keyword.Text + " " + typeName + "\n{\n" + members + "}\n";

        File.WriteAllText(
            destination,
            extracted);
        File.WriteAllText(
            file,
            removed.ToFullString());
    }
}
