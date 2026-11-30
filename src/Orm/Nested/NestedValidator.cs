namespace Korda.Orm;

internal static class NestedValidator
{
    // The physical JSON conversion set is closed and keyed by SQL identity and conversion together.
    internal static void ValidateCellEncoding(NestedShapeDescriptor shape, SqlProfile profile)
    {
        foreach (var cell in shape.JsonMembers)
        {
            if (cell.Kind != ResultMemberKind.Scalar)
            {
                if (cell.ConversionId != null || cell.Nested == null) throw Unsupported(cell, profile);
                ValidateCellEncoding(cell.Nested, profile);
                continue;
            }
            var type = cell.LogicalType;
            bool supported = (type.Id.Value, cell.ConversionId) switch
            {
                ("int16", "cast.int16.checked") or ("int32", "cast.int32.checked") => true,
                ("float64", "aggregate.floating.double") => true,
                ("decimal", "aggregate.int-sum.decimal") => true,
                ("decimal", "aggregate.numeric-avg.decimal" or "aggregate.decimal-sum.decimal") => profile.Family != DatabaseFamily.Sqlite,
                ("pg.jsonb", null) => profile.Family == DatabaseFamily.PostgreSql,
                ("timestamptz", null) when profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb =>
                    type.Facets.Precision is null or <= 6 && profile.Settings.GetValueOrDefault("time_zone") == "+00:00",
                ("time" or "timestamp" or "timestamptz", null) => type.Facets.Precision is null or <= 6,
                ("int16" or "int32" or "int64" or "boolean" or "text" or "float32" or "float64" or "decimal" or
                    "uuid" or "binary" or "date" or "json", null) => true,
                _ => false
            };
            if (!supported || type.Facets.Domain != null || type.Facets.ElementType != null)
                throw Unsupported(cell, profile);
        }
    }

    private static KordaOrmException Unsupported(NestedJsonMember cell, SqlProfile profile) =>
        new("KORM-NESTED-006", "Nested.Cell", $"Nested cell '{cell.LogicalType.Id.Value}' has no lossless encoding for '{profile.Family}'.")
            { Profile = profile, ExpressionPath = cell.Name };
}
