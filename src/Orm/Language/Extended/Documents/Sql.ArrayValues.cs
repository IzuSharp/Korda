namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Builds an array from an ordered sequence of SQL fields.</summary>
    public static Field<TArray> Array<TArray,T>(SqlArrayType<TArray,T> type, IEnumerable<Field<T>> fields) =>
        Array(type, fields.ToArray());

    /// <summary>Builds an array constructor with one typed capture for each supplied item.</summary>
    public static Field<TArray> Array<TArray,T>(SqlArrayType<TArray,T> type, IEnumerable<T> values) =>
        Array(type, values.Select(value => ExpressionOperand.Capture(value, type.Element)).ToArray());

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayAppend<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array, T item) =>
        ArrayAppend(type, array, ExpressionOperand.Capture(item, type.Element));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayAppend<TArray,T>(SqlArrayType<TArray,T> type, TArray array, Field<T> item) =>
        ArrayAppend(type, type.Value(array), item);

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayAppend<TArray,T>(SqlArrayType<TArray,T> type, TArray array, T item) =>
        ArrayAppend(type, type.Value(array), ExpressionOperand.Capture(item, type.Element));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayPrepend<TArray,T>(SqlArrayType<TArray,T> type, Field<T> item, TArray array) =>
        ArrayPrepend(type, item, type.Value(array));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayPrepend<TArray,T>(SqlArrayType<TArray,T> type, T item, Field<TArray> array) =>
        ArrayPrepend(type, ExpressionOperand.Capture(item, type.Element), array);

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayPrepend<TArray,T>(SqlArrayType<TArray,T> type, T item, TArray array) =>
        ArrayPrepend(type, ExpressionOperand.Capture(item, type.Element), type.Value(array));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayRemove<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array, T search) =>
        ArrayRemove(type, array, ExpressionOperand.Capture(search, type.Element));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayRemove<TArray,T>(SqlArrayType<TArray,T> type, TArray array, Field<T> search) =>
        ArrayRemove(type, type.Value(array), search);

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayRemove<TArray,T>(SqlArrayType<TArray,T> type, TArray array, T search) =>
        ArrayRemove(type, type.Value(array), ExpressionOperand.Capture(search, type.Element));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayReplace<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array, Field<T> search, T replacement) =>
        ArrayReplace(type, array, search, ExpressionOperand.Capture(replacement, type.Element));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayReplace<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array, T search, Field<T> replacement) =>
        ArrayReplace(type, array, ExpressionOperand.Capture(search, type.Element), replacement);

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayReplace<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array, T search, T replacement) =>
        ArrayReplace(type, array, ExpressionOperand.Capture(search, type.Element), ExpressionOperand.Capture(replacement, type.Element));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayReplace<TArray,T>(SqlArrayType<TArray,T> type, TArray array, Field<T> search, Field<T> replacement) =>
        ArrayReplace(type, type.Value(array), search, replacement);

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayReplace<TArray,T>(SqlArrayType<TArray,T> type, TArray array, Field<T> search, T replacement) =>
        ArrayReplace(type, type.Value(array), search, ExpressionOperand.Capture(replacement, type.Element));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayReplace<TArray,T>(SqlArrayType<TArray,T> type, TArray array, T search, Field<T> replacement) =>
        ArrayReplace(type, type.Value(array), ExpressionOperand.Capture(search, type.Element), replacement);

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayReplace<TArray,T>(SqlArrayType<TArray,T> type, TArray array, T search, T replacement) =>
        ArrayReplace(type, type.Value(array), ExpressionOperand.Capture(search, type.Element), ExpressionOperand.Capture(replacement, type.Element));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayConcat<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> left, TArray right) =>
        ArrayConcat(type, left, type.Value(right));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayConcat<TArray,T>(SqlArrayType<TArray,T> type, TArray left, Field<TArray> right) =>
        ArrayConcat(type, type.Value(left), right);

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayConcat<TArray,T>(SqlArrayType<TArray,T> type, TArray left, TArray right) =>
        ArrayConcat(type, type.Value(left), type.Value(right));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayCat<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> left, TArray right) =>
        ArrayCat(type, left, type.Value(right));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayCat<TArray,T>(SqlArrayType<TArray,T> type, TArray left, Field<TArray> right) =>
        ArrayCat(type, type.Value(left), right);

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayCat<TArray,T>(SqlArrayType<TArray,T> type, TArray left, TArray right) =>
        ArrayCat(type, type.Value(left), type.Value(right));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Condition ArrayOverlap<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> left, TArray right) =>
        ArrayOverlap(type, left, type.Value(right));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Condition ArrayOverlap<TArray,T>(SqlArrayType<TArray,T> type, TArray left, Field<TArray> right) =>
        ArrayOverlap(type, type.Value(left), right);

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Condition ArrayOverlap<TArray,T>(SqlArrayType<TArray,T> type, TArray left, TArray right) =>
        ArrayOverlap(type, type.Value(left), type.Value(right));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Condition ArrayContains<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> array, T item) =>
        ArrayContains(type, array, ExpressionOperand.Capture(item, type.Element));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Condition ArrayContains<TArray,T>(SqlArrayType<TArray,T> type, TArray array, Field<T> item) =>
        ArrayContains(type, type.Value(array), item);

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Condition ArrayContains<TArray,T>(SqlArrayType<TArray,T> type, TArray array, T item) =>
        ArrayContains(type, type.Value(array), ExpressionOperand.Capture(item, type.Element));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<TArray> ArrayReverse<TArray,T>(SqlArrayType<TArray,T> type, TArray array) =>
        ArrayReverse(type, type.Value(array));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<int?> ArrayLength<TArray,T>(SqlArrayType<TArray,T> type, TArray array) =>
        ArrayLength(type, type.Value(array));

    /// <summary>Captures array operands with their declared SQL types in argument order.</summary>
    public static Field<int?> Cardinality<TArray,T>(SqlArrayType<TArray,T> type, TArray array) =>
        Cardinality(type, type.Value(array));

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Condition ArrayAllMatch<TArray,T>(SqlArrayType<TArray,T> source, Field<TArray> array, Func<Field<T>, Condition> expression) =>
        ArrayAllMatch(source, array, Lambda("item", source.Element, expression));

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Condition ArrayAllMatch<TArray,T>(SqlArrayType<TArray,T> source, TArray array, SqlPredicateLambda<T> expression) =>
        ArrayAllMatch(source, source.Value(array), expression);

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Condition ArrayAllMatch<TArray,T>(SqlArrayType<TArray,T> source, TArray array, Func<Field<T>, Condition> expression) =>
        ArrayAllMatch(source, source.Value(array), Lambda("item", source.Element, expression));

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Condition ArrayAnyMatch<TArray,T>(SqlArrayType<TArray,T> source, Field<TArray> array, Func<Field<T>, Condition> expression) =>
        ArrayAnyMatch(source, array, Lambda("item", source.Element, expression));

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Condition ArrayAnyMatch<TArray,T>(SqlArrayType<TArray,T> source, TArray array, SqlPredicateLambda<T> expression) =>
        ArrayAnyMatch(source, source.Value(array), expression);

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Condition ArrayAnyMatch<TArray,T>(SqlArrayType<TArray,T> source, TArray array, Func<Field<T>, Condition> expression) =>
        ArrayAnyMatch(source, source.Value(array), Lambda("item", source.Element, expression));

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Condition ArrayNoneMatch<TArray,T>(SqlArrayType<TArray,T> source, Field<TArray> array, Func<Field<T>, Condition> expression) =>
        ArrayNoneMatch(source, array, Lambda("item", source.Element, expression));

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Condition ArrayNoneMatch<TArray,T>(SqlArrayType<TArray,T> source, TArray array, SqlPredicateLambda<T> expression) =>
        ArrayNoneMatch(source, source.Value(array), expression);

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Condition ArrayNoneMatch<TArray,T>(SqlArrayType<TArray,T> source, TArray array, Func<Field<T>, Condition> expression) =>
        ArrayNoneMatch(source, source.Value(array), Lambda("item", source.Element, expression));

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Field<TArray> ArrayFilter<TArray,T>(SqlArrayType<TArray,T> source, Field<TArray> array, Func<Field<T>, Condition> expression) =>
        ArrayFilter(source, array, Lambda("item", source.Element, expression));

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Field<TArray> ArrayFilter<TArray,T>(SqlArrayType<TArray,T> source, TArray array, SqlPredicateLambda<T> expression) =>
        ArrayFilter(source, source.Value(array), expression);

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Field<TArray> ArrayFilter<TArray,T>(SqlArrayType<TArray,T> source, TArray array, Func<Field<T>, Condition> expression) =>
        ArrayFilter(source, source.Value(array), Lambda("item", source.Element, expression));

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Field<TResultArray> ArrayMap<TArray,T,TResultArray,TResult>(SqlArrayType<TArray,T> source, Field<TArray> array, SqlArrayType<TResultArray,TResult> result, Func<Field<T>, Field<TResult>> expression) =>
        ArrayMap(source, array, result, Lambda("item", source.Element, expression));

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Field<TResultArray> ArrayMap<TArray,T,TResultArray,TResult>(SqlArrayType<TArray,T> source, TArray array, SqlArrayType<TResultArray,TResult> result, SqlLambda<T,TResult> expression) =>
        ArrayMap(source, source.Value(array), result, expression);

    /// <summary>Applies a typed SQL lambda to the array; construction callbacks run once.</summary>
    public static Field<TResultArray> ArrayMap<TArray,T,TResultArray,TResult>(SqlArrayType<TArray,T> source, TArray array, SqlArrayType<TResultArray,TResult> result, Func<Field<T>, Field<TResult>> expression) =>
        ArrayMap(source, source.Value(array), result, Lambda("item", source.Element, expression));

    /// <summary>Captures a SQL array subscript.</summary>
    public static Field<TResult> ArrayGet<TArray,T,TResult>(SqlArrayType<TArray,T> type, Field<TArray> array, int index, SqlType<TResult> result) =>
        ArrayGet(type, array, ExpressionOperand.Capture(index, SqlTypes.Int32), result);

    /// <summary>Captures an array and delimiter as separate SQL parameters.</summary>
    public static Field<string?> ArrayToString<TArray,T>(SqlArrayType<TArray,T> type, TArray array, string delimiter) =>
        ArrayToString(type, type.Value(array), ExpressionOperand.Capture(delimiter, SqlTypes.Text));

    /// <summary>Captures an array, delimiter and NULL replacement as separate SQL parameters.</summary>
    public static Field<string?> ArrayToString<TArray,T>(SqlArrayType<TArray,T> type, TArray array, string delimiter, string nullString) =>
        ArrayToString(type, type.Value(array), ExpressionOperand.Capture(delimiter, SqlTypes.Text), ExpressionOperand.Capture(nullString, SqlTypes.Text));

    /// <summary>Captures the text and delimiter for splitting into a typed SQL array.</summary>
    public static Field<TArray> StringToArray<TArray>(SqlArrayType<TArray,string?> type, string text, string delimiter) =>
        StringToArray(type, ExpressionOperand.Capture(text, SqlTypes.Text), ExpressionOperand.Capture(delimiter, SqlTypes.Text));

    /// <summary>Captures the text and delimiter for splitting into a typed SQL array.</summary>
    public static Field<TArray> StringToArray<TArray>(SqlArrayType<TArray,string?> type, string text, string delimiter, string nullString) =>
        StringToArray(type, ExpressionOperand.Capture(text, SqlTypes.Text), ExpressionOperand.Capture(delimiter, SqlTypes.Text), ExpressionOperand.Capture(nullString, SqlTypes.Text));
}
