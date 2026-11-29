using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>SQL conditional and positional expressions.</summary>
public static partial class Sql
{
    /// <summary>Selects the true branch only when the condition is SQL TRUE.</summary>
    public static Field<T> If<T>(Condition condition, Field<T> ifTrue, Field<T> ifFalse) =>
        SelectWhen(condition, ifTrue, ifFalse);

    /// <summary>Selects the true branch only when the condition is SQL TRUE.</summary>
    public static Field<T> If<T>(Condition condition, Field<T> ifTrue, T ifFalse) =>
        SelectWhen(condition, ifTrue, ExpressionOperand.Capture(ifFalse, ifTrue.Type));

    /// <summary>Selects the true branch only when the condition is SQL TRUE.</summary>
    public static Field<T> If<T>(Condition condition, T ifTrue, Field<T> ifFalse) =>
        SelectWhen(condition, ExpressionOperand.Capture(ifTrue, ifFalse.Type), ifFalse);

    /// <summary>Selects the true branch only when the condition is SQL TRUE.</summary>
    public static Field<T> If<T>(Condition condition, T ifTrue, T ifFalse, SqlType<T> type) =>
        SelectWhen(condition, ExpressionOperand.Capture(ifTrue, type), ExpressionOperand.Capture(ifFalse, type));

    /// <summary>Selects the true branch only when the condition is SQL TRUE.</summary>
    public static Field<T> Iif<T>(Condition condition, Field<T> ifTrue, Field<T> ifFalse) =>
        SelectWhen(condition, ifTrue, ifFalse);

    /// <summary>Selects the true branch only when the condition is SQL TRUE.</summary>
    public static Field<T> Iif<T>(Condition condition, Field<T> ifTrue, T ifFalse) =>
        SelectWhen(condition, ifTrue, ExpressionOperand.Capture(ifFalse, ifTrue.Type));

    /// <summary>Selects the true branch only when the condition is SQL TRUE.</summary>
    public static Field<T> Iif<T>(Condition condition, T ifTrue, Field<T> ifFalse) =>
        SelectWhen(condition, ExpressionOperand.Capture(ifTrue, ifFalse.Type), ifFalse);

    /// <summary>Selects the true branch only when the condition is SQL TRUE.</summary>
    public static Field<T> Iif<T>(Condition condition, T ifTrue, T ifFalse, SqlType<T> type) =>
        SelectWhen(condition, ExpressionOperand.Capture(ifTrue, type), ExpressionOperand.Capture(ifFalse, type));

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> Nvl<T>(T value, T fallback, SqlType<T> type) =>
        Coalesce(ExpressionOperand.Capture(value, type), ExpressionOperand.Capture(fallback, type));

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> Nvl<T>(T value, Field<T> fallback) =>
        Coalesce(ExpressionOperand.Capture(value, fallback.Type), fallback);

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> Nvl<T>(Field<T> value, T fallback) =>
        Coalesce(value, ExpressionOperand.Capture(fallback, value.Type));

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> Nvl<T>(Field<T> value, Field<T> fallback) =>
        Coalesce(value, fallback);

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> IfNull<T>(T value, T fallback, SqlType<T> type) =>
        Coalesce(ExpressionOperand.Capture(value, type), ExpressionOperand.Capture(fallback, type));

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> IfNull<T>(T value, Field<T> fallback) =>
        Coalesce(ExpressionOperand.Capture(value, fallback.Type), fallback);

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> IfNull<T>(Field<T> value, T fallback) =>
        Coalesce(value, ExpressionOperand.Capture(fallback, value.Type));

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> IfNull<T>(Field<T> value, Field<T> fallback) =>
        Coalesce(value, fallback);

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> IsNull<T>(T value, T fallback, SqlType<T> type) =>
        Coalesce(ExpressionOperand.Capture(value, type), ExpressionOperand.Capture(fallback, type));

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> IsNull<T>(T value, Field<T> fallback) =>
        Coalesce(ExpressionOperand.Capture(value, fallback.Type), fallback);

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> IsNull<T>(Field<T> value, T fallback) =>
        Coalesce(value, ExpressionOperand.Capture(fallback, value.Type));

    /// <summary>Returns the first non-NULL SQL operand.</summary>
    public static Field<T> IsNull<T>(Field<T> value, Field<T> fallback) =>
        Coalesce(value, fallback);

