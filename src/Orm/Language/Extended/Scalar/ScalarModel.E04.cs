// Named scalar operand roles from the pinned jOOQ QOM.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class ScalarModelOperations
{
    /// <summary>Replaces the bytes operand of the SQL BinaryBitLength model.</summary>
    public static Field<TResult> WithBinaryBitLengthBytes<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryBitLength, 0, value, false);

    /// <summary>Reads the bytes operand of the SQL BinaryBitLength model.</summary>
    public static SqlFieldOperand GetBinaryBitLengthBytes<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryBitLength, 0, false)!;

    /// <summary>Reads the bytes1 operand of the SQL BinaryConcat model.</summary>
    public static SqlFieldOperand GetBinaryConcatBytes1<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryConcat, 0, false)!;

    /// <summary>Replaces the bytes1 operand of the SQL BinaryConcat model.</summary>
    public static Field<TResult> WithBinaryConcatBytes1<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryConcat, 0, value, false);

    /// <summary>Reads the bytes2 operand of the SQL BinaryConcat model.</summary>
    public static SqlFieldOperand GetBinaryConcatBytes2<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryConcat, 1, false)!;

    /// <summary>Replaces the bytes2 operand of the SQL BinaryConcat model.</summary>
    public static Field<TResult> WithBinaryConcatBytes2<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryConcat, 1, value, false);

    /// <summary>Reads the bytes operand of the SQL BinaryLength model.</summary>
    public static SqlFieldOperand GetBinaryLengthBytes<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryLength, 0, false)!;

    /// <summary>Replaces the bytes operand of the SQL BinaryLength model.</summary>
    public static Field<TResult> WithBinaryLengthBytes<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryLength, 0, value, false);

    /// <summary>Reads the bytes operand of the SQL BinaryLtrim model.</summary>
    public static SqlFieldOperand GetBinaryLtrimBytes<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryLtrim, 0, false)!;

    /// <summary>Replaces the bytes operand of the SQL BinaryLtrim model.</summary>
    public static Field<TResult> WithBinaryLtrimBytes<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryLtrim, 0, value, false);

    /// <summary>Reads the characters operand of the SQL BinaryLtrim model.</summary>
    public static SqlFieldOperand GetBinaryLtrimCharacters<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryLtrim, 1, false)!;

    /// <summary>Replaces the characters operand of the SQL BinaryLtrim model.</summary>
    public static Field<TResult> WithBinaryLtrimCharacters<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryLtrim, 1, value, false);

    /// <summary>Reads the bytes operand of the SQL BinaryMd5 model.</summary>
    public static SqlFieldOperand GetBinaryMd5Bytes<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryMd5, 0, false)!;

    /// <summary>Replaces the bytes operand of the SQL BinaryMd5 model.</summary>
    public static Field<TResult> WithBinaryMd5Bytes<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryMd5, 0, value, false);

    /// <summary>Replaces the bytes operand of the SQL BinaryOctetLength model.</summary>
    public static Field<TResult> WithBinaryOctetLengthBytes<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryOctetLength, 0, value, false);

    /// <summary>Reads the bytes operand of the SQL BinaryOctetLength model.</summary>
    public static SqlFieldOperand GetBinaryOctetLengthBytes<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryOctetLength, 0, false)!;

    /// <summary>Replaces the in operand of the SQL BinaryOverlay model.</summary>
    public static Field<TResult> WithBinaryOverlayIn<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryOverlay, 0, value, false);

    /// <summary>Reads the in operand of the SQL BinaryOverlay model.</summary>
    public static SqlFieldOperand GetBinaryOverlayIn<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryOverlay, 0, false)!;

    /// <summary>Reads the length operand of the SQL BinaryOverlay model.</summary>
    public static SqlFieldOperand? GetBinaryOverlayLength<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryOverlay, 3, true);

    /// <summary>Replaces the length operand of the SQL BinaryOverlay model.</summary>
    public static Field<TResult> WithBinaryOverlayLength<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.BinaryOverlay, 3, value, true);

    /// <summary>Reads the placing operand of the SQL BinaryOverlay model.</summary>
    public static SqlFieldOperand GetBinaryOverlayPlacing<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryOverlay, 1, false)!;

    /// <summary>Replaces the placing operand of the SQL BinaryOverlay model.</summary>
    public static Field<TResult> WithBinaryOverlayPlacing<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryOverlay, 1, value, false);

    /// <summary>Replaces the startIndex operand of the SQL BinaryOverlay model.</summary>
    public static Field<TResult> WithBinaryOverlayStartIndex<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryOverlay, 2, value, false);

    /// <summary>Reads the startIndex operand of the SQL BinaryOverlay model.</summary>
    public static SqlFieldOperand GetBinaryOverlayStartIndex<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryOverlay, 2, false)!;

    /// <summary>Replaces the in operand of the SQL BinaryPosition model.</summary>
    public static Field<TResult> WithBinaryPositionIn<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryPosition, 0, value, false);

    /// <summary>Reads the in operand of the SQL BinaryPosition model.</summary>
    public static SqlFieldOperand GetBinaryPositionIn<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryPosition, 0, false)!;

    /// <summary>Reads the search operand of the SQL BinaryPosition model.</summary>
    public static SqlFieldOperand GetBinaryPositionSearch<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryPosition, 1, false)!;

    /// <summary>Replaces the search operand of the SQL BinaryPosition model.</summary>
    public static Field<TResult> WithBinaryPositionSearch<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryPosition, 1, value, false);

    /// <summary>Replaces the startIndex operand of the SQL BinaryPosition model.</summary>
    public static Field<TResult> WithBinaryPositionStartIndex<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.BinaryPosition, 2, value, true);

    /// <summary>Reads the startIndex operand of the SQL BinaryPosition model.</summary>
    public static SqlFieldOperand? GetBinaryPositionStartIndex<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryPosition, 2, true);

    /// <summary>Reads the bytes operand of the SQL BinaryRtrim model.</summary>
    public static SqlFieldOperand GetBinaryRtrimBytes<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryRtrim, 0, false)!;

    /// <summary>Replaces the bytes operand of the SQL BinaryRtrim model.</summary>
    public static Field<TResult> WithBinaryRtrimBytes<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryRtrim, 0, value, false);

    /// <summary>Reads the characters operand of the SQL BinaryRtrim model.</summary>
    public static SqlFieldOperand GetBinaryRtrimCharacters<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryRtrim, 1, false)!;

    /// <summary>Replaces the characters operand of the SQL BinaryRtrim model.</summary>
    public static Field<TResult> WithBinaryRtrimCharacters<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryRtrim, 1, value, false);

    /// <summary>Replaces the length operand of the SQL BinarySubstring model.</summary>
    public static Field<TResult> WithBinarySubstringLength<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.BinarySubstring, 2, value, true);

    /// <summary>Reads the length operand of the SQL BinarySubstring model.</summary>
    public static SqlFieldOperand? GetBinarySubstringLength<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinarySubstring, 2, true);

    /// <summary>Reads the startingPosition operand of the SQL BinarySubstring model.</summary>
    public static SqlFieldOperand GetBinarySubstringStartingPosition<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinarySubstring, 1, false)!;

    /// <summary>Replaces the startingPosition operand of the SQL BinarySubstring model.</summary>
    public static Field<TResult> WithBinarySubstringStartingPosition<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinarySubstring, 1, value, false);

    /// <summary>Replaces the string operand of the SQL BinarySubstring model.</summary>
    public static Field<TResult> WithBinarySubstringString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinarySubstring, 0, value, false);

    /// <summary>Reads the string operand of the SQL BinarySubstring model.</summary>
    public static SqlFieldOperand GetBinarySubstringString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinarySubstring, 0, false)!;

    /// <summary>Replaces the bytes operand of the SQL BinaryTrim model.</summary>
    public static Field<TResult> WithBinaryTrimBytes<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryTrim, 0, value, false);

    /// <summary>Reads the bytes operand of the SQL BinaryTrim model.</summary>
    public static SqlFieldOperand GetBinaryTrimBytes<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryTrim, 0, false)!;

    /// <summary>Reads the characters operand of the SQL BinaryTrim model.</summary>
    public static SqlFieldOperand GetBinaryTrimCharacters<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BinaryTrim, 1, false)!;

    /// <summary>Replaces the characters operand of the SQL BinaryTrim model.</summary>
    public static Field<TResult> WithBinaryTrimCharacters<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BinaryTrim, 1, value, false);
}
