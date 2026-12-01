using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class MutationModelSourceCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string setup = "var t=Table.Define(Sql.Name(\"target\")); var src=Table.Define(Sql.Name(\"source\")); var id=t.Column(\"id\",SqlTypes.Int32);";
        const string u = "Sql.Update(t).Set(id,Sql.Literal(12)).Where(Sql.True())", d = "Sql.DeleteFrom(t).Where(Sql.True())";
        var samples = new List<(string Setup,string Command)>();
        foreach (string start in new[] { u, d })
        {
            bool update = start == u;
            string from = update ? "From" : "Using";
            string add = "Add" + from;
            foreach (string sources in new[] { "new TableLike[] { src }", "(System.Collections.Generic.IEnumerable<TableLike>)new TableLike[] { src }" })
                foreach (string name in new[] { from, add })
                    samples.Add((setup, start + "." + name + "(" + sources + ")"));
            string built = start + "." + from + "(src)";
            samples.Add((setup, start + ".With" + from + "(" + built + ".Get" + from + "())"));
            samples.Add((setup, start + ".WithWhere(" + built + ".GetWhere())"));
            samples.Add((setup, start + ".WithWhere(null).AllRows()"));
            samples.Add((setup, start + ".WithLimit(" + start + ".Limit(Sql.Literal(2)).GetLimit())"));
            samples.Add((setup, start + ".Limit(Sql.Literal(2L)).WithLimit(null)"));
            samples.Add((setup, start + ".WithOrderBy(" + start + ".OrderBy(id.Desc()).GetOrderBy()).Limit(Sql.Literal(1))"));
            samples.Add((setup, start + ".OrderByOrdinal(1).Limit(Sql.Literal(1))"));
            foreach (string sorts in new[] { "new SortField[] { id.Desc() }", "(System.Collections.Generic.IEnumerable<SortField>)new SortField[] { id.Desc() }" })
                foreach (string name in new[] { "OrderBy", "AddOrderBy" })
                    samples.Add((setup, start + "." + name + "(" + sorts + ").Limit(Sql.Literal(2L))"));
        }
        samples.Add((setup, u + ".WithTable(" + u + ".GetTable())"));
        samples.Add((setup, d + ".WithFrom(" + d + ".GetFrom())"));
        samples.Add((setup, u + ".WithSet(" + u + ".GetSet())"));
        KeyedTargetCases.VerifyAvailableTemplates(basis, profiles, "KeptWriteModels", samples,
            ($"static int Limit(OrmSession s) {{ {setup} return {u}.Limit(Sql.Literal(-1)).Execute(s); }}","ORMPC008"),
            ($"static int Open(OrmSession s, TableLike[] sources) {{ {setup} return {d}.AddUsing(sources).Execute(s); }}","ORMPC004"),
            ($"static int InvalidScope(OrmSession s) {{ {setup} return {u}.WithTable(src).Execute(s); }}","ORMPC008"),
            ($"static int NoGuard(OrmSession s) {{ {setup} return {d}.WithWhere(null).Execute(s); }}","ORMPC008"),
            ($"static int Position(OrmSession s) {{ {setup} return {d}.OrderByOrdinal(0).Execute(s); }}","ORMPC008"));
    }
}
