// SQL behavior informed by jOOQ 3.21.10 DSL, SelectImpl and SelectQueryImpl (Apache-2.0).
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Begins a SELECT whose output will be supplied by the source table's static column declaration.</summary>
    public static SelectQueryStart Select() => new();

    /// <summary>Begins a composable SELECT before its projection is known.</summary>
    public static SelectQueryStart SelectQuery() => new();

    /// <summary>Begins a composable SELECT using an explicit sequence of source columns.</summary>
    public static Query<DynamicRecord> SelectQuery(TableLike table, params IField[] columns) => SelectFrom(table, columns);

    /// <summary>Projects one SQL integer constant.</summary>
    public static Query<int> SelectOne() => Select(Literal(1));

    /// <summary>Projects the SQL integer zero.</summary>
    public static Query<int> SelectZero() => Select(Literal(0));

    /// <summary>Projects COUNT(*) using Korda's non-null Int64 count contract.</summary>
    public static Query<long> SelectCount() => Select(Count());

    /// <summary>Projects the full 64-bit row count.</summary>
    public static Query<long> SelectCountLarge() => Select(Count());

    /// <summary>Projects a runtime list of fields and statically declared asterisks.</summary>
    public static Query<DynamicRecord> Select(params ISelectFieldOrAsterisk[] fields) => Select((IEnumerable<ISelectFieldOrAsterisk>)fields);

    /// <summary>Projects a collection of fields and statically declared asterisks.</summary>
    public static Query<DynamicRecord> Select(IEnumerable<ISelectFieldOrAsterisk> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var parts = ImmutableArray.CreateRange(fields);
        var output = DynamicProjection(SqlSemanticBuilder.ExpandSelectFields(parts));
        return Select(output.WithDeclaredParts(parts));
    }

    /// <summary>Eliminates duplicates from an ordered runtime list of output fields.</summary>
    public static Query<DynamicRecord> SelectDistinct(params ISelectFieldOrAsterisk[] fields) => Select(fields).Distinct();

    /// <summary>Eliminates duplicates from an ordered collection of output fields.</summary>
    public static Query<DynamicRecord> SelectDistinct(IEnumerable<ISelectFieldOrAsterisk> fields) => Select(fields).Distinct();

    /// <summary>Projects the complete schema declaration attached to a physical table.</summary>
    public static Query<DynamicRecord> SelectFrom(Table table) => Select(ReturningFields.All(table.Node).WithDeclaredParts([])).From(table);

    /// <summary>Projects a table's statically declared columns in order.</summary>
    public static Query<DynamicRecord> SelectFrom(TableLike table, params IField[] columns)
    {
        if (columns is { Length: 0 } && table is TableFunction { Node.Routine: not null })
            return Select(DynamicProjection([.. TableAliases.SourceColumns(table).Select(column => ReturningFields.Field(column, "SelectFrom"))]).WithDeclaredParts([])).From(table);
        return Select(DynamicProjection([.. table.Asterisk(columns).Fields]).WithDeclaredParts([])).From(table);
    }

    /// <summary>Projects explicitly declared output columns from a qualified table name.</summary>
    public static Query<T> SelectFrom<T>(SqlName name, Projection<T> output) => SelectFromDeclared(Table.Define(name), output);

    /// <summary>Projects the declared shape of a profile-specific table fragment under its scoped alias.</summary>
    public static Query<T> SelectFrom<T>(SqlFragment fragment, string alias, Projection<T> output)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        ArgumentNullException.ThrowIfNull(output);
        return SelectFromDeclared(fragment.AsTable(alias, output.Shape), output);
    }

    /// <summary>Projects output columns from a table fragment with typed SQL parts.</summary>
    public static Query<T> SelectFrom<T>(SqlProfile profile, string text, string alias, Projection<T> output, params SqlTemplatePart[] parts) =>
        SelectFrom(Fragment(profile, text, parts), alias, output);

    /// <summary>Projects output columns from a table fragment with typed field bindings.</summary>
    public static Query<T> SelectFrom<T>(SqlProfile profile, string text, string alias, Projection<T> output,
        IField firstBinding, params IField[] remainingBindings) =>
        SelectFrom(Fragment(profile, text, DeclaredSql.FieldParts(firstBinding, remainingBindings)), alias, output);

    private static Query<T> SelectFromDeclared<T>(TableLike table, Projection<T> output) =>
        Select(SqlSemanticBuilder.RebindProjection(output, table.Id).WithDeclaredParts([])).From(table);
}

/// <summary>A SELECT whose result columns have yet to be declared.</summary>
public sealed class SelectQueryStart
{
    internal SelectQueryStart() { }

    /// <summary>Supplies a static output projection.</summary>
    public Query<T> Select<T>(Projection<T> output) => Sql.Select(output);

    /// <summary>Supplies the output from an ordered runtime sequence.</summary>
    public Query<DynamicRecord> AddSelect(params ISelectFieldOrAsterisk[] fields) => Sql.Select(fields);

    /// <summary>Uses all columns of a physical table with a complete schema declaration.</summary>
    public Query<DynamicRecord> From(Table table) => Sql.SelectFrom(table);

    /// <summary>Supplies a table and its declared columns.</summary>
    public Query<DynamicRecord> From(TableLike table, params IField[] columns) => Sql.SelectFrom(table, columns);
}

/// <summary>Inspects or changes the ordered output of an immutable SELECT.</summary>
public static class SelectListOperations
{
    /// <summary>Gets the ordered projection fields of a query without running it.</summary>
    public static ImmutableArray<IField> GetSelect<T>(this Query<T> query) => query.Projection.Fields;

