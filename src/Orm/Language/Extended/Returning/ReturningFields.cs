namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Returns every physical target column in declared schema order.</summary>
    public static ReturningMutation<DynamicRecord> Returning(this Mutation command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.Returning(ReturningFields.All(DmlValidator.Target(command.Node)));
    }

    /// <summary>Returns the listed expressions and fixed asterisks in their declared order.</summary>
    public static ReturningMutation<DynamicRecord> Returning(this Mutation command, params IFieldOrAsterisk[] fields) =>
        command.Returning(ReturningFields.Projection(command, fields));

    /// <summary>Returns the expressions and asterisks from one enumeration of the input.</summary>
    public static ReturningMutation<DynamicRecord> Returning(this Mutation command, IEnumerable<IFieldOrAsterisk> fields) =>
        command.Returning(ReturningFields.Projection(command, fields));

    /// <summary>Returns a variable-degree result after checking each supported scalar cell.</summary>
    public static ReturningMutation<DynamicRecord> ReturningResult(this Mutation command, params IFieldOrAsterisk[] fields) =>
        command.Returning(ReturningFields.Projection(command, fields));

    /// <summary>Returns a frozen result from a variable-degree sequence of fields and asterisks.</summary>
    public static ReturningMutation<DynamicRecord> ReturningResult(this Mutation command, IEnumerable<IFieldOrAsterisk> fields) =>
        command.Returning(ReturningFields.Projection(command, fields));
}

internal static class ReturningFields
{
    internal static Projection<DynamicRecord> Projection(Mutation command, IEnumerable<IFieldOrAsterisk> fields)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(fields);
        var target = DmlValidator.Target(command.Node);
        var expanded = new List<IField>();
        foreach (var part in fields)
        {
            switch (part)
            {
                case IField field:
                    expanded.Add(field);
                    break;
                case Asterisk star when star.Qualifier is { } qualifier && qualifier.Id != target.Relation:
                    throw new KordaOrmException("KORM-SCOPE-001", "Returning", "The asterisk qualifier must be the mutation target.");
                case Asterisk { HasKnownShape: true } star:
                    expanded.AddRange(star.Fields);
                    break;
                case Asterisk:
                    expanded.AddRange(All(target).Fields);
                    break;
                default:
                    throw DmlValidator.Invalid("Returning", "Expected a scalar field or an asterisk.");
            }
        }
        return Sql.SelectDynamic([.. expanded]).Projection;
    }

    internal static Projection<DynamicRecord> All(TableNode target)
    {
        if (target.DeclaredColumns.IsEmpty)
            throw DmlValidator.Invalid("Returning", "Returning all fields requires complete target column metadata.");
        return Sql.SelectDynamic([.. target.DeclaredColumns.Select(column => Field(column, "Returning"))]).Projection;
    }

    // Rebuild only the closed scalar carriers supported by DynamicRecord. Each field
    // keeps the exact declared facets, nullability, conversion and snapshot policy.
    internal static IField Field(ColumnNode column, string operation)
    {
        if (!SqlSemanticBuilder.SupportsDynamicCell(column.Type))
            throw new KordaOrmException("KORM-MAP-002", operation, "The declared column requires a statically typed projection.")
                { ColumnAlias = column.Name.Segments[0] };
        bool nullable = column.Type.Nullability == SqlNullability.Nullable;
        return column.Type.Id.Value switch
        {
            "boolean" => nullable ? Rebind(SqlTypes.NullableBoolean) : Rebind(SqlTypes.Boolean),
            "int16" => nullable ? Rebind(SqlTypes.NullableInt16) : Rebind(SqlTypes.Int16),
            "int32" => nullable ? Rebind(SqlTypes.NullableInt32) : Rebind(SqlTypes.Int32),
            "int64" => nullable ? Rebind(SqlTypes.NullableInt64) : Rebind(SqlTypes.Int64),
            "uint64" => nullable ? Rebind(SqlTypes.NullableUInt64) : Rebind(SqlTypes.UInt64),
            "float32" => nullable ? Rebind(SqlTypes.NullableFloat32) : Rebind(SqlTypes.Float32),
            "float64" => nullable ? Rebind(SqlTypes.NullableFloat64) : Rebind(SqlTypes.Float64),
            "decimal" => nullable ? Rebind(SqlTypes.NullableDecimal) : Rebind(SqlTypes.Decimal),
            "text" => nullable ? Rebind(SqlTypes.NullableText) : Rebind(SqlTypes.Text),
            "binary" => nullable ? Rebind(SqlTypes.NullableBinary) : Rebind(SqlTypes.Binary),
            "uuid" => nullable ? Rebind(SqlTypes.NullableUuid) : Rebind(SqlTypes.Uuid),
            "date" => nullable ? Rebind(SqlTypes.NullableDate) : Rebind(SqlTypes.Date),
            "time" => nullable ? Rebind(SqlTypes.NullableTime) : Rebind(SqlTypes.Time),
            "timestamp" => nullable ? Rebind(SqlTypes.NullableTimestamp) : Rebind(SqlTypes.Timestamp),
            "timestamptz" => nullable ? Rebind(SqlTypes.NullableTimestampTz) : Rebind(SqlTypes.TimestampTz),
            _ => throw DmlValidator.Invalid(operation, "Unknown dynamic scalar type.")
        };
        IField Rebind<T>(SqlType<T> shape) =>
            new Field<T>(new SqlType<T>(column.Type, shape.Snapshot), column, ParameterValues.Empty);
    }
}
