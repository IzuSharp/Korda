namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Returns NULL when two captured SQL values compare equal.</summary>
    public static Field<T?> NullIf<T>(T value, T other) where T : struct =>
        ExpressionOperand.Capture(value, GetDataType<T>()).NullIf(other);

    /// <summary>Returns NULL when a captured value equals the supplied SQL operand.</summary>
    public static Field<T?> NullIf<T>(T value, Field<T> other) where T : struct =>
        ExpressionOperand.Capture(value, other.Type).NullIf(other);

    /// <summary>Returns a nullable reference when the two captured SQL values compare equal.</summary>
    public static Field<T?> NullIfReference<T>(T value, T other) where T : class? =>
        ExpressionOperand.Capture(value, GetDataType<T>()).NullIfReference(other);

    /// <summary>Returns a nullable reference when the captured input equals another SQL expression.</summary>
    public static Field<T?> NullIfReference<T>(T value, Field<T> other) where T : class? =>
        ExpressionOperand.Capture(value, other.Type).NullIfReference(other);

    /// <summary>Compares captured inputs with SQL null-safe equality and returns a nullable result.</summary>
    public static Field<T?> Decode<TValue,T>(TValue value, TValue search, T result) where T : struct =>
        Decode(ExpressionOperand.Capture(value, GetDataType<TValue>()), ExpressionOperand.Capture(search, GetDataType<TValue>()),
            ExpressionOperand.Capture(result, GetDataType<T>()));

    /// <summary>Compares captured inputs with SQL null-safe equality, yielding a nullable reference result.</summary>
    public static Field<T?> DecodeReference<TValue,T>(TValue value, TValue search, T result) where T : class? =>
        DecodeReference(ExpressionOperand.Capture(value, GetDataType<TValue>()), ExpressionOperand.Capture(search, GetDataType<TValue>()),
            ExpressionOperand.Capture(result, GetDataType<T>()));

    /// <summary>Starts a CASE using a bound result and an SQL Boolean field.</summary>
    public static CaseBuilder<T> When<T>(Field<bool> condition, T result, SqlType<T> type) => When(Condition(condition), result, type);

    /// <summary>Starts a CASE using a bound result and a nullable SQL Boolean field.</summary>
    public static CaseBuilder<T> When<T>(Field<bool?> condition, T result, SqlType<T> type) => When(Condition(condition), result, type);

    /// <summary>Starts a CASE using a scalar-subquery result with zero-row NULL semantics.</summary>
    public static CaseBuilder<T?> When<T>(Condition condition, Query<T> result) where T : struct => When(condition, Scalar(result));

    /// <summary>Starts a CASE using an SQL Boolean field and a nullable scalar subquery result.</summary>
    public static CaseBuilder<T?> When<T>(Field<bool?> condition, Query<T> result) where T : struct => When(Condition(condition), result);

    /// <summary>Starts a CASE using an SQL Boolean field and a scalar-subquery result.</summary>
    public static CaseBuilder<T?> When<T>(Field<bool> condition, Query<T> result) where T : struct => When(Condition(condition), result);

    /// <summary>Starts a CASE returning nullable reference results from its scalar subquery.</summary>
    public static CaseBuilder<T?> WhenReference<T>(Condition condition, Query<T> result) where T : class => When(condition, ScalarReference(result));
}

public static partial class FieldOperations
{
    /// <summary>Compares the field to the supplied bound inputs with the database's GREATEST NULL policy.</summary>
    public static Field<T> Greatest<T>(this Field<T> value, params T[] others) =>
        Sql.Greatest(value, others.Select(item => ExpressionOperand.Capture(item, value.Type)).ToArray());

    /// <summary>Compares the field to the supplied bound inputs with the database's LEAST NULL policy.</summary>
    public static Field<T> Least<T>(this Field<T> value, params T[] others) =>
        Sql.Least(value, others.Select(item => ExpressionOperand.Capture(item, value.Type)).ToArray());

    /// <summary>Finds the first non-NULL value among this field and two or more SQL operands in total.</summary>
    public static Field<T> Coalesce<T>(this Field<T> value, T alternative, params T[] rest) =>
        Sql.Coalesce(value, ExpressionOperand.Capture(alternative, value.Type), rest.Select(item => ExpressionOperand.Capture(item, value.Type)).ToArray());

    /// <summary>Finds the first non-NULL value among the supplied typed SQL operands.</summary>
    public static Field<T> Coalesce<T>(this Field<T> value, Field<T> alternative, params Field<T>[] rest) =>
        Sql.Coalesce(value, alternative, rest);

    /// <summary>Returns a nullable decoded value using the receiver's input descriptor.</summary>
    public static Field<T?> Decode<TValue,T>(this Field<TValue> value, TValue search, T result) where T : struct =>
        Sql.Decode(value, ExpressionOperand.Capture(search, value.Type), ExpressionOperand.Capture(result, Sql.GetDataType<T>()));

    /// <summary>Returns a nullable decoded reference using the receiver's input descriptor.</summary>
    public static Field<T?> DecodeReference<TValue,T>(this Field<TValue> value, TValue search, T result) where T : class? =>
        Sql.DecodeReference(value, ExpressionOperand.Capture(search, value.Type), ExpressionOperand.Capture(result, Sql.GetDataType<T>()));
}
