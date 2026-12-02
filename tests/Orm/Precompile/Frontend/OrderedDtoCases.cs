using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class OrderedDtoCases
{
    internal const string Query = """
        var people = Table.Define(Sql.Name("people"));
        var peopleAge = people.Column("age", SqlTypes.Int32);
        return Sql.Select(Sql.Project<PersonView>(peopleAge.As("Age"))).From(people)
            .Where(peopleAge.Ge(Sql.Value(age()))).OrderBy(peopleAge.Asc()).First(s);
        """;

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            public sealed record PersonView(int Age);
            public static class Rows {
            """ + Method("Ordered", Query) + Method("WrongAlias", Query.Replace(".As(\"Age\")", ".As(\"Other\")")) +
            Method("ChangedField", Query.Replace("return Sql.Select", "peopleAge = people.Column(\"other_age\", SqlTypes.Int32); return Sql.Select")) + "}";
        string nested = Query.Replace("peopleAge.Ge(Sql.Value(age()))", "peopleAge.Ge(Sql.Value(age())).And(Sql.One().Eq(Sql.Select(Sql.CharLength(Sql.Literal(\"x\")))))");
        source = source[..^1] + Method("Nested", nested) + "}";
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "OrderedDtoCases.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites is not [{ Plan: { Variants: [var variant], Captures: [var slot] } }, { Diagnostic.Code: "ORMPC014" }, { Diagnostic.Code: "ORMPC004" }, { Plan.Variants: [var compound] }] ||
            slot.Descriptor != SqlTypes.Int32.Descriptor || slot.Expression.Syntax.ToString() != "age()" || variant.Templates.Count != profiles.Length)
            throw new InvalidOperationException("Ordered DTO proof: " + string.Join(" | ", sites.Select(site => site.Diagnostic?.ToString() ?? "compiled")));
        var people = Table.Define(Sql.Name("people"));
        var field = people.Column("age", SqlTypes.Int32);
        var nestedQuery = Sql.Select(Sql.Project<PersonView>(field.As("Age"))).From(people)
            .Where(field.Ge(Sql.Value(7)).And(Sql.One().Eq(Sql.Select(Sql.CharLength(Sql.Literal("x"))))))
            .OrderBy(field.Asc());
        foreach (var profile in profiles)
        {
            var rendered = SqlRenderer.Render(nestedQuery, profile.Profile);
            var template = compound.Templates[profile.Name];
            if (template.Sql != rendered.Sql || template.TemplateId != rendered.Id)
                throw new InvalidOperationException("The nested DTO expression changed its template identity or SQL.");
        }
        var ordinary = Sql.Select(Sql.Project<PersonView>(field.As("Age"))).From(people).Where(field.Ge(Sql.Value(7))).OrderBy(field.Asc());
        foreach (var profile in profiles)
        {
            var expected = SqlRenderer.Render(ordinary, profile.Profile);
            var actual = variant.Templates[profile.Name];
            if (actual.Sql != expected.Sql || actual.Parameters is not [{ Ordinal: 0 } occurrence] ||
                occurrence.Type != SqlTypes.Int32.Descriptor || actual.Result?.Columns is not [{ Alias: "Age" } output] || output.Type != SqlTypes.Int32.Descriptor)
                throw new InvalidOperationException("The ordered DTO lost its bound predicate, ordered projection or parameter layout.");
        }

        OrderedDtoIlCases.Verify(basis, profiles);

        static string Method(string name, string body) => $"public static PersonView {name}(OrmSession s, Func<int> age) {{ {body} }}\n";
    }

    private sealed record PersonView(int Age);
}
