using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static class OrderedCursorCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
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
