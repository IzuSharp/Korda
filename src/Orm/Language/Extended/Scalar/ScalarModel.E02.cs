// Named scalar operand roles from the pinned jOOQ QOM.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class ScalarModelOperations
{
    /// <summary>Replaces the value operand of the SQL BitCount model.</summary>
    public static Field<TResult> WithBitCountValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BitCount, 0, value, false);

    /// <summary>Reads the value operand of the SQL BitCount model.</summary>
    public static SqlFieldOperand GetBitCountValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BitCount, 0, false)!;

    /// <summary>Reads the bit operand of the SQL BitGet model.</summary>
    public static SqlFieldOperand GetBitGetBit<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BitGet, 1, false)!;

    /// <summary>Replaces the bit operand of the SQL BitGet model.</summary>
    public static Field<TResult> WithBitGetBit<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BitGet, 1, value, false);

    /// <summary>Replaces the value operand of the SQL BitGet model.</summary>
    public static Field<TResult> WithBitGetValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BitGet, 0, value, false);

    /// <summary>Reads the value operand of the SQL BitGet model.</summary>
    public static SqlFieldOperand GetBitGetValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BitGet, 0, false)!;

    /// <summary>Replaces the bit operand of the SQL BitSet model.</summary>
    public static Field<TResult> WithBitSetBit<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BitSet, 1, value, false);

    /// <summary>Reads the bit operand of the SQL BitSet model.</summary>
    public static SqlFieldOperand GetBitSetBit<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BitSet, 1, false)!;

    /// <summary>Reads the newValue operand of the SQL BitSet model.</summary>
    public static SqlFieldOperand? GetBitSetNewValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BitSet, 2, true);

    /// <summary>Replaces the newValue operand of the SQL BitSet model.</summary>
    public static Field<TResult> WithBitSetNewValue<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.BitSet, 2, value, true);

    /// <summary>Replaces the value operand of the SQL BitSet model.</summary>
    public static Field<TResult> WithBitSetValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BitSet, 0, value, false);

    /// <summary>Reads the value operand of the SQL BitSet model.</summary>
    public static SqlFieldOperand GetBitSetValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BitSet, 0, false)!;

    /// <summary>Reads the count operand of the SQL Shl model.</summary>
    public static SqlFieldOperand GetShlCount<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Shl, 1, false)!;

    /// <summary>Replaces the count operand of the SQL Shl model.</summary>
    public static Field<TResult> WithShlCount<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Shl, 1, value, false);

    /// <summary>Replaces the value operand of the SQL Shl model.</summary>
    public static Field<TResult> WithShlValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Shl, 0, value, false);

    /// <summary>Reads the value operand of the SQL Shl model.</summary>
    public static SqlFieldOperand GetShlValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Shl, 0, false)!;

    /// <summary>Replaces the count operand of the SQL Shr model.</summary>
    public static Field<TResult> WithShrCount<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Shr, 1, value, false);

    /// <summary>Reads the count operand of the SQL Shr model.</summary>
    public static SqlFieldOperand GetShrCount<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Shr, 1, false)!;

    /// <summary>Replaces the value operand of the SQL Shr model.</summary>
    public static Field<TResult> WithShrValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Shr, 0, value, false);

    /// <summary>Reads the value operand of the SQL Shr model.</summary>
    public static SqlFieldOperand GetShrValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Shr, 0, false)!;
}
