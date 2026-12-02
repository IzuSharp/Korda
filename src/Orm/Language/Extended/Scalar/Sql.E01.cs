// SQL semantics reference: jOOQ 3.21.10, commit 3c58109e7ab69772de75e640852935ee7e284177.
// Independently implemented C# forms freeze raw arguments and preserve explicit SQL handles.
namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Constructs the SQL Acos operation.</summary>
    public static Field<double?> Acos(double value) =>
        ScalarFunctions.Create(FunctionId.Acos, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Acos operation.</summary>
    public static Field<double?> Acos(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Acos, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Acos operation for nullable operands.</summary>
    public static Field<double?> AcosNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Acos, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Acos operation for nullable operands.</summary>
    public static Field<double?> AcosNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Acos, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Asin operation.</summary>
    public static Field<double?> Asin(double value) =>
        ScalarFunctions.Create(FunctionId.Asin, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Asin operation.</summary>
    public static Field<double?> Asin(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Asin, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Asin operation for nullable operands.</summary>
    public static Field<double?> AsinNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Asin, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Asin operation for nullable operands.</summary>
    public static Field<double?> AsinNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Asin, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Atan operation.</summary>
    public static Field<double?> Atan(double value) =>
        ScalarFunctions.Create(FunctionId.Atan, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Atan operation.</summary>
    public static Field<double?> Atan(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Atan, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Atan operation for nullable operands.</summary>
    public static Field<double?> AtanNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Atan, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Atan operation for nullable operands.</summary>
    public static Field<double?> AtanNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Atan, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Acosh operation.</summary>
    public static Field<double?> Acosh(double value) =>
        ScalarFunctions.Create(FunctionId.Acosh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Acosh operation.</summary>
    public static Field<double?> Acosh(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Acosh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Acosh operation for nullable operands.</summary>
    public static Field<double?> AcoshNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Acosh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Acosh operation for nullable operands.</summary>
    public static Field<double?> AcoshNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Acosh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Asinh operation.</summary>
    public static Field<double?> Asinh(double value) =>
        ScalarFunctions.Create(FunctionId.Asinh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Asinh operation.</summary>
    public static Field<double?> Asinh(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Asinh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Asinh operation for nullable operands.</summary>
    public static Field<double?> AsinhNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Asinh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Asinh operation for nullable operands.</summary>
    public static Field<double?> AsinhNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Asinh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Atanh operation.</summary>
    public static Field<double?> Atanh(double value) =>
        ScalarFunctions.Create(FunctionId.Atanh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Atanh operation.</summary>
    public static Field<double?> Atanh(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Atanh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Atanh operation for nullable operands.</summary>
    public static Field<double?> AtanhNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Atanh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Atanh operation for nullable operands.</summary>
    public static Field<double?> AtanhNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Atanh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Cos operation.</summary>
    public static Field<double?> Cos(double value) =>
        ScalarFunctions.Create(FunctionId.Cos, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Cos operation.</summary>
    public static Field<double?> Cos(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Cos, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Cos operation for nullable operands.</summary>
    public static Field<double?> CosNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Cos, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Cos operation for nullable operands.</summary>
    public static Field<double?> CosNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Cos, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Cosh operation.</summary>
    public static Field<double?> Cosh(double value) =>
        ScalarFunctions.Create(FunctionId.Cosh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Cosh operation.</summary>
    public static Field<double?> Cosh(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Cosh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Cosh operation for nullable operands.</summary>
    public static Field<double?> CoshNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Cosh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Cosh operation for nullable operands.</summary>
    public static Field<double?> CoshNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Cosh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Sin operation.</summary>
    public static Field<double?> Sin(double value) =>
        ScalarFunctions.Create(FunctionId.Sin, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Sin operation.</summary>
    public static Field<double?> Sin(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Sin, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Sin operation for nullable operands.</summary>
    public static Field<double?> SinNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Sin, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Sin operation for nullable operands.</summary>
    public static Field<double?> SinNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Sin, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Sinh operation.</summary>
    public static Field<double?> Sinh(double value) =>
        ScalarFunctions.Create(FunctionId.Sinh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Sinh operation.</summary>
    public static Field<double?> Sinh(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Sinh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Sinh operation for nullable operands.</summary>
    public static Field<double?> SinhNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Sinh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Sinh operation for nullable operands.</summary>
    public static Field<double?> SinhNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Sinh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Tan operation.</summary>
    public static Field<double?> Tan(double value) =>
        ScalarFunctions.Create(FunctionId.Tan, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Tan operation.</summary>
    public static Field<double?> Tan(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Tan, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Tan operation for nullable operands.</summary>
    public static Field<double?> TanNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Tan, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Tan operation for nullable operands.</summary>
    public static Field<double?> TanNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Tan, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Tanh operation.</summary>
    public static Field<double?> Tanh(double value) =>
        ScalarFunctions.Create(FunctionId.Tanh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Tanh operation.</summary>
    public static Field<double?> Tanh(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Tanh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Tanh operation for nullable operands.</summary>
    public static Field<double?> TanhNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Tanh, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Tanh operation for nullable operands.</summary>
    public static Field<double?> TanhNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Tanh, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Exp operation.</summary>
    public static Field<double?> Exp(double value) =>
        ScalarFunctions.Create(FunctionId.Exp, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Exp operation.</summary>
    public static Field<double?> Exp(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Exp, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Exp operation for nullable operands.</summary>
    public static Field<double?> ExpNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Exp, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Exp operation for nullable operands.</summary>
    public static Field<double?> ExpNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Exp, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Ln operation.</summary>
    public static Field<double?> Ln(double value) =>
        ScalarFunctions.Create(FunctionId.Ln, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Ln operation.</summary>
    public static Field<double?> Ln(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Ln, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Ln operation for nullable operands.</summary>
    public static Field<double?> LnNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Ln, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Ln operation for nullable operands.</summary>
    public static Field<double?> LnNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Ln, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Log10 operation.</summary>
    public static Field<double?> Log10(double value) =>
        ScalarFunctions.Create(FunctionId.Log10, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Log10 operation.</summary>
    public static Field<double?> Log10(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Log10, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Log10 operation for nullable operands.</summary>
    public static Field<double?> Log10Nullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Log10, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Log10 operation for nullable operands.</summary>
    public static Field<double?> Log10Nullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Log10, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Sqrt operation.</summary>
    public static Field<double?> Sqrt(double value) =>
        ScalarFunctions.Create(FunctionId.Sqrt, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Sqrt operation.</summary>
    public static Field<double?> Sqrt(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Sqrt, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Sqrt operation for nullable operands.</summary>
    public static Field<double?> SqrtNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Sqrt, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Sqrt operation for nullable operands.</summary>
    public static Field<double?> SqrtNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Sqrt, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Power operation.</summary>
    public static Field<double?> Power(double value, double exponent) =>
        ScalarFunctions.Create(FunctionId.Power, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64), ExpressionOperand.Capture(exponent, SqlTypes.Float64));

    /// <summary>Constructs the SQL Power operation.</summary>
    public static Field<double?> Power(Field<double> value, double exponent) =>
        ScalarFunctions.Create(FunctionId.Power, SqlTypes.NullableFloat64,
            value, ExpressionOperand.Capture(exponent, SqlTypes.Float64));

    /// <summary>Constructs the SQL Power operation.</summary>
    public static Field<double?> Power(double value, Field<double> exponent) =>
        ScalarFunctions.Create(FunctionId.Power, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64), exponent);

    /// <summary>Constructs the SQL Power operation.</summary>
    public static Field<double?> Power(Field<double> value, Field<double> exponent) =>
        ScalarFunctions.Create(FunctionId.Power, SqlTypes.NullableFloat64,
            value, exponent);

    /// <summary>Constructs the SQL Power operation for nullable operands.</summary>
    public static Field<double?> PowerNullable(double? value, double? exponent) =>
        ScalarFunctions.Create(FunctionId.Power, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), ExpressionOperand.Capture(exponent, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Power operation for nullable operands.</summary>
    public static Field<double?> PowerNullable(Field<double?> value, double? exponent) =>
        ScalarFunctions.Create(FunctionId.Power, SqlTypes.NullableFloat64,
            value, ExpressionOperand.Capture(exponent, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Power operation for nullable operands.</summary>
    public static Field<double?> PowerNullable(double? value, Field<double?> exponent) =>
        ScalarFunctions.Create(FunctionId.Power, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), exponent);

    /// <summary>Constructs the SQL Power operation for nullable operands.</summary>
    public static Field<double?> PowerNullable(Field<double?> value, Field<double?> exponent) =>
        ScalarFunctions.Create(FunctionId.Power, SqlTypes.NullableFloat64,
            value, exponent);

    /// <summary>Constructs the SQL Atan2 operation.</summary>
    public static Field<double?> Atan2(double y, double x) =>
        ScalarFunctions.Create(FunctionId.Atan2, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(y, SqlTypes.Float64), ExpressionOperand.Capture(x, SqlTypes.Float64));

    /// <summary>Constructs the SQL Atan2 operation.</summary>
    public static Field<double?> Atan2(Field<double> y, double x) =>
        ScalarFunctions.Create(FunctionId.Atan2, SqlTypes.NullableFloat64,
            y, ExpressionOperand.Capture(x, SqlTypes.Float64));

    /// <summary>Constructs the SQL Atan2 operation.</summary>
    public static Field<double?> Atan2(double y, Field<double> x) =>
        ScalarFunctions.Create(FunctionId.Atan2, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(y, SqlTypes.Float64), x);

    /// <summary>Constructs the SQL Atan2 operation.</summary>
    public static Field<double?> Atan2(Field<double> y, Field<double> x) =>
        ScalarFunctions.Create(FunctionId.Atan2, SqlTypes.NullableFloat64,
            y, x);

    /// <summary>Constructs the SQL Atan2 operation for nullable operands.</summary>
    public static Field<double?> Atan2Nullable(double? y, double? x) =>
        ScalarFunctions.Create(FunctionId.Atan2, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(y, SqlTypes.NullableFloat64), ExpressionOperand.Capture(x, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Atan2 operation for nullable operands.</summary>
    public static Field<double?> Atan2Nullable(Field<double?> y, double? x) =>
        ScalarFunctions.Create(FunctionId.Atan2, SqlTypes.NullableFloat64,
            y, ExpressionOperand.Capture(x, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Atan2 operation for nullable operands.</summary>
    public static Field<double?> Atan2Nullable(double? y, Field<double?> x) =>
        ScalarFunctions.Create(FunctionId.Atan2, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(y, SqlTypes.NullableFloat64), x);

    /// <summary>Constructs the SQL Atan2 operation for nullable operands.</summary>
    public static Field<double?> Atan2Nullable(Field<double?> y, Field<double?> x) =>
        ScalarFunctions.Create(FunctionId.Atan2, SqlTypes.NullableFloat64,
            y, x);

    /// <summary>Constructs the SQL Pi operation.</summary>
    public static Field<double> Pi() =>
        ScalarFunctions.Create(FunctionId.Pi, SqlTypes.Float64);

    /// <summary>Constructs the SQL Ceil operation.</summary>
    public static Field<double> Ceil(double value) =>
        ScalarFunctions.Create(FunctionId.Ceil, SqlTypes.Float64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Ceil operation.</summary>
    public static Field<double> Ceil(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Ceil, SqlTypes.Float64,
            value);

    /// <summary>Constructs the SQL Ceil operation for nullable operands.</summary>
    public static Field<double?> CeilNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Ceil, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Ceil operation for nullable operands.</summary>
    public static Field<double?> CeilNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Ceil, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Floor operation.</summary>
    public static Field<double> Floor(double value) =>
        ScalarFunctions.Create(FunctionId.Floor, SqlTypes.Float64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Floor operation.</summary>
    public static Field<double> Floor(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Floor, SqlTypes.Float64,
            value);

    /// <summary>Constructs the SQL Floor operation for nullable operands.</summary>
    public static Field<double?> FloorNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Floor, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Floor operation for nullable operands.</summary>
    public static Field<double?> FloorNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Floor, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Cbrt operation.</summary>
    public static Field<double?> Cbrt(double value) =>
        ScalarFunctions.Create(FunctionId.Cbrt, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Cbrt operation.</summary>
    public static Field<double?> Cbrt(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Cbrt, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Cbrt operation for nullable operands.</summary>
    public static Field<double?> CbrtNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Cbrt, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Cbrt operation for nullable operands.</summary>
    public static Field<double?> CbrtNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Cbrt, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Cot operation.</summary>
    public static Field<double?> Cot(double value) =>
        ScalarFunctions.Create(FunctionId.Cot, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Cot operation.</summary>
    public static Field<double?> Cot(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Cot, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Cot operation for nullable operands.</summary>
    public static Field<double?> CotNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Cot, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Cot operation for nullable operands.</summary>
    public static Field<double?> CotNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Cot, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Deg operation.</summary>
    public static Field<double?> Deg(double value) =>
        ScalarFunctions.Create(FunctionId.Deg, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Deg operation.</summary>
    public static Field<double?> Deg(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Deg, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Deg operation for nullable operands.</summary>
    public static Field<double?> DegNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Deg, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Deg operation for nullable operands.</summary>
    public static Field<double?> DegNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Deg, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Rad operation.</summary>
    public static Field<double?> Rad(double value) =>
        ScalarFunctions.Create(FunctionId.Rad, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Rad operation.</summary>
    public static Field<double?> Rad(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Rad, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Rad operation for nullable operands.</summary>
    public static Field<double?> RadNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Rad, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Rad operation for nullable operands.</summary>
    public static Field<double?> RadNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Rad, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Square operation.</summary>
    public static Field<double?> Square(double value) =>
        ScalarFunctions.Create(FunctionId.Square, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Square operation.</summary>
    public static Field<double?> Square(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Square, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Square operation for nullable operands.</summary>
    public static Field<double?> SquareNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Square, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Square operation for nullable operands.</summary>
    public static Field<double?> SquareNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Square, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Acot operation.</summary>
    public static Field<double?> Acot(double value) =>
        ScalarFunctions.Create(FunctionId.Acot, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Acot operation.</summary>
    public static Field<double?> Acot(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Acot, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Acot operation for nullable operands.</summary>
    public static Field<double?> AcotNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Acot, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Acot operation for nullable operands.</summary>
    public static Field<double?> AcotNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Acot, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Acoth operation.</summary>
    public static Field<double?> Acoth(double value) =>
        ScalarFunctions.Create(FunctionId.Acoth, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Acoth operation.</summary>
    public static Field<double?> Acoth(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Acoth, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Acoth operation for nullable operands.</summary>
    public static Field<double?> AcothNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Acoth, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Acoth operation for nullable operands.</summary>
    public static Field<double?> AcothNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Acoth, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Coth operation.</summary>
    public static Field<double?> Coth(double value) =>
        ScalarFunctions.Create(FunctionId.Coth, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Coth operation.</summary>
    public static Field<double?> Coth(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Coth, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Coth operation for nullable operands.</summary>
    public static Field<double?> CothNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Coth, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Coth operation for nullable operands.</summary>
    public static Field<double?> CothNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Coth, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Root operation.</summary>
    public static Field<double?> Root(double value, double degree) =>
        ScalarFunctions.Create(FunctionId.Root, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64), ExpressionOperand.Capture(degree, SqlTypes.Float64));

    /// <summary>Constructs the SQL Root operation.</summary>
    public static Field<double?> Root(Field<double> value, double degree) =>
        ScalarFunctions.Create(FunctionId.Root, SqlTypes.NullableFloat64,
            value, ExpressionOperand.Capture(degree, SqlTypes.Float64));

    /// <summary>Constructs the SQL Root operation.</summary>
    public static Field<double?> Root(double value, Field<double> degree) =>
        ScalarFunctions.Create(FunctionId.Root, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64), degree);

    /// <summary>Constructs the SQL Root operation.</summary>
    public static Field<double?> Root(Field<double> value, Field<double> degree) =>
        ScalarFunctions.Create(FunctionId.Root, SqlTypes.NullableFloat64,
            value, degree);

    /// <summary>Constructs the SQL Root operation for nullable operands.</summary>
    public static Field<double?> RootNullable(double? value, double? degree) =>
        ScalarFunctions.Create(FunctionId.Root, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), ExpressionOperand.Capture(degree, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Root operation for nullable operands.</summary>
    public static Field<double?> RootNullable(Field<double?> value, double? degree) =>
        ScalarFunctions.Create(FunctionId.Root, SqlTypes.NullableFloat64,
            value, ExpressionOperand.Capture(degree, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Root operation for nullable operands.</summary>
    public static Field<double?> RootNullable(double? value, Field<double?> degree) =>
        ScalarFunctions.Create(FunctionId.Root, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), degree);

    /// <summary>Constructs the SQL Root operation for nullable operands.</summary>
    public static Field<double?> RootNullable(Field<double?> value, Field<double?> degree) =>
        ScalarFunctions.Create(FunctionId.Root, SqlTypes.NullableFloat64,
            value, degree);

    /// <summary>Constructs the SQL Log operation.</summary>
    public static Field<double?> Log(double value, int radix) =>
        ScalarFunctions.Create(FunctionId.Log, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64), ExpressionOperand.Capture(radix, SqlTypes.Int32));

    /// <summary>Constructs the SQL Log operation.</summary>
    public static Field<double?> Log(Field<double> value, int radix) =>
        ScalarFunctions.Create(FunctionId.Log, SqlTypes.NullableFloat64,
            value, ExpressionOperand.Capture(radix, SqlTypes.Int32));

    /// <summary>Constructs the SQL Log operation.</summary>
    public static Field<double?> Log(double value, Field<int> radix) =>
        ScalarFunctions.Create(FunctionId.Log, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.Float64), radix);

    /// <summary>Constructs the SQL Log operation.</summary>
    public static Field<double?> Log(Field<double> value, Field<int> radix) =>
        ScalarFunctions.Create(FunctionId.Log, SqlTypes.NullableFloat64,
            value, radix);

    /// <summary>Constructs the SQL Log operation for nullable operands.</summary>
    public static Field<double?> LogNullable(double? value, int? radix) =>
        ScalarFunctions.Create(FunctionId.Log, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), ExpressionOperand.Capture(radix, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Log operation for nullable operands.</summary>
    public static Field<double?> LogNullable(Field<double?> value, int? radix) =>
        ScalarFunctions.Create(FunctionId.Log, SqlTypes.NullableFloat64,
            value, ExpressionOperand.Capture(radix, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Log operation for nullable operands.</summary>
    public static Field<double?> LogNullable(double? value, Field<int?> radix) =>
        ScalarFunctions.Create(FunctionId.Log, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), radix);

    /// <summary>Constructs the SQL Log operation for nullable operands.</summary>
    public static Field<double?> LogNullable(Field<double?> value, Field<int?> radix) =>
        ScalarFunctions.Create(FunctionId.Log, SqlTypes.NullableFloat64,
            value, radix);

    /// <summary>Constructs the SQL Sign operation.</summary>
    public static Field<int?> Sign(double value) =>
        ScalarFunctions.Create(FunctionId.Sign, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Sign operation.</summary>
    public static Field<int?> Sign(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Sign, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Sign operation for nullable operands.</summary>
    public static Field<int?> SignNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Sign, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Sign operation for nullable operands.</summary>
    public static Field<int?> SignNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Sign, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL E operation.</summary>
    public static Field<double> E() =>
        ScalarFunctions.Create(FunctionId.E, SqlTypes.Float64);

    /// <summary>Constructs the SQL Tau operation.</summary>
    public static Field<double> Tau() =>
        ScalarFunctions.Create(FunctionId.Tau, SqlTypes.Float64);

    /// <summary>Constructs the SQL Rand operation.</summary>
    public static Field<double> Rand() =>
        ScalarFunctions.Create(FunctionId.Rand, SqlTypes.Float64);

    /// <summary>Constructs the SQL Minus operation.</summary>
    public static Field<double> Minus(double value) =>
        ScalarFunctions.Create(FunctionId.Minus, SqlTypes.Float64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Minus operation.</summary>
    public static Field<double> Minus(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Minus, SqlTypes.Float64,
            value);

    /// <summary>Constructs the SQL Minus operation for nullable operands.</summary>
    public static Field<double?> MinusNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Minus, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Minus operation for nullable operands.</summary>
    public static Field<double?> MinusNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Minus, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Neg operation.</summary>
    public static Field<double> Neg(double value) =>
        ScalarFunctions.Create(FunctionId.Neg, SqlTypes.Float64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Neg operation.</summary>
    public static Field<double> Neg(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Neg, SqlTypes.Float64,
            value);

    /// <summary>Constructs the SQL Neg operation for nullable operands.</summary>
    public static Field<double?> NegNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Neg, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Neg operation for nullable operands.</summary>
    public static Field<double?> NegNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Neg, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Abs operation.</summary>
    public static Field<double> Abs(double value) =>
        ScalarFunctions.Create(FunctionId.Abs, SqlTypes.Float64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Abs operation.</summary>
    public static Field<double> Abs(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Abs, SqlTypes.Float64,
            value);

    /// <summary>Constructs the SQL Abs operation for nullable operands.</summary>
    public static Field<double?> AbsNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Abs, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Abs operation for nullable operands.</summary>
    public static Field<double?> AbsNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Abs, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Round operation.</summary>
    public static Field<double> Round(double value) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.Float64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Round operation.</summary>
    public static Field<double> Round(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.Float64,
            value);

    /// <summary>Constructs the SQL Round operation for nullable operands.</summary>
    public static Field<double?> RoundNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Round operation for nullable operands.</summary>
    public static Field<double?> RoundNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Round operation.</summary>
    public static Field<double> Round(double value, int places) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.Float64,
            ExpressionOperand.Capture(value, SqlTypes.Float64), ExpressionOperand.Capture(places, SqlTypes.Int32));

    /// <summary>Constructs the SQL Round operation.</summary>
    public static Field<double> Round(Field<double> value, int places) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.Float64,
            value, ExpressionOperand.Capture(places, SqlTypes.Int32));

    /// <summary>Constructs the SQL Round operation.</summary>
    public static Field<double> Round(double value, Field<int> places) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.Float64,
            ExpressionOperand.Capture(value, SqlTypes.Float64), places);

    /// <summary>Constructs the SQL Round operation.</summary>
    public static Field<double> Round(Field<double> value, Field<int> places) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.Float64,
            value, places);

    /// <summary>Constructs the SQL Round operation for nullable operands.</summary>
    public static Field<double?> RoundNullable(double? value, int? places) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), ExpressionOperand.Capture(places, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Round operation for nullable operands.</summary>
    public static Field<double?> RoundNullable(Field<double?> value, int? places) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.NullableFloat64,
            value, ExpressionOperand.Capture(places, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Round operation for nullable operands.</summary>
    public static Field<double?> RoundNullable(double? value, Field<int?> places) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), places);

    /// <summary>Constructs the SQL Round operation for nullable operands.</summary>
    public static Field<double?> RoundNullable(Field<double?> value, Field<int?> places) =>
        ScalarFunctions.Create(FunctionId.Round, SqlTypes.NullableFloat64,
            value, places);

    /// <summary>Constructs the SQL Trunc operation.</summary>
    public static Field<double> Trunc(double value) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.Float64,
            ExpressionOperand.Capture(value, SqlTypes.Float64));

    /// <summary>Constructs the SQL Trunc operation.</summary>
    public static Field<double> Trunc(Field<double> value) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.Float64,
            value);

    /// <summary>Constructs the SQL Trunc operation for nullable operands.</summary>
    public static Field<double?> TruncNullable(double? value) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64));

    /// <summary>Constructs the SQL Trunc operation for nullable operands.</summary>
    public static Field<double?> TruncNullable(Field<double?> value) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.NullableFloat64,
            value);

    /// <summary>Constructs the SQL Trunc operation.</summary>
    public static Field<double> Trunc(double value, int places) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.Float64,
            ExpressionOperand.Capture(value, SqlTypes.Float64), ExpressionOperand.Capture(places, SqlTypes.Int32));

    /// <summary>Constructs the SQL Trunc operation.</summary>
    public static Field<double> Trunc(Field<double> value, int places) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.Float64,
            value, ExpressionOperand.Capture(places, SqlTypes.Int32));

    /// <summary>Constructs the SQL Trunc operation.</summary>
    public static Field<double> Trunc(double value, Field<int> places) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.Float64,
            ExpressionOperand.Capture(value, SqlTypes.Float64), places);

    /// <summary>Constructs the SQL Trunc operation.</summary>
    public static Field<double> Trunc(Field<double> value, Field<int> places) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.Float64,
            value, places);

    /// <summary>Constructs the SQL Trunc operation for nullable operands.</summary>
    public static Field<double?> TruncNullable(double? value, int? places) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), ExpressionOperand.Capture(places, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Trunc operation for nullable operands.</summary>
    public static Field<double?> TruncNullable(Field<double?> value, int? places) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.NullableFloat64,
            value, ExpressionOperand.Capture(places, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL Trunc operation for nullable operands.</summary>
    public static Field<double?> TruncNullable(double? value, Field<int?> places) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.NullableFloat64,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), places);

    /// <summary>Constructs the SQL Trunc operation for nullable operands.</summary>
    public static Field<double?> TruncNullable(Field<double?> value, Field<int?> places) =>
        ScalarFunctions.Create(FunctionId.Trunc, SqlTypes.NullableFloat64,
            value, places);

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(double value, double low, double high, int buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Float64), ExpressionOperand.Capture(low, SqlTypes.Float64), ExpressionOperand.Capture(high, SqlTypes.Float64), ExpressionOperand.Capture(buckets, SqlTypes.Int32));

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(Field<double> value, double low, double high, int buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, ExpressionOperand.Capture(low, SqlTypes.Float64), ExpressionOperand.Capture(high, SqlTypes.Float64), ExpressionOperand.Capture(buckets, SqlTypes.Int32));

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(double value, Field<double> low, double high, int buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Float64), low, ExpressionOperand.Capture(high, SqlTypes.Float64), ExpressionOperand.Capture(buckets, SqlTypes.Int32));

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(Field<double> value, Field<double> low, double high, int buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, low, ExpressionOperand.Capture(high, SqlTypes.Float64), ExpressionOperand.Capture(buckets, SqlTypes.Int32));

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(double value, double low, Field<double> high, int buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Float64), ExpressionOperand.Capture(low, SqlTypes.Float64), high, ExpressionOperand.Capture(buckets, SqlTypes.Int32));

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(Field<double> value, double low, Field<double> high, int buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, ExpressionOperand.Capture(low, SqlTypes.Float64), high, ExpressionOperand.Capture(buckets, SqlTypes.Int32));

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(double value, Field<double> low, Field<double> high, int buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Float64), low, high, ExpressionOperand.Capture(buckets, SqlTypes.Int32));

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(Field<double> value, Field<double> low, Field<double> high, int buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, low, high, ExpressionOperand.Capture(buckets, SqlTypes.Int32));

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(double value, double low, double high, Field<int> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Float64), ExpressionOperand.Capture(low, SqlTypes.Float64), ExpressionOperand.Capture(high, SqlTypes.Float64), buckets);

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(Field<double> value, double low, double high, Field<int> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, ExpressionOperand.Capture(low, SqlTypes.Float64), ExpressionOperand.Capture(high, SqlTypes.Float64), buckets);

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(double value, Field<double> low, double high, Field<int> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Float64), low, ExpressionOperand.Capture(high, SqlTypes.Float64), buckets);

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(Field<double> value, Field<double> low, double high, Field<int> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, low, ExpressionOperand.Capture(high, SqlTypes.Float64), buckets);

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(double value, double low, Field<double> high, Field<int> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Float64), ExpressionOperand.Capture(low, SqlTypes.Float64), high, buckets);

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(Field<double> value, double low, Field<double> high, Field<int> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, ExpressionOperand.Capture(low, SqlTypes.Float64), high, buckets);

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(double value, Field<double> low, Field<double> high, Field<int> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.Float64), low, high, buckets);

    /// <summary>Constructs the SQL WidthBucket operation.</summary>
    public static Field<int?> WidthBucket(Field<double> value, Field<double> low, Field<double> high, Field<int> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, low, high, buckets);

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(double? value, double? low, double? high, int? buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), ExpressionOperand.Capture(low, SqlTypes.NullableFloat64), ExpressionOperand.Capture(high, SqlTypes.NullableFloat64), ExpressionOperand.Capture(buckets, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(Field<double?> value, double? low, double? high, int? buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, ExpressionOperand.Capture(low, SqlTypes.NullableFloat64), ExpressionOperand.Capture(high, SqlTypes.NullableFloat64), ExpressionOperand.Capture(buckets, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(double? value, Field<double?> low, double? high, int? buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), low, ExpressionOperand.Capture(high, SqlTypes.NullableFloat64), ExpressionOperand.Capture(buckets, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(Field<double?> value, Field<double?> low, double? high, int? buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, low, ExpressionOperand.Capture(high, SqlTypes.NullableFloat64), ExpressionOperand.Capture(buckets, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(double? value, double? low, Field<double?> high, int? buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), ExpressionOperand.Capture(low, SqlTypes.NullableFloat64), high, ExpressionOperand.Capture(buckets, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(Field<double?> value, double? low, Field<double?> high, int? buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, ExpressionOperand.Capture(low, SqlTypes.NullableFloat64), high, ExpressionOperand.Capture(buckets, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(double? value, Field<double?> low, Field<double?> high, int? buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), low, high, ExpressionOperand.Capture(buckets, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(Field<double?> value, Field<double?> low, Field<double?> high, int? buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, low, high, ExpressionOperand.Capture(buckets, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(double? value, double? low, double? high, Field<int?> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), ExpressionOperand.Capture(low, SqlTypes.NullableFloat64), ExpressionOperand.Capture(high, SqlTypes.NullableFloat64), buckets);

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(Field<double?> value, double? low, double? high, Field<int?> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, ExpressionOperand.Capture(low, SqlTypes.NullableFloat64), ExpressionOperand.Capture(high, SqlTypes.NullableFloat64), buckets);

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(double? value, Field<double?> low, double? high, Field<int?> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), low, ExpressionOperand.Capture(high, SqlTypes.NullableFloat64), buckets);

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(Field<double?> value, Field<double?> low, double? high, Field<int?> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, low, ExpressionOperand.Capture(high, SqlTypes.NullableFloat64), buckets);

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(double? value, double? low, Field<double?> high, Field<int?> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), ExpressionOperand.Capture(low, SqlTypes.NullableFloat64), high, buckets);

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(Field<double?> value, double? low, Field<double?> high, Field<int?> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, ExpressionOperand.Capture(low, SqlTypes.NullableFloat64), high, buckets);

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(double? value, Field<double?> low, Field<double?> high, Field<int?> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableFloat64), low, high, buckets);

    /// <summary>Constructs the SQL WidthBucket operation for nullable operands.</summary>
    public static Field<int?> WidthBucketNullable(Field<double?> value, Field<double?> low, Field<double?> high, Field<int?> buckets) =>
        ScalarFunctions.Create(FunctionId.WidthBucket, SqlTypes.NullableInt32,
            value, low, high, buckets);

    /// <summary>Constructs the SQL CubridDecr operation.</summary>
    public static Field<int> CubridDecr(Field<int> column) =>
        ScalarFunctions.Create(FunctionId.CubridDecr, SqlTypes.Int32,
            column);

    /// <summary>Constructs the SQL CubridDecr operation for nullable operands.</summary>
    public static Field<int?> CubridDecrNullable(Field<int?> column) =>
        ScalarFunctions.Create(FunctionId.CubridDecr, SqlTypes.NullableInt32,
            column);

    /// <summary>Constructs the SQL CubridIncr operation.</summary>
    public static Field<int> CubridIncr(Field<int> column) =>
        ScalarFunctions.Create(FunctionId.CubridIncr, SqlTypes.Int32,
            column);

    /// <summary>Constructs the SQL CubridIncr operation for nullable operands.</summary>
    public static Field<int?> CubridIncrNullable(Field<int?> column) =>
        ScalarFunctions.Create(FunctionId.CubridIncr, SqlTypes.NullableInt32,
            column);

    /// <summary>Preserves the input field, including its SQL type, read conversion and frozen values.</summary>
    public static Field<T> UnaryPlus<T>(Field<T> value) => SqlSemanticBuilder.UnaryPlus(value);

    /// <summary>Truncates the SQL temporal value at the structural calendar boundary.</summary>
    public static Field<DateOnly> Trunc(DateOnly value, SqlDatePart part = SqlDatePart.Day) =>
        TemporalParts.Truncate(ExpressionOperand.Capture(value, SqlTypes.Date), part);

    /// <summary>Truncates the SQL temporal value at the structural calendar boundary.</summary>
    public static Field<DateOnly> Trunc(Field<DateOnly> value, SqlDatePart part = SqlDatePart.Day) =>
        TemporalParts.Truncate(value, part);

    /// <summary>Truncates the SQL temporal value at the structural calendar boundary.</summary>
    public static Field<DateOnly?> TruncNullable(DateOnly? value, SqlDatePart part = SqlDatePart.Day) =>
        TemporalParts.Truncate(ExpressionOperand.Capture(value, SqlTypes.NullableDate), part);

    /// <summary>Truncates the SQL temporal value at the structural calendar boundary.</summary>
    public static Field<DateOnly?> TruncNullable(Field<DateOnly?> value, SqlDatePart part = SqlDatePart.Day) =>
        TemporalParts.Truncate(value, part);

    /// <summary>Truncates the SQL temporal value at the structural calendar boundary.</summary>
    public static Field<DateTime> Trunc(DateTime value, SqlDatePart part = SqlDatePart.Day) =>
        TemporalParts.Truncate(ExpressionOperand.Capture(value, SqlTypes.Timestamp), part);

    /// <summary>Truncates the SQL temporal value at the structural calendar boundary.</summary>
    public static Field<DateTime> Trunc(Field<DateTime> value, SqlDatePart part = SqlDatePart.Day) =>
        TemporalParts.Truncate(value, part);

    /// <summary>Truncates the SQL temporal value at the structural calendar boundary.</summary>
    public static Field<DateTime?> TruncNullable(DateTime? value, SqlDatePart part = SqlDatePart.Day) =>
        TemporalParts.Truncate(ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), part);

    /// <summary>Truncates the SQL temporal value at the structural calendar boundary.</summary>
    public static Field<DateTime?> TruncNullable(Field<DateTime?> value, SqlDatePart part = SqlDatePart.Day) =>
        TemporalParts.Truncate(value, part);
}
