using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ColumnDeclarationCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string column = "Sql.Column(Sql.Name(\"id\"), SqlTypes.Int32)";
        const string computed = column + ".WithGeneratedAlwaysAs(Sql.Literal(11)).WithGenerationLocation(SqlGenerationLocation.Client)";
        string[] expressions =
        [
            column + ".Defaulted()", "Sql.Column(Sql.Name(\"id\"), SqlTypes.Int32, Sql.Literal(4)).GetDefaultValue() is not null",
            column + ".WithDefaultValue(Sql.Literal(3)).Defaulted()", column + ".WithDefaultValue<int>(null).GetDefaultValue() is null",
            column + ".WithGeneratedAlwaysAs(Sql.Literal(9)).Computed()", column + ".GetGeneratedAlwaysAs() is null",
            computed + ".GetGeneratedAlwaysAs() is not null", column + ".ComputedOnServer()", computed + ".ComputedOnServer(SqliteProfile.Create())",
            column + ".Stored().GetGenerationOption().HasValue", column + ".Virtual().GetGenerationOption().HasValue",
            column + ".WithGenerationOption(null).GetGenerationOption() is null", column + ".Identity()",
            column + ".WithIdentityMode(SqlIdentityMode.Always).Identity(false).Identity()", column + ".AutoIncrement().GetIdentityMode().HasValue",
            column + ".GeneratedAlwaysAsIdentity().Identity()", column + ".GeneratedByDefaultAsIdentity().Identity()",
            "Sql.Column(Sql.Name(\"s\"), SqlTypes.Text).WithCharacterSet(Sql.CharacterSet(\"utf8\")).GetCharacterSet() is not null",
            "Sql.Column(Sql.Name(\"s\"), SqlTypes.Text).WithCollation(Sql.Collation(\"binary\")).GetCollation() is not null",
            computed + ".GetGenerationLocation().HasValue", computed + ".WithGenerationLocation(null).GetGenerationLocation() is null",
            computed + ".ComputedOnClient()", computed + ".ComputedOnClient(PostgreSqlProfile.Create())",
            computed + ".Stored().ComputedOnClientStored()", computed + ".Stored().ComputedOnClientStored(MySqlProfile.Create(0))",
            computed + ".Stored().ComputedOnClientStoredOn(SqlGeneratorStatement.Insert)",
            computed + ".Stored().ComputedOnClientStoredOn(SqlGeneratorStatement.Select, MariaDbProfile.Create(0))",
            computed + ".Virtual().ComputedOnClientVirtual()", computed + ".Virtual().ComputedOnClientVirtual(SqliteProfile.Create())",
            column + ".Hidden(true).Hidden()", column + ".Redacted(false).Redacted()", column + ".ReadOnly(true).ReadOnly()",
            computed + ".Stored().ReadOnlyInternal()", computed + ".Virtual().ReadOnlyInternal(PostgreSqlProfile.Create())"
        ];
        var methods = expressions.Select((value, i) => $"public static bool Expected{i}() => {value}; bool Q{i}(OrmSession s) => Sql.Select(Sql.Literal({value})).Single(s);");
        const string controls = """
            bool Invalid(OrmSession s) => Sql.Select(Sql.Literal(Sql.Column(Sql.Name("c"), SqlTypes.NullableInt32).Identity(true).Identity())).Single(s);
            bool Dynamic(OrmSession s, bool value) => Sql.Select(Sql.Literal(Sql.Column(Sql.Name("c"), SqlTypes.Int32).Hidden(value).Hidden())).Single(s);
            """;
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; public class ClosedColumns { " + string.Join("\n", methods) + controls + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "ClosedColumns.cs");
        var compilation = basis.WithAssemblyName("ClosedColumnsTests").AddSyntaxTrees(tree);
        using var buffer = new MemoryStream();
        var original = compilation.Emit(buffer);
        if (!original.Success) throw new InvalidOperationException(string.Join("\n", original.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        buffer.Position = 0;
        var ordinary = AssemblyLoadContext.Default.LoadFromStream(buffer).GetType("ClosedColumns")!;
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != expressions.Length + 2 || sites[^2].Diagnostic?.Code != "ORMPC008" || sites[^1].Diagnostic?.Code != "ORMPC004")
            throw new InvalidOperationException("Unexpected closed column diagnostics: " + string.Join(", ", sites.TakeLast(2).Select(s => s.Diagnostic?.Code)));
        for (int i = 0; i < expressions.Length; i++)
        {
            bool value = (bool)ordinary.GetMethod("Expected" + i, BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null)!;
            foreach (var profile in profiles)
            {
                var expected = SqlRenderer.Render(Sql.Select(Sql.Literal(value)), profile.Profile).Id;
                if (sites[i].Plan?.Variants.Single().Templates[profile.Name].TemplateId != expected)
                    throw new InvalidOperationException(profile.Name + " at " + expressions[i] + ": " + sites[i].Diagnostic?.Message);
            }
        }
    }
}