    /// <summary>Selects the first branch when the tested operand is non-NULL.</summary>
    public static Field<T> Nvl2<TValue,T>(Field<TValue> value, Field<T> ifPresent, Field<T> ifNull) =>
        SelectWhen(value.IsNotNull(), ifPresent, ifNull);

    /// <summary>Selects the first branch when the tested operand is non-NULL.</summary>
    public static Field<T> Nvl2<TValue,T>(Field<TValue> value, Field<T> ifPresent, T ifNull) =>
        SelectWhen(value.IsNotNull(), ifPresent, ExpressionOperand.Capture(ifNull, ifPresent.Type));

    /// <summary>Selects the first branch when the tested operand is non-NULL.</summary>
    public static Field<T> Nvl2<TValue,T>(Field<TValue> value, T ifPresent, Field<T> ifNull) =>
        SelectWhen(value.IsNotNull(), ExpressionOperand.Capture(ifPresent, ifNull.Type), ifNull);

    /// <summary>Selects the first branch when the tested operand is non-NULL.</summary>
    public static Field<T> Nvl2<TValue,T>(Field<TValue> value, T ifPresent, T ifNull, SqlType<T> type) =>
        SelectWhen(value.IsNotNull(), ExpressionOperand.Capture(ifPresent, type), ExpressionOperand.Capture(ifNull, type));

    /// <summary>Compares ordered values under the native profile’s NULL semantics.</summary>
    public static Field<T> Greatest<T>(Field<T> first, params Field<T>[] others) =>
        Extremum(FunctionId.Greatest, first, others);

    /// <summary>Captures each supplied ordered operand once.</summary>
    public static Field<T> Greatest<T>(SqlType<T> type, T first, params T[] others) =>
        Extremum(FunctionId.Greatest, ExpressionOperand.Capture(first, type), [.. others.Select(x => ExpressionOperand.Capture(x, type))]);

    /// <summary>Compares ordered values under the native profile’s NULL semantics.</summary>
    public static Field<T> Least<T>(Field<T> first, params Field<T>[] others) =>
        Extremum(FunctionId.Least, first, others);

    /// <summary>Captures each supplied ordered operand once.</summary>
    public static Field<T> Least<T>(SqlType<T> type, T first, params T[] others) =>
        Extremum(FunctionId.Least, ExpressionOperand.Capture(first, type), [.. others.Select(x => ExpressionOperand.Capture(x, type))]);

    /// <summary>Returns the one-based position of the first match or zero.</summary>
    public static Field<int> Field<T>(Field<T> value, params Field<T>[] values) =>
        Position(value, values);

    /// <summary>Returns the one-based position of the first match or zero.</summary>
    public static Field<int> Field<T>(Field<T> value, params T[] values) =>
        Field(value, values.Select(item => ExpressionOperand.Capture(item, value.Type)).ToArray());
}

public static partial class Sql
{
    private static Field<T> SelectWhen<T>(Condition condition, Field<T> first, Field<T> other) =>
        Case(first.Type).When(condition, first).Else(other);

    private static Field<T> Extremum<T>(FunctionId id, Field<T> first, Field<T>[] others)
    {
        ArgumentNullException.ThrowIfNull(others);
        SqlSemanticBuilder.RequireOrderable(first.TypeDescriptor);
        if (others.Length == 0) return first;
        return HomogeneousFunction(id, first, others, first.Type, SqlSemanticBuilder.EffectiveConversion(first.Node));
    }

    private static Field<int> Position<T>(Field<T> needle, Field<T>[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length == 0) return Literal(0, SqlTypes.Int32);
        return HomogeneousFunction(FunctionId.FieldPosition, needle, values, SqlTypes.Int32, null);
    }

    private static Field<TResult> HomogeneousFunction<T,TResult>(FunctionId id, Field<T> first, Field<T>[] rest,
        SqlType<TResult> result, string? conversion)
    {
        var arguments = ImmutableArray.CreateBuilder<SqlNode>(rest.Length + 1);
        arguments.Add(first.Node);
        var captured = first.Captured;
        foreach (var field in rest)
        {
            SqlSemanticBuilder.RequireMatch(first.TypeDescriptor, field.TypeDescriptor, "Function.Argument");
            SqlSemanticBuilder.SameConversion(first.Node, field.Node, "Function.ConversionId");
            arguments.Add(field.Node);
            captured = ParameterValues.MergeCaptured(captured, field.Captured);
        }
        return new(result, SqlSemanticBuilder.Function(id, arguments.MoveToImmutable(), result.Descriptor, conversion, false), captured);
    }

