namespace Korda.Orm;

/// <summary>Starts a searched or simple CASE before its input and result types are known.</summary>
public sealed class Case
{
    internal Case() { }

    /// <summary>Begins a simple CASE that evaluates one SQL operand.</summary>
    public CaseValueStep<T> Value<T>(Field<T> value) => new(value);

    /// <summary>Begins a simple CASE from a captured source value of a declared type.</summary>
    public CaseValueStep<T> Value<T>(T value, SqlType<T> type) => Value(ExpressionOperand.Capture(value, type));

    /// <summary>Begins a searched CASE using this condition and result.</summary>
    public CaseBuilder<T> When<T>(Condition condition, T result, SqlType<T> type) =>
        Sql.When(condition, result, type);

    /// <summary>Begins a searched CASE using this condition and result.</summary>
    public CaseBuilder<T> When<T>(Condition condition, Field<T> result) =>
        Sql.When(condition, result);

    /// <summary>Begins a searched CASE with a nullable scalar-subquery result.</summary>
    public CaseBuilder<T?> When<T>(Condition condition, Query<T> result) where T : struct =>
        Sql.When(condition, Sql.Scalar(result));

    /// <summary>Begins a searched CASE with a nullable scalar-subquery result.</summary>
    public CaseBuilder<T?> WhenReference<T>(Condition condition, Query<T> result) where T : class =>
        Sql.When(condition, Sql.ScalarReference(result));

    /// <summary>Begins a searched CASE using this condition and result.</summary>
    public CaseBuilder<T> When<T>(Field<bool> condition, T result, SqlType<T> type) =>
        Sql.When(Sql.Condition(condition), result, type);

    /// <summary>Begins a searched CASE using this condition and result.</summary>
    public CaseBuilder<T> When<T>(Field<bool> condition, Field<T> result) =>
        Sql.When(Sql.Condition(condition), result);

    /// <summary>Begins a searched CASE with a nullable scalar-subquery result.</summary>
    public CaseBuilder<T?> When<T>(Field<bool> condition, Query<T> result) where T : struct =>
        Sql.When(Sql.Condition(condition), Sql.Scalar(result));

    /// <summary>Begins a searched CASE with a nullable scalar-subquery result.</summary>
    public CaseBuilder<T?> WhenReference<T>(Field<bool> condition, Query<T> result) where T : class =>
        Sql.When(Sql.Condition(condition), Sql.ScalarReference(result));

    /// <summary>Begins a searched CASE using this condition and result.</summary>
    public CaseBuilder<T> When<T>(Field<bool?> condition, T result, SqlType<T> type) =>
        Sql.When(Sql.Condition(condition), result, type);

    /// <summary>Begins a searched CASE using this condition and result.</summary>
    public CaseBuilder<T> When<T>(Field<bool?> condition, Field<T> result) =>
        Sql.When(Sql.Condition(condition), result);

    /// <summary>Begins a searched CASE with a nullable scalar-subquery result.</summary>
    public CaseBuilder<T?> When<T>(Field<bool?> condition, Query<T> result) where T : struct =>
        Sql.When(Sql.Condition(condition), Sql.Scalar(result));

    /// <summary>Begins a searched CASE with a nullable scalar-subquery result.</summary>
    public CaseBuilder<T?> WhenReference<T>(Field<bool?> condition, Query<T> result) where T : class =>
        Sql.When(Sql.Condition(condition), Sql.ScalarReference(result));
}

/// <summary>A simple CASE whose result type is supplied by its first complete WHEN arm.</summary>
public sealed class CaseValueStep<TValue>
{
    private readonly Field<TValue> operand;
    internal CaseValueStep(Field<TValue> operand) => this.operand = operand;

    /// <summary>Starts the first simple CASE arm, establishing the result descriptor.</summary>
    public SimpleCaseBuilder<TValue,T> When<T>(TValue match, T result, SqlType<T> type) =>
        When(ExpressionOperand.Capture(match, operand.Type), ExpressionOperand.Capture(result, type));

