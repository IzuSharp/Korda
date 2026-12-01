using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class InsertRowCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<(string Setup, string Command)>();
        for (int degree = 1; degree <= 22; degree++)
        {
            var ordinals = Enumerable.Range(1, degree).ToArray();
            var setup = "var t=Table.Define(Sql.Name(\"pairs\"));" +
                string.Join(" ", ordinals.Select(i => $"var c{i}=t.Column(\"c{i}\",SqlTypes.Int32);"));
            string columns = string.Join(",", ordinals.Select(i => "c" + i));
            string values = string.Join(",", ordinals.Select(i => $"Sql.Literal({i})"));
            string row = $"Sql.Row({values})";
            string rowType = "RowExpression<" + string.Join(",", Enumerable.Repeat("int", degree)) + ">";
            string typed = $"Sql.InsertInto(t).Columns({columns})";
            string recordType = "Row<" + string.Join(",", Enumerable.Repeat("int", degree)) + ">";
            string record = $"new {recordType}({string.Join(",", ordinals)})";
            cases.Add((setup, $"{typed}.Values({record})"));
            cases.Add((setup, $"{typed}.ValuesOfRecords(rows: new[]{{{record},{record}}})"));
            cases.Add((setup, $"{typed}.ValuesOfRecords((System.Collections.Generic.IEnumerable<{recordType}>)new[]{{{record},{record}}})"));
            cases.Add((setup, $"Sql.InsertInto(t,Sql.Row({columns})).Values({row})"));
            cases.Add((setup, $"{typed}.Values({values}).AsInsert()"));
            cases.Add((setup, $"{typed}.Values({string.Join(",", ordinals)})"));
            cases.Add((setup, $"Sql.InsertInto(t,{columns}).Values({values})"));
            cases.Add((setup, $"{typed}.ValuesOfRows(new[]{{{row},{row}}})"));
            cases.Add((setup, $"{typed}.ValuesOfRows((System.Collections.Generic.IEnumerable<{rowType}>)new[]{{{row},{row}}})"));
            cases.Add((setup, $"{typed}.Select(Sql.Select({values}))"));
        }
        const string mixed = """
            var t = Table.Define(Sql.Name("pairs"));
            var col = t.Column("id", SqlTypes.Int32); var label = t.Column("tag", SqlTypes.Text);
            """;
        const string fields = "new IField[]{col,label}";
        const string nums = "new IField[]{Sql.Literal(7),Sql.Literal(\"mixed\",SqlTypes.Text)}";
        cases.Add((mixed, $"Sql.InsertInto(t,{fields}).Values({nums})"));
        cases.Add((mixed, $"Sql.InsertInto(t,(System.Collections.Generic.IEnumerable<IField>){fields}).Values({nums})"));
        cases.Add((mixed, $"Sql.InsertInto(t).Columns((System.Collections.Generic.IEnumerable<IField>){fields}).Select(Sql.Select(Sql.Literal(7),Sql.Literal(\"mixed\",SqlTypes.Text)))"));
        cases.Add((mixed, $"Sql.InsertInto(t).Columns({fields}).Values({nums}).AsInsert()"));
        string variable = $"Sql.InsertInto(t).Columns({fields})";
        string variableRow = $"Sql.Row({nums})";
        cases.Add((mixed, $"{variable}.Values({variableRow})"));
        cases.Add((mixed, $"{variable}.ValuesOfRows(new[]{{{variableRow},{variableRow}}})"));
        cases.Add((mixed, $"{variable}.ValuesOfRows((System.Collections.Generic.IEnumerable<RowExpressionN>)new[]{{{variableRow},{variableRow}}})"));
        cases.Add((mixed, "Sql.InsertInto(t).DefaultValues()"));
        cases.Add((mixed, $"Sql.InsertInto(t,{fields}).FromSelect(Sql.Select(Sql.Literal(5),Sql.Literal(\"from\",SqlTypes.Text)))"));
        KeyedTargetCases.VerifyTemplates(basis, profiles, "ClosedInsertRows", cases, false,
            ($"static int Open(OrmSession session, IField[] fields) {{ {mixed} return Sql.InsertInto(t,{fields}).Values(fields).Execute(session); }}", "ORMPC004"),
            ($"static int Swapped(OrmSession session) {{ {mixed} return Sql.InsertInto(t,{fields}).Values(new IField[]{{Sql.Literal(\"wrong\",SqlTypes.Text),Sql.Literal(4)}}).Execute(session); }}", "ORMPC008"),
            ($"static int Degree(OrmSession session) {{ {mixed} return Sql.InsertInto(t,{fields}).Values(new IField[]{{Sql.Literal(7)}}).Execute(session); }}", "ORMPC008"));
    }
}
