// SQL semantics reference: jOOQ 3.21.10, commit 3c58109e7ab69772de75e640852935ee7e284177.
// Independently implemented C# forms freeze raw arguments and preserve explicit SQL handles.
namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Constructs the SQL DateAdd operation.</summary>
    public static Field<DateOnly?> DateAdd(DateOnly date, int days) =>
        ScalarFunctions.Create(FunctionId.DateAdd, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.Date), ExpressionOperand.Capture(days, SqlTypes.Int32));

    /// <summary>Constructs the SQL DateAdd operation.</summary>
    public static Field<DateOnly?> DateAdd(Field<DateOnly> date, int days) =>
        ScalarFunctions.Create(FunctionId.DateAdd, SqlTypes.NullableDate,
            date, ExpressionOperand.Capture(days, SqlTypes.Int32));

    /// <summary>Constructs the SQL DateAdd operation.</summary>
    public static Field<DateOnly?> DateAdd(DateOnly date, Field<int> days) =>
        ScalarFunctions.Create(FunctionId.DateAdd, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.Date), days);

    /// <summary>Constructs the SQL DateAdd operation.</summary>
    public static Field<DateOnly?> DateAdd(Field<DateOnly> date, Field<int> days) =>
        ScalarFunctions.Create(FunctionId.DateAdd, SqlTypes.NullableDate,
            date, days);

    /// <summary>Constructs the SQL DateAdd operation for nullable operands.</summary>
    public static Field<DateOnly?> DateAddNullable(DateOnly? date, int? days) =>
        ScalarFunctions.Create(FunctionId.DateAdd, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.NullableDate), ExpressionOperand.Capture(days, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL DateAdd operation for nullable operands.</summary>
    public static Field<DateOnly?> DateAddNullable(Field<DateOnly?> date, int? days) =>
        ScalarFunctions.Create(FunctionId.DateAdd, SqlTypes.NullableDate,
            date, ExpressionOperand.Capture(days, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL DateAdd operation for nullable operands.</summary>
    public static Field<DateOnly?> DateAddNullable(DateOnly? date, Field<int?> days) =>
        ScalarFunctions.Create(FunctionId.DateAdd, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.NullableDate), days);

    /// <summary>Constructs the SQL DateAdd operation for nullable operands.</summary>
    public static Field<DateOnly?> DateAddNullable(Field<DateOnly?> date, Field<int?> days) =>
        ScalarFunctions.Create(FunctionId.DateAdd, SqlTypes.NullableDate,
            date, days);

    /// <summary>Constructs the SQL DateSub operation.</summary>
    public static Field<DateOnly?> DateSub(DateOnly date, int days) =>
        ScalarFunctions.Create(FunctionId.DateSub, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.Date), ExpressionOperand.Capture(days, SqlTypes.Int32));

    /// <summary>Constructs the SQL DateSub operation.</summary>
    public static Field<DateOnly?> DateSub(Field<DateOnly> date, int days) =>
        ScalarFunctions.Create(FunctionId.DateSub, SqlTypes.NullableDate,
            date, ExpressionOperand.Capture(days, SqlTypes.Int32));

    /// <summary>Constructs the SQL DateSub operation.</summary>
    public static Field<DateOnly?> DateSub(DateOnly date, Field<int> days) =>
        ScalarFunctions.Create(FunctionId.DateSub, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.Date), days);

    /// <summary>Constructs the SQL DateSub operation.</summary>
    public static Field<DateOnly?> DateSub(Field<DateOnly> date, Field<int> days) =>
        ScalarFunctions.Create(FunctionId.DateSub, SqlTypes.NullableDate,
            date, days);

    /// <summary>Constructs the SQL DateSub operation for nullable operands.</summary>
    public static Field<DateOnly?> DateSubNullable(DateOnly? date, int? days) =>
        ScalarFunctions.Create(FunctionId.DateSub, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.NullableDate), ExpressionOperand.Capture(days, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL DateSub operation for nullable operands.</summary>
    public static Field<DateOnly?> DateSubNullable(Field<DateOnly?> date, int? days) =>
        ScalarFunctions.Create(FunctionId.DateSub, SqlTypes.NullableDate,
            date, ExpressionOperand.Capture(days, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL DateSub operation for nullable operands.</summary>
    public static Field<DateOnly?> DateSubNullable(DateOnly? date, Field<int?> days) =>
        ScalarFunctions.Create(FunctionId.DateSub, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.NullableDate), days);

    /// <summary>Constructs the SQL DateSub operation for nullable operands.</summary>
    public static Field<DateOnly?> DateSubNullable(Field<DateOnly?> date, Field<int?> days) =>
        ScalarFunctions.Create(FunctionId.DateSub, SqlTypes.NullableDate,
            date, days);

    /// <summary>Constructs the SQL Year operation.</summary>
    public static Field<int> Year(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.Year, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL Year operation.</summary>
    public static Field<int> Year(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.Year, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Year operation for nullable operands.</summary>
    public static Field<int?> YearNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.Year, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL Year operation for nullable operands.</summary>
    public static Field<int?> YearNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Year, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Month operation.</summary>
    public static Field<int> Month(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.Month, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL Month operation.</summary>
    public static Field<int> Month(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.Month, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Month operation for nullable operands.</summary>
    public static Field<int?> MonthNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.Month, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL Month operation for nullable operands.</summary>
    public static Field<int?> MonthNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Month, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Day operation.</summary>
    public static Field<int> Day(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.Day, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL Day operation.</summary>
    public static Field<int> Day(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.Day, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Day operation for nullable operands.</summary>
    public static Field<int?> DayNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.Day, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL Day operation for nullable operands.</summary>
    public static Field<int?> DayNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Day, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL CurrentDate operation.</summary>
    public static Field<DateOnly> CurrentDate() =>
        ScalarFunctions.Create(FunctionId.CurrentDate, SqlTypes.Date);
}
