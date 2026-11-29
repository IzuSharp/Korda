// Named scalar operand roles from the pinned jOOQ QOM.
using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Reads and replaces named scalar operands while preserving immutable SQL expressions.</summary>
public static partial class ScalarModelOperations
{
    /// <summary>Replaces the value operand of the SQL Abs model.</summary>
    public static Field<TResult> WithAbsValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Abs, 0, value, false);

    /// <summary>Reads the value operand of the SQL Abs model.</summary>
    public static SqlFieldOperand GetAbsValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Abs, 0, false)!;

    /// <summary>Reads the value operand of the SQL Acos model.</summary>
    public static SqlFieldOperand GetAcosValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Acos, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Acos model.</summary>
    public static Field<TResult> WithAcosValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Acos, 0, value, false);

    /// <summary>Reads the value operand of the SQL Acosh model.</summary>
    public static SqlFieldOperand GetAcoshValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Acosh, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Acosh model.</summary>
    public static Field<TResult> WithAcoshValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Acosh, 0, value, false);

    /// <summary>Reads the value operand of the SQL Acot model.</summary>
    public static SqlFieldOperand GetAcotValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Acot, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Acot model.</summary>
    public static Field<TResult> WithAcotValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Acot, 0, value, false);

    /// <summary>Replaces the value operand of the SQL Acoth model.</summary>
    public static Field<TResult> WithAcothValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Acoth, 0, value, false);

    /// <summary>Reads the value operand of the SQL Acoth model.</summary>
    public static SqlFieldOperand GetAcothValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Acoth, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Asin model.</summary>
    public static Field<TResult> WithAsinValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Asin, 0, value, false);

    /// <summary>Reads the value operand of the SQL Asin model.</summary>
    public static SqlFieldOperand GetAsinValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Asin, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Asinh model.</summary>
    public static Field<TResult> WithAsinhValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Asinh, 0, value, false);

    /// <summary>Reads the value operand of the SQL Asinh model.</summary>
    public static SqlFieldOperand GetAsinhValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Asinh, 0, false)!;

    /// <summary>Reads the value operand of the SQL Atan model.</summary>
    public static SqlFieldOperand GetAtanValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Atan, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Atan model.</summary>
    public static Field<TResult> WithAtanValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Atan, 0, value, false);

    /// <summary>Replaces the x operand of the SQL Atan2 model.</summary>
    public static Field<TResult> WithAtan2X<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Atan2, 1, value, false);

    /// <summary>Reads the x operand of the SQL Atan2 model.</summary>
    public static SqlFieldOperand GetAtan2X<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Atan2, 1, false)!;

    /// <summary>Replaces the y operand of the SQL Atan2 model.</summary>
    public static Field<TResult> WithAtan2Y<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Atan2, 0, value, false);

    /// <summary>Reads the y operand of the SQL Atan2 model.</summary>
    public static SqlFieldOperand GetAtan2Y<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Atan2, 0, false)!;

    /// <summary>Reads the value operand of the SQL Atanh model.</summary>
    public static SqlFieldOperand GetAtanhValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Atanh, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Atanh model.</summary>
    public static Field<TResult> WithAtanhValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Atanh, 0, value, false);

    /// <summary>Reads the value operand of the SQL Cbrt model.</summary>
    public static SqlFieldOperand GetCbrtValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Cbrt, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Cbrt model.</summary>
    public static Field<TResult> WithCbrtValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Cbrt, 0, value, false);

    /// <summary>Replaces the value operand of the SQL Ceil model.</summary>
    public static Field<TResult> WithCeilValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Ceil, 0, value, false);

    /// <summary>Reads the value operand of the SQL Ceil model.</summary>
    public static SqlFieldOperand GetCeilValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Ceil, 0, false)!;

    /// <summary>Reads the value operand of the SQL Cos model.</summary>
    public static SqlFieldOperand GetCosValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Cos, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Cos model.</summary>
    public static Field<TResult> WithCosValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Cos, 0, value, false);

    /// <summary>Reads the value operand of the SQL Cosh model.</summary>
    public static SqlFieldOperand GetCoshValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Cosh, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Cosh model.</summary>
    public static Field<TResult> WithCoshValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Cosh, 0, value, false);

    /// <summary>Replaces the value operand of the SQL Cot model.</summary>
    public static Field<TResult> WithCotValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Cot, 0, value, false);

    /// <summary>Reads the value operand of the SQL Cot model.</summary>
    public static SqlFieldOperand GetCotValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Cot, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Coth model.</summary>
    public static Field<TResult> WithCothValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Coth, 0, value, false);

    /// <summary>Reads the value operand of the SQL Coth model.</summary>
    public static SqlFieldOperand GetCothValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Coth, 0, false)!;

    /// <summary>Reads the radians operand of the SQL Degrees model.</summary>
    public static SqlFieldOperand GetDegreesRadians<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Deg, 0, false)!;

    /// <summary>Replaces the radians operand of the SQL Degrees model.</summary>
    public static Field<TResult> WithDegreesRadians<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Deg, 0, value, false);

    /// <summary>Reads the value operand of the SQL Exp model.</summary>
    public static SqlFieldOperand GetExpValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Exp, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Exp model.</summary>
    public static Field<TResult> WithExpValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Exp, 0, value, false);

    /// <summary>Reads the value operand of the SQL Floor model.</summary>
    public static SqlFieldOperand GetFloorValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Floor, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Floor model.</summary>
    public static Field<TResult> WithFloorValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Floor, 0, value, false);

    /// <summary>Replaces the value operand of the SQL Ln model.</summary>
    public static Field<TResult> WithLnValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Ln, 0, value, false);

    /// <summary>Reads the value operand of the SQL Ln model.</summary>
    public static SqlFieldOperand GetLnValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Ln, 0, false)!;

    /// <summary>Reads the base operand of the SQL Log model.</summary>
    public static SqlFieldOperand GetLogBase<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Log, 1, false)!;

    /// <summary>Replaces the base operand of the SQL Log model.</summary>
    public static Field<TResult> WithLogBase<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Log, 1, value, false);

    /// <summary>Reads the value operand of the SQL Log model.</summary>
    public static SqlFieldOperand GetLogValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Log, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Log model.</summary>
    public static Field<TResult> WithLogValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Log, 0, value, false);

    /// <summary>Reads the value operand of the SQL Log10 model.</summary>
    public static SqlFieldOperand GetLog10Value<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Log10, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Log10 model.</summary>
    public static Field<TResult> WithLog10Value<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Log10, 0, value, false);

    /// <summary>Reads the dividend operand of the SQL Mod model.</summary>
    public static SqlFieldOperand GetModDividend<TResult>(this Field<TResult> model) =>
        ScalarModel.ModOperand(model, 0);

    /// <summary>Replaces the dividend operand of the SQL Mod model.</summary>
    public static Field<TResult> WithModDividend<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.WithModOperand(model, 0, value);

    /// <summary>Reads the divisor operand of the SQL Mod model.</summary>
    public static SqlFieldOperand GetModDivisor<TResult>(this Field<TResult> model) =>
        ScalarModel.ModOperand(model, 1);

    /// <summary>Replaces the divisor operand of the SQL Mod model.</summary>
    public static Field<TResult> WithModDivisor<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.WithModOperand(model, 1, value);

    /// <summary>Replaces the base operand of the SQL Power model.</summary>
    public static Field<TResult> WithPowerBase<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Power, 0, value, false);

    /// <summary>Reads the base operand of the SQL Power model.</summary>
    public static SqlFieldOperand GetPowerBase<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Power, 0, false)!;

    /// <summary>Reads the exponent operand of the SQL Power model.</summary>
    public static SqlFieldOperand GetPowerExponent<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Power, 1, false)!;

    /// <summary>Replaces the exponent operand of the SQL Power model.</summary>
    public static Field<TResult> WithPowerExponent<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Power, 1, value, false);

    /// <summary>Reads the degrees operand of the SQL Radians model.</summary>
    public static SqlFieldOperand GetRadiansDegrees<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Rad, 0, false)!;

    /// <summary>Replaces the degrees operand of the SQL Radians model.</summary>
    public static Field<TResult> WithRadiansDegrees<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Rad, 0, value, false);

    /// <summary>Reads the degree operand of the SQL Root model.</summary>
    public static SqlFieldOperand GetRootDegree<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Root, 1, false)!;

    /// <summary>Replaces the degree operand of the SQL Root model.</summary>
    public static Field<TResult> WithRootDegree<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Root, 1, value, false);

    /// <summary>Reads the value operand of the SQL Root model.</summary>
    public static SqlFieldOperand GetRootValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Root, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Root model.</summary>
    public static Field<TResult> WithRootValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Root, 0, value, false);

    /// <summary>Replaces the decimals operand of the SQL Round model.</summary>
    public static Field<TResult> WithRoundDecimals<TResult, TValue>(this Field<TResult> model, Field<TValue>? value) =>
        ScalarModel.Replace(model, FunctionId.Round, 1, value, true);

    /// <summary>Reads the decimals operand of the SQL Round model.</summary>
    public static SqlFieldOperand? GetRoundDecimals<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Round, 1, true);

    /// <summary>Replaces the value operand of the SQL Round model.</summary>
    public static Field<TResult> WithRoundValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Round, 0, value, false);

    /// <summary>Reads the value operand of the SQL Round model.</summary>
    public static SqlFieldOperand GetRoundValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Round, 0, false)!;

    /// <summary>Reads the value operand of the SQL Sign model.</summary>
    public static SqlFieldOperand GetSignValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Sign, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Sign model.</summary>
    public static Field<TResult> WithSignValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Sign, 0, value, false);

    /// <summary>Reads the value operand of the SQL Sin model.</summary>
    public static SqlFieldOperand GetSinValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Sin, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Sin model.</summary>
    public static Field<TResult> WithSinValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Sin, 0, value, false);

    /// <summary>Replaces the value operand of the SQL Sinh model.</summary>
    public static Field<TResult> WithSinhValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Sinh, 0, value, false);

    /// <summary>Reads the value operand of the SQL Sinh model.</summary>
    public static SqlFieldOperand GetSinhValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Sinh, 0, false)!;

    /// <summary>Reads the value operand of the SQL Sqrt model.</summary>
    public static SqlFieldOperand GetSqrtValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Sqrt, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Sqrt model.</summary>
    public static Field<TResult> WithSqrtValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Sqrt, 0, value, false);

    /// <summary>Replaces the value operand of the SQL Square model.</summary>
    public static Field<TResult> WithSquareValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Square, 0, value, false);

    /// <summary>Reads the value operand of the SQL Square model.</summary>
    public static SqlFieldOperand GetSquareValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Square, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Tan model.</summary>
    public static Field<TResult> WithTanValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Tan, 0, value, false);

    /// <summary>Reads the value operand of the SQL Tan model.</summary>
    public static SqlFieldOperand GetTanValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Tan, 0, false)!;

    /// <summary>Reads the value operand of the SQL Tanh model.</summary>
    public static SqlFieldOperand GetTanhValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Tanh, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Tanh model.</summary>
    public static Field<TResult> WithTanhValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Tanh, 0, value, false);

    /// <summary>Reads the decimals operand of the SQL Trunc model.</summary>
    public static SqlFieldOperand GetTruncDecimals<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Trunc, 1, false)!;

    /// <summary>Replaces the decimals operand of the SQL Trunc model.</summary>
    public static Field<TResult> WithTruncDecimals<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Trunc, 1, value, false);

    /// <summary>Reads the value operand of the SQL Trunc model.</summary>
    public static SqlFieldOperand GetTruncValue<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.Trunc, 0, false)!;

    /// <summary>Replaces the value operand of the SQL Trunc model.</summary>
    public static Field<TResult> WithTruncValue<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.Trunc, 0, value, false);

    /// <summary>Reads the buckets operand of the SQL WidthBucket model.</summary>
    public static SqlFieldOperand GetWidthBucketBuckets<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.WidthBucket, 3, false)!;

    /// <summary>Replaces the buckets operand of the SQL WidthBucket model.</summary>
    public static Field<TResult> WithWidthBucketBuckets<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.WidthBucket, 3, value, false);

    /// <summary>Reads the field operand of the SQL WidthBucket model.</summary>
    public static SqlFieldOperand GetWidthBucketField<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.WidthBucket, 0, false)!;

    /// <summary>Replaces the field operand of the SQL WidthBucket model.</summary>
    public static Field<TResult> WithWidthBucketField<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.WidthBucket, 0, value, false);

    /// <summary>Replaces the high operand of the SQL WidthBucket model.</summary>
    public static Field<TResult> WithWidthBucketHigh<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.WidthBucket, 2, value, false);

    /// <summary>Reads the high operand of the SQL WidthBucket model.</summary>
    public static SqlFieldOperand GetWidthBucketHigh<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.WidthBucket, 2, false)!;

    /// <summary>Reads the low operand of the SQL WidthBucket model.</summary>
    public static SqlFieldOperand GetWidthBucketLow<TResult>(this Field<TResult> model) =>
        ScalarModel.Read(model, FunctionId.WidthBucket, 1, false)!;

    /// <summary>Replaces the low operand of the SQL WidthBucket model.</summary>
    public static Field<TResult> WithWidthBucketLow<TResult, TValue>(this Field<TResult> model, Field<TValue> value) =>
        ScalarModel.Replace(model, FunctionId.WidthBucket, 1, value, false);
}
