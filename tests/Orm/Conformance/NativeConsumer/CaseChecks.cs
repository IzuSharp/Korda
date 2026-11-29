using System.Text.Json;

namespace Korda.Orm.Conformance;

internal static class CaseChecks
{
    private static readonly HashSet<string> ServiceDispositions =
        ["NON_LANGUAGE_SERVICE", "SOURCE_UNAVAILABLE", "OPTIONAL_FRONTEND", "EXTERNAL_SCHEMA_TOOL", "METADATA_ONLY"];
    private static readonly HashSet<string> ServiceFamilies = ["A00", "R01", "R03", "X02", "X03", "X04", "X05"];

    internal static void Validate(OracleCase item, Dictionary<string, SourceFile> sources)
    {
        if (item.SchemaVersion != 1 || item.Upstream.Commit != FixtureCatalog.Commit ||
            !sources.TryGetValue(item.Upstream.Path, out var file) || !file.Symbols.Contains(item.Upstream.Symbol))
            throw new InvalidDataException("Unregistered upstream source.");
        var profiles = item.Profiles.ToHashSet(StringComparer.Ordinal);
        if (profiles.Count != item.Profiles.Length || profiles.Count == 0 || !profiles.IsSubsetOf(FixtureCatalog.Profiles) ||
            !profiles.SetEquals(item.ExpectedSql.Keys)) throw new InvalidDataException("Invalid profile inventory.");
        if (item.Id.StartsWith("ORACLE-FAMILY-") && item.Family != item.Id["ORACLE-FAMILY-".Length..])
            throw new InvalidDataException("Incorrect family identity.");
        if (item.ExpectedDiagnostic.ValueKind == JsonValueKind.Object)
        {
            var error = item.ExpectedDiagnostic.Deserialize(CaseJsonContext.Default.DatabaseError)!;
            if (error.Category != "cardinality-violation" || !error.DriverCodes.SequenceEqual(["21000"]))
                throw new InvalidDataException("Unregistered database error category or driver code set.");
        }
        if (item.ExpectedDiagnostic.ValueKind != JsonValueKind.Null && item.ExpectedRows.Length != 0)
            throw new InvalidDataException("A failed operation cannot have successful result rows.");
        if (item.Difference is { } difference && (string.IsNullOrWhiteSpace(difference.Reason) ||
            string.IsNullOrWhiteSpace(difference.RuleId) || string.IsNullOrWhiteSpace(difference.ExpectedKorda) ||
            string.IsNullOrWhiteSpace(difference.UpstreamBehavior) || difference.ExpectedKorda == difference.UpstreamBehavior))
            throw new InvalidDataException("Intentional difference requires separate Korda and upstream expectations.");
        var slots = new Dictionary<string, (string, bool, bool)>(StringComparer.Ordinal);
        for (int i = 0; i < item.Parameters.Length; i++)
        {
            var p = item.Parameters[i];
            var type = (p.SqlType, p.Nullable, p.ElementIndex >= 0);
            if (p.Ordinal != i || p.ElementIndex < -1 ||
                (slots.TryGetValue(p.LogicalId, out var previous) && previous != type))
                throw new InvalidDataException("Invalid parameter layout.");
            slots[p.LogicalId] = type;
        }
        foreach (var (profile, sql) in item.ExpectedSql)
        {
            if (sql is not null) _ = SqlTokens.Read(sql, profile, item.Parameters);
            else if (item.ExpectedDiagnostic.ValueKind == JsonValueKind.Null &&
                     !(ServiceFamilies.Contains(item.Family) && item.Difference is { } delta && ServiceDispositions.Contains(delta.RuleId)))
                throw new InvalidDataException("Missing SQL, expected diagnostic or reviewed non-language disposition.");
        }
        Columns(item.Result);
        if (item.FloatTolerance is double epsilon && (!double.IsFinite(epsilon) || epsilon < 0 ||
            !item.Result.Any(ContainsFloatingColumn)))
            throw new InvalidDataException("Floating tolerance requires a finite threshold and a floating-point result.");
        if (item.RowComparison is { } ordering &&
            (ordering.KeyOrdinals.Any(k => k < 0 || k >= item.Result.Length) ||
             (ordering.Mode == "bag") != (ordering.KeyOrdinals.Length == 0)))
            throw new InvalidDataException("Ordered rows require an explicit key.");
        foreach (var row in item.ExpectedRows)
        {
            if (row.Length != item.Result.Length) throw new InvalidDataException("Expected row width disagrees with result shape.");
            for (int i = 0; i < row.Length; i++)
            {
                Cell(item.Result[i], row[i]);
            }
        }
        if (item.RowComparison is { Mode: "ordered" } order)
            for (int i = 0; i < item.ExpectedRows.Length; i++)
                for (int j = 0; j < i; j++)
                    if (Comparison.SameGroup(item.ExpectedRows[i], item.ExpectedRows[j], order.KeyOrdinals))
                        throw new InvalidDataException("Ordered rows lack a unique tie-breaker.");
        if (item.RowComparison is { Mode: "grouped" } grouping)
        {
            var starts = new List<OracleValue[]>();
            foreach (var row in item.ExpectedRows)
            {
                if (starts.Count > 0 && Comparison.SameGroup(starts[^1], row, grouping.KeyOrdinals)) continue;
                if (starts.Any(first => Comparison.SameGroup(first, row, grouping.KeyOrdinals)))
                    throw new InvalidDataException("Equal sort-key groups must be contiguous.");
                starts.Add(row);
            }
        }
    }

