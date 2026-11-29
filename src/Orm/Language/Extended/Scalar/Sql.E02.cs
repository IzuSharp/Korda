// SQL semantics reference: jOOQ 3.21.10, commit 3c58109e7ab69772de75e640852935ee7e284177.
// Independently implemented C# forms freeze raw arguments and preserve explicit SQL handles.
namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Constructs the SQL BitAnd operation.</summary>
    public static Field<int> BitAnd(int left, int right) =>
        ScalarFunctions.Create(FunctionId.BitAnd, SqlTypes.Int32,
            ExpressionOperand.Capture(left, SqlTypes.Int32), ExpressionOperand.Capture(right, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitAnd operation.</summary>
    public static Field<int> BitAnd(Field<int> left, int right) =>
        ScalarFunctions.Create(FunctionId.BitAnd, SqlTypes.Int32,
            left, ExpressionOperand.Capture(right, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitAnd operation.</summary>
    public static Field<int> BitAnd(int left, Field<int> right) =>
        ScalarFunctions.Create(FunctionId.BitAnd, SqlTypes.Int32,
            ExpressionOperand.Capture(left, SqlTypes.Int32), right);

    /// <summary>Constructs the SQL BitAnd operation.</summary>
    public static Field<int> BitAnd(Field<int> left, Field<int> right) =>
        ScalarFunctions.Create(FunctionId.BitAnd, SqlTypes.Int32,
            left, right);

    /// <summary>Constructs the SQL BitAnd operation for nullable operands.</summary>
    public static Field<int?> BitAndNullable(int? left, int? right) =>
        ScalarFunctions.Create(FunctionId.BitAnd, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(left, SqlTypes.NullableInt32), ExpressionOperand.Capture(right, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitAnd operation for nullable operands.</summary>
    public static Field<int?> BitAndNullable(Field<int?> left, int? right) =>
        ScalarFunctions.Create(FunctionId.BitAnd, SqlTypes.NullableInt32,
            left, ExpressionOperand.Capture(right, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitAnd operation for nullable operands.</summary>
    public static Field<int?> BitAndNullable(int? left, Field<int?> right) =>
        ScalarFunctions.Create(FunctionId.BitAnd, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(left, SqlTypes.NullableInt32), right);

    /// <summary>Constructs the SQL BitAnd operation for nullable operands.</summary>
    public static Field<int?> BitAndNullable(Field<int?> left, Field<int?> right) =>
        ScalarFunctions.Create(FunctionId.BitAnd, SqlTypes.NullableInt32,
            left, right);

    /// <summary>Constructs the SQL BitOr operation.</summary>
    public static Field<int> BitOr(int left, int right) =>
        ScalarFunctions.Create(FunctionId.BitOr, SqlTypes.Int32,
            ExpressionOperand.Capture(left, SqlTypes.Int32), ExpressionOperand.Capture(right, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitOr operation.</summary>
    public static Field<int> BitOr(Field<int> left, int right) =>
        ScalarFunctions.Create(FunctionId.BitOr, SqlTypes.Int32,
            left, ExpressionOperand.Capture(right, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitOr operation.</summary>
    public static Field<int> BitOr(int left, Field<int> right) =>
        ScalarFunctions.Create(FunctionId.BitOr, SqlTypes.Int32,
            ExpressionOperand.Capture(left, SqlTypes.Int32), right);

    /// <summary>Constructs the SQL BitOr operation.</summary>
    public static Field<int> BitOr(Field<int> left, Field<int> right) =>
        ScalarFunctions.Create(FunctionId.BitOr, SqlTypes.Int32,
            left, right);

    /// <summary>Constructs the SQL BitOr operation for nullable operands.</summary>
    public static Field<int?> BitOrNullable(int? left, int? right) =>
        ScalarFunctions.Create(FunctionId.BitOr, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(left, SqlTypes.NullableInt32), ExpressionOperand.Capture(right, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitOr operation for nullable operands.</summary>
    public static Field<int?> BitOrNullable(Field<int?> left, int? right) =>
        ScalarFunctions.Create(FunctionId.BitOr, SqlTypes.NullableInt32,
            left, ExpressionOperand.Capture(right, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitOr operation for nullable operands.</summary>
    public static Field<int?> BitOrNullable(int? left, Field<int?> right) =>
        ScalarFunctions.Create(FunctionId.BitOr, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(left, SqlTypes.NullableInt32), right);

    /// <summary>Constructs the SQL BitOr operation for nullable operands.</summary>
    public static Field<int?> BitOrNullable(Field<int?> left, Field<int?> right) =>
        ScalarFunctions.Create(FunctionId.BitOr, SqlTypes.NullableInt32,
            left, right);

    /// <summary>Constructs the SQL BitXor operation.</summary>
    public static Field<int> BitXor(int left, int right) =>
        ScalarFunctions.Create(FunctionId.BitXor, SqlTypes.Int32,
            ExpressionOperand.Capture(left, SqlTypes.Int32), ExpressionOperand.Capture(right, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitXor operation.</summary>
    public static Field<int> BitXor(Field<int> left, int right) =>
        ScalarFunctions.Create(FunctionId.BitXor, SqlTypes.Int32,
            left, ExpressionOperand.Capture(right, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitXor operation.</summary>
    public static Field<int> BitXor(int left, Field<int> right) =>
        ScalarFunctions.Create(FunctionId.BitXor, SqlTypes.Int32,
            ExpressionOperand.Capture(left, SqlTypes.Int32), right);

    /// <summary>Constructs the SQL BitXor operation.</summary>
    public static Field<int> BitXor(Field<int> left, Field<int> right) =>
        ScalarFunctions.Create(FunctionId.BitXor, SqlTypes.Int32,
            left, right);

    /// <summary>Constructs the SQL BitXor operation for nullable operands.</summary>
    public static Field<int?> BitXorNullable(int? left, int? right) =>
        ScalarFunctions.Create(FunctionId.BitXor, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(left, SqlTypes.NullableInt32), ExpressionOperand.Capture(right, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitXor operation for nullable operands.</summary>
    public static Field<int?> BitXorNullable(Field<int?> left, int? right) =>
        ScalarFunctions.Create(FunctionId.BitXor, SqlTypes.NullableInt32,
            left, ExpressionOperand.Capture(right, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitXor operation for nullable operands.</summary>
    public static Field<int?> BitXorNullable(int? left, Field<int?> right) =>
        ScalarFunctions.Create(FunctionId.BitXor, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(left, SqlTypes.NullableInt32), right);

    /// <summary>Constructs the SQL BitXor operation for nullable operands.</summary>
    public static Field<int?> BitXorNullable(Field<int?> left, Field<int?> right) =>
        ScalarFunctions.Create(FunctionId.BitXor, SqlTypes.NullableInt32,
            left, right);

    /// <summary>Constructs the SQL BitNot operation.</summary>
    public static Field<int> BitNot(int value) =>
        ScalarFunctions.Create(FunctionId.BitNot, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitNot operation.</summary>
    public static Field<int> BitNot(Field<int> value) =>
        ScalarFunctions.Create(FunctionId.BitNot, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL BitNot operation for nullable operands.</summary>
    public static Field<int?> BitNotNullable(int? value) =>
        ScalarFunctions.Create(FunctionId.BitNot, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitNot operation for nullable operands.</summary>
    public static Field<int?> BitNotNullable(Field<int?> value) =>
        ScalarFunctions.Create(FunctionId.BitNot, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Shl operation.</summary>
    public static Field<int> Shl(int value, int count) =>
        ScalarFunctions.Create(FunctionId.Shl, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), ScalarFunctions.ShiftCount(count));

    /// <summary>Constructs the SQL Shl operation.</summary>
    public static Field<int> Shl(Field<int> value, int count) =>
        ScalarFunctions.Create(FunctionId.Shl, SqlTypes.Int32,
            value, ScalarFunctions.ShiftCount(count));

    /// <summary>Constructs the SQL Shl operation.</summary>
    public static Field<int> Shl(int value, Field<int> count) =>
        ScalarFunctions.Create(FunctionId.Shl, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), count);

    /// <summary>Constructs the SQL Shl operation.</summary>
    public static Field<int> Shl(Field<int> value, Field<int> count) =>
        ScalarFunctions.Create(FunctionId.Shl, SqlTypes.Int32,
            value, count);

    /// <summary>Constructs the SQL Shl operation for nullable operands.</summary>
    public static Field<int?> ShlNullable(int? value, int? count) =>
        ScalarFunctions.Create(FunctionId.Shl, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), ScalarFunctions.ShiftCount(count));

    /// <summary>Constructs the SQL Shl operation for nullable operands.</summary>
    public static Field<int?> ShlNullable(Field<int?> value, int? count) =>
        ScalarFunctions.Create(FunctionId.Shl, SqlTypes.NullableInt32,
            value, ScalarFunctions.ShiftCount(count));

    /// <summary>Constructs the SQL Shl operation for nullable operands.</summary>
    public static Field<int?> ShlNullable(int? value, Field<int?> count) =>
        ScalarFunctions.Create(FunctionId.Shl, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), count);

    /// <summary>Constructs the SQL Shl operation for nullable operands.</summary>
    public static Field<int?> ShlNullable(Field<int?> value, Field<int?> count) =>
        ScalarFunctions.Create(FunctionId.Shl, SqlTypes.NullableInt32,
            value, count);

    /// <summary>Constructs the SQL Shr operation.</summary>
    public static Field<int> Shr(int value, int count) =>
        ScalarFunctions.Create(FunctionId.Shr, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), ScalarFunctions.ShiftCount(count));

    /// <summary>Constructs the SQL Shr operation.</summary>
    public static Field<int> Shr(Field<int> value, int count) =>
        ScalarFunctions.Create(FunctionId.Shr, SqlTypes.Int32,
            value, ScalarFunctions.ShiftCount(count));

    /// <summary>Constructs the SQL Shr operation.</summary>
    public static Field<int> Shr(int value, Field<int> count) =>
        ScalarFunctions.Create(FunctionId.Shr, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), count);

    /// <summary>Constructs the SQL Shr operation.</summary>
    public static Field<int> Shr(Field<int> value, Field<int> count) =>
        ScalarFunctions.Create(FunctionId.Shr, SqlTypes.Int32,
            value, count);

    /// <summary>Constructs the SQL Shr operation for nullable operands.</summary>
    public static Field<int?> ShrNullable(int? value, int? count) =>
        ScalarFunctions.Create(FunctionId.Shr, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), ScalarFunctions.ShiftCount(count));

    /// <summary>Constructs the SQL Shr operation for nullable operands.</summary>
    public static Field<int?> ShrNullable(Field<int?> value, int? count) =>
        ScalarFunctions.Create(FunctionId.Shr, SqlTypes.NullableInt32,
            value, ScalarFunctions.ShiftCount(count));

    /// <summary>Constructs the SQL Shr operation for nullable operands.</summary>
    public static Field<int?> ShrNullable(int? value, Field<int?> count) =>
        ScalarFunctions.Create(FunctionId.Shr, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), count);

    /// <summary>Constructs the SQL Shr operation for nullable operands.</summary>
    public static Field<int?> ShrNullable(Field<int?> value, Field<int?> count) =>
        ScalarFunctions.Create(FunctionId.Shr, SqlTypes.NullableInt32,
            value, count);
}
