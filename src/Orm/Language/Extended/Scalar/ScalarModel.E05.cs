// Named scalar operand roles from the pinned jOOQ QOM.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class ScalarModelOperations
{
    /// <summary>Replaces the date operand of the SQL DateAdd model.</summary>
    public static Field<TResult> WithDateAddDate<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.DateAdd, 0, value, false);

    /// <summary>Reads the date operand of the SQL DateAdd model.</summary>
    public static SqlFieldOperand GetDateAddDate<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.DateAdd, 0, false)!;

    /// <summary>Reads the datePart operand of the SQL DateAdd model.</summary>
    public static SqlDatePart? GetDateAddDatePart<TResult>(this Field<TResult> model) =>
        ScalarModel.DatePart(model, FunctionId.DateAdd);

    /// <summary>Replaces the datePart operand of the SQL DateAdd model.</summary>
    public static Field<TResult> WithDateAddDatePart<TResult>(this Field<TResult> model, SqlDatePart? part) =>
        ScalarModel.WithDatePart(model, part);

    /// <summary>Replaces the interval operand of the SQL DateAdd model.</summary>
    public static Field<TResult> WithDateAddInterval<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.DateAdd, 1, value, false);

    /// <summary>Reads the interval operand of the SQL DateAdd model.</summary>
    public static SqlFieldOperand GetDateAddInterval<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.DateAdd, 1, false)!;

    /// <summary>Reads the datePart operand of the SQL Extract model.</summary>
    public static SqlDatePart GetExtractDatePart<TResult>(this Field<TResult> model) =>
        ScalarModel.DatePart(model, FunctionId.Extract)!.Value;

    /// <summary>Reads the field operand of the SQL Extract model.</summary>
    public static SqlFieldOperand GetExtractField<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Extract, 0, false)!;

    /// <summary>Reads the minuend operand of the SQL TimestampDiff model.</summary>
    public static SqlFieldOperand GetTimestampDiffMinuend<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.TimestampDiff, 0, false)!;

    /// <summary>Reads the subtrahend operand of the SQL TimestampDiff model.</summary>
    public static SqlFieldOperand GetTimestampDiffSubtrahend<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.TimestampDiff, 1, false)!;

    /// <summary>Reads the formatMask operand of the SQL ToChar model.</summary>
    public static SqlFieldOperand? GetToCharFormatMask<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.ToChar, 1, true);

    /// <summary>Replaces the formatMask operand of the SQL ToChar model.</summary>
    public static Field<TResult> WithToCharFormatMask<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.ToChar, 1, value, true);

    /// <summary>Replaces the value operand of the SQL ToChar model.</summary>
    public static Field<TResult> WithToCharValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.ToChar, 0, value, false);

    /// <summary>Reads the value operand of the SQL ToChar model.</summary>
    public static SqlFieldOperand GetToCharValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.ToChar, 0, false)!;

    /// <summary>Replaces the formatMask operand of the SQL ToDate model.</summary>
    public static Field<TResult> WithToDateFormatMask<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.ToDate, 1, value, false);

    /// <summary>Reads the formatMask operand of the SQL ToDate model.</summary>
    public static SqlFieldOperand GetToDateFormatMask<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.ToDate, 1, false)!;

    /// <summary>Replaces the value operand of the SQL ToDate model.</summary>
    public static Field<TResult> WithToDateValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.ToDate, 0, value, false);

    /// <summary>Reads the value operand of the SQL ToDate model.</summary>
    public static SqlFieldOperand GetToDateValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.ToDate, 0, false)!;

    /// <summary>Replaces the formatMask operand of the SQL ToTimestamp model.</summary>
    public static Field<TResult> WithToTimestampFormatMask<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.ToTimestamp, 1, value, false);

    /// <summary>Reads the formatMask operand of the SQL ToTimestamp model.</summary>
    public static SqlFieldOperand GetToTimestampFormatMask<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.ToTimestamp, 1, false)!;

    /// <summary>Replaces the value operand of the SQL ToTimestamp model.</summary>
    public static Field<TResult> WithToTimestampValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.ToTimestamp, 0, value, false);

    /// <summary>Reads the value operand of the SQL ToTimestamp model.</summary>
    public static SqlFieldOperand GetToTimestampValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.ToTimestamp, 0, false)!;
}
