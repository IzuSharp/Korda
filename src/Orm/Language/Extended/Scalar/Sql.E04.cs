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

    /// <summary>Constructs the SQL BinaryLtrim operation.</summary>
    public static Field<byte[]> BinaryLtrim(byte[] value, byte[] characters) =>
        ScalarFunctions.Create(FunctionId.BinaryLtrim, SqlTypes.Binary,
            ExpressionOperand.Capture(value, SqlTypes.Binary), ExpressionOperand.Capture(characters, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryLtrim operation.</summary>
    public static Field<byte[]> BinaryLtrim(Field<byte[]> value, byte[] characters) =>
        ScalarFunctions.Create(FunctionId.BinaryLtrim, SqlTypes.Binary,
            value, ExpressionOperand.Capture(characters, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryLtrim operation.</summary>
    public static Field<byte[]> BinaryLtrim(byte[] value, Field<byte[]> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryLtrim, SqlTypes.Binary,
            ExpressionOperand.Capture(value, SqlTypes.Binary), characters);

    /// <summary>Constructs the SQL BinaryLtrim operation.</summary>
    public static Field<byte[]> BinaryLtrim(Field<byte[]> value, Field<byte[]> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryLtrim, SqlTypes.Binary,
            value, characters);

    /// <summary>Constructs the SQL BinaryLtrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryLtrimNullable(byte[]? value, byte[]? characters) =>
        ScalarFunctions.Create(FunctionId.BinaryLtrim, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(value, SqlTypes.NullableBinary), ExpressionOperand.Capture(characters, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryLtrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryLtrimNullable(Field<byte[]?> value, byte[]? characters) =>
        ScalarFunctions.Create(FunctionId.BinaryLtrim, SqlTypes.NullableBinary,
            value, ExpressionOperand.Capture(characters, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryLtrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryLtrimNullable(byte[]? value, Field<byte[]?> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryLtrim, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(value, SqlTypes.NullableBinary), characters);

    /// <summary>Constructs the SQL BinaryLtrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryLtrimNullable(Field<byte[]?> value, Field<byte[]?> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryLtrim, SqlTypes.NullableBinary,
            value, characters);

    /// <summary>Constructs the SQL BinaryRtrim operation.</summary>
    public static Field<byte[]> BinaryRtrim(byte[] value, byte[] characters) =>
        ScalarFunctions.Create(FunctionId.BinaryRtrim, SqlTypes.Binary,
            ExpressionOperand.Capture(value, SqlTypes.Binary), ExpressionOperand.Capture(characters, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryRtrim operation.</summary>
    public static Field<byte[]> BinaryRtrim(Field<byte[]> value, byte[] characters) =>
        ScalarFunctions.Create(FunctionId.BinaryRtrim, SqlTypes.Binary,
            value, ExpressionOperand.Capture(characters, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryRtrim operation.</summary>
    public static Field<byte[]> BinaryRtrim(byte[] value, Field<byte[]> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryRtrim, SqlTypes.Binary,
            ExpressionOperand.Capture(value, SqlTypes.Binary), characters);

    /// <summary>Constructs the SQL BinaryRtrim operation.</summary>
    public static Field<byte[]> BinaryRtrim(Field<byte[]> value, Field<byte[]> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryRtrim, SqlTypes.Binary,
            value, characters);

    /// <summary>Constructs the SQL BinaryRtrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryRtrimNullable(byte[]? value, byte[]? characters) =>
        ScalarFunctions.Create(FunctionId.BinaryRtrim, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(value, SqlTypes.NullableBinary), ExpressionOperand.Capture(characters, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryRtrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryRtrimNullable(Field<byte[]?> value, byte[]? characters) =>
        ScalarFunctions.Create(FunctionId.BinaryRtrim, SqlTypes.NullableBinary,
            value, ExpressionOperand.Capture(characters, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryRtrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryRtrimNullable(byte[]? value, Field<byte[]?> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryRtrim, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(value, SqlTypes.NullableBinary), characters);

    /// <summary>Constructs the SQL BinaryRtrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryRtrimNullable(Field<byte[]?> value, Field<byte[]?> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryRtrim, SqlTypes.NullableBinary,
            value, characters);

    /// <summary>Constructs the SQL BinaryTrim operation.</summary>
    public static Field<byte[]> BinaryTrim(byte[] value, byte[] characters) =>
        ScalarFunctions.Create(FunctionId.BinaryTrim, SqlTypes.Binary,
            ExpressionOperand.Capture(value, SqlTypes.Binary), ExpressionOperand.Capture(characters, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryTrim operation.</summary>
    public static Field<byte[]> BinaryTrim(Field<byte[]> value, byte[] characters) =>
        ScalarFunctions.Create(FunctionId.BinaryTrim, SqlTypes.Binary,
            value, ExpressionOperand.Capture(characters, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryTrim operation.</summary>
    public static Field<byte[]> BinaryTrim(byte[] value, Field<byte[]> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryTrim, SqlTypes.Binary,
            ExpressionOperand.Capture(value, SqlTypes.Binary), characters);

    /// <summary>Constructs the SQL BinaryTrim operation.</summary>
    public static Field<byte[]> BinaryTrim(Field<byte[]> value, Field<byte[]> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryTrim, SqlTypes.Binary,
            value, characters);

    /// <summary>Constructs the SQL BinaryTrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryTrimNullable(byte[]? value, byte[]? characters) =>
        ScalarFunctions.Create(FunctionId.BinaryTrim, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(value, SqlTypes.NullableBinary), ExpressionOperand.Capture(characters, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryTrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryTrimNullable(Field<byte[]?> value, byte[]? characters) =>
        ScalarFunctions.Create(FunctionId.BinaryTrim, SqlTypes.NullableBinary,
            value, ExpressionOperand.Capture(characters, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryTrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryTrimNullable(byte[]? value, Field<byte[]?> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryTrim, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(value, SqlTypes.NullableBinary), characters);

    /// <summary>Constructs the SQL BinaryTrim operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryTrimNullable(Field<byte[]?> value, Field<byte[]?> characters) =>
        ScalarFunctions.Create(FunctionId.BinaryTrim, SqlTypes.NullableBinary,
            value, characters);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, byte[] replacement, int start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), ExpressionOperand.Capture(replacement, SqlTypes.Binary), ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, byte[] replacement, int start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Binary), ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, Field<byte[]> replacement, int start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), replacement, ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, Field<byte[]> replacement, int start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, byte[] replacement, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), ExpressionOperand.Capture(replacement, SqlTypes.Binary), start);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, byte[] replacement, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Binary), start);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, Field<byte[]> replacement, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), replacement, start);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, Field<byte[]> replacement, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, replacement, start);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, byte[]? replacement, int? start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, byte[]? replacement, int? start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, Field<byte[]?> replacement, int? start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, Field<byte[]?> replacement, int? start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, byte[]? replacement, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), start);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, byte[]? replacement, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), start);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, Field<byte[]?> replacement, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), replacement, start);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, Field<byte[]?> replacement, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, replacement, start);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, byte[] replacement, int start, int length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), ExpressionOperand.Capture(replacement, SqlTypes.Binary), ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, byte[] replacement, int start, int length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Binary), ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, Field<byte[]> replacement, int start, int length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), replacement, ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, Field<byte[]> replacement, int start, int length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.Int32), ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, byte[] replacement, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), ExpressionOperand.Capture(replacement, SqlTypes.Binary), start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, byte[] replacement, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Binary), start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, Field<byte[]> replacement, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), replacement, start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, Field<byte[]> replacement, Field<int> start, int length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, replacement, start, ExpressionOperand.Capture(length, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, byte[] replacement, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), ExpressionOperand.Capture(replacement, SqlTypes.Binary), ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, byte[] replacement, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Binary), ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, Field<byte[]> replacement, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), replacement, ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, Field<byte[]> replacement, int start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.Int32), length);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, byte[] replacement, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), ExpressionOperand.Capture(replacement, SqlTypes.Binary), start, length);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, byte[] replacement, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.Binary), start, length);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(byte[] source, Field<byte[]> replacement, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            ExpressionOperand.Capture(source, SqlTypes.Binary), replacement, start, length);

    /// <summary>Constructs the SQL BinaryOverlay operation.</summary>
    public static Field<byte[]> BinaryOverlay(Field<byte[]> source, Field<byte[]> replacement, Field<int> start, Field<int> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.Binary,
            source, replacement, start, length);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, byte[]? replacement, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, byte[]? replacement, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, Field<byte[]?> replacement, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, Field<byte[]?> replacement, int? start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, byte[]? replacement, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, byte[]? replacement, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, Field<byte[]?> replacement, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), replacement, start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, Field<byte[]?> replacement, Field<int?> start, int? length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, replacement, start, ExpressionOperand.Capture(length, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, byte[]? replacement, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, byte[]? replacement, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, Field<byte[]?> replacement, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, Field<byte[]?> replacement, int? start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, replacement, ExpressionOperand.Capture(start, SqlTypes.NullableInt32), length);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, byte[]? replacement, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), start, length);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, byte[]? replacement, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, ExpressionOperand.Capture(replacement, SqlTypes.NullableBinary), start, length);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(byte[]? source, Field<byte[]?> replacement, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), replacement, start, length);

    /// <summary>Constructs the SQL BinaryOverlay operation for nullable operands.</summary>
    public static Field<byte[]?> BinaryOverlayNullable(Field<byte[]?> source, Field<byte[]?> replacement, Field<int?> start, Field<int?> length) =>
        ScalarFunctions.Create(FunctionId.BinaryOverlay, SqlTypes.NullableBinary,
            source, replacement, start, length);

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(byte[] source, byte[] search) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Binary), ExpressionOperand.Capture(search, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(Field<byte[]> source, byte[] search) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            source, ExpressionOperand.Capture(search, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(byte[] source, Field<byte[]> search) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Binary), search);

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(Field<byte[]> source, Field<byte[]> search) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            source, search);

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(byte[]? source, byte[]? search) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), ExpressionOperand.Capture(search, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(Field<byte[]?> source, byte[]? search) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            source, ExpressionOperand.Capture(search, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(byte[]? source, Field<byte[]?> search) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), search);

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(Field<byte[]?> source, Field<byte[]?> search) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            source, search);

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(byte[] source, byte[] search, int start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Binary), ExpressionOperand.Capture(search, SqlTypes.Binary), ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(Field<byte[]> source, byte[] search, int start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            source, ExpressionOperand.Capture(search, SqlTypes.Binary), ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(byte[] source, Field<byte[]> search, int start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Binary), search, ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(Field<byte[]> source, Field<byte[]> search, int start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            source, search, ExpressionOperand.Capture(start, SqlTypes.Int32));

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(byte[] source, byte[] search, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Binary), ExpressionOperand.Capture(search, SqlTypes.Binary), start);

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(Field<byte[]> source, byte[] search, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            source, ExpressionOperand.Capture(search, SqlTypes.Binary), start);

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(byte[] source, Field<byte[]> search, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            ExpressionOperand.Capture(source, SqlTypes.Binary), search, start);

    /// <summary>Constructs the SQL BinaryPosition operation.</summary>
    public static Field<int> BinaryPosition(Field<byte[]> source, Field<byte[]> search, Field<int> start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.Int32,
            source, search, start);

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(byte[]? source, byte[]? search, int? start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), ExpressionOperand.Capture(search, SqlTypes.NullableBinary), ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(Field<byte[]?> source, byte[]? search, int? start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            source, ExpressionOperand.Capture(search, SqlTypes.NullableBinary), ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(byte[]? source, Field<byte[]?> search, int? start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), search, ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(Field<byte[]?> source, Field<byte[]?> search, int? start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            source, search, ExpressionOperand.Capture(start, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(byte[]? source, byte[]? search, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), ExpressionOperand.Capture(search, SqlTypes.NullableBinary), start);

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(Field<byte[]?> source, byte[]? search, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            source, ExpressionOperand.Capture(search, SqlTypes.NullableBinary), start);

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(byte[]? source, Field<byte[]?> search, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(source, SqlTypes.NullableBinary), search, start);

    /// <summary>Constructs the SQL BinaryPosition operation for nullable operands.</summary>
    public static Field<int?> BinaryPositionNullable(Field<byte[]?> source, Field<byte[]?> search, Field<int?> start) =>
        ScalarFunctions.Create(FunctionId.BinaryPosition, SqlTypes.NullableInt32,
            source, search, start);
}
