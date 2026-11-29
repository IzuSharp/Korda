using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>An immutable INSERT with 1 typed input column(s).</summary>
public sealed class InsertRows<T1> : InsertRowSet<InsertRows<T1>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1> Values(Field<T1> v1) =>
        Copy(Command.Values(new IField[] { v1 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1> Values(T1 v1) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1> Values(RowExpression<T1> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1> Values(Row<T1> row) => Values(row.Value1);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1> ValuesOfRows(params RowExpression<T1>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1> ValuesOfRows(IEnumerable<RowExpression<T1>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1> ValuesOfRecords(params Row<T1>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1> ValuesOfRecords(IEnumerable<Row<T1>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<T1> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1> Columns<T1>(this InsertBuilder command, Field<T1> c1)
    {
        ImmutableArray<IField> fields = [c1];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1> InsertInto<T1>(Table table, RowExpression<T1> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 2 typed input column(s).</summary>
public sealed class InsertRows<T1, T2> : InsertRowSet<InsertRows<T1, T2>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2> Values(Field<T1> v1, Field<T2> v2) =>
        Copy(Command.Values(new IField[] { v1, v2 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2> Values(T1 v1, T2 v2) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2> Values(RowExpression<T1, T2> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2> Values(Row<T1, T2> row) => Values(row.Value1, row.Value2);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2> ValuesOfRows(params RowExpression<T1, T2>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2> ValuesOfRows(IEnumerable<RowExpression<T1, T2>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2> ValuesOfRecords(params Row<T1, T2>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2> ValuesOfRecords(IEnumerable<Row<T1, T2>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2> Columns<T1, T2>(this InsertBuilder command, Field<T1> c1, Field<T2> c2)
    {
        ImmutableArray<IField> fields = [c1, c2];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2> InsertInto<T1, T2>(Table table, RowExpression<T1, T2> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 3 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3> : InsertRowSet<InsertRows<T1, T2, T3>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3) =>
        Copy(Command.Values(new IField[] { v1, v2, v3 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3> Values(T1 v1, T2 v2, T3 v3) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3> Values(RowExpression<T1, T2, T3> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3> Values(Row<T1, T2, T3> row) => Values(row.Value1, row.Value2, row.Value3);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3> ValuesOfRows(params RowExpression<T1, T2, T3>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3> ValuesOfRecords(params Row<T1, T2, T3>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3> ValuesOfRecords(IEnumerable<Row<T1, T2, T3>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3> Columns<T1, T2, T3>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3)
    {
        ImmutableArray<IField> fields = [c1, c2, c3];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3> InsertInto<T1, T2, T3>(Table table, RowExpression<T1, T2, T3> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 4 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4> : InsertRowSet<InsertRows<T1, T2, T3, T4>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4> Values(T1 v1, T2 v2, T3 v3, T4 v4) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4> Values(RowExpression<T1, T2, T3, T4> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4> Values(Row<T1, T2, T3, T4> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4> ValuesOfRows(params RowExpression<T1, T2, T3, T4>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4> ValuesOfRecords(params Row<T1, T2, T3, T4>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4> Columns<T1, T2, T3, T4>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4> InsertInto<T1, T2, T3, T4>(Table table, RowExpression<T1, T2, T3, T4> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 5 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5> Values(RowExpression<T1, T2, T3, T4, T5> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5> Values(Row<T1, T2, T3, T4, T5> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5> ValuesOfRecords(params Row<T1, T2, T3, T4, T5>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5> Columns<T1, T2, T3, T4, T5>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5> InsertInto<T1, T2, T3, T4, T5>(Table table, RowExpression<T1, T2, T3, T4, T5> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 6 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6> Values(RowExpression<T1, T2, T3, T4, T5, T6> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6> Values(Row<T1, T2, T3, T4, T5, T6> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6> Columns<T1, T2, T3, T4, T5, T6>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6> InsertInto<T1, T2, T3, T4, T5, T6>(Table table, RowExpression<T1, T2, T3, T4, T5, T6> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 7 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7> Values(Row<T1, T2, T3, T4, T5, T6, T7> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7> Columns<T1, T2, T3, T4, T5, T6, T7>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7> InsertInto<T1, T2, T3, T4, T5, T6, T7>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 8 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> Columns<T1, T2, T3, T4, T5, T6, T7, T8>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 9 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 10 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 11 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 12 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11, Field<T12> v12) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11, v12 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11, T12 v12) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type),
            Sql.Value(v12, ((Field<T12>)Fields[11]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11, row.Value12);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11, Field<T12> c12)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11, c12];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 13 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11, Field<T12> v12, Field<T13> v13) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11, v12, v13 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11, T12 v12, T13 v13) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type),
            Sql.Value(v12, ((Field<T12>)Fields[11]).Type),
            Sql.Value(v13, ((Field<T13>)Fields[12]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11, row.Value12, row.Value13);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11, Field<T12> c12, Field<T13> c13)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11, c12, c13];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 14 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11, Field<T12> v12, Field<T13> v13, Field<T14> v14) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11, v12, v13, v14 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11, T12 v12, T13 v13, T14 v14) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type),
            Sql.Value(v12, ((Field<T12>)Fields[11]).Type),
            Sql.Value(v13, ((Field<T13>)Fields[12]).Type),
            Sql.Value(v14, ((Field<T14>)Fields[13]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11, row.Value12, row.Value13, row.Value14);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11, Field<T12> c12, Field<T13> c13, Field<T14> c14)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11, c12, c13, c14];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 15 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11, Field<T12> v12, Field<T13> v13, Field<T14> v14, Field<T15> v15) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11, v12, v13, v14, v15 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11, T12 v12, T13 v13, T14 v14, T15 v15) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type),
            Sql.Value(v12, ((Field<T12>)Fields[11]).Type),
            Sql.Value(v13, ((Field<T13>)Fields[12]).Type),
            Sql.Value(v14, ((Field<T14>)Fields[13]).Type),
            Sql.Value(v15, ((Field<T15>)Fields[14]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11, row.Value12, row.Value13, row.Value14, row.Value15);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11, Field<T12> c12, Field<T13> c13, Field<T14> c14, Field<T15> c15)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11, c12, c13, c14, c15];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 16 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11, Field<T12> v12, Field<T13> v13, Field<T14> v14, Field<T15> v15, Field<T16> v16) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11, v12, v13, v14, v15, v16 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11, T12 v12, T13 v13, T14 v14, T15 v15, T16 v16) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type),
            Sql.Value(v12, ((Field<T12>)Fields[11]).Type),
            Sql.Value(v13, ((Field<T13>)Fields[12]).Type),
            Sql.Value(v14, ((Field<T14>)Fields[13]).Type),
            Sql.Value(v15, ((Field<T15>)Fields[14]).Type),
            Sql.Value(v16, ((Field<T16>)Fields[15]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11, row.Value12, row.Value13, row.Value14, row.Value15, row.Value16);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11, Field<T12> c12, Field<T13> c13, Field<T14> c14, Field<T15> c15, Field<T16> c16)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11, c12, c13, c14, c15, c16];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 17 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11, Field<T12> v12, Field<T13> v13, Field<T14> v14, Field<T15> v15, Field<T16> v16, Field<T17> v17) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11, v12, v13, v14, v15, v16, v17 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11, T12 v12, T13 v13, T14 v14, T15 v15, T16 v16, T17 v17) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type),
            Sql.Value(v12, ((Field<T12>)Fields[11]).Type),
            Sql.Value(v13, ((Field<T13>)Fields[12]).Type),
            Sql.Value(v14, ((Field<T14>)Fields[13]).Type),
            Sql.Value(v15, ((Field<T15>)Fields[14]).Type),
            Sql.Value(v16, ((Field<T16>)Fields[15]).Type),
            Sql.Value(v17, ((Field<T17>)Fields[16]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11, row.Value12, row.Value13, row.Value14, row.Value15, row.Value16, row.Value17);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11, Field<T12> c12, Field<T13> c13, Field<T14> c14, Field<T15> c15, Field<T16> c16, Field<T17> c17)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11, c12, c13, c14, c15, c16, c17];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 18 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11, Field<T12> v12, Field<T13> v13, Field<T14> v14, Field<T15> v15, Field<T16> v16, Field<T17> v17, Field<T18> v18) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11, v12, v13, v14, v15, v16, v17, v18 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11, T12 v12, T13 v13, T14 v14, T15 v15, T16 v16, T17 v17, T18 v18) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type),
            Sql.Value(v12, ((Field<T12>)Fields[11]).Type),
            Sql.Value(v13, ((Field<T13>)Fields[12]).Type),
            Sql.Value(v14, ((Field<T14>)Fields[13]).Type),
            Sql.Value(v15, ((Field<T15>)Fields[14]).Type),
            Sql.Value(v16, ((Field<T16>)Fields[15]).Type),
            Sql.Value(v17, ((Field<T17>)Fields[16]).Type),
            Sql.Value(v18, ((Field<T18>)Fields[17]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11, row.Value12, row.Value13, row.Value14, row.Value15, row.Value16, row.Value17, row.Value18);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11, Field<T12> c12, Field<T13> c13, Field<T14> c14, Field<T15> c15, Field<T16> c16, Field<T17> c17, Field<T18> c18)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11, c12, c13, c14, c15, c16, c17, c18];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 19 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11, Field<T12> v12, Field<T13> v13, Field<T14> v14, Field<T15> v15, Field<T16> v16, Field<T17> v17, Field<T18> v18, Field<T19> v19) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11, v12, v13, v14, v15, v16, v17, v18, v19 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11, T12 v12, T13 v13, T14 v14, T15 v15, T16 v16, T17 v17, T18 v18, T19 v19) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type),
            Sql.Value(v12, ((Field<T12>)Fields[11]).Type),
            Sql.Value(v13, ((Field<T13>)Fields[12]).Type),
            Sql.Value(v14, ((Field<T14>)Fields[13]).Type),
            Sql.Value(v15, ((Field<T15>)Fields[14]).Type),
            Sql.Value(v16, ((Field<T16>)Fields[15]).Type),
            Sql.Value(v17, ((Field<T17>)Fields[16]).Type),
            Sql.Value(v18, ((Field<T18>)Fields[17]).Type),
            Sql.Value(v19, ((Field<T19>)Fields[18]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11, row.Value12, row.Value13, row.Value14, row.Value15, row.Value16, row.Value17, row.Value18, row.Value19);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11, Field<T12> c12, Field<T13> c13, Field<T14> c14, Field<T15> c15, Field<T16> c16, Field<T17> c17, Field<T18> c18, Field<T19> c19)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11, c12, c13, c14, c15, c16, c17, c18, c19];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 20 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11, Field<T12> v12, Field<T13> v13, Field<T14> v14, Field<T15> v15, Field<T16> v16, Field<T17> v17, Field<T18> v18, Field<T19> v19, Field<T20> v20) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11, v12, v13, v14, v15, v16, v17, v18, v19, v20 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11, T12 v12, T13 v13, T14 v14, T15 v15, T16 v16, T17 v17, T18 v18, T19 v19, T20 v20) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type),
            Sql.Value(v12, ((Field<T12>)Fields[11]).Type),
            Sql.Value(v13, ((Field<T13>)Fields[12]).Type),
            Sql.Value(v14, ((Field<T14>)Fields[13]).Type),
            Sql.Value(v15, ((Field<T15>)Fields[14]).Type),
            Sql.Value(v16, ((Field<T16>)Fields[15]).Type),
            Sql.Value(v17, ((Field<T17>)Fields[16]).Type),
            Sql.Value(v18, ((Field<T18>)Fields[17]).Type),
            Sql.Value(v19, ((Field<T19>)Fields[18]).Type),
            Sql.Value(v20, ((Field<T20>)Fields[19]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11, row.Value12, row.Value13, row.Value14, row.Value15, row.Value16, row.Value17, row.Value18, row.Value19, row.Value20);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11, Field<T12> c12, Field<T13> c13, Field<T14> c14, Field<T15> c15, Field<T16> c16, Field<T17> c17, Field<T18> c18, Field<T19> c19, Field<T20> c20)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11, c12, c13, c14, c15, c16, c17, c18, c19, c20];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 21 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11, Field<T12> v12, Field<T13> v13, Field<T14> v14, Field<T15> v15, Field<T16> v16, Field<T17> v17, Field<T18> v18, Field<T19> v19, Field<T20> v20, Field<T21> v21) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11, v12, v13, v14, v15, v16, v17, v18, v19, v20, v21 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11, T12 v12, T13 v13, T14 v14, T15 v15, T16 v16, T17 v17, T18 v18, T19 v19, T20 v20, T21 v21) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type),
            Sql.Value(v12, ((Field<T12>)Fields[11]).Type),
            Sql.Value(v13, ((Field<T13>)Fields[12]).Type),
            Sql.Value(v14, ((Field<T14>)Fields[13]).Type),
            Sql.Value(v15, ((Field<T15>)Fields[14]).Type),
            Sql.Value(v16, ((Field<T16>)Fields[15]).Type),
            Sql.Value(v17, ((Field<T17>)Fields[16]).Type),
            Sql.Value(v18, ((Field<T18>)Fields[17]).Type),
            Sql.Value(v19, ((Field<T19>)Fields[18]).Type),
            Sql.Value(v20, ((Field<T20>)Fields[19]).Type),
            Sql.Value(v21, ((Field<T21>)Fields[20]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11, row.Value12, row.Value13, row.Value14, row.Value15, row.Value16, row.Value17, row.Value18, row.Value19, row.Value20, row.Value21);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11, Field<T12> c12, Field<T13> c13, Field<T14> c14, Field<T15> c15, Field<T16> c16, Field<T17> c17, Field<T18> c18, Field<T19> c19, Field<T20> c20, Field<T21> c21)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11, c12, c13, c14, c15, c16, c17, c18, c19, c20, c21];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}