    /// <summary>Starts the first simple CASE arm, establishing the result descriptor.</summary>
    public SimpleCaseBuilder<TValue,T> When<T>(TValue match, Field<T> result) =>
        Sql.Case(operand, result.Type).When(ExpressionOperand.Capture(match, operand.Type), result);

    /// <summary>Infers a nullable CASE result from a scalar subquery.</summary>
    public SimpleCaseBuilder<TValue,T?> When<T>(TValue match, Query<T> result) where T : struct =>
        When(ExpressionOperand.Capture(match, operand.Type), Sql.Scalar(result));

    /// <summary>Infers a nullable CASE result from a scalar subquery.</summary>
    public SimpleCaseBuilder<TValue,T?> WhenReference<T>(TValue match, Query<T> result) where T : class =>
        When(ExpressionOperand.Capture(match, operand.Type), Sql.ScalarReference(result));

    /// <summary>Starts the first simple CASE arm, establishing the result descriptor.</summary>
    public SimpleCaseBuilder<TValue,T> When<T>(Field<TValue> match, T result, SqlType<T> type) =>
        When(match, ExpressionOperand.Capture(result, type));

    /// <summary>Starts the first simple CASE arm, establishing the result descriptor.</summary>
    public SimpleCaseBuilder<TValue,T> When<T>(Field<TValue> match, Field<T> result) =>
        Sql.Case(operand, result.Type).When(match, result);

    /// <summary>Infers a nullable CASE result from a scalar subquery.</summary>
    public SimpleCaseBuilder<TValue,T?> When<T>(Field<TValue> match, Query<T> result) where T : struct =>
        When(match, Sql.Scalar(result));

    /// <summary>Infers a nullable CASE result from a scalar subquery.</summary>
    public SimpleCaseBuilder<TValue,T?> WhenReference<T>(Field<TValue> match, Query<T> result) where T : class =>
        When(match, Sql.ScalarReference(result));

    /// <summary>Builds ordered CASE arms from a finite sequence of typed match/result pairs.</summary>
    public SimpleCaseBuilder<TValue,T> MapFields<T>(IEnumerable<KeyValuePair<Field<TValue>,Field<T>>> fields)
    {
        using var items = fields.GetEnumerator();
        if (!items.MoveNext()) throw new KordaOrmException("KORM-QUERY-002", "Case", "A CASE map requires at least one arm.");
        var builder = When(items.Current.Key, items.Current.Value);
        while (items.MoveNext()) builder = builder.When(items.Current.Key, items.Current.Value);
        return builder;
    }

    /// <summary>Captures the ordered match/result values of a finite simple CASE map.</summary>
    public SimpleCaseBuilder<TValue,T> MapValues<T>(IEnumerable<KeyValuePair<TValue,T>> values, SqlType<T> type)
    {
        var builder = Sql.Case(operand, type);
        return builder.MapValues(values);
    }
}

public static partial class Sql
{
    /// <summary>Starts a deferred CASE expression.</summary>
    public static Case Case() => new();

    /// <summary>Starts a deferred CASE expression.</summary>
    public static Case Choose() => Case();

    /// <summary>Starts a deferred CASE expression.</summary>
    public static Case Decode() => Case();

    /// <summary>Starts a simple CASE from one field before determining the result type.</summary>
    public static CaseValueStep<T> Case<T>(Field<T> value) => new(value);

    /// <summary>Starts a simple CASE from one bound operand.</summary>
    public static CaseValueStep<T> Case<T>(T value, SqlType<T> type) => new(ExpressionOperand.Capture(value, type));

    /// <summary>Starts a simple CASE from one field.</summary>
    public static CaseValueStep<T> Choose<T>(Field<T> value) => Case(value);

    /// <summary>Starts a simple CASE from one captured value.</summary>
    public static CaseValueStep<T> Choose<T>(T value, SqlType<T> type) => Case(value, type);
}

public static partial class CaseOperations
{
    /// <summary>Appends a scalar-subquery result which yields NULL on zero rows.</summary>
    public static CaseBuilder<T?> When<T>(this CaseBuilder<T?> builder, Condition condition, Query<T> result) where T : struct =>
        builder.When(condition, Sql.Scalar(result));

