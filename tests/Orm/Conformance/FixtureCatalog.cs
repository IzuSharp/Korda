using Korda.Orm;

namespace Korda.Orm.Conformance;

internal static class FixtureCatalog
{
    internal const string Commit = "3c58109e7ab69772de75e640852935ee7e284177";
    internal static readonly string[] Profiles = ["postgres-18", "sqlite-3.45", "mysql-8.4", "mariadb-11.8"];
    internal static readonly Dictionary<string, string> Constructions = Build();

    private static Dictionary<string, string> Build()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (group, count) in new (string, int)[]
        {
            ("TRUTH", 21), ("NULL", 4), ("LIST", 4), ("SCOPE", 4), ("SET", 4), ("CTE", 3),
            ("WINDOW", 4), ("DML", 5), ("AGG", 4), ("TYPES", 5), ("NESTED", 6), ("PARAM", 4)
        })
            for (int i = 1; i <= count; i++)
            {
                var suffix = $"{group}-{i:D2}";
                result.Add("ORACLE-" + suffix, suffix == "NULL-01" ? "users-age-is-null-id" : suffix.ToLowerInvariant());
            }
        foreach (var (group, first, last) in new (string, int, int)[]
        {
            ("A", 0, 7), ("E", 0, 15), ("N", 1, 5), ("Q", 1, 10), ("M", 1, 6),
            ("D", 1, 9), ("R", 1, 3), ("X", 1, 5)
        })
            for (int i = first; i <= last; i++)
            {
                var suffix = $"{group}{i:D2}";
                result.Add("ORACLE-FAMILY-" + suffix, "family-" + suffix.ToLowerInvariant());
            }
        foreach (var extra in new[] { "QUALIFY", "ANTI", "FILTER-SUM", "FILTER-EMPTY", "GROUPS", "GROUPS-UNSUPPORTED",
            "QUANTIFIER-NULL", "QUANTIFIER-EMPTY", "JSON-KINDS", "MERGE-UNSUPPORTED", "JSONTABLE-UNSUPPORTED",
            "XMLTABLE-UNSUPPORTED", "ARRAY-UNSUPPORTED", "NESTED-DUPLICATE", "EMPTY-READER", "MERGE-CARDINALITY" })
            result.Add("ORACLE-EXTRA-" + extra, "extra-" + extra.ToLowerInvariant());
        return result;
    }

    internal sealed record Department(long Id, string Name);
    internal sealed record User(long Id, string Name, int? Age, bool Active, long? DepartmentId);
    internal static readonly Department[] Departments = [new(1, "Engineering"), new(2, "Operations")];
    internal static readonly User[] Users =
    [
        new(1, "Alice", 32, true, 1), new(2, "Bob", 18, true, 1), new(3, "Carol", null, false, 2),
        new(4, "Dana", 44, true, 2), new(5, "Eve", 18, true, null)
    ];

    internal static void VerifyAvailableContracts(OracleCase definition)
    {
        if (!Constructions.TryGetValue(definition.Id, out var key) || key != definition.Construction)
            throw new InvalidDataException("Unknown case construction.");
        Comparison.Layout(definition.Parameters, MakeLayout(key));
        if (key != "users-age-is-null-id") return;

        var users = Table.Define(new SqlName(["users"]), [new TableKeyDefinition(["id"], true, true)]);
        var alias = users.As("u");
        if (users.Id == alias.Id) throw new OracleMismatch("relation identity");
        var idType = new SqlTypeDescriptor(new SqlTypeId("int64"), typeof(long), SqlNullability.NonNull, new());
        var shape = ResultShape.Flat([new ResultColumn(0, "Id", idType)]);
        var columns = shape.Columns.Select(c => new ColumnSpec(c.Ordinal, c.Alias, c.Type.Id.Value,
            c.Type.Nullability != SqlNullability.NonNull, null)).ToArray();
        Comparison.Result(definition.Result, columns);
        var nullIds = Users.Where(u => u.Age is null).OrderBy(u => u.Id)
            .Select(u => new OracleValue[] { new IntegerValue(u.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)) })
            .ToArray();
        Comparison.Rows(definition.ExpectedRows, nullIds, definition.RowComparison);
    }

    // Independently construct the bound shapes of the closed fixtures, including repeated references
    // to one logical slot and the row-major INSERT layout. No renderer or driver participates.
    private sealed record Input(string Name, string Type = "int64", int Element = -1, bool Nullable = false);

    private static ParameterSpec[] MakeLayout(string key)
    {
        Input[] recipe = key switch
        {
            "null-02" => [new("age", "int32", Nullable: true)],
            "list-02" => [new("ids", Element: 0)],
            "list-03" => [new("ids", Element: 0), new("ids", Element: 1), new("ids", Element: 2)],
            "list-04" => [new("ids", Element: 0, Nullable: true), new("ids", Element: 1, Nullable: true)],
            "dml-01" => [new("id1"), new("name1", "text"), new("id2"), new("name2", "text")],
            "param-01" => [new("id"), new("id")],
            "param-02" => [new("first"), new("second")],
            "param-03" => [new("name", "text")],
            "param-04" => [new("value"), new("value")],
            "family-a02" => [new("v"), new("v")],
            "family-x01" => [new("v")],
            _ => []
        };
        var slots = new Dictionary<string, SlotId>(StringComparer.Ordinal);
        var names = new Dictionary<SlotId, string>();
        var actual = new List<ParameterSpec>();
        foreach (var input in recipe)
        {
            if (!slots.TryGetValue(input.Name, out var id))
            {
                slots.Add(input.Name, id = new SlotId(slots.Count + 1));
                names.Add(id, input.Name);
            }
            Type carrier = (input.Type, input.Nullable) switch
            {
                ("int32", true) => typeof(int?),
                ("int64", true) => typeof(long?),
                ("int64", false) => typeof(long),
                ("text", false) => typeof(string),
                _ => throw new InvalidDataException("Invalid fixture parameter carrier.")
            };
            var type = new SqlTypeDescriptor(new(input.Type), carrier,
                input.Nullable ? SqlNullability.Nullable : SqlNullability.NonNull, new());
            var occurrence = new ParameterOccurrence(id, input.Element, actual.Count, $"p{actual.Count}", type);
            actual.Add(new(names[occurrence.Slot], occurrence.Ordinal, occurrence.ElementIndex,
                occurrence.Type.Id.Value, occurrence.Type.Nullability == SqlNullability.Nullable));
        }
        return actual.ToArray();
    }
}
