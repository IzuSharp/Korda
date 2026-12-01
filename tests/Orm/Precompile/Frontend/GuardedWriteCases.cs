using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class GuardedWriteCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string setup = "var t=Table.Define(Sql.Name(\"target\")); var src=Table.Define(Sql.Name(\"source\")); var id=t.Column(\"id\",SqlTypes.Int32); var score=t.Column(\"score\",SqlTypes.NullableInt32);";
        const string update = "Sql.Update(t).Set(id,Sql.Literal(2))", delete = "Sql.DeleteFrom(t)";
        const string profile = "PostgreSqlProfile.Create()";
        const string group = "new[] { Sql.True(), Sql.False() }";
        const string sequence = "(System.Collections.Generic.IEnumerable<Condition>)" + group;
        var samples = new List<(string Setup, string Command)>();
        foreach (string builder in new[] { update, delete })
        {
            foreach (string name in new[] { "Where", "And", "Or", "AndNot", "OrNot" })
            {
                foreach (string predicate in new[] { "Sql.True()", "Sql.Literal(true)", "Sql.Literal((bool?)null)" })
                    samples.Add((setup, builder + "." + name + "(" + predicate + ")"));
                if (name is "AndNot" or "OrNot") continue;
                foreach (string declared in new[] { "Sql.Raw(" + profile + ", \"TRUE\")",
                    profile + ", \"{0}\", SqlTemplatePart.From(Sql.True())", profile + ", \"{0} = {1}\", id, Sql.Literal(1)" })
                    samples.Add((setup, builder + "." + name + "(" + declared + ")"));
            }
            foreach (string name in new[] { "WhereExists", "WhereNotExists", "AndExists", "AndNotExists", "OrExists", "OrNotExists" })
                foreach (string operand in new[] { "src", "Sql.Select(Sql.Literal(1)).From(src).Where(Sql.True())" })
                    samples.Add((setup, builder + "." + name + "(" + operand + ")"));
            foreach (string collection in new[] { group, sequence })
            {
                samples.Add((setup, builder + ".Where(" + collection + ")"));
                samples.Add((setup, builder + ".AddConditions(" + collection + ")"));
                samples.Add((setup, builder + ".Where(Sql.True()).AddConditions(ConditionOperator.Or," + collection + ")"));
            }
            samples.Add((setup, builder + ".AllRows().Where(new Condition[0])"));
            samples.Add((setup, builder + ".Where(Sql.False()).AllRows()"));
        }
        for (int degree = 1; degree <= 22; degree++)
        {
            var ordinals = Enumerable.Range(1, degree).ToArray();
            string columns = string.Join(",", ordinals.Select(i => "c" + i));
            string literals = string.Join(",", ordinals.Select(i => "Sql.Literal(" + i + ")"));
            string rowSetup = setup + string.Join(" ", ordinals.Select(i => $"var c{i}=t.Column(\"c{i}\",SqlTypes.Int32);"));
            foreach (string input in new[] { "Sql.Row(" + literals + ")", "Sql.Select(" + literals + ")" })
                samples.Add((rowSetup, "Sql.Update(t).Set(Sql.Row(" + columns + ")," + input + ").AllRows()"));
        }
        samples.Add((setup, "Sql.Update(t).Set(Sql.Row(new IField[] { id }),Sql.Row(new IField[] { Sql.Literal(8) })).AllRows()"));
        samples.Add((setup, "Sql.Update(t).Set(Sql.Row(new IField[] { id }),Sql.Select(Sql.Literal(9))).AllRows()"));
        samples.Add((setup, "Sql.Update(t).Set(new[] { Sql.Set(id,Sql.Literal(3)) }).AllRows()"));
        samples.Add((setup, "Sql.Update(t).SetNull(score).Where(Sql.True())"));
        KeyedTargetCases.VerifyAvailableTemplates(basis, profiles, "GuardedClosedWrites", samples,
            ($"static int Opaque(OrmSession s, Condition p) {{ {setup} return {update}.AndNot(p).Execute(s); }}", "ORMPC004"),
            ($"static int UnknownGroup(OrmSession s, Condition[] p) {{ {setup} return {delete}.AddConditions(p).Execute(s); }}", "ORMPC004"),
            ($"static int InvalidKind(OrmSession s) {{ {setup} return {update}.AddConditions((ConditionOperator)17,Sql.True()).Execute(s); }}", "ORMPC008"),
            ($"static int UnsafeDelete(OrmSession s) {{ {setup} return {delete}.Where(new Condition[0]).Execute(s); }}", "ORMPC008"),
            ($"static int DifferentDegree(OrmSession s) {{ {setup} return Sql.Update(t).Set(Sql.Row(new IField[] {{ id,score }}),Sql.Row(new IField[] {{ Sql.Literal(1) }})).AllRows().Execute(s); }}", "ORMPC008"),
            ($"static int BadNull(OrmSession s) {{ {setup} return Sql.Update(t).SetNull(id).AllRows().Execute(s); }}", "ORMPC008"));
    }
}