    /// <summary>Uses one-based indexing. A NULL or out-of-range index yields NULL.</summary>
    public static Field<TResult> Choose<T,TResult>(Field<int> index, SqlType<TResult> nullableResult, params Field<T>[] choices)
    {
        if (nullableResult.Descriptor.Nullability != SqlNullability.Nullable)
            throw SqlSemanticBuilder.TypeMismatch("Choose.Result");
        ArgumentNullException.ThrowIfNull(choices);
        if (choices.Length == 0)
            return new(nullableResult, new LiteralNode(new TypedLiteral.NullValue(), nullableResult.Descriptor), ParameterValues.Empty);
        var first = choices[0];
        var branches = ImmutableArray.CreateBuilder<CaseBranchNode>(choices.Length);
        var captured = index.Captured;
        for (int i = 0; i < choices.Length; i++)
        {
            var choice = choices[i];
            SqlSemanticBuilder.RequireMatch(choice.TypeDescriptor, nullableResult.Descriptor, "Choose.Type", allowNullablePair: true);
            SqlSemanticBuilder.SameConversion(first.Node, choice.Node, "Choose.ConversionId");
            branches.Add(new(Literal(i + 1, SqlTypes.Int32).Node, choice.Node));
            captured = ParameterValues.MergeCaptured(captured, choice.Captured);
        }
        return new(nullableResult, SqlSemanticBuilder.Case(CaseKind.Simple, index.Node, branches.MoveToImmutable(), null,
            nullableResult.Descriptor, SqlSemanticBuilder.EffectiveConversion(first.Node)), captured);
    }

    /// <summary>Uses one-based indexing into a list of int-compatible, typed SQL results.</summary>
    public static Field<T?> Choose<T>(Field<int> index, Field<T> first, params Field<T>[] others) where T : struct =>
        Choose(index, SqlTypes.Nullable(first.Type), [first, .. others]);

    /// <summary>Uses one-based indexing into a list of reference-typed results.</summary>
    public static Field<T?> ChooseReference<T>(Field<int> index, Field<T> first, params Field<T>[] others) where T : class? =>
        Choose(index, ReferenceResult(first.Type), [first, .. others]);

    /// <summary>Uses a bound position to select a nullable result.</summary>
    public static Field<TResult> Choose<T,TResult>(int index, SqlType<TResult> nullableResult, params Field<T>[] choices) =>
        Choose(ExpressionOperand.Capture(index, SqlTypes.Int32), nullableResult, choices);

    /// <summary>Begins a searched CASE using the result's type and conversion metadata.</summary>
    public static CaseBuilder<T> When<T>(Condition test, Field<T> result) => Case(result.Type).When(test, result);

    /// <summary>Begins a searched CASE with a bound result of the declared type.</summary>
    public static CaseBuilder<T> When<T>(Condition test, T result, SqlType<T> type) => Case(type).When(test, result);

    /// <summary>Begins a searched CASE using a nullable Boolean field.</summary>
    public static CaseBuilder<T> When<T>(Field<bool?> test, Field<T> result) => When(Condition(test), result);

    /// <summary>Begins a searched CASE using a Boolean field.</summary>
    public static CaseBuilder<T> When<T>(Field<bool> test, Field<T> result) => When(Condition(test), result);

    /// <summary>Returns the result on a null-safe match, otherwise the fallback SQL value.</summary>
    public static Field<T> Decode<TValue,T>(Field<TValue> value, Field<TValue> search, Field<T> result, Field<T> fallback) =>
        SelectWhen(value.IsNotDistinctFrom(search), result, fallback);

    /// <summary>Returns the result on a null-safe match, otherwise SQL NULL.</summary>
    public static Field<T?> Decode<TValue,T>(Field<TValue> value, Field<TValue> search, Field<T> result) where T : struct =>
        Case(result.Type).When(value.IsNotDistinctFrom(search), result).End();

    /// <summary>Returns the reference result on a null-safe match, otherwise SQL NULL.</summary>
    public static Field<T?> DecodeReference<TValue,T>(Field<TValue> value, Field<TValue> search, Field<T> result) where T : class? =>
        Case(result.Type).When(value.IsNotDistinctFrom(search), result).EndReference();
}
