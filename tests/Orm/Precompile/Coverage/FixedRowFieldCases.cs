using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class FixedRowFieldCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        var identities = new HashSet<string>(StringComparer.Ordinal);
        var rows = catalog.Bindings.Where(row => row.OperationId is "row.components" or "model.n01.record.read-field")
            .ToDictionary(row => row.DocumentationId, StringComparer.Ordinal);
        ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "corpus"),
            new("sqlite", SqliteProfile.Create(), "corpus"), new("mysql", MySqlProfile.Create(0), "corpus"),
            new("maria", MariaDbProfile.Create(0), "corpus")];
        var expectedSql = new Dictionary<string, string>
        {
            ["pg"] = "SELECT $1 AS \"Value1\"",
            ["sqlite"] = "SELECT @p0 AS \"Value1\"",
            ["mysql"] = "SELECT @p0 AS `Value1`",
            ["maria"] = "SELECT @p0 AS `Value1`"
        };
        for (int degree = 1; degree <= 22; degree++)
        {
            string path = Path.Combine(directory, $"RowFields{degree:D2}.cs");
            var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: path);
            var compilation = basis.AddSyntaxTrees(tree);
            var errors = compilation.GetDiagnostics().Where(item => item.Severity == DiagnosticSeverity.Error);
            if (errors.FirstOrDefault() is { } error) throw new InvalidDataException(error.ToString());
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 4 * degree) throw new InvalidDataException($"Lost field calls in degree {degree}.");
            foreach (var site in sites.Where(site => site.Site.Policy != SqlPrecompilePolicy.Off))
            {
                var plan = site.Plan ?? throw new InvalidDataException($"Degree {degree}, line {site.Site.SourceSpan.Start}: {site.Diagnostic}");
                foreach (var (name, template) in plan.Variants.Single().Templates)
                {
                    if (template.Sql != expectedSql[name] || template.Parameters.Length != 1 ||
                        template.Parameters[0].Type != SqlTypes.NullableInt32.Descriptor ||
                        template.Result?.Columns.Single().Type != SqlTypes.NullableInt32.Descriptor)
                        throw new InvalidDataException($"Unexpected {name} SQL, selected parameter or nullable result: {template.Sql}");
                }
                if (plan.Variants.Single().Templates.Count != profiles.Length) throw new InvalidDataException("Lost a field profile.");
            }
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
