// SQL reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177), Apache-2.0.
// Add, Sub, Mul, Div, Mod, Abs. Independently implemented for immutable C# handles and frozen parameters.
namespace Korda.Orm;

/// <summary>Applies concrete, explicitly promoted numeric SQL operations.</summary>
public static class NumericFields
{
    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long> Add(this Field<short> left, short right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Int64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long> Add(this Field<short> left, Param<short> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Int64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long> Add(this Field<short> left, Field<short> right) =>
        Binary(left, right, SqlTypes.Int64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<short> left, short? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<short> left, Param<short?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<short> left, Field<short?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<short?> left, short right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<short?> left, Param<short> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<short?> left, Field<short> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<short?> left, short? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<short?> left, Param<short?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<short?> left, Field<short?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long> Subtract(this Field<short> left, short right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Int64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long> Subtract(this Field<short> left, Param<short> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Int64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long> Subtract(this Field<short> left, Field<short> right) =>
        Binary(left, right, SqlTypes.Int64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<short> left, short? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<short> left, Param<short?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<short> left, Field<short?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<short?> left, short right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<short?> left, Param<short> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<short?> left, Field<short> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<short?> left, short? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<short?> left, Param<short?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<short?> left, Field<short?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long> Multiply(this Field<short> left, short right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Int64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long> Multiply(this Field<short> left, Param<short> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Int64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long> Multiply(this Field<short> left, Field<short> right) =>
        Binary(left, right, SqlTypes.Int64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<short> left, short? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<short> left, Param<short?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<short> left, Field<short?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<short?> left, short right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<short?> left, Param<short> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<short?> left, Field<short> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<short?> left, short? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<short?> left, Param<short?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<short?> left, Field<short?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short> left, short right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short> left, Param<short> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short> left, Field<short> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short> left, short? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short> left, Param<short?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short> left, Field<short?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short?> left, short right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short?> left, Param<short> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short?> left, Field<short> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short?> left, short? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short?> left, Param<short?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<short?> left, Field<short?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short> left, short right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short> left, Param<short> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short> left, Field<short> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short> left, short? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short> left, Param<short?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short> left, Field<short?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short?> left, short right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short?> left, Param<short> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short?> left, Field<short> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short?> left, short? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short?> left, Param<short?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<short?> left, Field<short?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<long> Abs(this Field<short> value) =>
        Unary(value, SqlTypes.Int64, ArithmeticKind.Abs);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<long?> Abs(this Field<short?> value) =>
        Unary(value, SqlTypes.NullableInt64, ArithmeticKind.Abs);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<long> Negate(this Field<short> value) =>
        Unary(value, SqlTypes.Int64, ArithmeticKind.Negate);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<long?> Negate(this Field<short?> value) =>
        Unary(value, SqlTypes.NullableInt64, ArithmeticKind.Negate);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long> Add(this Field<int> left, int right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Int64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long> Add(this Field<int> left, Param<int> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Int64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long> Add(this Field<int> left, Field<int> right) =>
        Binary(left, right, SqlTypes.Int64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<int> left, int? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<int> left, Param<int?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<int> left, Field<int?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<int?> left, int right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<int?> left, Param<int> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<int?> left, Field<int> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<int?> left, int? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<int?> left, Param<int?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<int?> left, Field<int?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long> Subtract(this Field<int> left, int right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Int64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long> Subtract(this Field<int> left, Param<int> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Int64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long> Subtract(this Field<int> left, Field<int> right) =>
        Binary(left, right, SqlTypes.Int64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<int> left, int? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<int> left, Param<int?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<int> left, Field<int?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<int?> left, int right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<int?> left, Param<int> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<int?> left, Field<int> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<int?> left, int? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<int?> left, Param<int?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<int?> left, Field<int?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long> Multiply(this Field<int> left, int right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Int64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long> Multiply(this Field<int> left, Param<int> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Int64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long> Multiply(this Field<int> left, Field<int> right) =>
        Binary(left, right, SqlTypes.Int64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<int> left, int? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<int> left, Param<int?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<int> left, Field<int?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<int?> left, int right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<int?> left, Param<int> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<int?> left, Field<int> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<int?> left, int? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<int?> left, Param<int?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<int?> left, Field<int?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int> left, int right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int> left, Param<int> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int> left, Field<int> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int> left, int? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int> left, Param<int?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int> left, Field<int?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int?> left, int right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int?> left, Param<int> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int?> left, Field<int> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int?> left, int? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int?> left, Param<int?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<int?> left, Field<int?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int> left, int right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int> left, Param<int> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int> left, Field<int> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int> left, int? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int> left, Param<int?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int> left, Field<int?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int?> left, int right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int?> left, Param<int> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int?> left, Field<int> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int?> left, int? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int?> left, Param<int?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<int?> left, Field<int?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<long> Abs(this Field<int> value) =>
        Unary(value, SqlTypes.Int64, ArithmeticKind.Abs);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<long?> Abs(this Field<int?> value) =>
        Unary(value, SqlTypes.NullableInt64, ArithmeticKind.Abs);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<long> Negate(this Field<int> value) =>
        Unary(value, SqlTypes.Int64, ArithmeticKind.Negate);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<long?> Negate(this Field<int?> value) =>
        Unary(value, SqlTypes.NullableInt64, ArithmeticKind.Negate);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long> Add(this Field<long> left, long right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Int64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long> Add(this Field<long> left, Param<long> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Int64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long> Add(this Field<long> left, Field<long> right) =>
        Binary(left, right, SqlTypes.Int64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<long> left, long? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<long> left, Param<long?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<long> left, Field<long?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<long?> left, long right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<long?> left, Param<long> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<long?> left, Field<long> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<long?> left, long? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<long?> left, Param<long?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<long?> Add(this Field<long?> left, Field<long?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Add);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long> Subtract(this Field<long> left, long right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Int64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long> Subtract(this Field<long> left, Param<long> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Int64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long> Subtract(this Field<long> left, Field<long> right) =>
        Binary(left, right, SqlTypes.Int64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<long> left, long? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<long> left, Param<long?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<long> left, Field<long?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<long?> left, long right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<long?> left, Param<long> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<long?> left, Field<long> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<long?> left, long? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<long?> left, Param<long?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<long?> Subtract(this Field<long?> left, Field<long?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long> Multiply(this Field<long> left, long right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Int64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long> Multiply(this Field<long> left, Param<long> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Int64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long> Multiply(this Field<long> left, Field<long> right) =>
        Binary(left, right, SqlTypes.Int64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<long> left, long? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<long> left, Param<long?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<long> left, Field<long?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<long?> left, long right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<long?> left, Param<long> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<long?> left, Field<long> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<long?> left, long? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<long?> left, Param<long?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<long?> Multiply(this Field<long?> left, Field<long?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long> left, long right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long> left, Param<long> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long> left, Field<long> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long> left, long? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long> left, Param<long?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long> left, Field<long?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long?> left, long right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long?> left, Param<long> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long?> left, Field<long> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long?> left, long? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long?> left, Param<long?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL IntegerDivide after numeric promotion.</summary>
    public static Field<long?> IntegerDivide(this Field<long?> left, Field<long?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.IntegerDivide);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long> left, long right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long> left, Param<long> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long> left, Field<long> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long> left, long? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long> left, Param<long?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long> left, Field<long?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long?> left, long right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long?> left, Param<long> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long?> left, Field<long> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long?> left, long? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long?> left, Param<long?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Modulo after numeric promotion.</summary>
    public static Field<long?> Modulo(this Field<long?> left, Field<long?> right) =>
        Binary(left, right, SqlTypes.NullableInt64, ArithmeticKind.Modulo);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<long> Abs(this Field<long> value) =>
        Unary(value, SqlTypes.Int64, ArithmeticKind.Abs);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<long?> Abs(this Field<long?> value) =>
        Unary(value, SqlTypes.NullableInt64, ArithmeticKind.Abs);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<long> Negate(this Field<long> value) =>
        Unary(value, SqlTypes.Int64, ArithmeticKind.Negate);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<long?> Negate(this Field<long?> value) =>
        Unary(value, SqlTypes.NullableInt64, ArithmeticKind.Negate);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double> Add(this Field<float> left, float right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Float64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double> Add(this Field<float> left, Param<float> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Float64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double> Add(this Field<float> left, Field<float> right) =>
        Binary(left, right, SqlTypes.Float64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<float> left, float? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<float> left, Param<float?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<float> left, Field<float?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<float?> left, float right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<float?> left, Param<float> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<float?> left, Field<float> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<float?> left, float? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<float?> left, Param<float?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<float?> left, Field<float?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double> Subtract(this Field<float> left, float right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Float64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double> Subtract(this Field<float> left, Param<float> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Float64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double> Subtract(this Field<float> left, Field<float> right) =>
        Binary(left, right, SqlTypes.Float64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<float> left, float? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<float> left, Param<float?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<float> left, Field<float?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<float?> left, float right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<float?> left, Param<float> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<float?> left, Field<float> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<float?> left, float? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<float?> left, Param<float?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<float?> left, Field<float?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double> Multiply(this Field<float> left, float right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Float64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double> Multiply(this Field<float> left, Param<float> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Float64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double> Multiply(this Field<float> left, Field<float> right) =>
        Binary(left, right, SqlTypes.Float64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<float> left, float? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<float> left, Param<float?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<float> left, Field<float?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<float?> left, float right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<float?> left, Param<float> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<float?> left, Field<float> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<float?> left, float? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<float?> left, Param<float?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<float?> left, Field<float?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float> left, float right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float> left, Param<float> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float> left, Field<float> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float> left, float? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float> left, Param<float?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float> left, Field<float?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float?> left, float right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float?> left, Param<float> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float?> left, Field<float> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float?> left, float? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float?> left, Param<float?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<float?> left, Field<float?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<double> Abs(this Field<float> value) =>
        Unary(value, SqlTypes.Float64, ArithmeticKind.Abs);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<double?> Abs(this Field<float?> value) =>
        Unary(value, SqlTypes.NullableFloat64, ArithmeticKind.Abs);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<double> Negate(this Field<float> value) =>
        Unary(value, SqlTypes.Float64, ArithmeticKind.Negate);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<double?> Negate(this Field<float?> value) =>
        Unary(value, SqlTypes.NullableFloat64, ArithmeticKind.Negate);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double> Add(this Field<double> left, double right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Float64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double> Add(this Field<double> left, Param<double> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Float64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double> Add(this Field<double> left, Field<double> right) =>
        Binary(left, right, SqlTypes.Float64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<double> left, double? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<double> left, Param<double?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<double> left, Field<double?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<double?> left, double right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<double?> left, Param<double> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<double?> left, Field<double> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<double?> left, double? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<double?> left, Param<double?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<double?> Add(this Field<double?> left, Field<double?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Add);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double> Subtract(this Field<double> left, double right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Float64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double> Subtract(this Field<double> left, Param<double> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Float64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double> Subtract(this Field<double> left, Field<double> right) =>
        Binary(left, right, SqlTypes.Float64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<double> left, double? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<double> left, Param<double?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<double> left, Field<double?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<double?> left, double right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<double?> left, Param<double> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<double?> left, Field<double> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<double?> left, double? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<double?> left, Param<double?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<double?> Subtract(this Field<double?> left, Field<double?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double> Multiply(this Field<double> left, double right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Float64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double> Multiply(this Field<double> left, Param<double> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Float64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double> Multiply(this Field<double> left, Field<double> right) =>
        Binary(left, right, SqlTypes.Float64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<double> left, double? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<double> left, Param<double?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<double> left, Field<double?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<double?> left, double right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<double?> left, Param<double> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<double?> left, Field<double> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<double?> left, double? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<double?> left, Param<double?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<double?> Multiply(this Field<double?> left, Field<double?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double> left, double right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double> left, Param<double> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double> left, Field<double> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double> left, double? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double> left, Param<double?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double> left, Field<double?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double?> left, double right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double?> left, Param<double> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double?> left, Field<double> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double?> left, double? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double?> left, Param<double?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<double?> Divide(this Field<double?> left, Field<double?> right) =>
        Binary(left, right, SqlTypes.NullableFloat64, ArithmeticKind.Divide);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<double> Abs(this Field<double> value) =>
        Unary(value, SqlTypes.Float64, ArithmeticKind.Abs);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<double?> Abs(this Field<double?> value) =>
        Unary(value, SqlTypes.NullableFloat64, ArithmeticKind.Abs);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<double> Negate(this Field<double> value) =>
        Unary(value, SqlTypes.Float64, ArithmeticKind.Negate);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<double?> Negate(this Field<double?> value) =>
        Unary(value, SqlTypes.NullableFloat64, ArithmeticKind.Negate);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal> Add(this Field<decimal> left, decimal right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Decimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal> Add(this Field<decimal> left, Param<decimal> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Decimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal> Add(this Field<decimal> left, Field<decimal> right) =>
        Binary(left, right, SqlTypes.Decimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal?> Add(this Field<decimal> left, decimal? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableDecimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal?> Add(this Field<decimal> left, Param<decimal?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal?> Add(this Field<decimal> left, Field<decimal?> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal?> Add(this Field<decimal?> left, decimal right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableDecimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal?> Add(this Field<decimal?> left, Param<decimal> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal?> Add(this Field<decimal?> left, Field<decimal> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal?> Add(this Field<decimal?> left, decimal? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableDecimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal?> Add(this Field<decimal?> left, Param<decimal?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Add after numeric promotion.</summary>
    public static Field<decimal?> Add(this Field<decimal?> left, Field<decimal?> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Add);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal> Subtract(this Field<decimal> left, decimal right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Decimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal> Subtract(this Field<decimal> left, Param<decimal> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Decimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal> Subtract(this Field<decimal> left, Field<decimal> right) =>
        Binary(left, right, SqlTypes.Decimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal?> Subtract(this Field<decimal> left, decimal? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableDecimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal?> Subtract(this Field<decimal> left, Param<decimal?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal?> Subtract(this Field<decimal> left, Field<decimal?> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal?> Subtract(this Field<decimal?> left, decimal right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableDecimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal?> Subtract(this Field<decimal?> left, Param<decimal> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal?> Subtract(this Field<decimal?> left, Field<decimal> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal?> Subtract(this Field<decimal?> left, decimal? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableDecimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal?> Subtract(this Field<decimal?> left, Param<decimal?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Subtract after numeric promotion.</summary>
    public static Field<decimal?> Subtract(this Field<decimal?> left, Field<decimal?> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Subtract);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal> Multiply(this Field<decimal> left, decimal right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.Decimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal> Multiply(this Field<decimal> left, Param<decimal> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.Decimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal> Multiply(this Field<decimal> left, Field<decimal> right) =>
        Binary(left, right, SqlTypes.Decimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal?> Multiply(this Field<decimal> left, decimal? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableDecimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal?> Multiply(this Field<decimal> left, Param<decimal?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal?> Multiply(this Field<decimal> left, Field<decimal?> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal?> Multiply(this Field<decimal?> left, decimal right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableDecimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal?> Multiply(this Field<decimal?> left, Param<decimal> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal?> Multiply(this Field<decimal?> left, Field<decimal> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal?> Multiply(this Field<decimal?> left, decimal? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableDecimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal?> Multiply(this Field<decimal?> left, Param<decimal?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Multiply after numeric promotion.</summary>
    public static Field<decimal?> Multiply(this Field<decimal?> left, Field<decimal?> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Multiply);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal> left, decimal right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal> left, Param<decimal> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal> left, Field<decimal> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal> left, decimal? right) =>
        Binary(left, ExpressionOperand.Capture(right, SqlTypes.Nullable(left.Type)), SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal> left, Param<decimal?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal> left, Field<decimal?> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal?> left, decimal right) =>
        Binary(left, ExpressionOperand.Capture(right, ExpressionOperand.RequireValue(left.Type)), SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal?> left, Param<decimal> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal?> left, Field<decimal> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal?> left, decimal? right) =>
        Binary(left, ExpressionOperand.Capture(right, left.Type), SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal?> left, Param<decimal?> right) =>
        Binary(left, ExpressionOperand.Parameter(right), SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Divide after numeric promotion.</summary>
    public static Field<decimal?> Divide(this Field<decimal?> left, Field<decimal?> right) =>
        Binary(left, right, SqlTypes.NullableDecimal, ArithmeticKind.Divide);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<decimal> Abs(this Field<decimal> value) =>
        Unary(value, SqlTypes.Decimal, ArithmeticKind.Abs);

    /// <summary>Applies SQL Abs to a promoted operand.</summary>
    public static Field<decimal?> Abs(this Field<decimal?> value) =>
        Unary(value, SqlTypes.NullableDecimal, ArithmeticKind.Abs);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<decimal> Negate(this Field<decimal> value) =>
        Unary(value, SqlTypes.Decimal, ArithmeticKind.Negate);

    /// <summary>Applies SQL Negate to a promoted operand.</summary>
    public static Field<decimal?> Negate(this Field<decimal?> value) =>
        Unary(value, SqlTypes.NullableDecimal, ArithmeticKind.Negate);

    private static Field<TOut> Unary<T, TOut>(Field<T> value, SqlType<TOut> result, ArithmeticKind kind) =>
        new(result, SqlSemanticBuilder.PromotedArithmetic(kind, value.Node, value.TypeDescriptor, null, null,
            result.Descriptor), value.Captured);

    private static Field<TOut> Binary<TLeft, TRight, TOut>(Field<TLeft> left, Field<TRight> right,
        SqlType<TOut> result, ArithmeticKind kind) =>
        new(result, SqlSemanticBuilder.PromotedArithmetic(kind, left.Node, left.TypeDescriptor, right.Node,
            right.TypeDescriptor, result.Descriptor), ParameterValues.MergeCaptured(left.Captured, right.Captured));
}

internal static partial class SqlSemanticBuilder
{
    internal static ArithmeticNode PromotedArithmetic(ArithmeticKind kind, SqlNode left, SqlTypeDescriptor leftType,
        SqlNode? right, SqlTypeDescriptor? rightType, SqlTypeDescriptor result)
    {
        if (rightType is not null) RequireMatch(leftType, rightType, "Arithmetic.Right", allowNullablePair: true);
        var promoted = leftType.Id.Value switch
        {
            "int16" or "int32" or "int64" => "int64",
            "float32" or "float64" => "float64",
            "decimal" => "decimal",
            _ => throw UnsupportedType("Arithmetic.Left")
        };
        if (leftType.Facets.Domain is not null || result.Id.Value != promoted ||
            (kind is ArithmeticKind.IntegerDivide or ArithmeticKind.Modulo && promoted != "int64") ||
            (kind == ArithmeticKind.Divide && promoted == "int64"))
            throw UnsupportedType("Arithmetic.Type");
        SqlNode Promote(SqlNode node, SqlTypeDescriptor type)
        {
            if (promoted == "decimal") return node;
            bool nullable = type.Nullability != SqlNullability.NonNull;
            var descriptor = promoted == "int64"
                ? (nullable ? SqlTypes.NullableInt64.Descriptor : SqlTypes.Int64.Descriptor)
                : (nullable ? SqlTypes.NullableFloat64.Descriptor : SqlTypes.Float64.Descriptor);
            if (type.RuntimeClrType is null)
                descriptor = SqlTypeDescriptor.FromMetadata(descriptor.Id, descriptor.ClrIdentity, descriptor.Nullability, descriptor.Facets);
            return Cast(node, descriptor, null);
        }
        return Arithmetic(kind, Promote(left, leftType), right is null ? null : Promote(right, rightType!), result, null);
    }
}
