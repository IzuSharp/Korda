// Named scalar operand roles from the pinned jOOQ QOM.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class ScalarModelOperations
{
    /// <summary>Replaces the bytes operand of the SQL BinToUuid model.</summary>
    public static Field<TResult> WithBinToUuidBytes<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinToUuid, 0, value, false);

    /// <summary>Reads the bytes operand of the SQL BinToUuid model.</summary>
    public static SqlFieldOperand GetBinToUuidBytes<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinToUuid, 0, false)!;

    /// <summary>Replaces the uuid operand of the SQL UuidToBin model.</summary>
    public static Field<TResult> WithUuidToBinUuid<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.UuidToBin, 0, value, false);

    /// <summary>Reads the uuid operand of the SQL UuidToBin model.</summary>
    public static SqlFieldOperand GetUuidToBinUuid<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.UuidToBin, 0, false)!;
}
