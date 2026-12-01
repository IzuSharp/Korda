using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class ArrayQueryCases
{
    private static void DocumentMutationRefusals(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new[]
        {
            Case(() => Sql.Select(Sql.JsonbInsert(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.a"), Sql.Two()))),
            Case(() => Sql.Select(Sql.JsonbReplace(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two()))),
            Case(() => Sql.Select(Sql.JsonbSet(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two()))),
            Case(() => Sql.Select(Sql.JsonbRemove(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"))))
        };
        var methods = cases.Select((c, i) => $"object? Q{i}(OrmSession s) => {c.Source}.First(s);");
        var source = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class C {" + string.Join("\n", methods) + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("JsonMutationProfiles.cs"));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != cases.Length || sites.Any(s => s.Plan is not null || s.Diagnostic?.Code != "ORMPC027"))
            throw new InvalidDataException("A pinned unsupported JSONB mutation produced a plan or lost its profile diagnostic.");
        foreach (var (fixture, i) in cases.Select((c, i) => (c, i)))
            foreach (var profile in profiles)
            {
                var operation = profile.Profile.Family switch
                {
                    DatabaseFamily.PostgreSql => i == 3 ? "json.remove.path-lowering" : "json.mutation.path-lowering",
                    DatabaseFamily.Sqlite => "Sqlite.Type",
                    DatabaseFamily.MySql => "mysql.type",
                    DatabaseFamily.MariaDb => "mariadb.type",
                    _ => throw new InvalidDataException()
                };
                try { _ = fixture.Render(profile.Profile); throw new InvalidDataException("An unsupported raw JSONB mutation rendered."); }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == operation) { }
            }
    }

    private static IEnumerable<ArrayCase> JsonChangeExamples() =>
    [
        Case(() => Sql.Select(Sql.JsonKeys(Sql.JsonObject(Sql.Literal("k"), Sql.One())))),
        Case(() => Sql.Select(Sql.JsonKeys(Sql.JsonGetAttribute(Sql.JsonObject(Sql.Literal("d"), Sql.JsonObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d"))))),
        Case(() => Sql.Select(Sql.JsonKeys(Sql.JsonObject(Sql.Literal("k"), Sql.One()))
            .WithJsonKeysField(Sql.JsonObject(Sql.Literal("f"), Sql.Two())).GetJsonKeysField().AsField(Sql.GetDataType<JsonText>()))),
        Case(() => Sql.Select(Sql.JsonSet(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonSet(Sql.JsonGetAttribute(Sql.JsonObject(Sql.Literal("d"), Sql.JsonObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), Sql.Literal("$.k"), Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonSet(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonSetField(Sql.JsonObject(Sql.Literal("f"), Sql.Two())).GetJsonSetField().AsField(Sql.GetDataType<JsonText>()))),
        Case(() => Sql.Select(Sql.JsonSet(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonSetPath(Sql.Literal("$.updated")).GetJsonSetPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonSet(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonSetValue(Sql.Zero()).GetJsonSetValue().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonInsert(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonInsert(Sql.JsonGetAttribute(Sql.JsonObject(Sql.Literal("d"), Sql.JsonObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), Sql.Literal("$.k"), Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonInsert(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonInsertField(Sql.JsonObject(Sql.Literal("f"), Sql.Two())).GetJsonInsertField().AsField(Sql.GetDataType<JsonText>()))),
        Case(() => Sql.Select(Sql.JsonInsert(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonInsertPath(Sql.Literal("$.updated")).GetJsonInsertPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonInsert(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonInsertValue(Sql.Zero()).GetJsonInsertValue().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonReplace(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonReplace(Sql.JsonGetAttribute(Sql.JsonObject(Sql.Literal("d"), Sql.JsonObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), Sql.Literal("$.k"), Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonReplace(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonReplaceField(Sql.JsonObject(Sql.Literal("f"), Sql.Two())).GetJsonReplaceField().AsField(Sql.GetDataType<JsonText>()))),
        Case(() => Sql.Select(Sql.JsonReplace(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonReplacePath(Sql.Literal("$.updated")).GetJsonReplacePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonReplace(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonReplaceValue(Sql.Zero()).GetJsonReplaceValue().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonRemove(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k")))),
        Case(() => Sql.Select(Sql.JsonRemove(Sql.JsonGetAttribute(Sql.JsonObject(Sql.Literal("d"), Sql.JsonObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), Sql.Literal("$.k")))),
        Case(() => Sql.Select(Sql.JsonRemove(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"))
            .WithJsonRemoveField(Sql.JsonObject(Sql.Literal("f"), Sql.Two())).GetJsonRemoveField().AsField(Sql.GetDataType<JsonText>()))),
        Case(() => Sql.Select(Sql.JsonRemove(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"))
            .WithJsonRemovePath(Sql.Literal("$.updated")).GetJsonRemovePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbKeys(Sql.JsonbObject(Sql.Literal("k"), Sql.One())))),
        Case(() => Sql.Select(Sql.JsonbKeys(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.Literal("d"), Sql.JsonbObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d"))))),
        Case(() => Sql.Select(Sql.JsonbKeys(Sql.JsonbObject(Sql.Literal("k"), Sql.One()))
            .WithJsonKeysField(Sql.JsonbObject(Sql.Literal("f"), Sql.Two())).GetJsonKeysField().AsField(Sql.GetDataType<JsonbText>()))),
        Case(() => Sql.Select(Sql.JsonbSet(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two()).GetJsonSetPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbSet(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.Literal("d"), Sql.JsonbObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), Sql.Literal("$.k"), Sql.Two()).GetJsonSetPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbSet(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonSetField(Sql.JsonbObject(Sql.Literal("f"), Sql.Two())).GetJsonSetField().AsField(Sql.GetDataType<JsonbText>()))),
        Case(() => Sql.Select(Sql.JsonbSet(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonSetPath(Sql.Literal("$.updated")).GetJsonSetPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbSet(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonSetValue(Sql.Zero()).GetJsonSetValue().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonbInsert(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two()).GetJsonInsertPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbInsert(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.Literal("d"), Sql.JsonbObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), Sql.Literal("$.k"), Sql.Two()).GetJsonInsertPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbInsert(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonInsertField(Sql.JsonbObject(Sql.Literal("f"), Sql.Two())).GetJsonInsertField().AsField(Sql.GetDataType<JsonbText>()))),
        Case(() => Sql.Select(Sql.JsonbInsert(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonInsertPath(Sql.Literal("$.updated")).GetJsonInsertPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbInsert(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonInsertValue(Sql.Zero()).GetJsonInsertValue().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonbReplace(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two()).GetJsonReplacePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbReplace(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.Literal("d"), Sql.JsonbObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), Sql.Literal("$.k"), Sql.Two()).GetJsonReplacePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbReplace(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonReplaceField(Sql.JsonbObject(Sql.Literal("f"), Sql.Two())).GetJsonReplaceField().AsField(Sql.GetDataType<JsonbText>()))),
        Case(() => Sql.Select(Sql.JsonbReplace(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonReplacePath(Sql.Literal("$.updated")).GetJsonReplacePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbReplace(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), Sql.Two())
            .WithJsonReplaceValue(Sql.Zero()).GetJsonReplaceValue().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonbRemove(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k")).GetJsonRemovePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbRemove(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.Literal("d"), Sql.JsonbObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), Sql.Literal("$.k")).GetJsonRemovePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbRemove(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"))
            .WithJsonRemoveField(Sql.JsonbObject(Sql.Literal("f"), Sql.Two())).GetJsonRemoveField().AsField(Sql.GetDataType<JsonbText>()))),
        Case(() => Sql.Select(Sql.JsonbRemove(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"))
            .WithJsonRemovePath(Sql.Literal("$.updated")).GetJsonRemovePath().AsField(SqlTypes.Text))),
    ];
}
