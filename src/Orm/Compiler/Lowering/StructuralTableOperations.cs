using System.Collections.ObjectModel;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralTableOperations
{
    internal static object? SampleTableCall(SampleTable sample, string method, object?[] operands) =>
        (method, operands) switch
        {
            (nameof(SampleTable.GetMethod), []) => sample.GetMethod(),
            (nameof(SampleTable.GetSizeType), []) => sample.GetSizeType(),
            (nameof(SampleTable.GetTable), []) => sample.GetTable(),
            (nameof(SampleTable.Percent), []) => sample.Percent(),
            (nameof(SampleTable.Repeatable), [IField value]) => sample.Repeatable(value),
            (nameof(SampleTable.Rows), []) => sample.Rows(),
            (nameof(SampleTable.WithMethod), [SampleMethod algorithm]) => sample.WithMethod(algorithm),
            (nameof(SampleTable.WithMethod), [null]) => sample.WithMethod(null),
            (nameof(SampleTable.WithSeed), [IField value]) => sample.WithSeed(value),
            (nameof(SampleTable.WithSeed), [null]) => sample.WithSeed(null),
            (nameof(SampleTable.WithSize), [IField value]) => sample.WithSize(value),
            (nameof(SampleTable.WithSizeType), [SampleSizeType unit]) => sample.WithSizeType(unit),
            (nameof(SampleTable.WithSizeType), [null]) => sample.WithSizeType(null),
            (nameof(SampleTable.WithTable), [TableLike table]) => sample.WithTable(table),
            _ => throw new ArgumentException("Invalid operands for SampleTable.")
        };

    internal static object? SelectRelationsCall(string method, object?[] operands) =>
        (method, operands) switch
        {
            (nameof(SelectRelations.AddFrom), [Query<object> query, TableLike table]) => SelectRelations.AddFrom(query, table),
            (nameof(SelectRelations.AddFrom), [Query<object> query, TableLike[] tables]) => SelectRelations.AddFrom(query, tables),
            (nameof(SelectRelations.AddFrom), [Query<object> query, ReadOnlyCollection<TableLike> tables]) => SelectRelations.AddFrom(query, tables),
            (nameof(SelectRelations.From), [Query<object> query, SqlFragment fragment, string alias, ResultShape output]) => SelectRelations.From(query, fragment, alias, output),
            (nameof(SelectRelations.From), [Query<object> query, SqlName name]) => SelectRelations.From(query, name),
            (nameof(SelectRelations.From), [Query<object> query, SqlProfile profile, string text, string alias, ResultShape output, IField firstBinding, IField[] remainingBindings]) => SelectRelations.From(query, profile, text, alias, output, firstBinding, remainingBindings),
            (nameof(SelectRelations.From), [Query<object> query, SqlProfile profile, string text, string alias, ResultShape output, SqlTemplatePart[] parts]) => SelectRelations.From(query, profile, text, alias, output, parts),
            (nameof(SelectRelations.From), [Query<object> query, TableLike[] tables]) => SelectRelations.From(query, tables),
            (nameof(SelectRelations.From), [Query<object> query, ReadOnlyCollection<TableLike> tables]) => SelectRelations.From(query, tables),
            (nameof(SelectRelations.GetFrom), [Query<object> query]) => SelectRelations.GetFrom(query),
            (nameof(SelectRelations.WithFrom), [Query<object> query, SqlFromClause group]) => SelectRelations.WithFrom(query, group),
            (nameof(SelectRelations.WithFrom), [Query<object> query, ReadOnlyCollection<TableLike> tables]) => SelectRelations.WithFrom(query, tables),
            _ => throw new ArgumentException("Invalid operands for SelectRelations.")
        };

    internal static object? SqlCall(string method, object?[] operands) =>
        (method, operands) switch
        {
            (nameof(Sql.Dual), []) => Sql.Dual(),
            (nameof(Sql.GenerateSeries), [Field<int> start, Field<int> end]) => Sql.GenerateSeries(start, end),
            (nameof(Sql.GenerateSeries), [Field<int> start, Field<int> end, Field<int> step]) => Sql.GenerateSeries(start, end, step),
            (nameof(Sql.Lateral), [TableLike table]) => Sql.Lateral(table),
            (nameof(Sql.RowsFrom), [TableFunction[] inputs]) => Sql.RowsFrom(inputs),
            (nameof(Sql.Values), [RowExpressionN[] rows]) => Sql.Values(rows),
            (nameof(Sql.NoPath), []) => Sql.NoPath(),
            (nameof(Sql.NoTable), []) => Sql.NoTable(),
            (nameof(Sql.Only), [Table table]) => Sql.Only(table),
            (nameof(Sql.TableFrom), [Query<object> query, string alias]) => Sql.TableFrom(query, alias),
            _ => throw new ArgumentException("Invalid operands for Sql.")
        };

    internal static object? TableAliasesCall(string method, object?[] operands) =>
        (method, operands) switch
        {
            (nameof(TableAliases.As), [TableLike source, SqlName alias]) => TableAliases.As(source, alias),
            (nameof(TableAliases.As), [TableLike source, SqlName alias, SqlName[] columns]) => TableAliases.As(source, alias, columns),
            (nameof(TableAliases.As), [TableLike source, SqlName alias, ReadOnlyCollection<SqlName> columns]) => TableAliases.As(source, alias, columns),
            (nameof(TableAliases.As), [TableLike source, TableLike alias]) => TableAliases.As(source, alias),
            (nameof(TableAliases.As), [TableLike source, TableLike alias, IField[] columns]) => TableAliases.As(source, alias, columns),
            (nameof(TableAliases.As), [TableLike source, TableLike alias, ReadOnlyCollection<IField> columns]) => TableAliases.As(source, alias, columns),
            (nameof(TableAliases.As), [TableLike source, string alias]) => TableAliases.As(source, alias),
            (nameof(TableAliases.As), [TableLike source, string alias, ReadOnlyCollection<string> columns]) => TableAliases.As(source, alias, columns),
            (nameof(TableAliases.As), [TableLike source, string alias, string[] columns]) => TableAliases.As(source, alias, columns),
            (nameof(TableAliases.AsTable), [TableLike source]) => TableAliases.AsTable(source),
            (nameof(TableAliases.AsTable), [TableLike source, SqlName alias]) => TableAliases.AsTable(source, alias),
            (nameof(TableAliases.AsTable), [TableLike source, SqlName alias, SqlName[] columns]) => TableAliases.AsTable(source, alias, columns),
            (nameof(TableAliases.AsTable), [TableLike source, SqlName alias, ReadOnlyCollection<SqlName> columns]) => TableAliases.AsTable(source, alias, columns),
            (nameof(TableAliases.AsTable), [TableLike source, TableLike alias]) => TableAliases.AsTable(source, alias),
            (nameof(TableAliases.AsTable), [TableLike source, TableLike alias, IField[] columns]) => TableAliases.AsTable(source, alias, columns),
            (nameof(TableAliases.AsTable), [TableLike source, TableLike alias, ReadOnlyCollection<IField> columns]) => TableAliases.AsTable(source, alias, columns),
            (nameof(TableAliases.AsTable), [TableLike source, string alias]) => TableAliases.AsTable(source, alias),
            (nameof(TableAliases.AsTable), [TableLike source, string alias, ReadOnlyCollection<string> columns]) => TableAliases.AsTable(source, alias, columns),
            (nameof(TableAliases.AsTable), [TableLike source, string alias, string[] columns]) => TableAliases.AsTable(source, alias, columns),
            (nameof(TableAliases.GetAlias), [TableLike source]) => TableAliases.GetAlias(source),
            (nameof(TableAliases.GetAliased), [TableLike source]) => TableAliases.GetAliased(source),
            (nameof(TableAliases.GetTable), [TableLike source]) => TableAliases.GetTable(source),
            (nameof(TableAliases.Where), [TableLike source, Condition predicate]) => TableAliases.Where(source, predicate),
            (nameof(TableAliases.Where), [TableLike source, Condition[] predicates]) => TableAliases.Where(source, predicates),
            (nameof(TableAliases.Where), [TableLike source, Field<bool> predicate]) => TableAliases.Where(source, predicate),
            (nameof(TableAliases.Where), [TableLike source, Field<bool?> predicate]) => TableAliases.Where(source, predicate),
            (nameof(TableAliases.Where), [TableLike source, SqlFragment predicate]) => TableAliases.Where(source, predicate),
            (nameof(TableAliases.Where), [TableLike source, SqlProfile profile, string text, IField first, IField[] rest]) => TableAliases.Where(source, profile, text, first, rest),
            (nameof(TableAliases.Where), [TableLike source, SqlProfile profile, string text, SqlTemplatePart[] children]) => TableAliases.Where(source, profile, text, children),
            (nameof(TableAliases.Where), [TableLike source, ReadOnlyCollection<Condition> predicates]) => TableAliases.Where(source, predicates),
            (nameof(TableAliases.WhereExists), [TableLike source, TableLike table]) => TableAliases.WhereExists(source, table),
            (nameof(TableAliases.WhereExists), [TableLike source, Query<object> query]) => TableAliases.WhereExists(source, query),
            (nameof(TableAliases.WhereNotExists), [TableLike source, TableLike table]) => TableAliases.WhereNotExists(source, table),
            (nameof(TableAliases.WhereNotExists), [TableLike source, Query<object> query]) => TableAliases.WhereNotExists(source, query),
            _ => throw new ArgumentException("Invalid operands for TableAliases.")
        };

    internal static object Function(TableFunction table, string method, object?[] arguments) =>
        (method, arguments) switch
        {
            (nameof(TableFunction.As), [string alias, string[] columns]) => table.As(alias, columns),
            (nameof(TableFunction.WithOrdinality), [string column]) => table.WithOrdinality(column),
            (nameof(TableFunction.Lateral), []) => table.Lateral(),
            _ => throw new ArgumentException("Invalid table function operands.")
        };

    internal static object? FunctionOperand(string method, object?[] arguments) =>
        (method, arguments) switch
        {
            (nameof(TableFunctionOperands.GetFrom), [TableFunction source]) => source.GetFrom(),
            (nameof(TableFunctionOperands.GetTo), [TableFunction source]) => source.GetTo(),
            (nameof(TableFunctionOperands.GetStep), [TableFunction source]) => source.GetStep(),
            (nameof(TableModifierOperands.GetOrdinalityTable), [TableFunction source]) => source.GetOrdinalityTable(),
            (nameof(TableModifierOperands.WithOrdinalityTable), [TableFunction source, TableFunction replacement]) =>
                source.WithOrdinalityTable(replacement),
            _ => throw new ArgumentException("Invalid table function operands.")
        };

    internal static object? TableSamplingCall(string method, object?[] operands) =>
        (method, operands) switch
        {
            (nameof(TableSampling.TableSample), [TableLike table, IField size]) => TableSampling.TableSample(table, size),
            (nameof(TableSampling.TableSampleBernoulli), [TableLike table, IField size]) => TableSampling.TableSampleBernoulli(table, size),
            (nameof(TableSampling.TableSampleSystem), [TableLike table, IField size]) => TableSampling.TableSampleSystem(table, size),
            _ => throw new ArgumentException("Invalid operands for TableSampling.")
        };
}
