// SQL reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177), Apache-2.0.
// Coalesce, Nullif. Independently implemented for immutable C# handles and frozen parameters.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Returns the first non-NULL value among two or more compatible fields.</summary>
    public static Field<T> Coalesce<T>(params Field<T>[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length < 2)
            throw new KordaOrmException("KORM-QUERY-002", "Coalesce", "At least two fields are required.");
        var first = values[0];
        var type = first.Type;
        var result = ParameterValues.Empty;
        var args = ImmutableArray.CreateBuilder<SqlNode>(values.Length);
        foreach (var field in values)
        {
            SqlSemanticBuilder.CheckCoalesceOperand(first.Node, first.TypeDescriptor, field.Node, field.TypeDescriptor);
            if (field.TypeDescriptor.Nullability == SqlNullability.NonNull) type = field.Type;
            args.Add(field.Node);
            result = ParameterValues.MergeCaptured(result, field.Captured);
        }
        if (type.Descriptor.Nullability == SqlNullability.Unknown)
            type = new(type.Descriptor with { Nullability = SqlNullability.Nullable }, type.Snapshot);
        return new(type, SqlSemanticBuilder.Function(FunctionId.Coalesce, args.MoveToImmutable(), type.Descriptor,
            SqlSemanticBuilder.EffectiveConversion(first.Node), false), result);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static void CheckCoalesceOperand(SqlNode first, SqlTypeDescriptor firstType, SqlNode other, SqlTypeDescriptor otherType)
    {
        RequireMatch(firstType, otherType, "Coalesce.Type", allowNullablePair: true);
        SameConversion(first, other, "Coalesce.ConversionId");
    }

    internal static void SameConversion(SqlNode left, SqlNode right, string path)
    {
        if (EffectiveConversion(left) != EffectiveConversion(right))
            throw TypeMismatch(path);
    }

    internal static FunctionNode NullFunction(FunctionId kind, SqlNode value, SqlTypeDescriptor type,
        SqlNode other, SqlTypeDescriptor otherType, SqlTypeDescriptor result)
    {
        RequireMatch(type, otherType, "NullFunction.Type", allowNullablePair: kind == FunctionId.Coalesce);
        if (kind == FunctionId.Coalesce) SameConversion(value, other, "Coalesce.ConversionId");
        return Function(kind, [value, other], result, EffectiveConversion(value), false);
    }
}

public static partial class FieldOperations
{
    /// <summary>Supplies a guaranteed non-NULL fallback.</summary>
    public static Field<T> Coalesce<T>(this Field<T?> value, T fallback) where T : struct =>
        Coalesce(value, ExpressionOperand.Capture(fallback, ExpressionOperand.RequireValue(value.Type)));

    /// <summary>Supplies a guaranteed non-NULL fallback.</summary>
    public static Field<T> Coalesce<T>(this Field<T?> value, Param<T> fallback) where T : struct =>
        Coalesce(value, ExpressionOperand.Parameter(fallback));

    /// <summary>Supplies a guaranteed non-NULL fallback.</summary>
    public static Field<T> Coalesce<T>(this Field<T?> value, Field<T> fallback) where T : struct =>
        Fallback(value, fallback, fallback.Type);

    /// <summary>Supplies a guaranteed non-NULL fallback.</summary>
    public static Field<T> CoalesceReference<T>(this Field<T?> value, T fallback) where T : class =>
        CoalesceReference(value, ExpressionOperand.Capture(fallback, ExpressionOperand.RequireReference(value.Type)));

    /// <summary>Supplies a guaranteed non-NULL fallback.</summary>
    public static Field<T> CoalesceReference<T>(this Field<T?> value, Param<T> fallback) where T : class =>
        CoalesceReference(value, ExpressionOperand.Parameter(fallback));

    /// <summary>Supplies a guaranteed non-NULL fallback.</summary>
    public static Field<T> CoalesceReference<T>(this Field<T?> value, Field<T> fallback) where T : class =>
        Fallback(value, fallback, fallback.Type);

    /// <summary>Returns NULL when the two values compare equal in SQL.</summary>
    public static Field<T?> NullIf<T>(this Field<T> value, T other) where T : struct =>
        NullIf(value, ExpressionOperand.Capture(other, value.Type));

    /// <summary>Returns NULL when the two values compare equal in SQL.</summary>
    public static Field<T?> NullIf<T>(this Field<T> value, Param<T> other) where T : struct =>
        NullIf(value, ExpressionOperand.Parameter(other));

    /// <summary>Returns NULL when the two values compare equal in SQL.</summary>
    public static Field<T?> NullIf<T>(this Field<T> value, Field<T> other) where T : struct =>
        NullWhenEqual(value, other, SqlTypes.Nullable(value.Type));

    /// <summary>Returns NULL when the two values compare equal in SQL.</summary>
    public static Field<T?> NullIf<T>(this Field<T?> value, T? other) where T : struct =>
        NullIf(value, ExpressionOperand.Capture(other, value.Type));

    /// <summary>Returns NULL when the two values compare equal in SQL.</summary>
    public static Field<T?> NullIf<T>(this Field<T?> value, Param<T?> other) where T : struct =>
        NullIf(value, ExpressionOperand.Parameter(other));

    /// <summary>Returns NULL when the two values compare equal in SQL.</summary>
    public static Field<T?> NullIf<T>(this Field<T?> value, Field<T?> other) where T : struct =>
        NullWhenEqual(value, other, value.Type);

    /// <summary>Returns NULL when the two values compare equal in SQL.</summary>
    public static Field<T?> NullIfReference<T>(this Field<T> value, T other) where T : class? =>
        NullIfReference(value, ExpressionOperand.Capture(other, value.Type));

    /// <summary>Returns NULL when the two values compare equal in SQL.</summary>
    public static Field<T?> NullIfReference<T>(this Field<T> value, Param<T> other) where T : class? =>
        NullIfReference(value, ExpressionOperand.Parameter(other));

    /// <summary>Returns NULL when the two values compare equal in SQL.</summary>
    public static Field<T?> NullIfReference<T>(this Field<T> value, Field<T> other) where T : class? =>
        NullWhenEqual(value, other, Sql.ReferenceResult(value.Type));

    internal static Field<TOut> Fallback<T, TOut>(Field<T> value, Field<TOut> fallback, SqlType<TOut> result)
    {
        if (result.Descriptor.Nullability != SqlNullability.NonNull)
            throw SqlSemanticBuilder.TypeMismatch("Coalesce.Fallback");
        var function = SqlSemanticBuilder.NullFunction(FunctionId.Coalesce, value.Node, value.TypeDescriptor,
            fallback.Node, fallback.TypeDescriptor, result.Descriptor);
        return new(result, function, ParameterValues.MergeCaptured(value.Captured, fallback.Captured));
    }

    private static Field<TOut> NullWhenEqual<T, TOut>(Field<T> value, Field<T> other, SqlType<TOut> result) =>
        new(result, SqlSemanticBuilder.NullFunction(FunctionId.NullIf, value.Node, value.TypeDescriptor,
            other.Node, other.TypeDescriptor, result.Descriptor), ParameterValues.MergeCaptured(value.Captured, other.Captured));
}
