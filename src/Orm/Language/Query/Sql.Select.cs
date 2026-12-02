using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

/// <summary>Creates typed SQL expressions and statements.</summary>
public static partial class Sql
{
    /// <summary>Declares a projection for a statically mapped result type.</summary>
    public static Projection<T> Project<T>(params IField[] fields) =>
        QueryProjection.Create<T>(fields, ordinalAliases: false);

    /// <summary>Starts an immutable query over the supplied projection.</summary>
    public static Query<T> Select<T>(Projection<T> projection)
    {
        ArgumentNullException.ThrowIfNull(projection);
        return new(projection, SqlSemanticBuilder.SelectProjection(QueryProjection.Items(projection)), projection.Captured);
    }

    /// <summary>Selects one scalar field with its declared SQL type.</summary>
    public static Query<T> Select<T>(Field<T> field) => Select(Project<T>(field));

    /// <summary>Selects an explicit run-time sequence of supported scalar fields.</summary>
    public static Query<DynamicRecord> SelectDynamic(params IField[] fields) => Select(DynamicProjection(fields));

    private static Projection<DynamicRecord> DynamicProjection(IField[] fields)
    {
        var projection = Project<DynamicRecord>(fields);
        foreach (var column in projection.Shape.Columns)
            if (!SqlSemanticBuilder.SupportsDynamicCell(column.Type))
                throw new KordaOrmException("KORM-MAP-002", "SelectDynamic", "A dynamic cell requires a supported scalar SQL type.")
                { ColumnOrdinal = column.Ordinal, ColumnAlias = column.Alias };
        return projection;
    }
}

internal static class QueryProjection
{
    internal static IFieldPayload Payload(IField field) => field as IFieldPayload
        ?? throw Diagnostics.Argument("KORM-QUERY-002", nameof(field), "A field must carry a typed SQL expression.");

    internal static Projection<T> Create<T>(IField[] fields, bool ordinalAliases)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (fields.Length == 0)
            throw Diagnostics.Argument("KORM-QUERY-002", nameof(fields), "A projection requires at least one field.");
        var frozen = ImmutableArray.CreateRange(fields);
        var columns = ImmutableArray.CreateBuilder<ResultColumn>(frozen.Length);
        for (int i = 0; i < frozen.Length; ++i)
        {
            var field = frozen[i];
            var expression = Payload(field).Node;
            columns.Add(SqlSemanticBuilder.ProjectColumn(expression, field.TypeDescriptor, i, ordinalAliases));
        }
        return new(ResultShape.Flat(columns.MoveToImmutable()), frozen);
    }

    internal static ImmutableArray<ProjectionItem> Items<T>(Projection<T> projection) =>
        projection.Fields.Select((field, i) => new ProjectionItem(
            SqlSemanticBuilder.Unalias(Payload(field).Node), projection.Shape.Columns[i].Alias, field.TypeDescriptor)).ToImmutableArray();
}

