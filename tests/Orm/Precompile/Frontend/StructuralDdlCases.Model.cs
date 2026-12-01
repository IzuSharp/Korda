using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class StructuralDdlCases
{
    private static Fixture[] ModelFixtures() => [
        Case(() => Sql.DropView("flag").WithIfExists(Sql.CreateTable("inner").WithIfNotExists(true).GetIfNotExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.CreateSchema("inner").WithIfNotExists(true).GetIfNotExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.CreateDatabase("inner").WithIfNotExists(true).GetIfNotExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.CreateDomain("inner").WithIfNotExists(true).GetIfNotExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.CreateType("inner").WithIfNotExists(true).GetIfNotExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.CreateIndex("inner").WithIfNotExists(true).GetIfNotExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.CreateView("inner").WithIfNotExists(true).GetIfNotExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.CreateMaterializedView("inner").WithIfNotExists(true).GetIfNotExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.CreateSequence("inner").WithIfNotExists(true).GetIfNotExists()).ToCommand()),
        Case(() => Sql.DropSchema("discard").WithSchema(Sql.CreateSchema("inner").WithSchema(Sql.Name("target schema")).GetSchema()).ToCommand()),
        Case(() => Sql.DropDatabase("discard").WithDatabase(Sql.CreateDatabase("inner").WithDatabase(Sql.Name("target database")).GetDatabase()).ToCommand()),
        Case(() => Sql.DropIndex("discard").WithIndex(Sql.CreateIndex("inner").WithIndex(Sql.DropIndex("target index").GetIndex()).GetIndex()).ToCommand()),
        Case(() => Sql.DropDomain("discard").WithDomain(Sql.CreateDomain("inner").WithDomain(Sql.DropDomain("target domain").GetDomain()).GetDomain()).ToCommand()),
        Case(() => Sql.DropView("discard").WithView(Sql.CreateView("inner").WithView(Table.Define(Sql.Name("target view"))).GetView()).ToCommand()),
        Case(() => Sql.DropView("materialized flag").WithIfExists(Sql.CreateView("inner").WithMaterialized(true).GetMaterialized()).ToCommand()),
        Case(() => Sql.DropMaterializedView("discard").WithView(Sql.CreateMaterializedView("inner").WithView(Table.Define(Sql.Name("target mat view"))).GetView()).ToCommand()),
        Case(() => Sql.DropView("materialized flag").WithIfExists(Sql.CreateMaterializedView("inner").WithMaterialized(false).GetMaterialized()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.AlterSchema("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.AlterDatabase("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.AlterDomain("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.AlterType("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.AlterIndex("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.AlterView("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.AlterMaterializedView("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.AlterSequence("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropSchema("discard").WithSchema(Sql.AlterSchema("inner").WithSchema(Sql.Name("target schema")).GetSchema()).ToCommand()),
        Case(() => Sql.DropDatabase("discard").WithDatabase(Sql.AlterDatabase("inner").WithDatabase(Sql.Name("target database")).GetDatabase()).ToCommand()),
        Case(() => Sql.DropIndex("discard").WithIndex(Sql.AlterIndex("inner").WithIndex(Sql.DropIndex("target index").GetIndex()).GetIndex()).ToCommand()),
        Case(() => Sql.DropDomain("discard").WithDomain(Sql.AlterDomain("inner").WithDomain(Sql.DropDomain("target domain").GetDomain()).GetDomain()).ToCommand()),
        Case(() => Sql.DropView("discard").WithView(Sql.AlterView("inner").WithView(Table.Define(Sql.Name("target view"))).GetView()).ToCommand()),
        Case(() => Sql.DropView("materialized flag").WithIfExists(Sql.AlterView("inner").WithMaterialized(true).GetMaterialized()).ToCommand()),
        Case(() => Sql.DropMaterializedView("discard").WithView(Sql.AlterMaterializedView("inner").WithView(Table.Define(Sql.Name("target mat view"))).GetView()).ToCommand()),
        Case(() => Sql.DropView("materialized flag").WithIfExists(Sql.AlterMaterializedView("inner").WithMaterialized(false).GetMaterialized()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.DropTable("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.DropSchema("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.DropDatabase("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.DropDomain("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.DropType("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.DropIndex("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.DropView("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.DropMaterializedView("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropView("flag").WithIfExists(Sql.DropSequence("inner").WithIfExists(true).GetIfExists()).ToCommand()),
        Case(() => Sql.DropSchema("discard").WithSchema(Sql.DropSchema("inner").WithSchema(Sql.Name("target schema")).GetSchema()).ToCommand()),
        Case(() => Sql.DropDatabase("discard").WithDatabase(Sql.DropDatabase("inner").WithDatabase(Sql.Name("target database")).GetDatabase()).ToCommand()),
        Case(() => Sql.DropIndex("discard").WithIndex(Sql.DropIndex("inner").WithIndex(Sql.DropIndex("target index").GetIndex()).GetIndex()).ToCommand()),
        Case(() => Sql.DropDomain("discard").WithDomain(Sql.DropDomain("inner").WithDomain(Sql.DropDomain("target domain").GetDomain()).GetDomain()).ToCommand()),
        Case(() => Sql.DropView("discard").WithView(Sql.DropView("inner").WithView(Table.Define(Sql.Name("target view"))).GetView()).ToCommand()),
        Case(() => Sql.DropView("materialized flag").WithIfExists(Sql.DropView("inner").WithMaterialized(true).GetMaterialized()).ToCommand()),
        Case(() => Sql.DropMaterializedView("discard").WithView(Sql.DropMaterializedView("inner").WithView(Table.Define(Sql.Name("target mat view"))).GetView()).ToCommand()),
        Case(() => Sql.DropView("materialized flag").WithIfExists(Sql.DropMaterializedView("inner").WithMaterialized(false).GetMaterialized()).ToCommand()),
        Case(() => Sql.DropViewIfExists("flag").WithIfExists(Sql.CreateTableIfNotExists("inner").WithIfNotExists(false).GetIfNotExists()).ToCommand())
    ];

    private static void VerifyModelReceivers(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string sample = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            public class Statements {
                int Routed(OrmSession s) => Sql.DropView("v")
                    .WithIfExists(Sql.CreateIndex("i").WithIfNotExists(true).GetIfNotExists()).ToCommand().Execute(s);
                int Unregistered(OrmSession s) => Sql.AlterTable("t").WithIfExists(true).ToCommand().Execute(s);
                int External(OrmSession s, bool flag) => Sql.DropView("v").WithIfExists(flag).ToCommand().Execute(s);
            }
            """;
        var text = SourceText.From(sample, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ModelReceivers.cs"));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
            Convert.ToHexStringLower(text.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require,
            [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        string[] expected = ["model.d04.createindex.GetIfNotExists", "model.d04.createindex.WithIfNotExists", "model.d05.dropview.WithIfExists"];
        if (sites.Length != 3 || sites[0].Plan?.Ddl is not { } ddl ||
            !ddl.ReceiverOperations.Values.Order(StringComparer.Ordinal).SequenceEqual(expected))
            throw new Exception("The nested DDL model must record each operation at its own closed receiver.");
        if (sites[1].Plan is not null || sites[1].Diagnostic?.Code != "ORMPC004" ||
            sites[2].Plan is not null || sites[2].Diagnostic is null)
            throw new Exception("An unregistered builder or an opaque existence flag escaped static proof.");
    }
}