    /// <summary>Appends a scalar-subquery result which yields NULL on zero rows.</summary>
    public static CaseBuilder<T?> WhenReference<T>(this CaseBuilder<T?> builder, Condition condition, Query<T> result) where T : class =>
        builder.When(condition, Sql.ScalarReference(result));

    /// <summary>Appends a searched CASE branch guarded by a Boolean field.</summary>
    public static CaseBuilder<T> When<T>(this CaseBuilder<T> builder, Field<bool> condition, T result) =>
        builder.When(Sql.Condition(condition), result);

    /// <summary>Appends a searched CASE branch guarded by a Boolean field.</summary>
    public static CaseBuilder<T> When<T>(this CaseBuilder<T> builder, Field<bool> condition, Field<T> result) =>
        builder.When(Sql.Condition(condition), result);

    /// <summary>Appends a scalar-subquery result which yields NULL on zero rows.</summary>
    public static CaseBuilder<T?> When<T>(this CaseBuilder<T?> builder, Field<bool> condition, Query<T> result) where T : struct =>
        builder.When(Sql.Condition(condition), Sql.Scalar(result));

    /// <summary>Appends a scalar-subquery result which yields NULL on zero rows.</summary>
    public static CaseBuilder<T?> WhenReference<T>(this CaseBuilder<T?> builder, Field<bool> condition, Query<T> result) where T : class =>
        builder.When(Sql.Condition(condition), Sql.ScalarReference(result));

    /// <summary>Appends a searched CASE branch guarded by a Boolean field.</summary>
    public static CaseBuilder<T> When<T>(this CaseBuilder<T> builder, Field<bool?> condition, T result) =>
        builder.When(Sql.Condition(condition), result);

    /// <summary>Appends a searched CASE branch guarded by a Boolean field.</summary>
    public static CaseBuilder<T> When<T>(this CaseBuilder<T> builder, Field<bool?> condition, Field<T> result) =>
        builder.When(Sql.Condition(condition), result);

    /// <summary>Appends a scalar-subquery result which yields NULL on zero rows.</summary>
    public static CaseBuilder<T?> When<T>(this CaseBuilder<T?> builder, Field<bool?> condition, Query<T> result) where T : struct =>
        builder.When(Sql.Condition(condition), Sql.Scalar(result));

    /// <summary>Appends a scalar-subquery result which yields NULL on zero rows.</summary>
    public static CaseBuilder<T?> WhenReference<T>(this CaseBuilder<T?> builder, Field<bool?> condition, Query<T> result) where T : class =>
        builder.When(Sql.Condition(condition), Sql.ScalarReference(result));

    /// <summary>Appends a scalar subquery as the final fallback for a nullable RESULT.</summary>
    public static Field<T?> Else<T>(this CaseBuilder<T?> builder, Query<T> result) where T : struct => builder.Else(Sql.Scalar(result));

    /// <summary>Appends a reference-typed scalar subquery as the final fallback.</summary>
    public static Field<T?> ElseReference<T>(this CaseBuilder<T?> builder, Query<T> result) where T : class =>
        builder.Else(Sql.ScalarReference(result));

    /// <summary>Appends ordered simple CASE arms from a finite map of fields.</summary>
    public static SimpleCaseBuilder<TValue,T> MapFields<TValue,T>(this SimpleCaseBuilder<TValue,T> builder,
        IEnumerable<KeyValuePair<Field<TValue>,Field<T>>> fields)
    {
        foreach (var (key, value) in fields) builder = builder.When(key, value);
        return builder;
    }

    /// <summary>Appends ordered simple CASE arms, capturing the enumerated values once.</summary>
    public static SimpleCaseBuilder<TValue,T> MapValues<TValue,T>(this SimpleCaseBuilder<TValue,T> builder,
        IEnumerable<KeyValuePair<TValue,T>> values)
    {
        foreach (var (key, value) in values) builder = builder.When(key, value);
        if (builder.Node.Branches.IsEmpty) throw new KordaOrmException("KORM-QUERY-002", "Case", "A CASE map requires at least one arm.");
        return builder;
    }
}
