// SQL semantics reference: jOOQ 3.21.10, commit 3c58109e7ab69772de75e640852935ee7e284177.
// Independently implemented C# forms freeze raw arguments and preserve explicit SQL handles.
namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Constructs the SQL BinaryLength operation.</summary>
    public static Field<int> BinaryLength(byte[] value) =>
        ScalarFunctions.Create(FunctionId.BinaryLength, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryLength operation.</summary>
    public static Field<int> BinaryLength(Field<byte[]> value) =>
        ScalarFunctions.Create(FunctionId.BinaryLength, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL BinaryLength operation for nullable operands.</summary>
    public static Field<int?> BinaryLengthNullable(byte[]? value) =>
        ScalarFunctions.Create(FunctionId.BinaryLength, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryLength operation for nullable operands.</summary>
    public static Field<int?> BinaryLengthNullable(Field<byte[]?> value) =>
        ScalarFunctions.Create(FunctionId.BinaryLength, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL BinaryOctetLength operation.</summary>
    public static Field<int> BinaryOctetLength(byte[] value) =>
        ScalarFunctions.Create(FunctionId.BinaryOctetLength, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryOctetLength operation.</summary>
    public static Field<int> BinaryOctetLength(Field<byte[]> value) =>
        ScalarFunctions.Create(FunctionId.BinaryOctetLength, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL BinaryOctetLength operation for nullable operands.</summary>
    public static Field<int?> BinaryOctetLengthNullable(byte[]? value) =>
        ScalarFunctions.Create(FunctionId.BinaryOctetLength, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryOctetLength operation for nullable operands.</summary>
    public static Field<int?> BinaryOctetLengthNullable(Field<byte[]?> value) =>
        ScalarFunctions.Create(FunctionId.BinaryOctetLength, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL BinaryBitLength operation.</summary>
    public static Field<int> BinaryBitLength(byte[] value) =>
        ScalarFunctions.Create(FunctionId.BinaryBitLength, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryBitLength operation.</summary>
    public static Field<int> BinaryBitLength(Field<byte[]> value) =>
        ScalarFunctions.Create(FunctionId.BinaryBitLength, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL BinaryBitLength operation for nullable operands.</summary>
    public static Field<int?> BinaryBitLengthNullable(byte[]? value) =>
        ScalarFunctions.Create(FunctionId.BinaryBitLength, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryBitLength operation for nullable operands.</summary>
    public static Field<int?> BinaryBitLengthNullable(Field<byte[]?> value) =>
        ScalarFunctions.Create(FunctionId.BinaryBitLength, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(byte[] bytes, int start) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            ExpressionOperand.Capture(bytes, SqlTypes.Binary), ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(Field<byte[]> bytes, int start) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            bytes, ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(byte[] bytes, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            ExpressionOperand.Capture(bytes, SqlTypes.Binary), start);

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(Field<byte[]> bytes, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            bytes, start);

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(byte[]? bytes, int? start) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(bytes, SqlTypes.NullableBinary), ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(Field<byte[]?> bytes, int? start) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            bytes, ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(byte[]? bytes, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(bytes, SqlTypes.NullableBinary), start);

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(Field<byte[]?> bytes, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            bytes, start);

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(byte[] bytes, int start, int length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            ExpressionOperand.Capture(bytes, SqlTypes.Binary), ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(Field<byte[]> bytes, int start, int length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            bytes, ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(byte[] bytes, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            ExpressionOperand.Capture(bytes, SqlTypes.Binary), start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(Field<byte[]> bytes, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            bytes, start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(byte[] bytes, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            ExpressionOperand.Capture(bytes, SqlTypes.Binary), ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(Field<byte[]> bytes, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            bytes, ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(byte[] bytes, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            ExpressionOperand.Capture(bytes, SqlTypes.Binary), start, length);

    /// <summary>Constructs the SQL BinarySubstring operation.</summary>
    public static Field<byte[]> BinarySubstring(Field<byte[]> bytes, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.Binary,
            bytes, start, length);

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(byte[]? bytes, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(bytes, SqlTypes.NullableBinary), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(Field<byte[]?> bytes, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            bytes, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(byte[]? bytes, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(bytes, SqlTypes.NullableBinary), start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(Field<byte[]?> bytes, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            bytes, start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(byte[]? bytes, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(bytes, SqlTypes.NullableBinary), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(Field<byte[]?> bytes, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            bytes, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(byte[]? bytes, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(bytes, SqlTypes.NullableBinary), start, length);

    /// <summary>Constructs the SQL BinarySubstring operation for nullable operands.</summary>
    public static Field<byte[]?> BinarySubstringNullable(Field<byte[]?> bytes, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinarySubstring, SqlTypes.NullableBinary,
            bytes, start, length);

    /// <summary>Constructs the SQL BinaryConcat operation.</summary>
    public static Field<byte[]> BinaryConcat(byte[] left, byte[] right) =>
        ScalarFunctions.Create(FunctionId.BinaryConcat, SqlTypes.Binary,
            ExpressionOperand.Capture(left, SqlTypes.Binary), ExpressionOperand.Capture(right, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryConcat operation.</summary>
    public static Field<byte[]> BinaryConcat(Field<byte[]> left, byte[] right) =>
        ScalarFunctions.Create(FunctionId.BinaryConcat, SqlTypes.Binary,
            left, ExpressionOperand.Capture(right, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryConcat operation.</summary>
    public static Field<byte[]> BinaryConcat(byte[] left, Field<byte[]> right) =>
        ScalarFunctions.Create(FunctionId.BinaryConcat, SqlTypes.Binary,
            ExpressionOperand.Capture(left, SqlTypes.Binary), right);

    /// <summary>Constructs the SQL BinaryConcat operation.</summary>
    public static Field<byte[]> BinaryConcat(Field<byte[]> left, Field<byte[]> right) =>
        ScalarFunctions.Create(FunctionId.BinaryConcat, SqlTypes.Binary,
            left, right);

    /// <summary>Constructs the SQL BinaryConcat operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryConcatNullable(byte[]? left, byte[]? right) =>
        ScalarFunctions.Create(FunctionId.BinaryConcat, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(left, SqlTypes.NullableBinary), ExpressionOperand.Capture(right, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryConcat operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryConcatNullable(Field<byte[]?> left, byte[]? right) =>
        ScalarFunctions.Create(FunctionId.BinaryConcat, SqlTypes.NullableBinary,
            left, ExpressionOperand.Capture(right, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryConcat operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryConcatNullable(byte[]? left, Field<byte[]?> right) =>
        ScalarFunctions.Create(FunctionId.BinaryConcat, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(left, SqlTypes.NullableBinary), right);

    /// <summary>Constructs the SQL BinaryConcat operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryConcatNullable(Field<byte[]?> left, Field<byte[]?> right) =>
        ScalarFunctions.Create(FunctionId.BinaryConcat, SqlTypes.NullableBinary,
            left, right);

    /// <summary>Constructs the SQL BinaryMd5 operation.</summary>
    public static Field<byte[]> BinaryMd5(byte[] value) =>
        ScalarFunctions.Create(FunctionId.BinaryMd5, SqlTypes.Binary,
            ExpressionOperand.Capture(value, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryMd5 operation.</summary>
    public static Field<byte[]> BinaryMd5(Field<byte[]> value) =>
        ScalarFunctions.Create(FunctionId.BinaryMd5, SqlTypes.Binary,
            value);

    /// <summary>Constructs the SQL BinaryMd5 operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryMd5Nullable(byte[]? value) =>
        ScalarFunctions.Create(FunctionId.BinaryMd5, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(value, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryMd5 operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryMd5Nullable(Field<byte[]?> value) =>
        ScalarFunctions.Create(FunctionId.BinaryMd5, SqlTypes.NullableBinary,
            value);
}
