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

    /// <summary>Constructs the SQL DayOfWeek operation.</summary>
    public static Field<int> DayOfWeek(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.DayOfWeek, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL DayOfWeek operation.</summary>
    public static Field<int> DayOfWeek(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.DayOfWeek, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL DayOfWeek operation for nullable operands.</summary>
    public static Field<int?> DayOfWeekNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.DayOfWeek, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL DayOfWeek operation for nullable operands.</summary>
    public static Field<int?> DayOfWeekNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.DayOfWeek, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL DayOfYear operation.</summary>
    public static Field<int> DayOfYear(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.DayOfYear, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL DayOfYear operation.</summary>
    public static Field<int> DayOfYear(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.DayOfYear, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL DayOfYear operation for nullable operands.</summary>
    public static Field<int?> DayOfYearNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.DayOfYear, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL DayOfYear operation for nullable operands.</summary>
    public static Field<int?> DayOfYearNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.DayOfYear, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL IsoDayOfWeek operation.</summary>
    public static Field<int> IsoDayOfWeek(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.IsoDayOfWeek, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL IsoDayOfWeek operation.</summary>
    public static Field<int> IsoDayOfWeek(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.IsoDayOfWeek, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL IsoDayOfWeek operation for nullable operands.</summary>
    public static Field<int?> IsoDayOfWeekNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.IsoDayOfWeek, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL IsoDayOfWeek operation for nullable operands.</summary>
    public static Field<int?> IsoDayOfWeekNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.IsoDayOfWeek, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Century operation.</summary>
    public static Field<int> Century(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.Century, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL Century operation.</summary>
    public static Field<int> Century(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.Century, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Century operation for nullable operands.</summary>
    public static Field<int?> CenturyNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.Century, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL Century operation for nullable operands.</summary>
    public static Field<int?> CenturyNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Century, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Decade operation.</summary>
    public static Field<int> Decade(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.Decade, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL Decade operation.</summary>
    public static Field<int> Decade(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.Decade, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Decade operation for nullable operands.</summary>
    public static Field<int?> DecadeNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.Decade, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL Decade operation for nullable operands.</summary>
    public static Field<int?> DecadeNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Decade, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Millennium operation.</summary>
    public static Field<int> Millennium(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.Millennium, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL Millennium operation.</summary>
    public static Field<int> Millennium(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.Millennium, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Millennium operation for nullable operands.</summary>
    public static Field<int?> MillenniumNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.Millennium, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL Millennium operation for nullable operands.</summary>
    public static Field<int?> MillenniumNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Millennium, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Quarter operation.</summary>
    public static Field<int> Quarter(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.Quarter, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL Quarter operation.</summary>
    public static Field<int> Quarter(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.Quarter, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Quarter operation for nullable operands.</summary>
    public static Field<int?> QuarterNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.Quarter, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL Quarter operation for nullable operands.</summary>
    public static Field<int?> QuarterNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Quarter, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Week operation.</summary>
    public static Field<int> Week(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.Week, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL Week operation.</summary>
    public static Field<int> Week(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.Week, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Week operation for nullable operands.</summary>
    public static Field<int?> WeekNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.Week, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL Week operation for nullable operands.</summary>
    public static Field<int?> WeekNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Week, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL EpochLarge operation.</summary>
    public static Field<long> EpochLarge(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.EpochLarge, SqlTypes.Int64,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL EpochLarge operation.</summary>
    public static Field<long> EpochLarge(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.EpochLarge, SqlTypes.Int64,
            value);

    /// <summary>Constructs the SQL EpochLarge operation for nullable operands.</summary>
    public static Field<long?> EpochLargeNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.EpochLarge, SqlTypes.NullableInt64,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL EpochLarge operation for nullable operands.</summary>
    public static Field<long?> EpochLargeNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.EpochLarge, SqlTypes.NullableInt64,
            value);

    /// <summary>Constructs the SQL Hour operation.</summary>
    public static Field<int> Hour(TimeOnly value) =>
        ScalarFunctions.Create(FunctionId.Hour, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Time));

    /// <summary>Constructs the SQL Hour operation.</summary>
    public static Field<int> Hour(Field<TimeOnly> value) =>
        ScalarFunctions.Create(FunctionId.Hour, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Hour operation for nullable operands.</summary>
    public static Field<int?> HourNullable(TimeOnly? value) =>
        ScalarFunctions.Create(FunctionId.Hour, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableTime));

    /// <summary>Constructs the SQL Hour operation for nullable operands.</summary>
    public static Field<int?> HourNullable(Field<TimeOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Hour, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Minute operation.</summary>
    public static Field<int> Minute(TimeOnly value) =>
        ScalarFunctions.Create(FunctionId.Minute, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Time));

    /// <summary>Constructs the SQL Minute operation.</summary>
    public static Field<int> Minute(Field<TimeOnly> value) =>
        ScalarFunctions.Create(FunctionId.Minute, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Minute operation for nullable operands.</summary>
    public static Field<int?> MinuteNullable(TimeOnly? value) =>
        ScalarFunctions.Create(FunctionId.Minute, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableTime));

    /// <summary>Constructs the SQL Minute operation for nullable operands.</summary>
    public static Field<int?> MinuteNullable(Field<TimeOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Minute, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Second operation.</summary>
    public static Field<int> Second(TimeOnly value) =>
        ScalarFunctions.Create(FunctionId.Second, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Time));

    /// <summary>Constructs the SQL Second operation.</summary>
    public static Field<int> Second(Field<TimeOnly> value) =>
        ScalarFunctions.Create(FunctionId.Second, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Second operation for nullable operands.</summary>
    public static Field<int?> SecondNullable(TimeOnly? value) =>
        ScalarFunctions.Create(FunctionId.Second, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableTime));

    /// <summary>Constructs the SQL Second operation for nullable operands.</summary>
    public static Field<int?> SecondNullable(Field<TimeOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Second, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL DateDiff operation.</summary>
    public static Field<int> DateDiff(DateOnly endDate, DateOnly startDate) =>
        ScalarFunctions.Create(FunctionId.DateDiff, SqlTypes.Int32,
            ExpressionOperand.Capture(endDate, SqlTypes.Date), ExpressionOperand.Capture(startDate, SqlTypes.Date));

    /// <summary>Constructs the SQL DateDiff operation.</summary>
    public static Field<int> DateDiff(Field<DateOnly> endDate, DateOnly startDate) =>
        ScalarFunctions.Create(FunctionId.DateDiff, SqlTypes.Int32,
            endDate, ExpressionOperand.Capture(startDate, SqlTypes.Date));

    /// <summary>Constructs the SQL DateDiff operation.</summary>
    public static Field<int> DateDiff(DateOnly endDate, Field<DateOnly> startDate) =>
        ScalarFunctions.Create(FunctionId.DateDiff, SqlTypes.Int32,
            ExpressionOperand.Capture(endDate, SqlTypes.Date), startDate);

    /// <summary>Constructs the SQL DateDiff operation.</summary>
    public static Field<int> DateDiff(Field<DateOnly> endDate, Field<DateOnly> startDate) =>
        ScalarFunctions.Create(FunctionId.DateDiff, SqlTypes.Int32,
            endDate, startDate);

    /// <summary>Constructs the SQL DateDiff operation for nullable operands.</summary>
    public static Field<int?> DateDiffNullable(DateOnly? endDate, DateOnly? startDate) =>
        ScalarFunctions.Create(FunctionId.DateDiff, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(endDate, SqlTypes.NullableDate), ExpressionOperand.Capture(startDate, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL DateDiff operation for nullable operands.</summary>
    public static Field<int?> DateDiffNullable(Field<DateOnly?> endDate, DateOnly? startDate) =>
        ScalarFunctions.Create(FunctionId.DateDiff, SqlTypes.NullableInt32,
            endDate, ExpressionOperand.Capture(startDate, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL DateDiff operation for nullable operands.</summary>
    public static Field<int?> DateDiffNullable(DateOnly? endDate, Field<DateOnly?> startDate) =>
        ScalarFunctions.Create(FunctionId.DateDiff, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(endDate, SqlTypes.NullableDate), startDate);

    /// <summary>Constructs the SQL DateDiff operation for nullable operands.</summary>
    public static Field<int?> DateDiffNullable(Field<DateOnly?> endDate, Field<DateOnly?> startDate) =>
        ScalarFunctions.Create(FunctionId.DateDiff, SqlTypes.NullableInt32,
            endDate, startDate);

    /// <summary>Constructs the SQL LocalDateDiff operation.</summary>
    public static Field<int> LocalDateDiff(DateOnly endDate, DateOnly startDate) =>
        ScalarFunctions.Create(FunctionId.LocalDateDiff, SqlTypes.Int32,
            ExpressionOperand.Capture(endDate, SqlTypes.Date), ExpressionOperand.Capture(startDate, SqlTypes.Date));

    /// <summary>Constructs the SQL LocalDateDiff operation.</summary>
    public static Field<int> LocalDateDiff(Field<DateOnly> endDate, DateOnly startDate) =>
        ScalarFunctions.Create(FunctionId.LocalDateDiff, SqlTypes.Int32,
            endDate, ExpressionOperand.Capture(startDate, SqlTypes.Date));

    /// <summary>Constructs the SQL LocalDateDiff operation.</summary>
    public static Field<int> LocalDateDiff(DateOnly endDate, Field<DateOnly> startDate) =>
        ScalarFunctions.Create(FunctionId.LocalDateDiff, SqlTypes.Int32,
            ExpressionOperand.Capture(endDate, SqlTypes.Date), startDate);

    /// <summary>Constructs the SQL LocalDateDiff operation.</summary>
    public static Field<int> LocalDateDiff(Field<DateOnly> endDate, Field<DateOnly> startDate) =>
        ScalarFunctions.Create(FunctionId.LocalDateDiff, SqlTypes.Int32,
            endDate, startDate);

    /// <summary>Constructs the SQL LocalDateDiff operation for nullable operands.</summary>
    public static Field<int?> LocalDateDiffNullable(DateOnly? endDate, DateOnly? startDate) =>
        ScalarFunctions.Create(FunctionId.LocalDateDiff, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(endDate, SqlTypes.NullableDate), ExpressionOperand.Capture(startDate, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL LocalDateDiff operation for nullable operands.</summary>
    public static Field<int?> LocalDateDiffNullable(Field<DateOnly?> endDate, DateOnly? startDate) =>
        ScalarFunctions.Create(FunctionId.LocalDateDiff, SqlTypes.NullableInt32,
            endDate, ExpressionOperand.Capture(startDate, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL LocalDateDiff operation for nullable operands.</summary>
    public static Field<int?> LocalDateDiffNullable(DateOnly? endDate, Field<DateOnly?> startDate) =>
        ScalarFunctions.Create(FunctionId.LocalDateDiff, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(endDate, SqlTypes.NullableDate), startDate);

    /// <summary>Constructs the SQL LocalDateDiff operation for nullable operands.</summary>
    public static Field<int?> LocalDateDiffNullable(Field<DateOnly?> endDate, Field<DateOnly?> startDate) =>
        ScalarFunctions.Create(FunctionId.LocalDateDiff, SqlTypes.NullableInt32,
            endDate, startDate);

    /// <summary>Constructs the SQL LocalDateAdd operation.</summary>
    public static Field<DateOnly?> LocalDateAdd(DateOnly date, int days) =>
        ScalarFunctions.Create(FunctionId.LocalDateAdd, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.Date), ExpressionOperand.Capture(days, SqlTypes.Int32));

    /// <summary>Constructs the SQL LocalDateAdd operation.</summary>
    public static Field<DateOnly?> LocalDateAdd(Field<DateOnly> date, int days) =>
        ScalarFunctions.Create(FunctionId.LocalDateAdd, SqlTypes.NullableDate,
            date, ExpressionOperand.Capture(days, SqlTypes.Int32));

    /// <summary>Constructs the SQL LocalDateAdd operation.</summary>
    public static Field<DateOnly?> LocalDateAdd(DateOnly date, Field<int> days) =>
        ScalarFunctions.Create(FunctionId.LocalDateAdd, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.Date), days);

    /// <summary>Constructs the SQL LocalDateAdd operation.</summary>
    public static Field<DateOnly?> LocalDateAdd(Field<DateOnly> date, Field<int> days) =>
        ScalarFunctions.Create(FunctionId.LocalDateAdd, SqlTypes.NullableDate,
            date, days);

    /// <summary>Constructs the SQL LocalDateAdd operation for nullable operands.</summary>
    public static Field<DateOnly?> LocalDateAddNullable(DateOnly? date, int? days) =>
        ScalarFunctions.Create(FunctionId.LocalDateAdd, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.NullableDate), ExpressionOperand.Capture(days, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL LocalDateAdd operation for nullable operands.</summary>
    public static Field<DateOnly?> LocalDateAddNullable(Field<DateOnly?> date, int? days) =>
        ScalarFunctions.Create(FunctionId.LocalDateAdd, SqlTypes.NullableDate,
            date, ExpressionOperand.Capture(days, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL LocalDateAdd operation for nullable operands.</summary>
    public static Field<DateOnly?> LocalDateAddNullable(DateOnly? date, Field<int?> days) =>
        ScalarFunctions.Create(FunctionId.LocalDateAdd, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.NullableDate), days);

    /// <summary>Constructs the SQL LocalDateAdd operation for nullable operands.</summary>
    public static Field<DateOnly?> LocalDateAddNullable(Field<DateOnly?> date, Field<int?> days) =>
        ScalarFunctions.Create(FunctionId.LocalDateAdd, SqlTypes.NullableDate,
            date, days);

    /// <summary>Constructs the SQL LocalDateSub operation.</summary>
    public static Field<DateOnly?> LocalDateSub(DateOnly date, int days) =>
        ScalarFunctions.Create(FunctionId.LocalDateSub, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.Date), ExpressionOperand.Capture(days, SqlTypes.Int32));

    /// <summary>Constructs the SQL LocalDateSub operation.</summary>
    public static Field<DateOnly?> LocalDateSub(Field<DateOnly> date, int days) =>
        ScalarFunctions.Create(FunctionId.LocalDateSub, SqlTypes.NullableDate,
            date, ExpressionOperand.Capture(days, SqlTypes.Int32));

    /// <summary>Constructs the SQL LocalDateSub operation.</summary>
    public static Field<DateOnly?> LocalDateSub(DateOnly date, Field<int> days) =>
        ScalarFunctions.Create(FunctionId.LocalDateSub, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.Date), days);

    /// <summary>Constructs the SQL LocalDateSub operation.</summary>
    public static Field<DateOnly?> LocalDateSub(Field<DateOnly> date, Field<int> days) =>
        ScalarFunctions.Create(FunctionId.LocalDateSub, SqlTypes.NullableDate,
            date, days);

    /// <summary>Constructs the SQL LocalDateSub operation for nullable operands.</summary>
    public static Field<DateOnly?> LocalDateSubNullable(DateOnly? date, int? days) =>
        ScalarFunctions.Create(FunctionId.LocalDateSub, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.NullableDate), ExpressionOperand.Capture(days, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL LocalDateSub operation for nullable operands.</summary>
    public static Field<DateOnly?> LocalDateSubNullable(Field<DateOnly?> date, int? days) =>
        ScalarFunctions.Create(FunctionId.LocalDateSub, SqlTypes.NullableDate,
            date, ExpressionOperand.Capture(days, SqlTypes.NullableInt32));

    /// <summary>Constructs the SQL LocalDateSub operation for nullable operands.</summary>
    public static Field<DateOnly?> LocalDateSubNullable(DateOnly? date, Field<int?> days) =>
        ScalarFunctions.Create(FunctionId.LocalDateSub, SqlTypes.NullableDate,
            ExpressionOperand.Capture(date, SqlTypes.NullableDate), days);

    /// <summary>Constructs the SQL LocalDateSub operation for nullable operands.</summary>
    public static Field<DateOnly?> LocalDateSubNullable(Field<DateOnly?> date, Field<int?> days) =>
        ScalarFunctions.Create(FunctionId.LocalDateSub, SqlTypes.NullableDate,
            date, days);

    /// <summary>Constructs the SQL CurrentLocalDate operation.</summary>
    public static Field<DateOnly> CurrentLocalDate() =>
        ScalarFunctions.Create(FunctionId.CurrentLocalDate, SqlTypes.Date);

    /// <summary>Constructs the SQL CurrentLocalTime operation.</summary>
    public static Field<TimeOnly> CurrentLocalTime() =>
        ScalarFunctions.Create(FunctionId.CurrentLocalTime, SqlTypes.Time);

    /// <summary>Constructs the SQL CurrentTime operation.</summary>
    public static Field<TimeOnly> CurrentTime() =>
        ScalarFunctions.Create(FunctionId.CurrentTime, SqlTypes.Time);

    /// <summary>Constructs the SQL CurrentTimestamp operation.</summary>
    public static Field<DateTime> CurrentTimestamp() =>
        ScalarFunctions.Create(FunctionId.CurrentTimestamp, SqlTypes.Timestamp);

    /// <summary>Constructs the SQL CurrentLocalDateTime operation.</summary>
    public static Field<DateTime> CurrentLocalDateTime() =>
        ScalarFunctions.Create(FunctionId.CurrentLocalDateTime, SqlTypes.Timestamp);

    /// <summary>Constructs the SQL Now operation.</summary>
    public static Field<DateTime> Now() =>
        ScalarFunctions.Create(FunctionId.Now, SqlTypes.Timestamp);

    /// <summary>Constructs the SQL CurrentInstant operation.</summary>
    public static Field<DateTimeOffset> CurrentInstant() =>
        ScalarFunctions.Create(FunctionId.CurrentInstant, SqlTypes.TimestampTz);

    /// <summary>Constructs the SQL Date operation.</summary>
    public static Field<DateOnly> Date(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.Date, SqlTypes.Date,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL Date operation.</summary>
    public static Field<DateOnly> Date(Field<DateOnly> value) =>
        TemporalParts.Identity(FunctionId.Date, value);

    /// <summary>Constructs the SQL Date operation for nullable operands.</summary>
    public static Field<DateOnly?> DateNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.Date, SqlTypes.NullableDate,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL Date operation for nullable operands.</summary>
    public static Field<DateOnly?> DateNullable(Field<DateOnly?> value) =>
        TemporalParts.Identity(FunctionId.Date, value);

    /// <summary>Constructs the SQL LocalDate operation.</summary>
    public static Field<DateOnly> LocalDate(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.LocalDate, SqlTypes.Date,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL LocalDate operation.</summary>
    public static Field<DateOnly> LocalDate(Field<DateOnly> value) =>
        TemporalParts.Identity(FunctionId.LocalDate, value);

    /// <summary>Constructs the SQL LocalDate operation for nullable operands.</summary>
    public static Field<DateOnly?> LocalDateNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.LocalDate, SqlTypes.NullableDate,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL LocalDate operation for nullable operands.</summary>
    public static Field<DateOnly?> LocalDateNullable(Field<DateOnly?> value) =>
        TemporalParts.Identity(FunctionId.LocalDate, value);

    /// <summary>Constructs the SQL Time operation.</summary>
    public static Field<TimeOnly> Time(TimeOnly value) =>
        ScalarFunctions.Create(FunctionId.Time, SqlTypes.Time,
            ExpressionOperand.Capture(value, SqlTypes.Time));

    /// <summary>Constructs the SQL Time operation.</summary>
    public static Field<TimeOnly> Time(Field<TimeOnly> value) =>
        TemporalParts.Identity(FunctionId.Time, value);

    /// <summary>Constructs the SQL Time operation for nullable operands.</summary>
    public static Field<TimeOnly?> TimeNullable(TimeOnly? value) =>
        ScalarFunctions.Create(FunctionId.Time, SqlTypes.NullableTime,
            ExpressionOperand.Capture(value, SqlTypes.NullableTime));

    /// <summary>Constructs the SQL Time operation for nullable operands.</summary>
    public static Field<TimeOnly?> TimeNullable(Field<TimeOnly?> value) =>
        TemporalParts.Identity(FunctionId.Time, value);

    /// <summary>Constructs the SQL LocalTime operation.</summary>
    public static Field<TimeOnly> LocalTime(TimeOnly value) =>
        ScalarFunctions.Create(FunctionId.LocalTime, SqlTypes.Time,
            ExpressionOperand.Capture(value, SqlTypes.Time));

    /// <summary>Constructs the SQL LocalTime operation.</summary>
    public static Field<TimeOnly> LocalTime(Field<TimeOnly> value) =>
        TemporalParts.Identity(FunctionId.LocalTime, value);

    /// <summary>Constructs the SQL LocalTime operation for nullable operands.</summary>
    public static Field<TimeOnly?> LocalTimeNullable(TimeOnly? value) =>
        ScalarFunctions.Create(FunctionId.LocalTime, SqlTypes.NullableTime,
            ExpressionOperand.Capture(value, SqlTypes.NullableTime));

    /// <summary>Constructs the SQL LocalTime operation for nullable operands.</summary>
    public static Field<TimeOnly?> LocalTimeNullable(Field<TimeOnly?> value) =>
        TemporalParts.Identity(FunctionId.LocalTime, value);

    /// <summary>Constructs the SQL Timestamp operation.</summary>
    public static Field<DateTime> Timestamp(DateTime value) =>
        ScalarFunctions.Create(FunctionId.Timestamp, SqlTypes.Timestamp,
            ExpressionOperand.Capture(value, SqlTypes.Timestamp));

    /// <summary>Constructs the SQL Timestamp operation.</summary>
    public static Field<DateTime> Timestamp(Field<DateTime> value) =>
        TemporalParts.Identity(FunctionId.Timestamp, value);

    /// <summary>Constructs the SQL Timestamp operation for nullable operands.</summary>
    public static Field<DateTime?> TimestampNullable(DateTime? value) =>
        ScalarFunctions.Create(FunctionId.Timestamp, SqlTypes.NullableTimestamp,
            ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp));

    /// <summary>Constructs the SQL Timestamp operation for nullable operands.</summary>
    public static Field<DateTime?> TimestampNullable(Field<DateTime?> value) =>
        TemporalParts.Identity(FunctionId.Timestamp, value);

    /// <summary>Constructs the SQL LocalDateTime operation.</summary>
    public static Field<DateTime> LocalDateTime(DateTime value) =>
        ScalarFunctions.Create(FunctionId.LocalDateTime, SqlTypes.Timestamp,
            ExpressionOperand.Capture(value, SqlTypes.Timestamp));

    /// <summary>Constructs the SQL LocalDateTime operation.</summary>
    public static Field<DateTime> LocalDateTime(Field<DateTime> value) =>
        TemporalParts.Identity(FunctionId.LocalDateTime, value);

    /// <summary>Constructs the SQL LocalDateTime operation for nullable operands.</summary>
    public static Field<DateTime?> LocalDateTimeNullable(DateTime? value) =>
        ScalarFunctions.Create(FunctionId.LocalDateTime, SqlTypes.NullableTimestamp,
            ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp));

    /// <summary>Constructs the SQL LocalDateTime operation for nullable operands.</summary>
    public static Field<DateTime?> LocalDateTimeNullable(Field<DateTime?> value) =>
        TemporalParts.Identity(FunctionId.LocalDateTime, value);

    /// <summary>Constructs the SQL Instant operation.</summary>
    public static Field<DateTimeOffset> Instant(DateTimeOffset value) =>
        ScalarFunctions.Create(FunctionId.Instant, SqlTypes.TimestampTz,
            ExpressionOperand.Capture(value, SqlTypes.TimestampTz));

    /// <summary>Constructs the SQL Instant operation.</summary>
    public static Field<DateTimeOffset> Instant(Field<DateTimeOffset> value) =>
        TemporalParts.Identity(FunctionId.Instant, value);

    /// <summary>Constructs the SQL Instant operation for nullable operands.</summary>
    public static Field<DateTimeOffset?> InstantNullable(DateTimeOffset? value) =>
        ScalarFunctions.Create(FunctionId.Instant, SqlTypes.NullableTimestampTz,
            ExpressionOperand.Capture(value, SqlTypes.NullableTimestampTz));

    /// <summary>Constructs the SQL Instant operation for nullable operands.</summary>
    public static Field<DateTimeOffset?> InstantNullable(Field<DateTimeOffset?> value) =>
        TemporalParts.Identity(FunctionId.Instant, value);

    /// <summary>Returns the database's transaction-stable wall time and UTC offset.</summary>
    public static Field<SqlOffsetTime> CurrentOffsetTime() =>
        ScalarFunctions.Create(FunctionId.CurrentOffsetTime, SqlTypes.OffsetTime);

    /// <summary>Captures a date-less offset time at the default precision of six fractional digits.</summary>
    public static Field<SqlOffsetTime> OffsetTime(SqlOffsetTime value) =>
        OffsetTime(ExpressionOperand.Capture(value, SqlTypes.OffsetTime));

    /// <summary>Parses an invariant clock with a mandatory numeric offset or Z and captures it.</summary>
    public static Field<SqlOffsetTime> OffsetTime(string value) => OffsetTime(OffsetTimeOperand.Parse(value));

    /// <summary>Preserves a timetz field's declared precision and frozen values.</summary>
    public static Field<SqlOffsetTime> OffsetTime(Field<SqlOffsetTime> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return ScalarFunctions.Create(FunctionId.OffsetTime, value.Type, value);
    }

    /// <summary>Captures a nullable offset time at the default precision of six fractional digits.</summary>
    public static Field<SqlOffsetTime?> OffsetTimeNullable(SqlOffsetTime? value) =>
        OffsetTimeNullable(ExpressionOperand.Capture(value, SqlTypes.NullableOffsetTime));

    /// <summary>Parses a non-null invariant clock or captures SQL NULL.</summary>
    public static Field<SqlOffsetTime?> OffsetTimeNullable(string? value) =>
        OffsetTimeNullable(value is null ? (SqlOffsetTime?)null : OffsetTimeOperand.Parse(value));

    /// <summary>Preserves the declared precision and SQL nullability of a timetz field.</summary>
    public static Field<SqlOffsetTime?> OffsetTimeNullable(Field<SqlOffsetTime?> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return ScalarFunctions.Create(FunctionId.OffsetTime, value.Type, value);
    }

    /// <summary>Constructs the SQL ToDate operation.</summary>
    public static Field<DateOnly> ToDate(string value, string formatMask) =>
        ScalarFunctions.Create(FunctionId.ToDate, SqlTypes.Date,
            ExpressionOperand.Capture(value, SqlTypes.Text), ExpressionOperand.Capture(formatMask, SqlTypes.Text));

    /// <summary>Constructs the SQL ToDate operation.</summary>
    public static Field<DateOnly> ToDate(Field<string> value, string formatMask) =>
        ScalarFunctions.Create(FunctionId.ToDate, SqlTypes.Date,
            value, ExpressionOperand.Capture(formatMask, SqlTypes.Text));

    /// <summary>Constructs the SQL ToDate operation.</summary>
    public static Field<DateOnly> ToDate(string value, Field<string> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToDate, SqlTypes.Date,
            ExpressionOperand.Capture(value, SqlTypes.Text), formatMask);

    /// <summary>Constructs the SQL ToDate operation.</summary>
    public static Field<DateOnly> ToDate(Field<string> value, Field<string> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToDate, SqlTypes.Date,
            value, formatMask);

    /// <summary>Constructs the SQL ToDate operation for nullable operands.</summary>
    public static Field<DateOnly?> ToDateNullable(string? value, string? formatMask) =>
        ScalarFunctions.Create(FunctionId.ToDate, SqlTypes.NullableDate,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), ExpressionOperand.Capture(formatMask, SqlTypes.NullableText));

    /// <summary>Constructs the SQL ToDate operation for nullable operands.</summary>
    public static Field<DateOnly?> ToDateNullable(Field<string?> value, string? formatMask) =>
        ScalarFunctions.Create(FunctionId.ToDate, SqlTypes.NullableDate,
            value, ExpressionOperand.Capture(formatMask, SqlTypes.NullableText));

    /// <summary>Constructs the SQL ToDate operation for nullable operands.</summary>
    public static Field<DateOnly?> ToDateNullable(string? value, Field<string?> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToDate, SqlTypes.NullableDate,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), formatMask);

    /// <summary>Constructs the SQL ToDate operation for nullable operands.</summary>
    public static Field<DateOnly?> ToDateNullable(Field<string?> value, Field<string?> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToDate, SqlTypes.NullableDate,
            value, formatMask);

    /// <summary>Constructs the SQL ToLocalDate operation.</summary>
    public static Field<DateOnly> ToLocalDate(string value, string formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDate, SqlTypes.Date,
            ExpressionOperand.Capture(value, SqlTypes.Text), ExpressionOperand.Capture(formatMask, SqlTypes.Text));

    /// <summary>Constructs the SQL ToLocalDate operation.</summary>
    public static Field<DateOnly> ToLocalDate(Field<string> value, string formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDate, SqlTypes.Date,
            value, ExpressionOperand.Capture(formatMask, SqlTypes.Text));

    /// <summary>Constructs the SQL ToLocalDate operation.</summary>
    public static Field<DateOnly> ToLocalDate(string value, Field<string> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDate, SqlTypes.Date,
            ExpressionOperand.Capture(value, SqlTypes.Text), formatMask);

    /// <summary>Constructs the SQL ToLocalDate operation.</summary>
    public static Field<DateOnly> ToLocalDate(Field<string> value, Field<string> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDate, SqlTypes.Date,
            value, formatMask);

    /// <summary>Constructs the SQL ToLocalDate operation for nullable operands.</summary>
    public static Field<DateOnly?> ToLocalDateNullable(string? value, string? formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDate, SqlTypes.NullableDate,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), ExpressionOperand.Capture(formatMask, SqlTypes.NullableText));

    /// <summary>Constructs the SQL ToLocalDate operation for nullable operands.</summary>
    public static Field<DateOnly?> ToLocalDateNullable(Field<string?> value, string? formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDate, SqlTypes.NullableDate,
            value, ExpressionOperand.Capture(formatMask, SqlTypes.NullableText));

    /// <summary>Constructs the SQL ToLocalDate operation for nullable operands.</summary>
    public static Field<DateOnly?> ToLocalDateNullable(string? value, Field<string?> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDate, SqlTypes.NullableDate,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), formatMask);

    /// <summary>Constructs the SQL ToLocalDate operation for nullable operands.</summary>
    public static Field<DateOnly?> ToLocalDateNullable(Field<string?> value, Field<string?> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDate, SqlTypes.NullableDate,
            value, formatMask);

    /// <summary>Constructs the SQL ToTimestamp operation.</summary>
    public static Field<DateTime> ToTimestamp(string value, string formatMask) =>
        ScalarFunctions.Create(FunctionId.ToTimestamp, SqlTypes.Timestamp,
            ExpressionOperand.Capture(value, SqlTypes.Text), ExpressionOperand.Capture(formatMask, SqlTypes.Text));

    /// <summary>Constructs the SQL ToTimestamp operation.</summary>
    public static Field<DateTime> ToTimestamp(Field<string> value, string formatMask) =>
        ScalarFunctions.Create(FunctionId.ToTimestamp, SqlTypes.Timestamp,
            value, ExpressionOperand.Capture(formatMask, SqlTypes.Text));

    /// <summary>Constructs the SQL ToTimestamp operation.</summary>
    public static Field<DateTime> ToTimestamp(string value, Field<string> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToTimestamp, SqlTypes.Timestamp,
            ExpressionOperand.Capture(value, SqlTypes.Text), formatMask);

    /// <summary>Constructs the SQL ToTimestamp operation.</summary>
    public static Field<DateTime> ToTimestamp(Field<string> value, Field<string> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToTimestamp, SqlTypes.Timestamp,
            value, formatMask);

    /// <summary>Constructs the SQL ToTimestamp operation for nullable operands.</summary>
    public static Field<DateTime?> ToTimestampNullable(string? value, string? formatMask) =>
        ScalarFunctions.Create(FunctionId.ToTimestamp, SqlTypes.NullableTimestamp,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), ExpressionOperand.Capture(formatMask, SqlTypes.NullableText));

    /// <summary>Constructs the SQL ToTimestamp operation for nullable operands.</summary>
    public static Field<DateTime?> ToTimestampNullable(Field<string?> value, string? formatMask) =>
        ScalarFunctions.Create(FunctionId.ToTimestamp, SqlTypes.NullableTimestamp,
            value, ExpressionOperand.Capture(formatMask, SqlTypes.NullableText));

    /// <summary>Constructs the SQL ToTimestamp operation for nullable operands.</summary>
    public static Field<DateTime?> ToTimestampNullable(string? value, Field<string?> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToTimestamp, SqlTypes.NullableTimestamp,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), formatMask);

    /// <summary>Constructs the SQL ToTimestamp operation for nullable operands.</summary>
    public static Field<DateTime?> ToTimestampNullable(Field<string?> value, Field<string?> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToTimestamp, SqlTypes.NullableTimestamp,
            value, formatMask);

    /// <summary>Constructs the SQL ToLocalDateTime operation.</summary>
    public static Field<DateTime> ToLocalDateTime(string value, string formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDateTime, SqlTypes.Timestamp,
            ExpressionOperand.Capture(value, SqlTypes.Text), ExpressionOperand.Capture(formatMask, SqlTypes.Text));

    /// <summary>Constructs the SQL ToLocalDateTime operation.</summary>
    public static Field<DateTime> ToLocalDateTime(Field<string> value, string formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDateTime, SqlTypes.Timestamp,
            value, ExpressionOperand.Capture(formatMask, SqlTypes.Text));

    /// <summary>Constructs the SQL ToLocalDateTime operation.</summary>
    public static Field<DateTime> ToLocalDateTime(string value, Field<string> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDateTime, SqlTypes.Timestamp,
            ExpressionOperand.Capture(value, SqlTypes.Text), formatMask);

    /// <summary>Constructs the SQL ToLocalDateTime operation.</summary>
    public static Field<DateTime> ToLocalDateTime(Field<string> value, Field<string> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDateTime, SqlTypes.Timestamp,
            value, formatMask);

    /// <summary>Constructs the SQL ToLocalDateTime operation for nullable operands.</summary>
    public static Field<DateTime?> ToLocalDateTimeNullable(string? value, string? formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDateTime, SqlTypes.NullableTimestamp,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), ExpressionOperand.Capture(formatMask, SqlTypes.NullableText));

    /// <summary>Constructs the SQL ToLocalDateTime operation for nullable operands.</summary>
    public static Field<DateTime?> ToLocalDateTimeNullable(Field<string?> value, string? formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDateTime, SqlTypes.NullableTimestamp,
            value, ExpressionOperand.Capture(formatMask, SqlTypes.NullableText));

    /// <summary>Constructs the SQL ToLocalDateTime operation for nullable operands.</summary>
    public static Field<DateTime?> ToLocalDateTimeNullable(string? value, Field<string?> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDateTime, SqlTypes.NullableTimestamp,
            ExpressionOperand.Capture(value, SqlTypes.NullableText), formatMask);

    /// <summary>Constructs the SQL ToLocalDateTime operation for nullable operands.</summary>
    public static Field<DateTime?> ToLocalDateTimeNullable(Field<string?> value, Field<string?> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToLocalDateTime, SqlTypes.NullableTimestamp,
            value, formatMask);

    /// <summary>Constructs the SQL ToChar operation.</summary>
    public static Field<string> ToChar(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL ToChar operation.</summary>
    public static Field<string> ToChar(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.Text,
            value);

    /// <summary>Constructs the SQL ToChar operation for nullable operands.</summary>
    public static Field<string?> ToCharNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL ToChar operation for nullable operands.</summary>
    public static Field<string?> ToCharNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.NullableText,
            value);

    /// <summary>Constructs the SQL ToChar operation.</summary>
    public static Field<string> ToChar(DateOnly value, string formatMask) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Date), ExpressionOperand.Capture(formatMask, SqlTypes.Text));

    /// <summary>Constructs the SQL ToChar operation.</summary>
    public static Field<string> ToChar(Field<DateOnly> value, string formatMask) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.Text,
            value, ExpressionOperand.Capture(formatMask, SqlTypes.Text));

    /// <summary>Constructs the SQL ToChar operation.</summary>
    public static Field<string> ToChar(DateOnly value, Field<string> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.Text,
            ExpressionOperand.Capture(value, SqlTypes.Date), formatMask);

    /// <summary>Constructs the SQL ToChar operation.</summary>
    public static Field<string> ToChar(Field<DateOnly> value, Field<string> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.Text,
            value, formatMask);

    /// <summary>Constructs the SQL ToChar operation for nullable operands.</summary>
    public static Field<string?> ToCharNullable(DateOnly? value, string? formatMask) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate), ExpressionOperand.Capture(formatMask, SqlTypes.NullableText));

    /// <summary>Constructs the SQL ToChar operation for nullable operands.</summary>
    public static Field<string?> ToCharNullable(Field<DateOnly?> value, string? formatMask) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.NullableText,
            value, ExpressionOperand.Capture(formatMask, SqlTypes.NullableText));

    /// <summary>Constructs the SQL ToChar operation for nullable operands.</summary>
    public static Field<string?> ToCharNullable(DateOnly? value, Field<string?> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.NullableText,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate), formatMask);

    /// <summary>Constructs the SQL ToChar operation for nullable operands.</summary>
    public static Field<string?> ToCharNullable(Field<DateOnly?> value, Field<string?> formatMask) =>
        ScalarFunctions.Create(FunctionId.ToChar, SqlTypes.NullableText,
            value, formatMask);

    /// <summary>Applies the SQL DateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateAdd(DateOnly value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateAdd, ExpressionOperand.Capture(value, SqlTypes.Date), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateAdd(Field<DateOnly> value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateAdd, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateAdd(DateOnly value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateAdd, ExpressionOperand.Capture(value, SqlTypes.Date), amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateAdd(Field<DateOnly> value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateAdd, value, amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateAddNullable(DateOnly? value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateAdd, ExpressionOperand.Capture(value, SqlTypes.NullableDate), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateAddNullable(Field<DateOnly?> value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateAdd, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateAddNullable(DateOnly? value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateAdd, ExpressionOperand.Capture(value, SqlTypes.NullableDate), amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateAddNullable(Field<DateOnly?> value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateAdd, value, amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateSub(DateOnly value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateSub, ExpressionOperand.Capture(value, SqlTypes.Date), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateSub(Field<DateOnly> value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateSub, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateSub(DateOnly value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateSub, ExpressionOperand.Capture(value, SqlTypes.Date), amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateSub(Field<DateOnly> value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateSub, value, amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateSubNullable(DateOnly? value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateSub, ExpressionOperand.Capture(value, SqlTypes.NullableDate), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateSubNullable(Field<DateOnly?> value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateSub, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateSubNullable(DateOnly? value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateSub, ExpressionOperand.Capture(value, SqlTypes.NullableDate), amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL DateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> DateSubNullable(Field<DateOnly?> value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.DateSub, value, amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateAdd(DateOnly value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateAdd, ExpressionOperand.Capture(value, SqlTypes.Date), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateAdd(Field<DateOnly> value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateAdd, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateAdd(DateOnly value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateAdd, ExpressionOperand.Capture(value, SqlTypes.Date), amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateAdd(Field<DateOnly> value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateAdd, value, amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateAddNullable(DateOnly? value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateAdd, ExpressionOperand.Capture(value, SqlTypes.NullableDate), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateAddNullable(Field<DateOnly?> value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateAdd, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateAddNullable(DateOnly? value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateAdd, ExpressionOperand.Capture(value, SqlTypes.NullableDate), amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateAdd operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateAddNullable(Field<DateOnly?> value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateAdd, value, amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateSub(DateOnly value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateSub, ExpressionOperand.Capture(value, SqlTypes.Date), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateSub(Field<DateOnly> value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateSub, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateSub(DateOnly value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateSub, ExpressionOperand.Capture(value, SqlTypes.Date), amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateSub(Field<DateOnly> value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateSub, value, amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateSubNullable(DateOnly? value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateSub, ExpressionOperand.Capture(value, SqlTypes.NullableDate), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateSubNullable(Field<DateOnly?> value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateSub, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateSubNullable(DateOnly? value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateSub, ExpressionOperand.Capture(value, SqlTypes.NullableDate), amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateSub operation with a structural calendar unit.</summary>
    public static Field<DateOnly?> LocalDateSubNullable(Field<DateOnly?> value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateSub, value, amount,
            part, SqlTypes.NullableDate);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeAdd(DateTime value, int amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, ExpressionOperand.Capture(value, SqlTypes.Timestamp), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeAdd(Field<DateTime> value, int amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeAdd(DateTime value, Field<int> amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, ExpressionOperand.Capture(value, SqlTypes.Timestamp), amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeAdd(Field<DateTime> value, Field<int> amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, value, amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeAddNullable(DateTime? value, int? amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeAddNullable(Field<DateTime?> value, int? amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeAddNullable(DateTime? value, Field<int?> amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeAddNullable(Field<DateTime?> value, Field<int?> amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, value, amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeAdd(DateTime value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, ExpressionOperand.Capture(value, SqlTypes.Timestamp), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeAdd(Field<DateTime> value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeAdd(DateTime value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, ExpressionOperand.Capture(value, SqlTypes.Timestamp), amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeAdd(Field<DateTime> value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, value, amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeAddNullable(DateTime? value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeAddNullable(Field<DateTime?> value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeAddNullable(DateTime? value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeAddNullable(Field<DateTime?> value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeAdd, value, amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeSub(DateTime value, int amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, ExpressionOperand.Capture(value, SqlTypes.Timestamp), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeSub(Field<DateTime> value, int amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeSub(DateTime value, Field<int> amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, ExpressionOperand.Capture(value, SqlTypes.Timestamp), amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeSub(Field<DateTime> value, Field<int> amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, value, amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeSubNullable(DateTime? value, int? amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeSubNullable(Field<DateTime?> value, int? amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeSubNullable(DateTime? value, Field<int?> amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a day interval.</summary>
    public static Field<DateTime?> LocalDateTimeSubNullable(Field<DateTime?> value, Field<int?> amount) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, value, amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeSub(DateTime value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, ExpressionOperand.Capture(value, SqlTypes.Timestamp), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeSub(Field<DateTime> value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeSub(DateTime value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, ExpressionOperand.Capture(value, SqlTypes.Timestamp), amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeSub(Field<DateTime> value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, value, amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeSubNullable(DateTime? value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeSubNullable(Field<DateTime?> value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeSubNullable(DateTime? value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL LocalDateTimeSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> LocalDateTimeSubNullable(Field<DateTime?> value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.LocalDateTimeSub, value, amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a day interval.</summary>
    public static Field<DateTime?> TimestampAdd(DateTime value, int amount) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, ExpressionOperand.Capture(value, SqlTypes.Timestamp), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a day interval.</summary>
    public static Field<DateTime?> TimestampAdd(Field<DateTime> value, int amount) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a day interval.</summary>
    public static Field<DateTime?> TimestampAdd(DateTime value, Field<int> amount) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, ExpressionOperand.Capture(value, SqlTypes.Timestamp), amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a day interval.</summary>
    public static Field<DateTime?> TimestampAdd(Field<DateTime> value, Field<int> amount) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, value, amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a day interval.</summary>
    public static Field<DateTime?> TimestampAddNullable(DateTime? value, int? amount) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a day interval.</summary>
    public static Field<DateTime?> TimestampAddNullable(Field<DateTime?> value, int? amount) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a day interval.</summary>
    public static Field<DateTime?> TimestampAddNullable(DateTime? value, Field<int?> amount) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a day interval.</summary>
    public static Field<DateTime?> TimestampAddNullable(Field<DateTime?> value, Field<int?> amount) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, value, amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampAdd(DateTime value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, ExpressionOperand.Capture(value, SqlTypes.Timestamp), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampAdd(Field<DateTime> value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampAdd(DateTime value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, ExpressionOperand.Capture(value, SqlTypes.Timestamp), amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampAdd(Field<DateTime> value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, value, amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampAddNullable(DateTime? value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampAddNullable(Field<DateTime?> value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampAddNullable(DateTime? value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampAdd operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampAddNullable(Field<DateTime?> value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampAdd, value, amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a day interval.</summary>
    public static Field<DateTime?> TimestampSub(DateTime value, int amount) =>
        TemporalParts.Shift(FunctionId.TimestampSub, ExpressionOperand.Capture(value, SqlTypes.Timestamp), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a day interval.</summary>
    public static Field<DateTime?> TimestampSub(Field<DateTime> value, int amount) =>
        TemporalParts.Shift(FunctionId.TimestampSub, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a day interval.</summary>
    public static Field<DateTime?> TimestampSub(DateTime value, Field<int> amount) =>
        TemporalParts.Shift(FunctionId.TimestampSub, ExpressionOperand.Capture(value, SqlTypes.Timestamp), amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a day interval.</summary>
    public static Field<DateTime?> TimestampSub(Field<DateTime> value, Field<int> amount) =>
        TemporalParts.Shift(FunctionId.TimestampSub, value, amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a day interval.</summary>
    public static Field<DateTime?> TimestampSubNullable(DateTime? value, int? amount) =>
        TemporalParts.Shift(FunctionId.TimestampSub, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a day interval.</summary>
    public static Field<DateTime?> TimestampSubNullable(Field<DateTime?> value, int? amount) =>
        TemporalParts.Shift(FunctionId.TimestampSub, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a day interval.</summary>
    public static Field<DateTime?> TimestampSubNullable(DateTime? value, Field<int?> amount) =>
        TemporalParts.Shift(FunctionId.TimestampSub, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a day interval.</summary>
    public static Field<DateTime?> TimestampSubNullable(Field<DateTime?> value, Field<int?> amount) =>
        TemporalParts.Shift(FunctionId.TimestampSub, value, amount,
            SqlDatePart.Day, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampSub(DateTime value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampSub, ExpressionOperand.Capture(value, SqlTypes.Timestamp), ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampSub(Field<DateTime> value, int amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampSub, value, ExpressionOperand.Capture(amount, SqlTypes.Int32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampSub(DateTime value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampSub, ExpressionOperand.Capture(value, SqlTypes.Timestamp), amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampSub(Field<DateTime> value, Field<int> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampSub, value, amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampSubNullable(DateTime? value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampSub, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampSubNullable(Field<DateTime?> value, int? amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampSub, value, ExpressionOperand.Capture(amount, SqlTypes.NullableInt32),
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampSubNullable(DateTime? value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampSub, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Applies the SQL TimestampSub operation with a structural calendar unit.</summary>
    public static Field<DateTime?> TimestampSubNullable(Field<DateTime?> value, Field<int?> amount, SqlDatePart part) =>
        TemporalParts.Shift(FunctionId.TimestampSub, value, amount,
            part, SqlTypes.NullableTimestamp);

    /// <summary>Computes a SQL DateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> DateDiff(SqlDatePart part, DateOnly start, DateOnly end) =>
        TemporalParts.Difference(FunctionId.DateDiff, ExpressionOperand.Capture(start, SqlTypes.Date), ExpressionOperand.Capture(end, SqlTypes.Date), part, SqlTypes.Int32);

    /// <summary>Computes a SQL DateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> DateDiff(SqlDatePart part, Field<DateOnly> start, DateOnly end) =>
        TemporalParts.Difference(FunctionId.DateDiff, start, ExpressionOperand.Capture(end, SqlTypes.Date), part, SqlTypes.Int32);

    /// <summary>Computes a SQL DateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> DateDiff(SqlDatePart part, DateOnly start, Field<DateOnly> end) =>
        TemporalParts.Difference(FunctionId.DateDiff, ExpressionOperand.Capture(start, SqlTypes.Date), end, part, SqlTypes.Int32);

    /// <summary>Computes a SQL DateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> DateDiff(SqlDatePart part, Field<DateOnly> start, Field<DateOnly> end) =>
        TemporalParts.Difference(FunctionId.DateDiff, start, end, part, SqlTypes.Int32);

    /// <summary>Computes a SQL DateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> DateDiffNullable(SqlDatePart part, DateOnly? start, DateOnly? end) =>
        TemporalParts.Difference(FunctionId.DateDiff, ExpressionOperand.Capture(start, SqlTypes.NullableDate), ExpressionOperand.Capture(end, SqlTypes.NullableDate), part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL DateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> DateDiffNullable(SqlDatePart part, Field<DateOnly?> start, DateOnly? end) =>
        TemporalParts.Difference(FunctionId.DateDiff, start, ExpressionOperand.Capture(end, SqlTypes.NullableDate), part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL DateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> DateDiffNullable(SqlDatePart part, DateOnly? start, Field<DateOnly?> end) =>
        TemporalParts.Difference(FunctionId.DateDiff, ExpressionOperand.Capture(start, SqlTypes.NullableDate), end, part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL DateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> DateDiffNullable(SqlDatePart part, Field<DateOnly?> start, Field<DateOnly?> end) =>
        TemporalParts.Difference(FunctionId.DateDiff, start, end, part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL LocalDateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> LocalDateDiff(SqlDatePart part, DateOnly start, DateOnly end) =>
        TemporalParts.Difference(FunctionId.LocalDateDiff, ExpressionOperand.Capture(start, SqlTypes.Date), ExpressionOperand.Capture(end, SqlTypes.Date), part, SqlTypes.Int32);

    /// <summary>Computes a SQL LocalDateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> LocalDateDiff(SqlDatePart part, Field<DateOnly> start, DateOnly end) =>
        TemporalParts.Difference(FunctionId.LocalDateDiff, start, ExpressionOperand.Capture(end, SqlTypes.Date), part, SqlTypes.Int32);

    /// <summary>Computes a SQL LocalDateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> LocalDateDiff(SqlDatePart part, DateOnly start, Field<DateOnly> end) =>
        TemporalParts.Difference(FunctionId.LocalDateDiff, ExpressionOperand.Capture(start, SqlTypes.Date), end, part, SqlTypes.Int32);

    /// <summary>Computes a SQL LocalDateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> LocalDateDiff(SqlDatePart part, Field<DateOnly> start, Field<DateOnly> end) =>
        TemporalParts.Difference(FunctionId.LocalDateDiff, start, end, part, SqlTypes.Int32);

    /// <summary>Computes a SQL LocalDateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> LocalDateDiffNullable(SqlDatePart part, DateOnly? start, DateOnly? end) =>
        TemporalParts.Difference(FunctionId.LocalDateDiff, ExpressionOperand.Capture(start, SqlTypes.NullableDate), ExpressionOperand.Capture(end, SqlTypes.NullableDate), part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL LocalDateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> LocalDateDiffNullable(SqlDatePart part, Field<DateOnly?> start, DateOnly? end) =>
        TemporalParts.Difference(FunctionId.LocalDateDiff, start, ExpressionOperand.Capture(end, SqlTypes.NullableDate), part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL LocalDateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> LocalDateDiffNullable(SqlDatePart part, DateOnly? start, Field<DateOnly?> end) =>
        TemporalParts.Difference(FunctionId.LocalDateDiff, ExpressionOperand.Capture(start, SqlTypes.NullableDate), end, part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL LocalDateDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> LocalDateDiffNullable(SqlDatePart part, Field<DateOnly?> start, Field<DateOnly?> end) =>
        TemporalParts.Difference(FunctionId.LocalDateDiff, start, end, part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL LocalDateTimeDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> LocalDateTimeDiff(SqlDatePart part, DateTime start, DateTime end) =>
        TemporalParts.Difference(FunctionId.LocalDateTimeDiff, ExpressionOperand.Capture(start, SqlTypes.Timestamp), ExpressionOperand.Capture(end, SqlTypes.Timestamp), part, SqlTypes.Int32);

    /// <summary>Computes a SQL LocalDateTimeDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> LocalDateTimeDiff(SqlDatePart part, Field<DateTime> start, DateTime end) =>
        TemporalParts.Difference(FunctionId.LocalDateTimeDiff, start, ExpressionOperand.Capture(end, SqlTypes.Timestamp), part, SqlTypes.Int32);

    /// <summary>Computes a SQL LocalDateTimeDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> LocalDateTimeDiff(SqlDatePart part, DateTime start, Field<DateTime> end) =>
        TemporalParts.Difference(FunctionId.LocalDateTimeDiff, ExpressionOperand.Capture(start, SqlTypes.Timestamp), end, part, SqlTypes.Int32);

    /// <summary>Computes a SQL LocalDateTimeDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> LocalDateTimeDiff(SqlDatePart part, Field<DateTime> start, Field<DateTime> end) =>
        TemporalParts.Difference(FunctionId.LocalDateTimeDiff, start, end, part, SqlTypes.Int32);

    /// <summary>Computes a SQL LocalDateTimeDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> LocalDateTimeDiffNullable(SqlDatePart part, DateTime? start, DateTime? end) =>
        TemporalParts.Difference(FunctionId.LocalDateTimeDiff, ExpressionOperand.Capture(start, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(end, SqlTypes.NullableTimestamp), part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL LocalDateTimeDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> LocalDateTimeDiffNullable(SqlDatePart part, Field<DateTime?> start, DateTime? end) =>
        TemporalParts.Difference(FunctionId.LocalDateTimeDiff, start, ExpressionOperand.Capture(end, SqlTypes.NullableTimestamp), part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL LocalDateTimeDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> LocalDateTimeDiffNullable(SqlDatePart part, DateTime? start, Field<DateTime?> end) =>
        TemporalParts.Difference(FunctionId.LocalDateTimeDiff, ExpressionOperand.Capture(start, SqlTypes.NullableTimestamp), end, part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL LocalDateTimeDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> LocalDateTimeDiffNullable(SqlDatePart part, Field<DateTime?> start, Field<DateTime?> end) =>
        TemporalParts.Difference(FunctionId.LocalDateTimeDiff, start, end, part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL TimestampDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> TimestampDiff(SqlDatePart part, DateTime start, DateTime end) =>
        TemporalParts.Difference(FunctionId.TimestampDiff, ExpressionOperand.Capture(start, SqlTypes.Timestamp), ExpressionOperand.Capture(end, SqlTypes.Timestamp), part, SqlTypes.Int32);

    /// <summary>Computes a SQL TimestampDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> TimestampDiff(SqlDatePart part, Field<DateTime> start, DateTime end) =>
        TemporalParts.Difference(FunctionId.TimestampDiff, start, ExpressionOperand.Capture(end, SqlTypes.Timestamp), part, SqlTypes.Int32);

    /// <summary>Computes a SQL TimestampDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> TimestampDiff(SqlDatePart part, DateTime start, Field<DateTime> end) =>
        TemporalParts.Difference(FunctionId.TimestampDiff, ExpressionOperand.Capture(start, SqlTypes.Timestamp), end, part, SqlTypes.Int32);

    /// <summary>Computes a SQL TimestampDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int> TimestampDiff(SqlDatePart part, Field<DateTime> start, Field<DateTime> end) =>
        TemporalParts.Difference(FunctionId.TimestampDiff, start, end, part, SqlTypes.Int32);

    /// <summary>Computes a SQL TimestampDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> TimestampDiffNullable(SqlDatePart part, DateTime? start, DateTime? end) =>
        TemporalParts.Difference(FunctionId.TimestampDiff, ExpressionOperand.Capture(start, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(end, SqlTypes.NullableTimestamp), part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL TimestampDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> TimestampDiffNullable(SqlDatePart part, Field<DateTime?> start, DateTime? end) =>
        TemporalParts.Difference(FunctionId.TimestampDiff, start, ExpressionOperand.Capture(end, SqlTypes.NullableTimestamp), part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL TimestampDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> TimestampDiffNullable(SqlDatePart part, DateTime? start, Field<DateTime?> end) =>
        TemporalParts.Difference(FunctionId.TimestampDiff, ExpressionOperand.Capture(start, SqlTypes.NullableTimestamp), end, part, SqlTypes.NullableInt32);

    /// <summary>Computes a SQL TimestampDiff using a structural temporal unit and ordered endpoints.</summary>
    public static Field<int?> TimestampDiffNullable(SqlDatePart part, Field<DateTime?> start, Field<DateTime?> end) =>
        TemporalParts.Difference(FunctionId.TimestampDiff, start, end, part, SqlTypes.NullableInt32);
    /// <summary>Constructs the SQL Epoch operation.</summary>
    public static Field<int> Epoch(DateOnly value) =>
        ScalarFunctions.Create(FunctionId.Epoch, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Date));

    /// <summary>Constructs the SQL Epoch operation.</summary>
    public static Field<int> Epoch(Field<DateOnly> value) =>
        ScalarFunctions.Create(FunctionId.Epoch, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Epoch operation for nullable operands.</summary>
    public static Field<int?> EpochNullable(DateOnly? value) =>
        ScalarFunctions.Create(FunctionId.Epoch, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableDate));

    /// <summary>Constructs the SQL Epoch operation for nullable operands.</summary>
    public static Field<int?> EpochNullable(Field<DateOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Epoch, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Microsecond operation.</summary>
    public static Field<int> Microsecond(TimeOnly value) =>
        ScalarFunctions.Create(FunctionId.Microsecond, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Time));

    /// <summary>Constructs the SQL Microsecond operation.</summary>
    public static Field<int> Microsecond(Field<TimeOnly> value) =>
        ScalarFunctions.Create(FunctionId.Microsecond, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Microsecond operation for nullable operands.</summary>
    public static Field<int?> MicrosecondNullable(TimeOnly? value) =>
        ScalarFunctions.Create(FunctionId.Microsecond, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableTime));

    /// <summary>Constructs the SQL Microsecond operation for nullable operands.</summary>
    public static Field<int?> MicrosecondNullable(Field<TimeOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Microsecond, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Millisecond operation.</summary>
    public static Field<int> Millisecond(TimeOnly value) =>
        ScalarFunctions.Create(FunctionId.Millisecond, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.Time));

    /// <summary>Constructs the SQL Millisecond operation.</summary>
    public static Field<int> Millisecond(Field<TimeOnly> value) =>
        ScalarFunctions.Create(FunctionId.Millisecond, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Millisecond operation for nullable operands.</summary>
    public static Field<int?> MillisecondNullable(TimeOnly? value) =>
        ScalarFunctions.Create(FunctionId.Millisecond, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableTime));

    /// <summary>Constructs the SQL Millisecond operation for nullable operands.</summary>
    public static Field<int?> MillisecondNullable(Field<TimeOnly?> value) =>
        ScalarFunctions.Create(FunctionId.Millisecond, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL Timezone operation.</summary>
    public static Field<int> Timezone(SqlOffsetTime value) =>
        ScalarFunctions.Create(FunctionId.Timezone, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.OffsetTime));

    /// <summary>Constructs the SQL Timezone operation.</summary>
    public static Field<int> Timezone(Field<SqlOffsetTime> value) =>
        ScalarFunctions.Create(FunctionId.Timezone, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL Timezone operation for nullable operands.</summary>
    public static Field<int?> TimezoneNullable(SqlOffsetTime? value) =>
        ScalarFunctions.Create(FunctionId.Timezone, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableOffsetTime));

    /// <summary>Constructs the SQL Timezone operation for nullable operands.</summary>
    public static Field<int?> TimezoneNullable(Field<SqlOffsetTime?> value) =>
        ScalarFunctions.Create(FunctionId.Timezone, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL TimezoneHour operation.</summary>
    public static Field<int> TimezoneHour(SqlOffsetTime value) =>
        ScalarFunctions.Create(FunctionId.TimezoneHour, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.OffsetTime));

    /// <summary>Constructs the SQL TimezoneHour operation.</summary>
    public static Field<int> TimezoneHour(Field<SqlOffsetTime> value) =>
        ScalarFunctions.Create(FunctionId.TimezoneHour, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL TimezoneHour operation for nullable operands.</summary>
    public static Field<int?> TimezoneHourNullable(SqlOffsetTime? value) =>
        ScalarFunctions.Create(FunctionId.TimezoneHour, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableOffsetTime));

    /// <summary>Constructs the SQL TimezoneHour operation for nullable operands.</summary>
    public static Field<int?> TimezoneHourNullable(Field<SqlOffsetTime?> value) =>
        ScalarFunctions.Create(FunctionId.TimezoneHour, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL TimezoneMinute operation.</summary>
    public static Field<int> TimezoneMinute(SqlOffsetTime value) =>
        ScalarFunctions.Create(FunctionId.TimezoneMinute, SqlTypes.Int32,
            ExpressionOperand.Capture(value, SqlTypes.OffsetTime));

    /// <summary>Constructs the SQL TimezoneMinute operation.</summary>
    public static Field<int> TimezoneMinute(Field<SqlOffsetTime> value) =>
        ScalarFunctions.Create(FunctionId.TimezoneMinute, SqlTypes.Int32,
            value);

    /// <summary>Constructs the SQL TimezoneMinute operation for nullable operands.</summary>
    public static Field<int?> TimezoneMinuteNullable(SqlOffsetTime? value) =>
        ScalarFunctions.Create(FunctionId.TimezoneMinute, SqlTypes.NullableInt32,
            ExpressionOperand.Capture(value, SqlTypes.NullableOffsetTime));

    /// <summary>Constructs the SQL TimezoneMinute operation for nullable operands.</summary>
    public static Field<int?> TimezoneMinuteNullable(Field<SqlOffsetTime?> value) =>
        ScalarFunctions.Create(FunctionId.TimezoneMinute, SqlTypes.NullableInt32,
            value);

    /// <summary>Constructs the SQL OffsetDateTime operation.</summary>
    public static Field<DateTimeOffset> OffsetDateTime(DateTimeOffset value) =>
        ScalarFunctions.Create(FunctionId.OffsetDateTime, SqlTypes.TimestampTz,
            ExpressionOperand.Capture(value, SqlTypes.TimestampTz));

    /// <summary>Constructs the SQL OffsetDateTime operation.</summary>
    public static Field<DateTimeOffset> OffsetDateTime(Field<DateTimeOffset> value) =>
        TemporalParts.Identity(FunctionId.OffsetDateTime, value);

    /// <summary>Constructs the SQL OffsetDateTime operation for nullable operands.</summary>
    public static Field<DateTimeOffset?> OffsetDateTimeNullable(DateTimeOffset? value) =>
        ScalarFunctions.Create(FunctionId.OffsetDateTime, SqlTypes.NullableTimestampTz,
            ExpressionOperand.Capture(value, SqlTypes.NullableTimestampTz));

    /// <summary>Constructs the SQL OffsetDateTime operation for nullable operands.</summary>
    public static Field<DateTimeOffset?> OffsetDateTimeNullable(Field<DateTimeOffset?> value) =>
        TemporalParts.Identity(FunctionId.OffsetDateTime, value);

    /// <summary>Constructs the SQL CurrentOffsetDateTime operation.</summary>
    public static Field<DateTimeOffset> CurrentOffsetDateTime() =>
        ScalarFunctions.Create(FunctionId.CurrentOffsetDateTime, SqlTypes.TimestampTz);

    /// <summary>Converts invariant temporal text into a captured nullable DateOnly value.</summary>
    public static Field<DateOnly?> Date(string? value) =>
        DateNullable(TemporalText.Date(value));

    /// <summary>Converts invariant temporal text into a captured nullable DateOnly value.</summary>
    public static Field<DateOnly?> LocalDate(string? value) =>
        LocalDateNullable(TemporalText.Date(value));

    /// <summary>Converts invariant temporal text into a captured nullable TimeOnly value.</summary>
    public static Field<TimeOnly?> Time(string? value) =>
        TimeNullable(TemporalText.Time(value, legacy: true));

    /// <summary>Converts invariant temporal text into a captured nullable TimeOnly value.</summary>
    public static Field<TimeOnly?> LocalTime(string? value) =>
        LocalTimeNullable(TemporalText.Time(value, legacy: false));

    /// <summary>Converts invariant temporal text into a captured nullable DateTime value.</summary>
    public static Field<DateTime?> Timestamp(string? value) =>
        TimestampNullable(TemporalText.Timestamp(value, legacy: true));

    /// <summary>Converts invariant temporal text into a captured nullable DateTime value.</summary>
    public static Field<DateTime?> LocalDateTime(string? value) =>
        LocalDateTimeNullable(TemporalText.Timestamp(value, legacy: false));

    /// <summary>Converts invariant temporal text into a captured nullable DateTimeOffset value.</summary>
    public static Field<DateTimeOffset?> Instant(string? value) =>
        InstantNullable(TemporalText.Zoned(value, instant: true));

    /// <summary>Converts invariant temporal text into a captured nullable DateTimeOffset value.</summary>
    public static Field<DateTimeOffset?> OffsetDateTime(string? value) =>
        OffsetDateTimeNullable(TemporalText.Zoned(value, instant: false));

    /// <summary>Reads the server timestamp at the requested fractional precision.</summary>
    public static Field<DateTime> CurrentLocalDateTime(int precision) =>
        TemporalParts.Clock(FunctionId.CurrentLocalDateTime, precision);

    /// <summary>Reads the server timestamp at the requested fractional precision.</summary>
    public static Field<DateTime> CurrentLocalDateTime(Field<int> precision) =>
        TemporalParts.Clock(FunctionId.CurrentLocalDateTime, precision);

    /// <summary>Reads the server timestamp at the requested fractional precision.</summary>
    public static Field<DateTime> CurrentTimestamp(int precision) =>
        TemporalParts.Clock(FunctionId.CurrentTimestamp, precision);

    /// <summary>Reads the server timestamp at the requested fractional precision.</summary>
    public static Field<DateTime> CurrentTimestamp(Field<int> precision) =>
        TemporalParts.Clock(FunctionId.CurrentTimestamp, precision);

    /// <summary>Reads the server timestamp at the requested fractional precision.</summary>
    public static Field<DateTime> Now(Field<int> precision) =>
        TemporalParts.Clock(FunctionId.Now, precision);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int> Extract(DateOnly value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.Date), part, SqlTypes.Int32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> Extract<TResult>(DateOnly value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.Date), part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int> Extract(this Field<DateOnly> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, SqlTypes.Int32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> Extract<TResult>(this Field<DateOnly> value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int?> ExtractNullable(DateOnly? value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.NullableDate), part, SqlTypes.NullableInt32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> ExtractNullable<TResult>(DateOnly? value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.NullableDate), part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int?> ExtractNullable(this Field<DateOnly?> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, SqlTypes.NullableInt32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> ExtractNullable<TResult>(this Field<DateOnly?> value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int> Extract(TimeOnly value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.Time), part, SqlTypes.Int32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> Extract<TResult>(TimeOnly value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.Time), part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int> Extract(this Field<TimeOnly> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, SqlTypes.Int32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> Extract<TResult>(this Field<TimeOnly> value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int?> ExtractNullable(TimeOnly? value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.NullableTime), part, SqlTypes.NullableInt32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> ExtractNullable<TResult>(TimeOnly? value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.NullableTime), part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int?> ExtractNullable(this Field<TimeOnly?> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, SqlTypes.NullableInt32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> ExtractNullable<TResult>(this Field<TimeOnly?> value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int> Extract(DateTime value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.Timestamp), part, SqlTypes.Int32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> Extract<TResult>(DateTime value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.Timestamp), part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int> Extract(this Field<DateTime> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, SqlTypes.Int32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> Extract<TResult>(this Field<DateTime> value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int?> ExtractNullable(DateTime? value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), part, SqlTypes.NullableInt32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> ExtractNullable<TResult>(DateTime? value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int?> ExtractNullable(this Field<DateTime?> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, SqlTypes.NullableInt32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> ExtractNullable<TResult>(this Field<DateTime?> value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int> Extract(DateTimeOffset value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.TimestampTz), part, SqlTypes.Int32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> Extract<TResult>(DateTimeOffset value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.TimestampTz), part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int> Extract(this Field<DateTimeOffset> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, SqlTypes.Int32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> Extract<TResult>(this Field<DateTimeOffset> value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int?> ExtractNullable(DateTimeOffset? value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.NullableTimestampTz), part, SqlTypes.NullableInt32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> ExtractNullable<TResult>(DateTimeOffset? value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.NullableTimestampTz), part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int?> ExtractNullable(this Field<DateTimeOffset?> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, SqlTypes.NullableInt32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> ExtractNullable<TResult>(this Field<DateTimeOffset?> value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int> Extract(SqlOffsetTime value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.OffsetTime), part, SqlTypes.Int32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> Extract<TResult>(SqlOffsetTime value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.OffsetTime), part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int> Extract(this Field<SqlOffsetTime> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, SqlTypes.Int32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> Extract<TResult>(this Field<SqlOffsetTime> value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int?> ExtractNullable(SqlOffsetTime? value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.NullableOffsetTime), part, SqlTypes.NullableInt32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> ExtractNullable<TResult>(SqlOffsetTime? value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, ExpressionOperand.Capture(value, SqlTypes.NullableOffsetTime), part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<int?> ExtractNullable(this Field<SqlOffsetTime?> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, SqlTypes.NullableInt32);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<TResult> ExtractNullable<TResult>(this Field<SqlOffsetTime?> value, SqlDatePart part, SqlType<TResult> resultType) =>
        TemporalParts.Extract(FunctionId.Extract, value, part, resultType);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long> ExtractLarge(DateOnly value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, ExpressionOperand.Capture(value, SqlTypes.Date), part, SqlTypes.Int64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long> ExtractLarge(this Field<DateOnly> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, value, part, SqlTypes.Int64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long?> ExtractLargeNullable(DateOnly? value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, ExpressionOperand.Capture(value, SqlTypes.NullableDate), part, SqlTypes.NullableInt64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long?> ExtractLargeNullable(this Field<DateOnly?> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, value, part, SqlTypes.NullableInt64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long> ExtractLarge(TimeOnly value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, ExpressionOperand.Capture(value, SqlTypes.Time), part, SqlTypes.Int64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long> ExtractLarge(this Field<TimeOnly> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, value, part, SqlTypes.Int64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long?> ExtractLargeNullable(TimeOnly? value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, ExpressionOperand.Capture(value, SqlTypes.NullableTime), part, SqlTypes.NullableInt64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long?> ExtractLargeNullable(this Field<TimeOnly?> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, value, part, SqlTypes.NullableInt64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long> ExtractLarge(DateTime value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, ExpressionOperand.Capture(value, SqlTypes.Timestamp), part, SqlTypes.Int64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long> ExtractLarge(this Field<DateTime> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, value, part, SqlTypes.Int64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long?> ExtractLargeNullable(DateTime? value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, ExpressionOperand.Capture(value, SqlTypes.NullableTimestamp), part, SqlTypes.NullableInt64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long?> ExtractLargeNullable(this Field<DateTime?> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, value, part, SqlTypes.NullableInt64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long> ExtractLarge(DateTimeOffset value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, ExpressionOperand.Capture(value, SqlTypes.TimestampTz), part, SqlTypes.Int64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long> ExtractLarge(this Field<DateTimeOffset> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, value, part, SqlTypes.Int64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long?> ExtractLargeNullable(DateTimeOffset? value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, ExpressionOperand.Capture(value, SqlTypes.NullableTimestampTz), part, SqlTypes.NullableInt64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long?> ExtractLargeNullable(this Field<DateTimeOffset?> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, value, part, SqlTypes.NullableInt64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long> ExtractLarge(SqlOffsetTime value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, ExpressionOperand.Capture(value, SqlTypes.OffsetTime), part, SqlTypes.Int64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long> ExtractLarge(this Field<SqlOffsetTime> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, value, part, SqlTypes.Int64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long?> ExtractLargeNullable(SqlOffsetTime? value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, ExpressionOperand.Capture(value, SqlTypes.NullableOffsetTime), part, SqlTypes.NullableInt64);

    /// <summary>Extracts a structural date or clock component as the specified SQL numeric result.</summary>
    public static Field<long?> ExtractLargeNullable(this Field<SqlOffsetTime?> value, SqlDatePart part) =>
        TemporalParts.Extract(FunctionId.ExtractLarge, value, part, SqlTypes.NullableInt64);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan> TimestampDiff(DateTime first, DateTime second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, ExpressionOperand.Capture(first, SqlTypes.Timestamp), ExpressionOperand.Capture(second, SqlTypes.Timestamp), SqlTypes.DayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan> TimestampDiff(DateTime first, Field<DateTime> second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, ExpressionOperand.Capture(first, SqlTypes.Timestamp), second, SqlTypes.DayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan> TimestampDiff(Field<DateTime> first, DateTime second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, first, ExpressionOperand.Capture(second, SqlTypes.Timestamp), SqlTypes.DayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan> TimestampDiff(Field<DateTime> first, Field<DateTime> second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, first, second, SqlTypes.DayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> TimestampDiffNullable(Field<DateTime> first, DateTime? second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, first, ExpressionOperand.Capture(second, SqlTypes.NullableTimestamp), SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> TimestampDiffNullable(Field<DateTime> first, Field<DateTime?> second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, first, second, SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> TimestampDiffNullable(DateTime? first, Field<DateTime> second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, ExpressionOperand.Capture(first, SqlTypes.NullableTimestamp), second, SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> TimestampDiffNullable(Field<DateTime?> first, Field<DateTime> second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, first, second, SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> TimestampDiffNullable(DateTime? first, DateTime? second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, ExpressionOperand.Capture(first, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(second, SqlTypes.NullableTimestamp), SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> TimestampDiffNullable(DateTime? first, Field<DateTime?> second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, ExpressionOperand.Capture(first, SqlTypes.NullableTimestamp), second, SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> TimestampDiffNullable(Field<DateTime?> first, DateTime? second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, first, ExpressionOperand.Capture(second, SqlTypes.NullableTimestamp), SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> TimestampDiffNullable(Field<DateTime?> first, Field<DateTime?> second) =>
        TemporalParts.Duration(FunctionId.TimestampDiff, first, second, SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan> LocalDateTimeDiff(DateTime first, DateTime second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, ExpressionOperand.Capture(first, SqlTypes.Timestamp), ExpressionOperand.Capture(second, SqlTypes.Timestamp), SqlTypes.DayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan> LocalDateTimeDiff(DateTime first, Field<DateTime> second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, ExpressionOperand.Capture(first, SqlTypes.Timestamp), second, SqlTypes.DayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan> LocalDateTimeDiff(Field<DateTime> first, DateTime second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, first, ExpressionOperand.Capture(second, SqlTypes.Timestamp), SqlTypes.DayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan> LocalDateTimeDiff(Field<DateTime> first, Field<DateTime> second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, first, second, SqlTypes.DayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> LocalDateTimeDiffNullable(Field<DateTime> first, DateTime? second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, first, ExpressionOperand.Capture(second, SqlTypes.NullableTimestamp), SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> LocalDateTimeDiffNullable(Field<DateTime> first, Field<DateTime?> second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, first, second, SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> LocalDateTimeDiffNullable(DateTime? first, Field<DateTime> second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, ExpressionOperand.Capture(first, SqlTypes.NullableTimestamp), second, SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> LocalDateTimeDiffNullable(Field<DateTime?> first, Field<DateTime> second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, first, second, SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> LocalDateTimeDiffNullable(DateTime? first, DateTime? second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, ExpressionOperand.Capture(first, SqlTypes.NullableTimestamp), ExpressionOperand.Capture(second, SqlTypes.NullableTimestamp), SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> LocalDateTimeDiffNullable(DateTime? first, Field<DateTime?> second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, ExpressionOperand.Capture(first, SqlTypes.NullableTimestamp), second, SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> LocalDateTimeDiffNullable(Field<DateTime?> first, DateTime? second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, first, ExpressionOperand.Capture(second, SqlTypes.NullableTimestamp), SqlTypes.NullableDayToSecond);

    /// <summary>Returns the signed elapsed duration of the first local timestamp minus the second.</summary>
    public static Field<TimeSpan?> LocalDateTimeDiffNullable(Field<DateTime?> first, Field<DateTime?> second) =>
        TemporalParts.Duration(FunctionId.LocalDateTimeDiff, first, second, SqlTypes.NullableDayToSecond);
}
