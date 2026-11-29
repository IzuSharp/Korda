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
}
