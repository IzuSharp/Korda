// SQL semantics reference: jOOQ 3.21.10, commit 3c58109e7ab69772de75e640852935ee7e284177.
// Independently implemented C# forms freeze raw arguments and preserve explicit SQL handles.
namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Constructs the SQL CurrentCatalog operation.</summary>
    public static Field<string?> CurrentCatalog() =>
        ScalarFunctions.Create(FunctionId.CurrentCatalog, SqlTypes.NullableText);

    /// <summary>Constructs the SQL CurrentSchema operation.</summary>
    public static Field<string?> CurrentSchema() =>
        ScalarFunctions.Create(FunctionId.CurrentSchema, SqlTypes.NullableText);

    /// <summary>Constructs the SQL CurrentUser operation.</summary>
    public static Field<string> CurrentUser() =>
        ScalarFunctions.Create(FunctionId.CurrentUser, SqlTypes.Text);

    /// <summary>Constructs the SQL Uuid operation.</summary>
    public static Field<Guid> Uuid() =>
        ScalarFunctions.Create(FunctionId.Uuid, SqlTypes.Uuid);

    /// <summary>Constructs the SQL UuidToBin operation.</summary>
    public static Field<byte[]> UuidToBin(Guid value) =>
        ScalarFunctions.Create(FunctionId.UuidToBin, SqlTypes.Binary,
            ExpressionOperand.Capture(value, SqlTypes.Uuid));

    /// <summary>Constructs the SQL UuidToBin operation.</summary>
    public static Field<byte[]> UuidToBin(Field<Guid> value) =>
        ScalarFunctions.Create(FunctionId.UuidToBin, SqlTypes.Binary,
            value);

    /// <summary>Constructs the SQL UuidToBin operation for nullable operands.</summary>
    public static Field<byte[]?> UuidToBinNullable(Guid? value) =>
        ScalarFunctions.Create(FunctionId.UuidToBin, SqlTypes.NullableBinary,
            ExpressionOperand.Capture(value, SqlTypes.NullableUuid));

    /// <summary>Constructs the SQL UuidToBin operation for nullable operands.</summary>
    public static Field<byte[]?> UuidToBinNullable(Field<Guid?> value) =>
        ScalarFunctions.Create(FunctionId.UuidToBin, SqlTypes.NullableBinary,
            value);

    /// <summary>Constructs the SQL BinToUuid operation.</summary>
    public static Field<Guid?> BinToUuid(byte[] value) =>
        ScalarFunctions.Create(FunctionId.BinToUuid, SqlTypes.NullableUuid,
            ExpressionOperand.Capture(value, SqlTypes.Binary));

    /// <summary>Constructs the SQL BinToUuid operation.</summary>
    public static Field<Guid?> BinToUuid(Field<byte[]> value) =>
        ScalarFunctions.Create(FunctionId.BinToUuid, SqlTypes.NullableUuid,
            value);

    /// <summary>Constructs the SQL BinToUuid operation for nullable operands.</summary>
    public static Field<Guid?> BinToUuidNullable(byte[]? value) =>
        ScalarFunctions.Create(FunctionId.BinToUuid, SqlTypes.NullableUuid,
            ExpressionOperand.Capture(value, SqlTypes.NullableBinary));

    /// <summary>Constructs the SQL BinToUuid operation for nullable operands.</summary>
    public static Field<Guid?> BinToUuidNullable(Field<byte[]?> value) =>
        ScalarFunctions.Create(FunctionId.BinToUuid, SqlTypes.NullableUuid,
            value);
}