    /// <summary>Gets the original ordered SELECT list, including declared asterisks. An implicit projection has no declared items.</summary>
    public static ImmutableArray<ISelectFieldOrAsterisk> GetSelectParts<T>(this Query<T> query) => query.Projection.DeclaredParts;

    /// <summary>Returns the immutable query represented by this completed selection.</summary>
    public static Query<T> GetQuery<T>(this Query<T> query) => query;

    /// <summary>Replaces the entire projection, keeping earlier binds that are still referenced.</summary>
    public static Query<TNew> WithSelect<T, TNew>(this Query<T> query, Projection<TNew> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var select = QueryOperations.RequireSelect(query.Node, "WithSelect");
        var retained = query.Captured.SelectCaptured(QueryExpressions.CapturedSlots(select with { Projection = [] }));
        var node = select with { Projection = QueryProjection.Items(output) };
        var captured = ParameterValues.MergeCaptured(retained, output.Captured);
        return new(output, node, captured);
    }

    /// <summary>Replaces every result field using a collection of fields and expanded asterisks.</summary>
    public static Query<DynamicRecord> WithSelect<T>(this Query<T> query, IEnumerable<ISelectFieldOrAsterisk> fields) =>
        query.WithSelect(Sql.Select(fields).Projection);

    /// <summary>Appends result fields in declaration order.</summary>
    public static Query<DynamicRecord> AddSelect<T>(this Query<T> query, IEnumerable<ISelectFieldOrAsterisk> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var parts = query.GetSelectParts();
        var additional = ImmutableArray.CreateRange(fields);
        if (parts.IsEmpty && additional.IsEmpty)
            return query.WithSelect(Sql.SelectDynamic([.. query.GetSelect()]).Projection.WithDeclaredParts([]));
        return query.WithSelect(parts.AddRange(additional));
    }

    /// <summary>Appends result fields and known asterisks in declaration order.</summary>
    public static Query<DynamicRecord> AddSelect<T>(this Query<T> query, params ISelectFieldOrAsterisk[] fields) =>
        query.AddSelect((IEnumerable<ISelectFieldOrAsterisk>)fields);

    /// <summary>Reads the duplicate elimination flag of a SELECT.</summary>
    public static bool GetDistinct<T>(this Query<T> query) =>
        QueryOperations.RequireSelect(query.Node, "Distinct").Distinct.PlainDistinct;

    /// <summary>Changes the plain DISTINCT flag while retaining the independently declared DISTINCT ON keys.</summary>
    public static Query<T> WithDistinct<T>(this Query<T> query, bool distinct)
    {
        var state = QueryOperations.RequireSelect(query.Node, "WithDistinct").Distinct;
        return UpdateDistinct(query, distinct, state.Keys, query.Captured);
    }

    /// <summary>Gets the ordered DISTINCT ON keys in the SELECT's scope.</summary>
    public static ImmutableArray<SqlFieldOperand> GetDistinctOn<T>(this Query<T> query) =>
        [.. QueryOperations.RequireSelect(query.Node, "GetDistinctOn").Distinct.Keys.Select(n => new SqlFieldOperand(n, query.Captured))];

    /// <summary>Replaces the DISTINCT ON key list without changing plain duplicate elimination.</summary>
    public static Query<T> WithDistinctOn<T>(this Query<T> query, IEnumerable<ISelectFieldOrAsterisk> keys) =>
        ChangeKeys(query, keys, append: false);

    /// <summary>Appends the declared DISTINCT ON keys in order.</summary>
    public static Query<T> AddDistinctOn<T>(this Query<T> query, IEnumerable<ISelectFieldOrAsterisk> keys) =>
        ChangeKeys(query, keys, append: true);

    /// <summary>Appends a list of fields and statically expanded asterisks to DISTINCT ON.</summary>
    public static Query<T> AddDistinctOn<T>(this Query<T> query, params ISelectFieldOrAsterisk[] keys) =>
        ChangeKeys(query, keys, append: true);

    private static Query<T> ChangeKeys<T>(Query<T> query, IEnumerable<ISelectFieldOrAsterisk> keys, bool append)
    {
        var state = QueryOperations.RequireSelect(query.Node, "DistinctOn").Distinct;
        var fields = SqlSemanticBuilder.ExpandSelectFields(keys);
        var nodes = fields.Select(item => QueryProjection.Payload(item).Node).ToImmutableArray();
        var captured = ParameterValues.Empty;
        foreach (var key in fields)
            captured = ParameterValues.MergeCaptured(captured, QueryProjection.Payload(key).Captured);
        var select = QueryOperations.RequireSelect(query.Node, "DistinctOn");
        var retained = append ? query.Captured :
            query.Captured.SelectCaptured(QueryExpressions.CapturedSlots(select with { Distinct = new(SelectDistinctKind.All, []) }));
        return UpdateDistinct(query, state.PlainDistinct, append ? state.Keys.AddRange(nodes) : nodes,
            ParameterValues.MergeCaptured(retained, captured));
    }

    private static Query<T> UpdateDistinct<T>(Query<T> query, bool distinct, ImmutableArray<SqlNode> keys, ParameterValues captured)
    {
        var kind = !keys.IsEmpty ? SelectDistinctKind.On : distinct ? SelectDistinctKind.Distinct : SelectDistinctKind.All;
        var node = SqlSemanticBuilder.Distinct(query.Node, new(kind, keys) { PlainDistinct = distinct });
        return new(query.Projection, node, captured);
    }
}