    private static void Cell(ColumnSpec descriptor, OracleValue value)
    {
        if (value is NullValue)
        {
            if (!descriptor.Nullable) throw new InvalidDataException("NULL in a required result column.");
            return;
        }
        string type = descriptor.SqlType;
        bool valid = (type, value) switch
        {
            ("boolean", BooleanValue) or ("text", TextValue) or ("bytes", BytesValue) or
            ("decimal", DecimalValue) or ("double", DoubleValue) or ("int64", IntegerValue) => true,
            ("int32", IntegerValue integer) => int.TryParse(integer.Value, System.Globalization.NumberStyles.AllowLeadingSign,
                System.Globalization.CultureInfo.InvariantCulture, out _),
            ("row", RowValue row) => descriptor.Nested is { } columns && columns.Length == row.Value.Length,
            (_, ArrayValue) => type.StartsWith("array<", StringComparison.Ordinal) && type.EndsWith('>'),
            _ => false
        };
        if (!valid) throw new InvalidDataException("Tagged cell and declared result type disagree.");
        if (value is RowValue nested)
        {
            for (int i = 0; i < nested.Value.Length; i++) Cell(descriptor.Nested![i], nested.Value[i]);
        }
        else if (value is ArrayValue array)
        {
            var element = type[6..^1];
            var item = descriptor with { SqlType = element.TrimEnd('?'), Nullable = element.EndsWith('?'), CollectionOrder = null };
            foreach (var member in array.Value) Cell(item, member);
        }
        else Comparison.ValidateValue(value);
    }

    private static bool ContainsFloatingColumn(ColumnSpec column) => column.SqlType == "double" ||
        column.SqlType is "array<double>" or "array<double?>" || (column.Nested?.Any(ContainsFloatingColumn) ?? false);

    private static void Columns(ColumnSpec[] columns)
    {
        var aliases = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < columns.Length; i++)
        {
            var c = columns[i];
            if (c.Ordinal != i || !aliases.Add(c.Alias)) throw new InvalidDataException("Invalid result-column order or alias.");
            if (c.CollectionOrder is not null && !c.SqlType.StartsWith("array<", StringComparison.Ordinal))
                throw new InvalidDataException("Only a collection can declare its element order.");
            if (c.Nested is not null) Columns(c.Nested);
        }
    }
}
