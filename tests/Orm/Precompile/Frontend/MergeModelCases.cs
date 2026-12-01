using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class MergeModelCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string setup = """
            var t = Table.Define(Sql.Name("target")); var source = Table.Define(Sql.Name("source"));
            var id = t.Column("id",SqlTypes.Int32); var other=source.Column("id",SqlTypes.Int32);
            var command=Sql.MergeInto(t).Using(source).On(id.Eq(other))
                .WhenMatched().ThenUpdate().Set(id,other)
                .WhenNotMatchedByTarget().ThenInsert(id).Values(other)
                .WhenNotMatchedBySource().ThenDelete();
            """;
        const string add = "command.GetWhenNotMatched()[0]";
        const string update = "command.GetWhenMatched()[0]";
        const string del = "command.GetWhenNotMatchedBySource()[0]";
        KeyedTargetCases.VerifyTemplates(basis, profiles, "RewrittenMergeAction",
            [(setup, "command.WithUsing(source).WithOn(id.Eq(other)).WithWhenMatched(command.GetWhenMatched())")], postgresOnly: true);
        var flags = new List<(string Setup, string Result, bool Expected)>
        {
            (setup, "command.WithInto(t).GetInto() is not null", true),
            (setup, "command.WithUsing(source).GetUsing() is not null", true),
            (setup, "command.WithOn(Sql.False()).GetOn() is not null", true),
            (setup, del + ".GetDelete()", true),
            (setup, update + ".WithDelete(true).GetDelete()", true),
            (setup, update + ".WithWhere(Sql.Unknown()).GetWhere() is not null", true),
            (setup, update + ".WithWhere(null).GetWhere() is null", true)
        };
        ClosedMetadataCases.Verify(basis, profiles, "ClosedMergeFlags", flags);
        var counts = new List<(string Setup, string Result, int Expected)>
        {
            (setup, add + ".WithColumns(" + add + ".GetColumns()).GetColumns().Length", 1),
            (setup, add + ".WithValues(" + add + ".GetValues()).GetValues().Length", 1),
            (setup, update + ".WithUpdateSet(" + update + ".GetUpdateSet()).GetUpdateSet().Length", 1),
            (setup, "command.WithWhenMatched(command.GetWhenMatched()).GetWhenMatched().Length", 1),
            (setup, "command.WithWhenNotMatched(command.GetWhenNotMatched()).GetWhenNotMatched().Length", 1),
            (setup, "command.WithWhenNotMatchedBySource(command.GetWhenNotMatchedBySource()).GetWhenNotMatchedBySource().Length", 1)
        };
        ClosedMetadataCases.Verify(basis, profiles, "ClosedMergeDetails", counts,
            ($"static int DifferentKind(OrmSession session) {{ {setup} return Sql.Select(Sql.Literal(command.WithWhenMatched(command.GetWhenNotMatched()).GetWhenMatched().Length)).Single(session); }}", "ORMPC008"),
            ($"static int Open(OrmSession session, System.Collections.Generic.IEnumerable<MergeModelAction> next) {{ {setup} return Sql.Select(Sql.Literal(command.WithWhenMatched(next).GetWhenMatched().Length)).Single(session); }}", "ORMPC004"));
    }
}
