using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class StructuralJoinCases
{
    internal static void VerifyLocks(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForKeyShare(new TableLike[] { left })),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForKeyShareOfFields(new IField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForNoKeyUpdate(new TableLike[] { left })),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForNoKeyUpdateOfFields(new IField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForShareOfFields(new IField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForUpdateOfFields(new IField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForUpdate().Of()),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForUpdate().Of(new IField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForUpdate().Of(new TableLike[] { left })),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForUpdate().Of((System.Collections.Generic.IEnumerable<IField>)new IField[] { left.Column("id", SqlTypes.Int32) })),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).SetForKeyShare(true)),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).SetForNoKeyUpdate(true)),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).SetForShare(true)),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).SetForUpdate(true)),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForUpdate().WaitFor(0)),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).SetForLockModeNoWait()),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).SetForLockModeNoWait().SetForLockModeSkipLocked()),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).SetForLockModeWait(0)),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForShare(left).SetForLockModeWait(4).SetForLockModeNoWait()),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).WithCheckOption().WithReadOnly()),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).WithReadOnly()),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForShare(new TableLike[] { left })),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForUpdate(new TableLike[] { left })),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForUpdate().NoWait()),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForUpdate().SkipLocked()),
            Case((left, right) => Sql.Select(left.Column("id", SqlTypes.Int32)).From(left).ForShare(left).NoWait().SetForShare(false)),
        ], "query.closed-lock");

        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class App {
                int Wait(OrmSession session, int seconds) =>
                    Sql.Select(Sql.One()).ForUpdate().WaitFor(seconds).Single(session);
                int Negative(OrmSession session) =>
                    Sql.Select(Sql.One()).ForUpdate().WaitFor(-1).Single(session);
                int ModelWait(OrmSession session, int seconds) =>
                    Sql.Select(Sql.One()).SetForLockModeWait(seconds).Single(session);
                int ModelNegative(OrmSession session) =>
                    Sql.Select(Sql.One()).SetForLockModeWait(-1).Single(session);
                int Foreign(OrmSession session) {
                    var table = Table.Define(Sql.Name("local_table"));
                    var other = Table.Define(Sql.Name("elsewhere"));
                    return Sql.Select(Sql.One()).From(table).ForUpdateOfFields(other.Column("id", SqlTypes.Int32)).Single(session);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("UnprovedLocks.cs"));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (!sites.Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC004", "ORMPC008", "ORMPC008"]))
            throw new InvalidDataException("Unexpected lock diagnostics: " + string.Join(", ", sites.Select(site => site.Diagnostic)));
    }
}