/// <summary>An immutable INSERT with 22 typed input column(s).</summary>
public sealed class InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> : InsertRowSet<InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>
{
    internal InsertRows(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one row of typed SQL expressions.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> Values(Field<T1> v1, Field<T2> v2, Field<T3> v3, Field<T4> v4, Field<T5> v5, Field<T6> v6, Field<T7> v7, Field<T8> v8, Field<T9> v9, Field<T10> v10, Field<T11> v11, Field<T12> v12, Field<T13> v13, Field<T14> v14, Field<T15> v15, Field<T16> v16, Field<T17> v17, Field<T18> v18, Field<T19> v19, Field<T20> v20, Field<T21> v21, Field<T22> v22) =>
        Copy(Command.Values(new IField[] { v1, v2, v3, v4, v5, v6, v7, v8, v9, v10, v11, v12, v13, v14, v15, v16, v17, v18, v19, v20, v21, v22 }));

    /// <summary>Freezes one row of CLR inputs using the corresponding target column types.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> Values(T1 v1, T2 v2, T3 v3, T4 v4, T5 v5, T6 v6, T7 v7, T8 v8, T9 v9, T10 v10, T11 v11, T12 v12, T13 v13, T14 v14, T15 v15, T16 v16, T17 v17, T18 v18, T19 v19, T20 v20, T21 v21, T22 v22) =>
        Values(
            Sql.Value(v1, ((Field<T1>)Fields[0]).Type),
            Sql.Value(v2, ((Field<T2>)Fields[1]).Type),
            Sql.Value(v3, ((Field<T3>)Fields[2]).Type),
            Sql.Value(v4, ((Field<T4>)Fields[3]).Type),
            Sql.Value(v5, ((Field<T5>)Fields[4]).Type),
            Sql.Value(v6, ((Field<T6>)Fields[5]).Type),
            Sql.Value(v7, ((Field<T7>)Fields[6]).Type),
            Sql.Value(v8, ((Field<T8>)Fields[7]).Type),
            Sql.Value(v9, ((Field<T9>)Fields[8]).Type),
            Sql.Value(v10, ((Field<T10>)Fields[9]).Type),
            Sql.Value(v11, ((Field<T11>)Fields[10]).Type),
            Sql.Value(v12, ((Field<T12>)Fields[11]).Type),
            Sql.Value(v13, ((Field<T13>)Fields[12]).Type),
            Sql.Value(v14, ((Field<T14>)Fields[13]).Type),
            Sql.Value(v15, ((Field<T15>)Fields[14]).Type),
            Sql.Value(v16, ((Field<T16>)Fields[15]).Type),
            Sql.Value(v17, ((Field<T17>)Fields[16]).Type),
            Sql.Value(v18, ((Field<T18>)Fields[17]).Type),
            Sql.Value(v19, ((Field<T19>)Fields[18]).Type),
            Sql.Value(v20, ((Field<T20>)Fields[19]).Type),
            Sql.Value(v21, ((Field<T21>)Fields[20]).Type),
            Sql.Value(v22, ((Field<T22>)Fields[21]).Type));

    /// <summary>Appends a typed SQL row expression.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> Values(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends the values of a closed CLR record.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> Values(Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> row) => Values(row.Value1, row.Value2, row.Value3, row.Value4, row.Value5, row.Value6, row.Value7, row.Value8, row.Value9, row.Value10, row.Value11, row.Value12, row.Value13, row.Value14, row.Value15, row.Value16, row.Value17, row.Value18, row.Value19, row.Value20, row.Value21, row.Value22);

    /// <summary>Appends the typed rows in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> ValuesOfRows(params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>[] rows) =>
        ValuesOfRows((IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>)rows);

    /// <summary>Appends the typed rows in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> ValuesOfRows(IEnumerable<RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Appends the typed records in order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> ValuesOfRecords(params Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>[] rows) =>
        ValuesOfRecords((IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>)rows);

    /// <summary>Appends the typed records in enumeration order.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> ValuesOfRecords(IEnumerable<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> rows) =>
        Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses one SELECT whose projected carriers match the input schema.</summary>
    public InsertBuilder Select(Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Declares typed INSERT columns in the supplied order.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> Columns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this InsertBuilder command, Field<T1> c1, Field<T2> c2, Field<T3> c3, Field<T4> c4, Field<T5> c5, Field<T6> c6, Field<T7> c7, Field<T8> c8, Field<T9> c9, Field<T10> c10, Field<T11> c11, Field<T12> c12, Field<T13> c13, Field<T14> c14, Field<T15> c15, Field<T16> c16, Field<T17> c17, Field<T18> c18, Field<T19> c19, Field<T20> c20, Field<T21> c21, Field<T22> c22)
    {
        ImmutableArray<IField> fields = [c1, c2, c3, c4, c5, c6, c7, c8, c9, c10, c11, c12, c13, c14, c15, c16, c17, c18, c19, c20, c21, c22];
        return new(DeclareInsertColumns(command, fields), fields);
    }
}

public static partial class Sql
{
    /// <summary>Begins a typed INSERT using the physical columns of the declared row.</summary>
    public static InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(Table table, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> columns) =>
        new(DmlOperations.DeclareInsertColumns(InsertInto(table), columns.Fields), columns.Fields);
}
