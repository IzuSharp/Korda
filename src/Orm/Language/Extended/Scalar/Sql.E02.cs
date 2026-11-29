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

    /// <summary>Constructs the SQL BitNand operation.</summary>
    public static Field<int> BitNand(int value, int other) =>
        ScalarFunctions.Create(FunctionId.BitNand, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), ExpressionOperand.Capture(other, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitNand operation.</summary>
    public static Field<int> BitNand(Field<int> value, int other) =>
        ScalarFunctions.Create(FunctionId.BitNand, SqlTypes.Int32,
            value, ExpressionOperand.Capture(other, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitNand operation.</summary>
    public static Field<int> BitNand(int value, Field<int> other) =>
        ScalarFunctions.Create(FunctionId.BitNand, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), other);

    /// <summary>Constructs the SQL BitNand operation.</summary>
    public static Field<int> BitNand(Field<int> value, Field<int> other) =>
        ScalarFunctions.Create(FunctionId.BitNand, SqlTypes.Int32,
            value, other);

    /// <summary>Constructs the SQL BitNand operation for nullable operands.</summary>
    public static Field<int?> BitNandNullable(int? value, int? other) =>
        ScalarFunctions.Create(FunctionId.BitNand, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), ExpressionOperand.Capture(other, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitNand operation for nullable operands.</summary>
    public static Field<int?> BitNandNullable(Field<int?> value, int? other) =>
        ScalarFunctions.Create(FunctionId.BitNand, SqlTypes.NullableInt32,
            value, ExpressionOperand.Capture(other, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitNand operation for nullable operands.</summary>
    public static Field<int?> BitNandNullable(int? value, Field<int?> other) =>
        ScalarFunctions.Create(FunctionId.BitNand, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), other);

    /// <summary>Constructs the SQL BitNand operation for nullable operands.</summary>
    public static Field<int?> BitNandNullable(Field<int?> value, Field<int?> other) =>
        ScalarFunctions.Create(FunctionId.BitNand, SqlTypes.NullableInt32,
            value, other);

    /// <summary>Constructs the SQL BitNor operation.</summary>
    public static Field<int> BitNor(int value, int other) =>
        ScalarFunctions.Create(FunctionId.BitNor, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), ExpressionOperand.Capture(other, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitNor operation.</summary>
    public static Field<int> BitNor(Field<int> value, int other) =>
        ScalarFunctions.Create(FunctionId.BitNor, SqlTypes.Int32,
            value, ExpressionOperand.Capture(other, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitNor operation.</summary>
    public static Field<int> BitNor(int value, Field<int> other) =>
        ScalarFunctions.Create(FunctionId.BitNor, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), other);

    /// <summary>Constructs the SQL BitNor operation.</summary>
    public static Field<int> BitNor(Field<int> value, Field<int> other) =>
        ScalarFunctions.Create(FunctionId.BitNor, SqlTypes.Int32,
            value, other);

    /// <summary>Constructs the SQL BitNor operation for nullable operands.</summary>
    public static Field<int?> BitNorNullable(int? value, int? other) =>
        ScalarFunctions.Create(FunctionId.BitNor, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), ExpressionOperand.Capture(other, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitNor operation for nullable operands.</summary>
    public static Field<int?> BitNorNullable(Field<int?> value, int? other) =>
        ScalarFunctions.Create(FunctionId.BitNor, SqlTypes.NullableInt32,
            value, ExpressionOperand.Capture(other, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitNor operation for nullable operands.</summary>
    public static Field<int?> BitNorNullable(int? value, Field<int?> other) =>
        ScalarFunctions.Create(FunctionId.BitNor, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), other);

    /// <summary>Constructs the SQL BitNor operation for nullable operands.</summary>
    public static Field<int?> BitNorNullable(Field<int?> value, Field<int?> other) =>
        ScalarFunctions.Create(FunctionId.BitNor, SqlTypes.NullableInt32,
            value, other);

    /// <summary>Constructs the SQL BitXNor operation.</summary>
    public static Field<int> BitXNor(int value, int other) =>
        ScalarFunctions.Create(FunctionId.BitXNor, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), ExpressionOperand.Capture(other, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitXNor operation.</summary>
    public static Field<int> BitXNor(Field<int> value, int other) =>
        ScalarFunctions.Create(FunctionId.BitXNor, SqlTypes.Int32,
            value, ExpressionOperand.Capture(other, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitXNor operation.</summary>
    public static Field<int> BitXNor(int value, Field<int> other) =>
        ScalarFunctions.Create(FunctionId.BitXNor, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), other);

    /// <summary>Constructs the SQL BitXNor operation.</summary>
    public static Field<int> BitXNor(Field<int> value, Field<int> other) =>
        ScalarFunctions.Create(FunctionId.BitXNor, SqlTypes.Int32,
            value, other);

    /// <summary>Constructs the SQL BitXNor operation for nullable operands.</summary>
    public static Field<int?> BitXNorNullable(int? value, int? other) =>
        ScalarFunctions.Create(FunctionId.BitXNor, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), ExpressionOperand.Capture(other, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitXNor operation for nullable operands.</summary>
    public static Field<int?> BitXNorNullable(Field<int?> value, int? other) =>
        ScalarFunctions.Create(FunctionId.BitXNor, SqlTypes.NullableInt32,
            value, ExpressionOperand.Capture(other, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitXNor operation for nullable operands.</summary>
    public static Field<int?> BitXNorNullable(int? value, Field<int?> other) =>
        ScalarFunctions.Create(FunctionId.BitXNor, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), other);

    /// <summary>Constructs the SQL BitXNor operation for nullable operands.</summary>
    public static Field<int?> BitXNorNullable(Field<int?> value, Field<int?> other) =>
        ScalarFunctions.Create(FunctionId.BitXNor, SqlTypes.NullableInt32,
            value, other);

    /// <summary>Constructs the SQL BitGet operation.</summary>
    public static Field<int> BitGet(int value, int bit) =>
        ScalarFunctions.Create(FunctionId.BitGet, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), ScalarFunctions.ShiftCount(bit));

    /// <summary>Constructs the SQL BitGet operation.</summary>
    public static Field<int> BitGet(Field<int> value, int bit) =>
        ScalarFunctions.Create(FunctionId.BitGet, SqlTypes.Int32,
            value, ScalarFunctions.ShiftCount(bit));

    /// <summary>Constructs the SQL BitGet operation.</summary>
    public static Field<int> BitGet(int value, Field<int> bit) =>
        ScalarFunctions.Create(FunctionId.BitGet, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), bit);

    /// <summary>Constructs the SQL BitGet operation.</summary>
    public static Field<int> BitGet(Field<int> value, Field<int> bit) =>
        ScalarFunctions.Create(FunctionId.BitGet, SqlTypes.Int32,
            value, bit);

    /// <summary>Constructs the SQL BitGet operation for nullable operands.</summary>
    public static Field<int?> BitGetNullable(int? value, int? bit) =>
        ScalarFunctions.Create(FunctionId.BitGet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), ScalarFunctions.ShiftCount(bit));

    /// <summary>Constructs the SQL BitGet operation for nullable operands.</summary>
    public static Field<int?> BitGetNullable(Field<int?> value, int? bit) =>
        ScalarFunctions.Create(FunctionId.BitGet, SqlTypes.NullableInt32,
            value, ScalarFunctions.ShiftCount(bit));

    /// <summary>Constructs the SQL BitGet operation for nullable operands.</summary>
    public static Field<int?> BitGetNullable(int? value, Field<int?> bit) =>
        ScalarFunctions.Create(FunctionId.BitGet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), bit);

    /// <summary>Constructs the SQL BitGet operation for nullable operands.</summary>
    public static Field<int?> BitGetNullable(Field<int?> value, Field<int?> bit) =>
        ScalarFunctions.Create(FunctionId.BitGet, SqlTypes.NullableInt32,
            value, bit);

    /// <summary>Constructs the SQL BitCount operation.</summary>
    public static Field<int> BitCount(int value) =>
        ScalarFunctions.Create(FunctionId.BitCount, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitCount operation.</summary>
    public static Field<int> BitCount(Field<int> value) =>
        ScalarFunctions.Create(FunctionId.BitCount, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL BitCount operation for nullable operands.</summary>
    public static Field<int?> BitCountNullable(int? value) =>
        ScalarFunctions.Create(FunctionId.BitCount, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitCount operation for nullable operands.</summary>
    public static Field<int?> BitCountNullable(Field<int?> value) =>
        ScalarFunctions.Create(FunctionId.BitCount, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(int value, int bit) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), ScalarFunctions.ShiftCount(bit));

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(Field<int> value, int bit) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, ScalarFunctions.ShiftCount(bit));

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(int value, Field<int> bit) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), bit);

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(Field<int> value, Field<int> bit) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, bit);

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(int? value, int? bit) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), ScalarFunctions.ShiftCount(bit));

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(Field<int?> value, int? bit) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, ScalarFunctions.ShiftCount(bit));

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(int? value, Field<int?> bit) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), bit);

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(Field<int?> value, Field<int?> bit) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, bit);

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(int value, int bit, int newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), ScalarFunctions.ShiftCount(bit), ExpressionOperand.Capture(newValue, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(Field<int> value, int bit, int newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, ScalarFunctions.ShiftCount(bit), ExpressionOperand.Capture(newValue, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(int value, Field<int> bit, int newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), bit, ExpressionOperand.Capture(newValue, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(Field<int> value, Field<int> bit, int newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, bit, ExpressionOperand.Capture(newValue, SqlTypes.Int32));

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(int value, int bit, Field<int> newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), ScalarFunctions.ShiftCount(bit), newValue);

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(Field<int> value, int bit, Field<int> newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, ScalarFunctions.ShiftCount(bit), newValue);

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(int value, Field<int> bit, Field<int> newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Int32), bit, newValue);

    /// <summary>Constructs the SQL BitSet operation.</summary>
    public static Field<int?> BitSet(Field<int> value, Field<int> bit, Field<int> newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, bit, newValue);

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(int? value, int? bit, int? newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), ScalarFunctions.ShiftCount(bit), ExpressionOperand.Capture(newValue, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(Field<int?> value, int? bit, int? newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, ScalarFunctions.ShiftCount(bit), ExpressionOperand.Capture(newValue, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(int? value, Field<int?> bit, int? newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), bit, ExpressionOperand.Capture(newValue, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(Field<int?> value, Field<int?> bit, int? newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, bit, ExpressionOperand.Capture(newValue, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(int? value, int? bit, Field<int?> newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), ScalarFunctions.ShiftCount(bit), newValue);

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(Field<int?> value, int? bit, Field<int?> newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, ScalarFunctions.ShiftCount(bit), newValue);

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(int? value, Field<int?> bit, Field<int?> newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableInt32), bit, newValue);

    /// <summary>Constructs the SQL BitSet operation for nullable operands.</summary>
    public static Field<int?> BitSetNullable(Field<int?> value, Field<int?> bit, Field<int?> newValue) =>
        ScalarFunctions.Create(FunctionId.BitSet, SqlTypes.NullableInt32,
            value, bit, newValue);
}
