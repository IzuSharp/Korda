using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class VariableRowCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string[] fields = ["Sql.Value(values[0])", "Sql.Value(values[1])"];
        string array = "new IField[] { " + string.Join(", ", fields) + " }";
        string left = $"Sql.Row({array})";
        string sequence = $"(System.Collections.Generic.IEnumerable<IField>){array}";
        const string boxed = "new object?[] { values[0], values[1] }";
        string right = $"Sql.Row({sequence})";
        var cases = new List<string> { $"{left}.IsNull()", $"{right}.IsNotNull()", $"{left}.In()", $"{right}.NotIn()" };
        string query = "Sql.SelectDynamic(Sql.Value(values[0]).As(\"first\"), Sql.Value(values[1]).As(\"second\")).Where(Sql.True())";
        cases.Add($"Sql.RowValues({boxed}).Eq({right})");
        cases.Add($"Sql.RowValues((System.Collections.Generic.IEnumerable<object?>){boxed}).Eq({right})");
        cases.Add($"{left}.In({query})");
        cases.Add($"{left}.NotIn({query})");
        foreach (string name in new[] { "Eq", "Ne", "Lt", "Le", "Gt", "Ge", "IsDistinctFrom", "IsNotDistinctFrom" })
        {
            cases.Add($"{left}.{name}({right})");
            cases.Add($"{left}.{name}({query})");
            cases.Add($"{left}.Compare(ComparisonKind.{name}, {query})");
            if (name is not ("IsDistinctFrom" or "IsNotDistinctFrom"))
                foreach (string quantifier in new[] { "Any", "All" })
                {
                    cases.Add($"{left}.{name}(Sql.{quantifier}({query}))");
                    cases.Add($"{left}.Compare(ComparisonKind.{name}, Sql.{quantifier}({query}))");
                }
            cases.Add($"{left}.{name}({array})");
            cases.Add($"{left}.{name}({boxed})");
            cases.Add($"{left}.Compare(ComparisonKind.{name}, {boxed})");
            cases.Add($"{left}.Compare(ComparisonKind.{name}, {right})");
            cases.Add($"{left}.Compare(ComparisonKind.{name}, {array})");
        }
        foreach (string name in new[] { "Between", "NotBetween", "BetweenSymmetric", "NotBetweenSymmetric" })
        {
            cases.Add($"{left}.{name}({right}, {left})");
            cases.Add($"{left}.{name}({right}).And({left})");
            cases.Add($"{left}.{name}({array}).And({array})");
            cases.Add($"{left}.{name}({boxed}).And({boxed})");
        }
        foreach (string name in new[] { "In", "NotIn" })
        {
            cases.Add($"{left}.{name}({right}, {left})");
            cases.Add($"{left}.{name}((System.Collections.Generic.IEnumerable<RowExpressionN>)new[] {{ {right}, {left} }})");
        }
        for (int degree = 1; degree <= 22; degree++)
        {
            string items = string.Join(", ", Enumerable.Range(0, degree).Select(i => $"Sql.Value(values[{i}])"));
            string typed = $"Sql.Row({items})";
            string variable = $"Sql.Row(new IField[] {{ {items} }})";
            cases.Add($"Sql.Value({typed}.Size()).Eq({degree})");
            cases.Add($"Sql.Value({variable}.Size()).Eq({degree})");
            cases.Add($"Sql.Row({typed}.Fields()).Eq({variable})");
            cases.Add($"Sql.Row({variable}.Fields()).Eq({variable})");
        }
        foreach (string cell in new[] { "Sql.Value((short?)values[0], SqlTypes.NullableInt16)",
            "Sql.Value((uint?)values[0], SqlTypes.NullableUInt32)" })
            cases.Add($"Sql.Row(new IField[] {{ {cell} }}).Eq(Sql.SelectDynamic({cell}.As(\"value\")))");
        cases.Add($"{left}.Eq(new object?[] {{ values[0] }})");
        cases.Add($"{left}.Eq(Sql.SelectDynamic(Sql.Value(values[0])))");
        cases.Add($"{left}.In(Sql.SelectDynamic(new IField[] {{ }}))");
        cases.Add("Sql.Row(new IField[] { Sql.One(), Sql.Literal(\"value\") }).Eq(" +
            "Sql.SelectDynamic(Sql.Literal(\"value\").As(\"text\"), Sql.One().As(\"number\")))");
        RowSubqueryCases.VerifyCases(basis, profiles, "VariableRows", 22, cases);
        for (int degree = 1; degree <= 22; degree++)
        {
            string source = "new[] { values[0], values[1] }";
            string selectors = string.Join(", ", Enumerable.Range(0, degree).Select(i => $"entry => Sql.Value(entry + values[{i}])"));
            string items = string.Join(", ", Enumerable.Range(0, degree).Select(i => $"Sql.Value(values[{i}])"));
            string row = $"Sql.Row({items})";
            var collectors = new List<string> { $"{row}.In(SqlRows.ToRowArray({source}, {selectors}))",
                $"{row}.NotIn(SqlRows.ToRowList({source}, {selectors}))" };
            if (degree == 1) collectors.Add($"{row}.NotIn(SqlRows.ToRowArray(new int[] {{ }}, {selectors}))");
            RowSubqueryCases.VerifyCases(basis, profiles, $"RowCollector{degree}", Math.Max(2, degree), collectors);
        }
        const string variableRow = "Sql.Row(new IField[] { Sql.Value(values[0]), Sql.Value(values[1]) })";
        const string selectorSource = "new[] { values[0], values[1] }";
        const string selectorsArray = "new System.Func<int, IField>[] { e => Sql.Value(e), e => Sql.Value(e + 1) }";
        RowSubqueryCases.VerifyCases(basis, profiles, "VariableCollector", 2,
            [$"{variableRow}.In(SqlRows.ToRowArray<int>({selectorSource}, e => Sql.Value(e), e => Sql.Value(e + 1)))",
             $"{variableRow}.NotIn(SqlRows.ToRowList<int>(selectors: {selectorsArray}, source: {selectorSource}))",
             $"{variableRow}.In(SqlRows.ToRowArray<int>({selectorSource}, new System.Func<int, IField>[] {{ }}))"]);
        const string span = "Sql.Row(Sql.Value(values[0]), Sql.Value(values[1]))";
        RowSubqueryCases.VerifyCases(basis, profiles, "RowOverlapConverse", 4,
            [$"{span}.Overlaps(Sql.Row(Sql.Value(values[2]), Sql.Value(values[3])))",
             $"{span}.Overlaps(Sql.Value(values[2]), Sql.Value(values[3]))",
             $"{span}.Overlaps(values[2], values[3])", $"{span}.Gt(values[2], values[3]).Converse()",
             "Sql.Value(values[0]).Lt(values[1]).Converse()", "Sql.True().Converse()",
             "Sql.Row(Sql.One(), Sql.Literal(true)).Overlaps(Sql.Row(Sql.One(), Sql.Literal(false)))"]);
        const string record = "Input(values)";
        var recordCases = new List<string>();
        foreach (string name in new[] { "Eq", "Ne", "Lt", "Le", "Gt", "Ge", "IsDistinctFrom", "IsNotDistinctFrom" })
        {
            recordCases.Add($"{left}.{name}({record})");
            recordCases.Add($"{left}.Compare(ComparisonKind.{name}, {record})");
        }
        foreach (string name in new[] { "Between", "BetweenSymmetric", "NotBetween", "NotBetweenSymmetric" })
        {
            recordCases.Add($"{left}.{name}({record}, {record})");
            recordCases.Add($"{left}.{name}({record}).And({record})");
        }
        foreach (string name in new[] { "In", "NotIn" })
        {
            recordCases.Add($"{left}.{name}({record}, {record})");
            recordCases.Add($"{left}.{name}((System.Collections.Generic.IEnumerable<DynamicRecord>)new[] {{ {record}, {record} }})");
        }
        recordCases.Add($"{left}.Record({record}).FieldsRow.Eq({left})");
        recordCases.Add($"{left}.Record({record}).ValuesRow.Eq({left})");
        const string makeRecord = """
            private static DynamicRecord Input(int[] values) => new(
                ResultShape.Flat([new ResultColumn(0, "a", SqlTypes.Int32.Descriptor), new ResultColumn(1, "b", SqlTypes.Int32.Descriptor)]),
                [DynamicCells.Create(SqlTypes.Int32, values[0]), DynamicCells.Create(SqlTypes.Int32, values[1])]);
            """;
        RowSubqueryCases.VerifyCases(basis, profiles, "VariableRecords", 2, recordCases, makeRecord);
    }
}
