using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class StructuralDdlCases
{
    private sealed record Fixture(string Expression, Func<DdlCommand> Ordinary, string Prelude = "");

    private static Fixture Case(Func<DdlCommand> build, [CallerArgumentExpression(nameof(build))] string expression = "") =>
        new(expression[(expression.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim(), build);

    private static Fixture WithTable(Func<Table, DdlCommand> build, [CallerArgumentExpression(nameof(build))] string expression = "") =>
        new(expression[(expression.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim(),
            () => build(Table.Define(Sql.Name("source"))), """var retained = Table.Define(Sql.Name("source"));""");

    private static Fixture WithTwoTables(Func<Table, Table, DdlCommand> build, [CallerArgumentExpression(nameof(build))] string expression = "") =>
        new(expression[(expression.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim(),
            () => build(Table.Define(Sql.Name("first")), Table.Define(Sql.Name("second"))),
            """var __kordaTables = Table.Define(Sql.Name("first")); var second = Table.Define(Sql.Name("second"));""");

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyModelReceivers(basis, profiles);
        VerifyUnprovedDeclarations(basis, profiles);
        Fixture[] fixtures = [
            Case(() => Sql.CreateSequence(Sql.Sequence<long>(Sql.Name("ordered")).WithOptions(cycle: true)).ToCommand()),
            Case(() => Sql.CreateSequenceIfNotExists(Sql.Sequence<int>(Sql.Name("ordered"))).ToCommand()),
            Case(() => Sql.AlterSequence(Sql.Sequence<int>(Sql.Name("ordered"))).Cycle().ToCommand()),
            Case(() => Sql.AlterSequenceIfExists(Sql.Sequence<long>(Sql.Name("ordered"))).NoCycle().ToCommand()),
            Case(() => Sql.DropSequence(Sql.Sequence<int>(Sql.Name("ordered"))).ToCommand()),
            Case(() => Sql.DropSequenceIfExists(Sql.Sequence<long>(Sql.Name("ordered"))).ToCommand()),
            WithTwoTables((__kordaTables, second) => Sql.TruncateTable(new Table[] { second, __kordaTables }).ToCommand()),
            Case(() => Sql.AlterType("quoted object").AddValue("new name").ToCommand()),
            Case(() => Sql.CreateSchema("quoted object").Authorization(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").DropConstraint("previous").Cascade().ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropConstraint("previous").Cascade().ToCommand()),
            Case(() => Sql.DropDomain("quoted object").Cascade().ToCommand()),
            Case(() => Sql.DropIndex("quoted object").Cascade().ToCommand()),
            Case(() => Sql.DropMaterializedView("quoted object").Cascade().ToCommand()),
            Case(() => Sql.DropSchema("quoted object").Cascade().ToCommand()),
            Case(() => Sql.DropTable("quoted object").Cascade().ToCommand()),
            Case(() => Sql.DropType("quoted object").Cascade().ToCommand()),
            Case(() => Sql.DropView("quoted object").Cascade().ToCommand()),
            Case(() => Sql.TruncateTable("quoted object").Cascade().ToCommand()),
            Case(() => Sql.AlterMaterializedView("quoted object").Comment("new name").ToCommand()),
            Case(() => Sql.AlterTable("quoted object").Comment("new name").ToCommand()),
            Case(() => Sql.AlterView("quoted object").Comment("new name").ToCommand()),
            Case(() => Sql.TruncateTable("quoted object").ContinueIdentity().ToCommand()),
            Case(() => Sql.AlterSequence("quoted object").Cycle().ToCommand()),
            Case(() => Sql.CreateSequence("quoted object").Cycle().ToCommand()),
            Case(() => Sql.AlterTable("quoted object").Drop(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterTable("quoted object").Drop("new name").ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropColumn(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropColumn("new name").ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropColumnIfExists(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropColumnIfExists("new name").ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").DropConstraint(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").DropConstraint("new name").ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropConstraint(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropConstraint("new name").ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").DropConstraintIfExists(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").DropConstraintIfExists("new name").ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropConstraintIfExists(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropConstraintIfExists("new name").ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").DropDefault().ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropForeignKey(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropForeignKey("new name").ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropIfExists(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropIfExists("new name").ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").DropNotNull().ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropPrimaryKey(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropPrimaryKey("new name").ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropUnique(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropUnique("new name").ToCommand()),
            Case(() => Sql.CommentOnTable(Sql.Name("quoted object")).Is("new name").ToCommand()),
            Case(() => Sql.AlterSequence("quoted object").NoCache().ToCommand()),
            Case(() => Sql.CreateSequence("quoted object").NoCache().ToCommand()),
            Case(() => Sql.AlterSequence("quoted object").NoCycle().ToCommand()),
            Case(() => Sql.CreateSequence("quoted object").NoCycle().ToCommand()),
            Case(() => Sql.AlterSequence("quoted object").NoMaxValue().ToCommand()),
            Case(() => Sql.CreateSequence("quoted object").NoMaxValue().ToCommand()),
            Case(() => Sql.AlterSequence("quoted object").NoMinValue().ToCommand()),
            Case(() => Sql.CreateSequence("quoted object").NoMinValue().ToCommand()),
            Case(() => Sql.AlterIndex("quoted object").On(Sql.Name("new name")).RenameTo("replacement").ToCommand()),
            Case(() => Sql.AlterIndex("quoted object").On("new name").RenameTo("replacement").ToCommand()),
            Case(() => Sql.DropIndex("quoted object").On(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.DropIndex("quoted object").On("new name").ToCommand()),
            Case(() => Sql.CreateSequence("quoted object").OwnedBy(Sql.Name("owner", "sequence_column")).ToCommand()),
            Case(() => Sql.CommentOnTable(Sql.Name("quoted object")).Remove().ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").RenameConstraint(Sql.Name("new name")).To("replacement").ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").RenameConstraint("new name").To("replacement").ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").RenameConstraintIfExists(Sql.Name("new name")).To("replacement").ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").RenameConstraintIfExists("new name").To("replacement").ToCommand()),
            Case(() => Sql.AlterDatabase("quoted object").RenameTo(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterDatabase("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").RenameTo(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterIndex("quoted object").RenameTo(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterIndex("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterMaterializedView("quoted object").RenameTo(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterMaterializedView("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterSchema("quoted object").RenameTo(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterSchema("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterSequence("quoted object").RenameTo(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterSequence("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterTable("quoted object").RenameTo(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterTable("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterType("quoted object").RenameTo(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterType("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterView("quoted object").RenameTo(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterView("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterType("quoted object").RenameValue("new name").To("replacement").ToCommand()),
            Case(() => Sql.AlterSequence("quoted object").Restart().ToCommand()),
            Case(() => Sql.TruncateTable("quoted object").RestartIdentity().ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").DropConstraint("previous").Restrict().ToCommand()),
            Case(() => Sql.AlterTable("quoted object").DropConstraint("previous").Restrict().ToCommand()),
            Case(() => Sql.DropDomain("quoted object").Restrict().ToCommand()),
            Case(() => Sql.DropIndex("quoted object").Restrict().ToCommand()),
            Case(() => Sql.DropMaterializedView("quoted object").Restrict().ToCommand()),
            Case(() => Sql.DropSchema("quoted object").Restrict().ToCommand()),
            Case(() => Sql.DropTable("quoted object").Restrict().ToCommand()),
            Case(() => Sql.DropType("quoted object").Restrict().ToCommand()),
            Case(() => Sql.DropView("quoted object").Restrict().ToCommand()),
            Case(() => Sql.TruncateTable("quoted object").Restrict().ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").SetNotNull().ToCommand()),
            Case(() => Sql.AlterType("quoted object").SetSchema(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterType("quoted object").SetSchema("new name").ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").RenameConstraint("old").To(Sql.Name("new name")).ToCommand()),
            Case(() => Sql.AlterDomain("quoted object").RenameConstraint("old").To("new name").ToCommand()),
            Case(() => Sql.AlterType("quoted object").RenameValue("old").To("new name").ToCommand()),
            Case(() => Sql.AlterDatabase(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterDatabaseIfExists(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterDatabaseIfExists("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterDomain(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterDomainIfExists(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterDomainIfExists("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterIndex(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterIndexIfExists(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterIndexIfExists("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterMaterializedView(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterMaterializedViewIfExists(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterMaterializedViewIfExists("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterSchema(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterSchemaIfExists(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterSchemaIfExists("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterSequence(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterSequenceIfExists(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterSequenceIfExists("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterTable(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterTableIfExists(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterTableIfExists("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterType(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterTypeIfExists(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterTypeIfExists("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterView(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterViewIfExists(Sql.Name("quoted object")).RenameTo("new name").ToCommand()),
            Case(() => Sql.AlterViewIfExists("quoted object").RenameTo("new name").ToCommand()),
            Case(() => Sql.CommentOnColumn(Sql.Name("parent", "child")).Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnColumn("quoted object").Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnConstraint(Sql.Name("quoted object")).Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnDatabase(Sql.Name("quoted object")).Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnDomain(Sql.Name("quoted object")).Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnIndex(Sql.Name("quoted object")).Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnMaterializedView(Sql.Name("quoted object")).Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnMaterializedView("quoted object").Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnSchema(Sql.Name("quoted object")).Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnSequence(Sql.Name("quoted object")).Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnTable(Sql.Name("quoted object")).Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnTable("quoted object").Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnType(Sql.Name("quoted object")).Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnView(Sql.Name("quoted object")).Is("reader's text").ToCommand()),
            Case(() => Sql.CommentOnView("quoted object").Is("reader's text").ToCommand()),
            Case(() => Sql.CreateDatabase(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.CreateDatabase("quoted object").ToCommand()),
            Case(() => Sql.CreateDatabaseIfNotExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.CreateDatabaseIfNotExists("quoted object").ToCommand()),
            Case(() => Sql.CreateSchema(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.CreateSchema("quoted object").ToCommand()),
            Case(() => Sql.CreateSchemaIfNotExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.CreateSchemaIfNotExists("quoted object").ToCommand()),
            Case(() => Sql.CreateSequence(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.CreateSequence("quoted object").ToCommand()),
            Case(() => Sql.CreateSequenceIfNotExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.CreateSequenceIfNotExists("quoted object").ToCommand()),
            Case(() => Sql.DropDatabase(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropDatabase("quoted object").ToCommand()),
            Case(() => Sql.DropDatabaseIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropDatabaseIfExists("quoted object").ToCommand()),
            Case(() => Sql.DropDomain(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropDomain("quoted object").ToCommand()),
            Case(() => Sql.DropDomainIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropDomainIfExists("quoted object").ToCommand()),
            Case(() => Sql.DropGlobalTemporaryTable(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropGlobalTemporaryTable("quoted object").ToCommand()),
            Case(() => Sql.DropGlobalTemporaryTableIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropGlobalTemporaryTableIfExists("quoted object").ToCommand()),
            Case(() => Sql.DropIndex(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropIndex("quoted object").ToCommand()),
            Case(() => Sql.DropIndexIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropIndexIfExists("quoted object").ToCommand()),
            Case(() => Sql.DropLocalTemporaryTable(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropLocalTemporaryTable("quoted object").ToCommand()),
            Case(() => Sql.DropLocalTemporaryTableIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropLocalTemporaryTableIfExists("quoted object").ToCommand()),
            Case(() => Sql.DropMaterializedView(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropMaterializedView("quoted object").ToCommand()),
            Case(() => Sql.DropMaterializedViewIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropMaterializedViewIfExists("quoted object").ToCommand()),
            Case(() => Sql.DropSchema(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropSchema("quoted object").ToCommand()),
            Case(() => Sql.DropSchemaIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropSchemaIfExists("quoted object").ToCommand()),
            Case(() => Sql.DropSequence(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropSequence("quoted object").ToCommand()),
            Case(() => Sql.DropSequenceIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropSequenceIfExists("quoted object").ToCommand()),
            Case(() => Sql.DropTable(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropTableIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropTemporaryTable(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropTemporaryTable("quoted object").ToCommand()),
            Case(() => Sql.DropTemporaryTableIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropTemporaryTableIfExists("quoted object").ToCommand()),
            Case(() => Sql.DropType(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropType("quoted object").ToCommand()),
            Case(() => Sql.DropTypeIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropTypeIfExists("quoted object").ToCommand()),
            Case(() => Sql.DropView(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.DropViewIfExists(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.TruncateTable(Sql.Name("quoted object")).ToCommand()),
            Case(() => Sql.TruncateTable("quoted object").ToCommand()),
            Case(() => Sql.DropTable("quoted object").ToCommand()),
            Case(() => Sql.DropTableIfExists("quoted object").ToCommand()),
            Case(() => Sql.DropView("quoted object").ToCommand()),
            Case(() => Sql.DropViewIfExists("quoted object").ToCommand()),
            Case(() => Sql.CommentOnTable(Sql.Name("mixed schema", "name")).Is((string?)null).ToCommand()),
            Case(() => Sql.DropTable(Sql.Name("mixed schema", "table").QuotedName()).ToCommand())
        ];
        VerifySequenceAllocations(basis, profiles);
        VerifyFixtures(basis, profiles, fixtures.Concat(OperandFixtures()).Concat(ViewAndTypeFixtures()).Concat(InspectionFixtures())
            .Concat(ReplacementFixtures()).Concat(ModelFixtures()).Concat(DeclarationFixtures()).Concat(TypedColumnFixtures()).Concat(ProjectionNameFixtures()).Concat(SequenceParameterFixtures()).Concat(IndexInspectionFixtures()));
    }

    internal static void VerifyDeclarations(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyUnprovedDeclarations(basis, profiles);
        VerifyOpaqueProjectionNames(basis, profiles);
        VerifySequenceAllocations(basis, profiles);
        VerifyFixtures(basis, profiles, DeclarationFixtures().Concat(TypedColumnFixtures()).Concat(ProjectionNameFixtures()).Concat(SequenceParameterFixtures()).Concat(IndexInspectionFixtures()));
    }

    internal static void VerifySelectInto(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles) =>
        VerifyFixtures(basis, profiles, [
            Case(() => Sql.SelectOne().Into(Table.Define(Sql.Name("stored_count"))).ToCommand()),
            Case(() => Sql.SelectZero().Into(Table.Define(Sql.Name("first_target"))).WithIntoTable(Table.Define(Sql.Name("replacement"))).ToCommand())
        ]);

    private static void VerifyFixtures(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, IEnumerable<Fixture> fixtures)
    {
        foreach (var batch in fixtures.Chunk(50))
        {
            var methods = batch.Select((f, i) => $"int Site{i}(OrmSession s) {{ {f.Prelude} return {f.Expression}.Execute(s); }}");
            var source = SourceText.From("#nullable enable\nusing Korda.Orm; using Korda.Orm.Execution; class Cases {" +
                string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("StaticDdlFamilies.cs"));
            var compilation = basis.AddSyntaxTrees(tree);
            var catalog = MethodBindingCatalog.Core;
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != batch.Length) throw new Exception("A typed DDL terminal did not bind.");
            var edits = new List<SiteReplacement>();
            foreach (var (site, test) in sites.Zip(batch))
            {
                DdlCommand command;
                try { command = test.Ordinary(); }
                catch (Exception error) { throw new Exception("Invalid ordinary DDL fixture: " + test.Expression, error); }
                foreach (var p in profiles)
                {
                    try
                    {
                        var ordinary = SqlRenderer.Render(command, p.Profile);
                        var plan = site.Plan ?? throw new Exception(test.Expression + ": " + site.Diagnostic?.Message);
                        var actual = plan.Variants.Single().Templates[p.Name];
                        if (actual.Sql != ordinary.Sql || actual.TemplateId != ordinary.Id || actual.SessionRequirement != ordinary.SessionRequirement ||
                            !actual.AppliedRuleIds.SequenceEqual(ordinary.AppliedRuleIds) || !actual.Parameters.IsEmpty)
                            throw new Exception("DDL diverged on " + p.Name + ": " + test.Expression);
                        FamilyRenderParity.Check(plan, actual, ordinary.Id, ordinary.Sql, null, ordinary.Parameters, ordinary.ListParameters);
                    }
                    catch (KordaOrmException error) when (error.Code is "KORM-DIALECT-001" or "KORM-DIALECT-002" or "KORM-DIALECT-004")
                    {
                        if (!site.RejectedProfiles.Any(r => r.Candidate.Name == p.Name && r.Reason == error.Operation))
                            throw new Exception($"Missing refusal on {p.Name} for {test.Expression} ({site.Diagnostic?.Code} {site.Diagnostic?.Message}).", error);
                    }
                }
                if (site.Plan is { } compiled)
                {
                    if (!CompiledSiteEmitter.TryEmit(compilation, compiled, out var edit, out var reason)) throw new Exception(reason);
                    edits.Add(edit);
                }
                else if (site.Diagnostic?.Code != "ORMPC027") throw new Exception("Unexpected DDL diagnostic: " + test.Expression);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
    }
}
