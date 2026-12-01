using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class MutationPredicateCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string setup = "var t=Table.Define(Sql.Name(\"target\")); var src=Table.Define(Sql.Name(\"source\")); var id=t.Column(\"id\", SqlTypes.Int32); var sid=src.Column(\"id\", SqlTypes.Int32);";
        const string conflict = "Sql.InsertInto(t,id).Values(Sql.Literal(1)).OnConflict(id)";
        const string insert = conflict + ".BeginUpdate().Set(id,Sql.Literal(2)).AsInsert()";
        const string merge = "Sql.MergeInto(t).Using(src)";
        const string matched = merge + ".On(Sql.True())";
        const string action = ".WhenMatched().ThenDoNothing()";
        const string profile = "PostgreSqlProfile.Create()";
        var mutations = new List<(string Setup, string Command)>();
        foreach (string operand in new[] {
            "Sql.Fragment(" + profile + ", \"{0} = {1}\", SqlTemplatePart.From(id), SqlTemplatePart.From(Sql.Literal(1)))",
            profile + ", \"{0} AND {1}\", new[] { SqlTemplatePart.From(Sql.True()), SqlTemplatePart.From(Sql.False()) }",
            profile + ", \"{0} = {1}\", id, Sql.Literal(1)" })
        {
            mutations.Add((setup, conflict + ".Where(" + operand + ").DoNothing()"));
            mutations.Add((setup, merge + ".On(" + operand + ")" + action));
            foreach (string name in new[] { "Where", "And", "Or" }) mutations.Add((setup, insert + "." + name + "(" + operand + ")"));
            foreach (string name in new[] { "And", "Or" }) mutations.Add((setup, matched + "." + name + "(" + operand + ")" + action));
            foreach (string name in new[] { "WhenMatched", "WhenNotMatchedByTarget", "WhenNotMatchedBySource" })
            {
                string input = name == "WhenNotMatchedByTarget" ? operand.Replace("(id)", "(sid)", StringComparison.Ordinal)
                    .Replace(", id,", ", sid,", StringComparison.Ordinal) : operand;
                mutations.Add((setup, matched + "." + name + "(" + input + ").ThenDoNothing()"));
            }
        }
        foreach (string name in new[] { "WhereExists", "WhereNotExists", "AndExists", "AndNotExists", "OrExists", "OrNotExists" })
        {
            foreach (string operand in new[] { "src", "Sql.Select(Sql.Literal(1)).From(src).Where(Sql.False())" })
                mutations.Add((setup, insert + "." + name + "(" + operand + ")"));
            if (!name.StartsWith("Where", StringComparison.Ordinal))
                mutations.Add((setup, matched + "." + name + "(Sql.Select(Sql.Literal(1)).Where(Sql.False()))" + action));
        }
        KeyedTargetCases.VerifyAvailableTemplates(basis, profiles, "ClosedMutationPredicates", mutations,
            ($"static int Opaque(OrmSession s, SqlProfile profile) {{ {setup} return {insert}.And(profile, \"TRUE\").Execute(s); }}", "ORMPC004"),
            ($"static int Open(OrmSession s, SqlFragment predicate) {{ {setup} return {insert}.Where(predicate).Execute(s); }}", "ORMPC004"),
            ($"static int InvisibleTarget(OrmSession s) {{ {setup} return {matched}.WhenNotMatchedByTarget({profile}, \"{{0}} = 1\", id).ThenDoNothing().Execute(s); }}", "ORMPC008"),
            ($"static int BadHole(OrmSession s) {{ {setup} return {insert}.Where({profile}, \"{{2}}\", id).Execute(s); }}", "ORMPC008"));
    }
}