internal static partial class SqlSemanticBuilder
{
    internal static bool SupportsDynamicCell(SqlTypeDescriptor type)
    {
        if (type.Facets is { Domain: not null } or { ElementType: not null }) return false;
        bool nullable = type.Nullability == SqlNullability.Nullable;
        SqlTypeDescriptor? builtIn = type.Id.Value switch
        {
            "boolean" => nullable ? SqlTypes.NullableBoolean.Descriptor : SqlTypes.Boolean.Descriptor,
            "int16" => nullable ? SqlTypes.NullableInt16.Descriptor : SqlTypes.Int16.Descriptor,
            "int32" => nullable ? SqlTypes.NullableInt32.Descriptor : SqlTypes.Int32.Descriptor,
            "int64" => nullable ? SqlTypes.NullableInt64.Descriptor : SqlTypes.Int64.Descriptor,
            "uint64" => nullable ? SqlTypes.NullableUInt64.Descriptor : SqlTypes.UInt64.Descriptor,
            "float32" => nullable ? SqlTypes.NullableFloat32.Descriptor : SqlTypes.Float32.Descriptor,
            "float64" => nullable ? SqlTypes.NullableFloat64.Descriptor : SqlTypes.Float64.Descriptor,
            "decimal" => nullable ? SqlTypes.NullableDecimal.Descriptor : SqlTypes.Decimal.Descriptor,
            "text" => nullable ? SqlTypes.NullableText.Descriptor : SqlTypes.Text.Descriptor,
            "binary" => nullable ? SqlTypes.NullableBinary.Descriptor : SqlTypes.Binary.Descriptor,
            "uuid" => nullable ? SqlTypes.NullableUuid.Descriptor : SqlTypes.Uuid.Descriptor,
            "date" => nullable ? SqlTypes.NullableDate.Descriptor : SqlTypes.Date.Descriptor,
            "time" => nullable ? SqlTypes.NullableTime.Descriptor : SqlTypes.Time.Descriptor,
            "timestamp" => nullable ? SqlTypes.NullableTimestamp.Descriptor : SqlTypes.Timestamp.Descriptor,
            "timestamptz" => nullable ? SqlTypes.NullableTimestampTz.Descriptor : SqlTypes.TimestampTz.Descriptor,
            _ => null
        };
        return builtIn is not null && builtIn.ClrIdentity == type.ClrIdentity;
    }

    internal static ResultColumn ProjectColumn(SqlNode expression, SqlTypeDescriptor type, int ordinal, bool ordinalAliases)
    {
        string alias = expression switch
        {
            AliasNode named => named.Alias,
            ColumnNode column when !ordinalAliases => column.Name.Segments[^1],
            _ => "Value" + (ordinal + 1).ToString(CultureInfo.InvariantCulture)
        };
        return new(ordinal, alias, type, EffectiveConversion(expression));
    }

    internal static SqlNode Unalias(SqlNode node)
    {
        while (node is AliasNode alias) node = alias.Expression;
        return node;
    }

    internal static SelectNode SelectProjection(ImmutableArray<ProjectionItem> items) =>
        items.IsDefaultOrEmpty
            ? throw Diagnostics.Argument("KORM-QUERY-002", nameof(items), "SELECT requires at least one field.")
            : Select(items, null, [], null, [], null, [], null, [], null, null, new(SelectDistinctKind.All, []), [], null);

    internal static (ImmutableArray<CteDefinitionNode> Nodes, ParameterValues Captured) AppendCtes(
        ImmutableArray<CteDefinitionNode> existing, ParameterValues captured, Cte[] definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var nodes = existing.ToBuilder();
        var names = existing.Select(cte => cte.Name).ToHashSet(StringComparer.Ordinal);
        var ids = existing.Select(cte => cte.Id).ToHashSet();
        foreach (var definition in definitions)
        {
            ArgumentNullException.ThrowIfNull(definition);
            if (!names.Add(definition.Node.Name) || !ids.Add(definition.Node.Id))
                throw Diagnostics.Argument("KORM-SCOPE-002", nameof(definitions), "A CTE name is already bound in this scope.");
            nodes.Add(definition.Node);
            captured = ParameterValues.MergeCaptured(captured, definition.Captured);
        }
        return (nodes.ToImmutable(), captured);
    }

    internal static CteDefinitionNode DefineCte(CteId id, string name, ResultShape columns, SqlNode body, bool recursive)
    {
        if (body is not QueryNode && (recursive || body is not (InsertNode { Returning: not null }
            or UpdateNode { Returning: not null } or DeleteNode { Returning: not null } or MergeNode { Returning: not null })))
            throw Diagnostics.Argument("KORM-QUERY-002", nameof(body), "A CTE requires a query or a nonrecursive returning mutation.");
        return new(id, SqlName.Segment(name), columns, body, recursive, CteMaterialization.Default);
    }
}
