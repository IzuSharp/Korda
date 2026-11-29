// Independent SQL semantics informed by jOOQ 3.21.10 (Apache-2.0),
// SelectQueryImpl.union and SelectQueryImpl.accept at 3c58109e7ab69772de75e640852935ee7e284177.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class QueryOperations
{
    /// <summary>Combines the rows of both operands, removing duplicates.</summary>
    public static Query<T> Union<T>(this Query<T> query, Query<T> other) => Combine(query, other, SetOperationKind.Union);

    /// <summary>Concatenates both operands with their original multiplicities.</summary>
    public static Query<T> UnionAll<T>(this Query<T> query, Query<T> other) => Combine(query, other, SetOperationKind.UnionAll);

    /// <summary>Returns distinct rows common to both operands.</summary>
    public static Query<T> Intersect<T>(this Query<T> query, Query<T> other) => Combine(query, other, SetOperationKind.Intersect);

    /// <summary>Returns common rows with the lesser of their multiplicities.</summary>
    public static Query<T> IntersectAll<T>(this Query<T> query, Query<T> other) => Combine(query, other, SetOperationKind.IntersectAll);

    /// <summary>Returns distinct left rows absent from the right operand.</summary>
    public static Query<T> Except<T>(this Query<T> query, Query<T> other) => Combine(query, other, SetOperationKind.Except);

    /// <summary>Subtracts the right operand's row multiplicities from the left operand's.</summary>
    public static Query<T> ExceptAll<T>(this Query<T> query, Query<T> other) => Combine(query, other, SetOperationKind.ExceptAll);

    private static Query<T> Combine<T>(Query<T> query, Query<T> other, SetOperationKind operation)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(other);
        var node = SqlSemanticBuilder.Combine(operation, query.Node, query.Projection.Shape, other.Node, other.Projection.Shape);
        return new(query.Projection, node, ParameterValues.MergeCaptured(query.Captured, other.Captured));
    }
}

internal static partial class SqlSemanticBuilder
{
    // jOOQ SelectQueryImpl keeps nested set operands and their local tails. The C#
    // result descriptor additionally fixes the read conversion and logical member layout.
    internal static SetNode Combine(SetOperationKind operation, QueryNode left, ResultShape leftShape,
        QueryNode right, ResultShape rightShape)
    {
        RelationalShape.RequireCompatible(leftShape, rightShape, "Set", matchNames: false);
        return Set(operation, left, right, [], null, null, []);
    }
}

internal static class RelationalShape
{
    internal static void RequireCompatible(ResultShape left, ResultShape right, string operation, bool matchNames)
    {
        void Mismatch(string path) => throw new KordaOrmException("KORM-QUERY-002", operation,
            "The operands have incompatible result shapes.") { ExpressionPath = operation + "." + path };

        if (left.Columns.Length != right.Columns.Length)
            Mismatch("Columns");
        for (int i = 0; i < left.Columns.Length; ++i)
        {
            var first = left.Columns[i];
            var second = right.Columns[i];
            if (first.Type != second.Type)
                Mismatch($"Columns[{i}].Type");
            if (first.ConversionId != second.ConversionId)
                Mismatch($"Columns[{i}].ConversionId");
            if (matchNames && first.Alias != second.Alias)
                Mismatch($"Columns[{i}].Alias");
        }
        if (!MembersEqual(left.Members, right.Members, matchNames))
            Mismatch("Members");
    }

    private static bool MembersEqual(ImmutableArray<ResultMember> left, ImmutableArray<ResultMember> right, bool matchNames)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; ++i)
        {
            var first = left[i];
            var second = right[i];
            if ((matchNames && first.Name != second.Name) || first.Kind != second.Kind ||
                first.FirstOrdinal != second.FirstOrdinal || first.Width != second.Width ||
                first.LogicalType != second.LogicalType || !NestedEqual(first.Nested, second.Nested))
                return false;
        }
        return true;
    }

    private static bool NestedEqual(NestedShapeDescriptor? left, NestedShapeDescriptor? right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left is null || right is null || left.Id != right.Id || left.MappingId != right.MappingId ||
            left.Presence != right.Presence || left.Budget != right.Budget ||
            !left.RowColumns.SequenceEqual(right.RowColumns) ||
            !MembersEqual(left.RowMembers, right.RowMembers, true) || left.JsonMembers.Length != right.JsonMembers.Length)
            return false;
        for (int i = 0; i < left.JsonMembers.Length; ++i)
        {
            var first = left.JsonMembers[i];
            var second = right.JsonMembers[i];
            if (first.CellIndex != second.CellIndex || first.Name != second.Name || first.Kind != second.Kind ||
                first.LogicalType != second.LogicalType || first.ConversionId != second.ConversionId ||
                !NestedEqual(first.Nested, second.Nested))
                return false;
        }
        return true;
    }
}
