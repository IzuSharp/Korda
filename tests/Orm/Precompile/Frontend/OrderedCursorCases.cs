using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class OrderedCursorCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string left = "Sql.Select(Sql.Value(values[0]))", right = "Sql.Select(Sql.Value(values[1]))";
        var compounds = new List<string>();
        foreach (string name in new[] { "Union", "UnionAll", "UnionDistinct", "Except", "ExceptAll", "ExceptDistinct",
            "Intersect", "IntersectAll", "IntersectDistinct" })
        {
            string owner = name.EndsWith("Distinct", StringComparison.Ordinal) ? "CompoundOperations" : "QueryOperations";
            compounds.Add($"Sql.Row(Sql.One()).In({left}.{name}({right}))");
            compounds.Add($"Sql.Row(Sql.One()).In({owner}.{name}(other: {right}, query: {left}).OrderBy(1).AddOrderBy(new int[] {{ 1 }}))");
        }
        compounds.Add($"Sql.Row(Sql.One()).In({left}.OrderBy(0))");
        compounds.Add($"Sql.Row(Sql.One()).In({left}.AddOrderBy(2))");
        RowSubqueryCases.VerifyCases(basis, profiles, "CompoundQueryPositions", 2, compounds);

        var terminalQueries = new List<string> {
            $"{left}.UnionAll({right}).OrderBy(1)",
            $"{left}.OrderBy(key1: Sql.Value(values[1])).SeekBefore(values[0])",
            $"{left}.OrderBy(key1: Sql.Value(values[1])).SeekAfter(values[0]).Where(Sql.True())",
            $"QueryOperations.Except(other: {right}, query: {left}).AddOrderBy(1)"
        };
        RowSubqueryCases.VerifyCases(basis, profiles, "TerminalQueryOperators", 2, terminalQueries, directQuery: true);
        string witnessed = "Sql.Select(Sql.Literal(1)).OrderBy(key1: Sql.Literal(1))";
        RowSubqueryCases.VerifyCases(basis, profiles, "BoxedCursor", 2, [
            $"{witnessed}.SeekValues(true, values[0])",
            $"SeekOperations.SeekValues(values: new object?[] {{ values[0] }}, before: false, query: {witnessed})",
            $"{witnessed}.AddOrderBy(1).SeekValues(true, values[0], values[1])",
            $"{witnessed}.SeekValues(false, values[0], values[1])"
        ], directQuery: true);

        var preferences = new List<string>();
        string ranked = "Sql.Value(values[0])";
        foreach (string name in new[] { "SortAsc", "SortDesc" })
        {
            preferences.Add($"{left}.OrderBy({ranked}.{name}(1, 7, 1))");
            preferences.Add($"{left}.OrderBy({ranked}.{name}((System.Collections.Generic.IEnumerable<int>)new int[] {{ 1, 7, 1 }}))");
        }
        foreach (var (type, value, descriptor, method) in new[] {
            ("int", "2", "Int32", "Sort"), ("int?", "null", "NullableInt32", "Sort"), ("string", "\"high\"", "Text", "SortReference") })
            preferences.Add($"{left}.OrderBy({ranked}.{method}(new System.Collections.Generic.KeyValuePair<int,{type}>[] {{ new(1, {value}) }}, SqlTypes.{descriptor}))");
        preferences.Add($"{left}.OrderBy({ranked}.SortAsc())");
        preferences.Add($"{left}.OrderBy({ranked}.SortAsc(3, 5, 3).NullsFirst()).SeekAfter(Sql.Literal((int?)1))");
        RowSubqueryCases.VerifyCases(basis, profiles, "PreferenceOrderKeys", 2, preferences, directQuery: true);

        var pages = new List<string>();
        foreach (string name in new[] { "Limit", "Offset" })
        {
            pages.Add($"QueryOperations.{name}(count: values[1], query: {left})");
            pages.Add($"FetchOperations.{name}(count: (long)values[1], query: {left})");
            pages.Add($"{left}.{name}(Sql.Value(values[1]))");
            pages.Add($"{left}.{name}(Sql.Value((long)values[1]))");
            pages.Add($"{left}.With{name}(Sql.Value(values[1])).With{name}(null)");
        }
        pages.Add($"QueryOrderModel.Limit(count: (long)values[1], query: {left}, offset: values[0])");
        pages.Add($"QueryOrderModel.Limit({left}, Sql.Value((long)values[0]), Sql.Value(values[1]))");
        pages.Add($"{left}.Limit(offset: values[1], count: Sql.Value((long)values[0]))");
        pages.Add($"{left}.OrderBy(1).LimitLiteral(7).WithTies()");
        pages.Add($"{left}.LimitLiteral(25).Percent()");
        pages.Add($"{left}.OrderBy(1).LimitLiteral(7).SetLimitPercent(false).SetLimitWithTies(true)");
        pages.Add($"{left}.SetLimitWithTies(true)");
        pages.Add($"{left}.LimitLiteral(-1)");
        pages.Add($"{left}.LimitLiteral(101).SetLimitPercent(true)");
        RowSubqueryCases.VerifyCases(basis, profiles, "PagedQueryTerminals", 2, pages, directQuery: true);

        var record = "ExtendedRowOperations.Record(values: new Row<int, int>(values[1], values[0]), left: Sql.Row(Sql.Value(values[0]), Sql.Value(values[1])))";
        RowSubqueryCases.VerifyCases(basis, profiles, "SelectedRecordRows", 2, [
            $"Sql.Select({record}.FieldsRow.Field1())", $"Sql.Select({record}.ValuesRow.Field1())",
            $"Sql.Select({record}.FieldsRow.Field2())", $"Sql.Select({record}.ValuesRow.Field2())"
        ], directQuery: true);

        for (int degree = 1; degree <= 22; degree++)
        {
            var indexes = Enumerable.Range(1, degree).Reverse().ToArray();
            string keys = string.Join(", ", indexes.Select(i => $"key{i}: Sql.Value(values[{i - 1}])"));
            string query = $"Sql.Select(Sql.One()).OrderBy({keys})";
            var conditions = new List<string>();
            string Test(string cursor) => $"Sql.Row(Sql.One()).In({cursor})";
            foreach (string name in new[] { "Seek", "SeekAfter", "SeekBefore" })
            {
                string raw = string.Join(", ", indexes.Select(i => $"value{i}: values[{i - 1}]"));
                string fields = string.Join(", ", indexes.Select(i => $"value{i}: Sql.Value(values[{i - 1}])"));
                conditions.Add(Test($"{query}.{name}({raw})"));
                conditions.Add(Test($"{query}.{name}({fields})"));
                if (degree == 2)
                    conditions.Add(Test($"SeekOperations.{name}(value2: Sql.Value(values[1]), query: {query}, value1: values[0])"));
                if (degree != 1) continue;
                conditions.Add(Test($"SeekOperations.{name}({query}, new IField[] {{ Sql.Value(values[0]) }})"));
                conditions.Add(Test($"SeekOperations.{name}(Sql.Select(Sql.One()), values[0])"));
            }
            if (degree == 2)
                foreach (string name in new[] { "AddSeekAfter", "AddSeekBefore" })
                    foreach (string cast in new[] { "", "(System.Collections.Generic.IEnumerable<IField>)" })
                        conditions.Add(Test($"SeekOperations.{name}({query}, {cast}new IField[] {{ Sql.Value(values[0]), Sql.Value(values[1]) }})"));
            RowSubqueryCases.VerifyCases(basis, profiles, $"OrderedCursor{degree}", degree, conditions);
        }
    }
}
