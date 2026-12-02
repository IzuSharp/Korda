using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static class FixedRowFieldCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        var identities = new HashSet<string>(StringComparer.Ordinal);
        var rows = catalog.Bindings.Where(row => row.OperationId is "row.components" or "model.n01.record.read-field")
            .ToDictionary(row => row.DocumentationId, StringComparer.Ordinal);
        for (int degree = 1; degree <= 22; degree++)
        {
            string path = Path.Combine(directory, $"RowFields{degree:D2}.cs");
            var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path);
            var compilation = basis.AddSyntaxTrees(tree);
            var errors = compilation.GetDiagnostics().Where(item => item.Severity == DiagnosticSeverity.Error);
            if (errors.FirstOrDefault() is { } error) throw new InvalidDataException(error.ToString());
            var model = compilation.GetSemanticModel(tree);
            var owner = tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
                .Single(type => type.Identifier.ValueText == "CompiledRowFields" + degree);
            foreach (var method in owner.Members.OfType<MethodDeclarationSyntax>())
            {
                var getter = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Single(call =>
                    call.Expression is MemberAccessExpressionSyntax member && member.Name.Identifier.ValueText.StartsWith("Field", StringComparison.Ordinal));
                var symbol = (IMethodSymbol)model.GetSymbolInfo(getter).Symbol!;
                string id = symbol.ReducedFrom!.OriginalDefinition.GetDocumentationCommentId()!;
                bool record = method.Identifier.ValueText.StartsWith("Record", StringComparison.Ordinal);
                int ordinal = int.Parse(method.Identifier.ValueText[(record ? 6 : 3)..]);
                if (symbol.Arity != degree || symbol.Name != "Field" + ordinal || ordinal < 1 || ordinal > degree ||
                    !rows.TryGetValue(id, out var binding) || !catalog.Matches(symbol.ReducedFrom.OriginalDefinition, binding) ||
                    binding.OperationId != (record ? "model.n01.record.read-field" : "row.components") || !identities.Add(id))
                    throw new InvalidDataException($"Wrong method or binding for {method.Identifier} of degree {degree}: {id}");
            }
        }
        if (identities.Count != 506) throw new InvalidDataException($"Found {identities.Count} distinct positional field identities.");
    }
}
