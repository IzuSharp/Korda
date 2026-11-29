using System.Collections.Immutable;

namespace Korda.Orm;

internal static class RowSemantics
{
    internal static RowValueNode Row(params ReadOnlySpan<IField> fields)
    {
        var items = ImmutableArray.CreateBuilder<SqlNode>(fields.Length);
        var types = ImmutableArray.CreateBuilder<SqlTypeDescriptor>(fields.Length);
        var conversions = ImmutableArray.CreateBuilder<string?>(fields.Length);
        foreach (var field in fields)
        {
            if (field is not IFieldPayload payload)
                throw Diagnostics.Argument("KORM-QUERY-002", nameof(fields), "A row requires SQL fields.");
            items.Add(payload.Node);
            types.Add(field.TypeDescriptor);
            conversions.Add(SqlSemanticBuilder.EffectiveConversion(payload.Node));
        }
        return SqlSemanticBuilder.RowValue(items.MoveToImmutable(), types.MoveToImmutable(),
            conversions.MoveToImmutable()).RequireDegree();
    }

    internal static ParameterValues Captures(params ReadOnlySpan<IField> fields)
    {
        var result = ParameterValues.Empty;
        foreach (var field in fields)
            result = ParameterValues.MergeCaptured(result, ((IFieldPayload)field).Captured);
        return result;
    }

    internal static Condition Compare(RowValueNode left, ParameterValues leftValues, ComparisonKind kind,
        RowValueNode right, ParameterValues rightValues) =>
        new(SqlSemanticBuilder.CheckedRowComparison(kind, left, right),
            ParameterValues.MergeCaptured(leftValues, rightValues));

    internal static Condition NullTest(RowValueNode row, ParameterValues values, bool negated) =>
        new(SqlSemanticBuilder.RowNullTest(row, negated), values);

    internal static Condition In<TRow>(RowValueNode row, ParameterValues values, Query<TRow> query, bool negated) =>
        new(SqlSemanticBuilder.RowMembership(row, query.Node, query.Projection.Shape, negated),
            ParameterValues.MergeCaptured(values, query.Captured));
}

internal static partial class SqlSemanticBuilder
{
    internal static RowCompareNode CheckedRowComparison(ComparisonKind kind, RowValueNode left, RowValueNode right)
    {
        if (left.Items.Length != right.Items.Length) throw RowDegree();
        for (int i = 0; i < left.Items.Length; i++)
        {
            CheckRowItem(left, i, right.Types[i], right.ConversionIds[i]);
            if (kind is ComparisonKind.Gt or ComparisonKind.Ge or ComparisonKind.Lt or ComparisonKind.Le)
                RequireOrderable(left.Types[i]);
        }
        return new(kind, left, right);
    }

    internal static RowNullTestNode RowNullTest(RowValueNode row, bool negated) => new(row, negated);

    internal static RowInNode RowMembership(RowValueNode row, QueryNode query, ResultShape shape, bool negated)
    {
        RequireFlat(shape, row.Items.Length);
        for (int i = 0; i < shape.Columns.Length; i++)
            CheckRowItem(row, i, shape.Columns[i].Type, shape.Columns[i].ConversionId);
        return new(row, query, negated);
    }

    private static KordaOrmException RowDegree() =>
        new("KORM-QUERY-002", "Row", "Both SQL rows must have the same degree.");

    private static void CheckRowItem(RowValueNode row, int index, SqlTypeDescriptor type, string? conversion)
    {
        RequireMatch(row.Types[index], type, $"Row.Items[{index}].Type");
        if (row.ConversionIds[index] != conversion)
            throw TypeMismatch($"Row.Items[{index}].ConversionId");
    }
}
