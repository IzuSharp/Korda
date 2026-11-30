// Named scalar operand roles from the pinned jOOQ QOM.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class ScalarModelOperations
{
    /// <summary>Reads the string operand of the SQL Ascii model.</summary>
    public static SqlFieldOperand GetAsciiString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Ascii, 0, false)!;

    /// <summary>Replaces the string operand of the SQL Ascii model.</summary>
    public static Field<TResult> WithAsciiString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Ascii, 0, value, false);

    /// <summary>Reads the string operand of the SQL BitLength model.</summary>
    public static SqlFieldOperand GetBitLengthString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.BitLength, 0, false)!;

    /// <summary>Replaces the string operand of the SQL BitLength model.</summary>
    public static Field<TResult> WithBitLengthString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.BitLength, 0, value, false);

    /// <summary>Reads the string operand of the SQL CharLength model.</summary>
    public static SqlFieldOperand GetCharLengthString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.CharLength, 0, false)!;

    /// <summary>Replaces the string operand of the SQL CharLength model.</summary>
    public static Field<TResult> WithCharLengthString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.CharLength, 0, value, false);

    /// <summary>Reads the value operand of the SQL Chr model.</summary>
    public static SqlFieldOperand GetChrValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Chr, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Chr model.</summary>
    public static Field<TResult> WithChrValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Chr, 0, value, false);

    /// <summary>Replaces the separator operand of the SQL ConcatWs model.</summary>
    public static Field<TResult> WithConcatWsSeparator<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.ConcatWs, 0, value, false);

    /// <summary>Reads the separator operand of the SQL ConcatWs model.</summary>
    public static SqlFieldOperand GetConcatWsSeparator<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.ConcatWs, 0, false)!;

    /// <summary>Reads the values operand of the SQL ConcatWs model.</summary>
    public static ImmutableArray<SqlFieldOperand> GetConcatWsValues<TResult>(this Field<TResult> model) =>
        ScalarModel.Values(model);

    /// <summary>Replaces the values operand of the SQL ConcatWs model.</summary>
    public static Field<TResult> WithConcatWsValues<TResult>(this Field<TResult> model, IReadOnlyCollection<Field<string?>> values) =>
        ScalarModel.WithValues(model, values);

    /// <summary>Replaces the value operand of the SQL Digits model.</summary>
    public static Field<TResult> WithDigitsValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Digits, 0, value, false);

    /// <summary>Reads the value operand of the SQL Digits model.</summary>
    public static SqlFieldOperand GetDigitsValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Digits, 0, false)!;

    /// <summary>Reads the length operand of the SQL Left model.</summary>
    public static SqlFieldOperand GetLeftLength<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Left, 1, false)!;

    /// <summary>Replaces the length operand of the SQL Left model.</summary>
    public static Field<TResult> WithLeftLength<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Left, 1, value, false);

    /// <summary>Replaces the string operand of the SQL Left model.</summary>
    public static Field<TResult> WithLeftString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Left, 0, value, false);

    /// <summary>Reads the string operand of the SQL Left model.</summary>
    public static SqlFieldOperand GetLeftString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Left, 0, false)!;

    /// <summary>Reads the string operand of the SQL Lower model.</summary>
    public static SqlFieldOperand GetLowerString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Lower, 0, false)!;

    /// <summary>Replaces the string operand of the SQL Lower model.</summary>
    public static Field<TResult> WithLowerString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Lower, 0, value, false);

    /// <summary>Replaces the character operand of the SQL Lpad model.</summary>
    public static Field<TResult> WithLpadCharacter<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.Lpad, 2, value, true);

    /// <summary>Reads the character operand of the SQL Lpad model.</summary>
    public static SqlFieldOperand? GetLpadCharacter<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Lpad, 2, true);

    /// <summary>Reads the length operand of the SQL Lpad model.</summary>
    public static SqlFieldOperand GetLpadLength<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Lpad, 1, false)!;

    /// <summary>Replaces the length operand of the SQL Lpad model.</summary>
    public static Field<TResult> WithLpadLength<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Lpad, 1, value, false);

    /// <summary>Reads the string operand of the SQL Lpad model.</summary>
    public static SqlFieldOperand GetLpadString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Lpad, 0, false)!;

    /// <summary>Replaces the string operand of the SQL Lpad model.</summary>
    public static Field<TResult> WithLpadString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Lpad, 0, value, false);

    /// <summary>Reads the characters operand of the SQL Ltrim model.</summary>
    public static SqlFieldOperand? GetLtrimCharacters<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Ltrim, 1, true);

    /// <summary>Replaces the characters operand of the SQL Ltrim model.</summary>
    public static Field<TResult> WithLtrimCharacters<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.Ltrim, 1, value, true);

    /// <summary>Reads the string operand of the SQL Ltrim model.</summary>
    public static SqlFieldOperand GetLtrimString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Ltrim, 0, false)!;

    /// <summary>Replaces the string operand of the SQL Ltrim model.</summary>
    public static Field<TResult> WithLtrimString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Ltrim, 0, value, false);

    /// <summary>Replaces the string operand of the SQL Md5 model.</summary>
    public static Field<TResult> WithMd5String<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Md5, 0, value, false);

    /// <summary>Reads the string operand of the SQL Md5 model.</summary>
    public static SqlFieldOperand GetMd5String<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Md5, 0, false)!;

    /// <summary>Reads the string operand of the SQL OctetLength model.</summary>
    public static SqlFieldOperand GetOctetLengthString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.OctetLength, 0, false)!;

    /// <summary>Replaces the string operand of the SQL OctetLength model.</summary>
    public static Field<TResult> WithOctetLengthString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.OctetLength, 0, value, false);

    /// <summary>Reads the in operand of the SQL Overlay model.</summary>
    public static SqlFieldOperand GetOverlayIn<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Overlay, 0, false)!;

    /// <summary>Replaces the in operand of the SQL Overlay model.</summary>
    public static Field<TResult> WithOverlayIn<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Overlay, 0, value, false);

    /// <summary>Reads the length operand of the SQL Overlay model.</summary>
    public static SqlFieldOperand? GetOverlayLength<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Overlay, 3, true);

    /// <summary>Replaces the length operand of the SQL Overlay model.</summary>
    public static Field<TResult> WithOverlayLength<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.Overlay, 3, value, true);

    /// <summary>Replaces the placing operand of the SQL Overlay model.</summary>
    public static Field<TResult> WithOverlayPlacing<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Overlay, 1, value, false);

    /// <summary>Reads the placing operand of the SQL Overlay model.</summary>
    public static SqlFieldOperand GetOverlayPlacing<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Overlay, 1, false)!;

    /// <summary>Replaces the startIndex operand of the SQL Overlay model.</summary>
    public static Field<TResult> WithOverlayStartIndex<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Overlay, 2, value, false);

    /// <summary>Reads the startIndex operand of the SQL Overlay model.</summary>
    public static SqlFieldOperand GetOverlayStartIndex<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Overlay, 2, false)!;

    /// <summary>Replaces the in operand of the SQL Position model.</summary>
    public static Field<TResult> WithPositionIn<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Position, 0, value, false);

    /// <summary>Reads the in operand of the SQL Position model.</summary>
    public static SqlFieldOperand GetPositionIn<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Position, 0, false)!;

    /// <summary>Replaces the search operand of the SQL Position model.</summary>
    public static Field<TResult> WithPositionSearch<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Position, 1, value, false);

    /// <summary>Reads the search operand of the SQL Position model.</summary>
    public static SqlFieldOperand GetPositionSearch<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Position, 1, false)!;

    /// <summary>Replaces the startIndex operand of the SQL Position model.</summary>
    public static Field<TResult> WithPositionStartIndex<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.Position, 2, value, true);

    /// <summary>Reads the startIndex operand of the SQL Position model.</summary>
    public static SqlFieldOperand? GetPositionStartIndex<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Position, 2, true);

    /// <summary>Replaces the count operand of the SQL Repeat model.</summary>
    public static Field<TResult> WithRepeatCount<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Repeat, 1, value, false);

    /// <summary>Reads the count operand of the SQL Repeat model.</summary>
    public static SqlFieldOperand GetRepeatCount<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Repeat, 1, false)!;

    /// <summary>Reads the string operand of the SQL Repeat model.</summary>
    public static SqlFieldOperand GetRepeatString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Repeat, 0, false)!;

    /// <summary>Replaces the string operand of the SQL Repeat model.</summary>
    public static Field<TResult> WithRepeatString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Repeat, 0, value, false);

    /// <summary>Replaces the replace operand of the SQL Replace model.</summary>
    public static Field<TResult> WithReplaceReplace<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.Replace, 2, value, true);

    /// <summary>Reads the replace operand of the SQL Replace model.</summary>
    public static SqlFieldOperand? GetReplaceReplace<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Replace, 2, true);

    /// <summary>Replaces the search operand of the SQL Replace model.</summary>
    public static Field<TResult> WithReplaceSearch<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Replace, 1, value, false);

    /// <summary>Reads the search operand of the SQL Replace model.</summary>
    public static SqlFieldOperand GetReplaceSearch<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Replace, 1, false)!;

    /// <summary>Replaces the string operand of the SQL Replace model.</summary>
    public static Field<TResult> WithReplaceString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Replace, 0, value, false);

    /// <summary>Reads the string operand of the SQL Replace model.</summary>
    public static SqlFieldOperand GetReplaceString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Replace, 0, false)!;

    /// <summary>Reads the string operand of the SQL Reverse model.</summary>
    public static SqlFieldOperand GetReverseString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Reverse, 0, false)!;

    /// <summary>Replaces the string operand of the SQL Reverse model.</summary>
    public static Field<TResult> WithReverseString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Reverse, 0, value, false);

    /// <summary>Replaces the length operand of the SQL Right model.</summary>
    public static Field<TResult> WithRightLength<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Right, 1, value, false);

    /// <summary>Reads the length operand of the SQL Right model.</summary>
    public static SqlFieldOperand GetRightLength<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Right, 1, false)!;

    /// <summary>Reads the string operand of the SQL Right model.</summary>
    public static SqlFieldOperand GetRightString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Right, 0, false)!;

    /// <summary>Replaces the string operand of the SQL Right model.</summary>
    public static Field<TResult> WithRightString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Right, 0, value, false);

    /// <summary>Reads the character operand of the SQL Rpad model.</summary>
    public static SqlFieldOperand? GetRpadCharacter<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Rpad, 2, true);

    /// <summary>Replaces the character operand of the SQL Rpad model.</summary>
    public static Field<TResult> WithRpadCharacter<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.Rpad, 2, value, true);

    /// <summary>Reads the length operand of the SQL Rpad model.</summary>
    public static SqlFieldOperand GetRpadLength<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Rpad, 1, false)!;

    /// <summary>Replaces the length operand of the SQL Rpad model.</summary>
    public static Field<TResult> WithRpadLength<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Rpad, 1, value, false);

    /// <summary>Replaces the string operand of the SQL Rpad model.</summary>
    public static Field<TResult> WithRpadString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Rpad, 0, value, false);

    /// <summary>Reads the string operand of the SQL Rpad model.</summary>
    public static SqlFieldOperand GetRpadString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Rpad, 0, false)!;

    /// <summary>Replaces the characters operand of the SQL Rtrim model.</summary>
    public static Field<TResult> WithRtrimCharacters<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.Rtrim, 1, value, true);

    /// <summary>Reads the characters operand of the SQL Rtrim model.</summary>
    public static SqlFieldOperand? GetRtrimCharacters<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Rtrim, 1, true);

    /// <summary>Reads the string operand of the SQL Rtrim model.</summary>
    public static SqlFieldOperand GetRtrimString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Rtrim, 0, false)!;

    /// <summary>Replaces the string operand of the SQL Rtrim model.</summary>
    public static Field<TResult> WithRtrimString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Rtrim, 0, value, false);

    /// <summary>Replaces the count operand of the SQL Space model.</summary>
    public static Field<TResult> WithSpaceCount<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Space, 0, value, false);

    /// <summary>Reads the count operand of the SQL Space model.</summary>
    public static SqlFieldOperand GetSpaceCount<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Space, 0, false)!;

    /// <summary>Reads the delimiter operand of the SQL SplitPart model.</summary>
    public static SqlFieldOperand GetSplitPartDelimiter<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.SplitPart, 1, false)!;

    /// <summary>Replaces the delimiter operand of the SQL SplitPart model.</summary>
    public static Field<TResult> WithSplitPartDelimiter<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.SplitPart, 1, value, false);

    /// <summary>Reads the n operand of the SQL SplitPart model.</summary>
    public static SqlFieldOperand GetSplitPartN<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.SplitPart, 2, false)!;

    /// <summary>Replaces the n operand of the SQL SplitPart model.</summary>
    public static Field<TResult> WithSplitPartN<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.SplitPart, 2, value, false);

    /// <summary>Replaces the string operand of the SQL SplitPart model.</summary>
    public static Field<TResult> WithSplitPartString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.SplitPart, 0, value, false);

    /// <summary>Reads the string operand of the SQL SplitPart model.</summary>
    public static SqlFieldOperand GetSplitPartString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.SplitPart, 0, false)!;

    /// <summary>Reads the length operand of the SQL Substring model.</summary>
    public static SqlFieldOperand? GetSubstringLength<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Substring, 2, true);

    /// <summary>Replaces the length operand of the SQL Substring model.</summary>
    public static Field<TResult> WithSubstringLength<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.Substring, 2, value, true);

    /// <summary>Reads the startingPosition operand of the SQL Substring model.</summary>
    public static SqlFieldOperand GetSubstringStartingPosition<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Substring, 1, false)!;

    /// <summary>Replaces the startingPosition operand of the SQL Substring model.</summary>
    public static Field<TResult> WithSubstringStartingPosition<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Substring, 1, value, false);

    /// <summary>Replaces the string operand of the SQL Substring model.</summary>
    public static Field<TResult> WithSubstringString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Substring, 0, value, false);

    /// <summary>Reads the string operand of the SQL Substring model.</summary>
    public static SqlFieldOperand GetSubstringString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Substring, 0, false)!;

    /// <summary>Reads the delimiter operand of the SQL SubstringIndex model.</summary>
    public static SqlFieldOperand GetSubstringIndexDelimiter<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.SubstringIndex, 1, false)!;

    /// <summary>Replaces the delimiter operand of the SQL SubstringIndex model.</summary>
    public static Field<TResult> WithSubstringIndexDelimiter<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.SubstringIndex, 1, value, false);

    /// <summary>Reads the n operand of the SQL SubstringIndex model.</summary>
    public static SqlFieldOperand GetSubstringIndexN<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.SubstringIndex, 2, false)!;

    /// <summary>Replaces the n operand of the SQL SubstringIndex model.</summary>
    public static Field<TResult> WithSubstringIndexN<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.SubstringIndex, 2, value, false);

    /// <summary>Replaces the string operand of the SQL SubstringIndex model.</summary>
    public static Field<TResult> WithSubstringIndexString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.SubstringIndex, 0, value, false);

    /// <summary>Reads the string operand of the SQL SubstringIndex model.</summary>
    public static SqlFieldOperand GetSubstringIndexString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.SubstringIndex, 0, false)!;

    /// <summary>Reads the value operand of the SQL ToHex model.</summary>
    public static SqlFieldOperand GetToHexValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.ToHex, 0, false)!;

    /// <summary>Replaces the value operand of the SQL ToHex model.</summary>
    public static Field<TResult> WithToHexValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.ToHex, 0, value, false);

    /// <summary>Replaces the from operand of the SQL Translate model.</summary>
    public static Field<TResult> WithTranslateFrom<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Translate, 1, value, false);

    /// <summary>Reads the from operand of the SQL Translate model.</summary>
    public static SqlFieldOperand GetTranslateFrom<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Translate, 1, false)!;

    /// <summary>Reads the string operand of the SQL Translate model.</summary>
    public static SqlFieldOperand GetTranslateString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Translate, 0, false)!;

    /// <summary>Replaces the string operand of the SQL Translate model.</summary>
    public static Field<TResult> WithTranslateString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Translate, 0, value, false);

    /// <summary>Replaces the to operand of the SQL Translate model.</summary>
    public static Field<TResult> WithTranslateTo<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Translate, 2, value, false);

    /// <summary>Reads the to operand of the SQL Translate model.</summary>
    public static SqlFieldOperand GetTranslateTo<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Translate, 2, false)!;

    /// <summary>Replaces the characters operand of the SQL Trim model.</summary>
    public static Field<TResult> WithTrimCharacters<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.Trim, 1, value, true);

    /// <summary>Reads the characters operand of the SQL Trim model.</summary>
    public static SqlFieldOperand? GetTrimCharacters<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Trim, 1, true);

    /// <summary>Reads the string operand of the SQL Trim model.</summary>
    public static SqlFieldOperand GetTrimString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Trim, 0, false)!;

    /// <summary>Replaces the string operand of the SQL Trim model.</summary>
    public static Field<TResult> WithTrimString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Trim, 0, value, false);

    /// <summary>Reads the string operand of the SQL Upper model.</summary>
    public static SqlFieldOperand GetUpperString<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Upper, 0, false)!;

    /// <summary>Replaces the string operand of the SQL Upper model.</summary>
    public static Field<TResult> WithUpperString<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Upper, 0, value, false);
}
