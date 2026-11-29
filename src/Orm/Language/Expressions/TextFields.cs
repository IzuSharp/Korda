// SQL reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177), Apache-2.0.
// Like, NotLike, Concat, Lower, Upper, CharLength. Independently implemented for immutable C# handles and frozen parameters.
namespace Korda.Orm;

/// <summary>Builds collation-sensitive native SQL text operations.</summary>
public static class TextFields
{
    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition Like(this Field<string> value, string right, char escape) =>
        Pattern(value, ExpressionOperand.Capture(right, value.Type), escape, false, false);

    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition Like(this Field<string> value, Param<string> right, char escape) =>
        Pattern(value, ExpressionOperand.Parameter(right), escape, false, false);

    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition Like(this Field<string> value, Field<string> right, char escape) =>
        Pattern(value, right, escape, false, false);

    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition NotLike(this Field<string> value, string right, char escape) =>
        Pattern(value, ExpressionOperand.Capture(right, value.Type), escape, true, false);

    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition NotLike(this Field<string> value, Param<string> right, char escape) =>
        Pattern(value, ExpressionOperand.Parameter(right), escape, true, false);

    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition NotLike(this Field<string> value, Field<string> right, char escape) =>
        Pattern(value, right, escape, true, false);

    /// <summary>Concatenates two SQL strings with NULL propagation.</summary>
    public static Field<string> Concat(this Field<string> value, string right) =>
        ConcatCore(value, ExpressionOperand.Capture(right, value.Type), SqlTypes.Text, false);

    /// <summary>Concatenates two SQL strings with NULL propagation.</summary>
    public static Field<string> Concat(this Field<string> value, Param<string> right) =>
        ConcatCore(value, ExpressionOperand.Parameter(right), SqlTypes.Text, false);

    /// <summary>Concatenates two SQL strings with NULL propagation.</summary>
    public static Field<string> Concat(this Field<string> value, Field<string> right) =>
        ConcatCore(value, right, SqlTypes.Text, false);

    /// <summary>Uses the database's native character lower operation.</summary>
    public static Field<string> Lower(this Field<string> value) =>
        Text(value, FunctionId.Lower, SqlTypes.Text, false);

    /// <summary>Uses the database's native character upper operation.</summary>
    public static Field<string> Upper(this Field<string> value) =>
        Text(value, FunctionId.Upper, SqlTypes.Text, false);

    /// <summary>Uses the database's native character length operation.</summary>
    public static Field<long> Length(this Field<string> value) =>
        Text(value, FunctionId.Length, SqlTypes.Int64, false);

    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition LikeNullable(this Field<string?> value, string? right, char escape) =>
        Pattern(value, ExpressionOperand.Capture(right, value.Type), escape, false, true);

    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition LikeNullable(this Field<string?> value, Param<string?> right, char escape) =>
        Pattern(value, ExpressionOperand.Parameter(right), escape, false, true);

    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition LikeNullable(this Field<string?> value, Field<string?> right, char escape) =>
        Pattern(value, right, escape, false, true);

    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition NotLikeNullable(this Field<string?> value, string? right, char escape) =>
        Pattern(value, ExpressionOperand.Capture(right, value.Type), escape, true, true);

    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition NotLikeNullable(this Field<string?> value, Param<string?> right, char escape) =>
        Pattern(value, ExpressionOperand.Parameter(right), escape, true, true);

    /// <summary>Matches a SQL pattern with the specified escape character.</summary>
    public static Condition NotLikeNullable(this Field<string?> value, Field<string?> right, char escape) =>
        Pattern(value, right, escape, true, true);

    /// <summary>Concatenates two SQL strings with NULL propagation.</summary>
    public static Field<string?> ConcatNullable(this Field<string?> value, string? right) =>
        ConcatCore(value, ExpressionOperand.Capture(right, value.Type), SqlTypes.NullableText, true);

    /// <summary>Concatenates two SQL strings with NULL propagation.</summary>
    public static Field<string?> ConcatNullable(this Field<string?> value, Param<string?> right) =>
        ConcatCore(value, ExpressionOperand.Parameter(right), SqlTypes.NullableText, true);

    /// <summary>Concatenates two SQL strings with NULL propagation.</summary>
    public static Field<string?> ConcatNullable(this Field<string?> value, Field<string?> right) =>
        ConcatCore(value, right, SqlTypes.NullableText, true);

    /// <summary>Uses the database's native character lower operation.</summary>
    public static Field<string?> LowerNullable(this Field<string?> value) =>
        Text(value, FunctionId.Lower, SqlTypes.NullableText, true);

    /// <summary>Uses the database's native character upper operation.</summary>
    public static Field<string?> UpperNullable(this Field<string?> value) =>
        Text(value, FunctionId.Upper, SqlTypes.NullableText, true);

    /// <summary>Uses the database's native character length operation.</summary>
    public static Field<long?> LengthNullable(this Field<string?> value) =>
        Text(value, FunctionId.Length, SqlTypes.NullableInt64, true);

    private static Field<TResult> Text<T, TResult>(Field<T> value, FunctionId function, SqlType<TResult> result,
        bool nullable) => new(result, SqlSemanticBuilder.TextFunction(function, value.Node, value.TypeDescriptor,
            null, null, result.Descriptor, nullable), value.Captured);

    private static Field<T> ConcatCore<T>(Field<T> value, Field<T> right, SqlType<T> result, bool nullable) =>
        new(result, SqlSemanticBuilder.TextFunction(FunctionId.Concat, value.Node, value.TypeDescriptor, right.Node,
            right.TypeDescriptor, result.Descriptor, nullable), ParameterValues.MergeCaptured(value.Captured, right.Captured));

    private static Condition Pattern<T>(Field<T> value, Field<T> right, char escape, bool negated, bool nullable) =>
        new(SqlSemanticBuilder.Pattern(value.Node, value.TypeDescriptor, right.Node, right.TypeDescriptor,
            escape, negated, nullable), ParameterValues.MergeCaptured(value.Captured, right.Captured));
}

internal static partial class SqlSemanticBuilder
{
    private static void RequireText(SqlTypeDescriptor type, bool nullable)
    {
        if (type.Id.Value != "text" || type.Facets.Domain is not null)
            throw UnsupportedType("Text");
        if (!nullable && type.Nullability != SqlNullability.NonNull)
            throw TypeMismatch("Text.Nullability");
    }

    internal static LikeNode Pattern(SqlNode value, SqlTypeDescriptor valueType, SqlNode pattern,
        SqlTypeDescriptor patternType, char escape, bool negated, bool nullable)
    {
        RequireText(valueType, nullable);
        RequireText(patternType, nullable);
        if (escape == '\0' || char.IsSurrogate(escape))
            throw Diagnostics.Argument("KORM-QUERY-002", nameof(escape), "LIKE requires a single non-NUL Unicode scalar escape.");
        return new(value, pattern, escape, negated);
    }

    internal static FunctionNode TextFunction(FunctionId function, SqlNode value, SqlTypeDescriptor type,
        SqlNode? right, SqlTypeDescriptor? rightType, SqlTypeDescriptor result, bool nullable)
    {
        RequireText(type, nullable);
        if (rightType is not null) RequireText(rightType, nullable);
        return Function(function, right is null ? [value] : [value, right], result, null, false);
    }
}
