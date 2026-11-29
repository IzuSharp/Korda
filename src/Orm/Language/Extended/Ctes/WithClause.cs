// SQL semantics informed by jOOQ 3.21.10 WithStep and WithImpl, Apache-2.0.
using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Ordered, immutable common table definitions for a subsequent statement.</summary>
public partial class WithClause
{
    private readonly bool recursiveKeyword;
    private readonly ImmutableArray<Cte> declarations;
    internal ImmutableArray<CteDefinitionNode> Definitions { get; }
    internal ParameterValues Captured { get; }

    internal WithClause(bool recursive, ImmutableArray<Cte> declarations, ImmutableArray<CteDefinitionNode> definitions, ParameterValues captured) =>
        (recursiveKeyword, this.declarations, Definitions, Captured) = (recursive, declarations, definitions, captured);

    internal WithClause(WithClause source) : this(source.recursiveKeyword, source.declarations, source.Definitions, source.Captured) { }

    internal static WithClause? FromDefinitions(ImmutableArray<CteDefinitionNode> nodes, ParameterValues captured)
    {
        if (nodes.IsEmpty) return null;
        var handles = ImmutableArray.CreateBuilder<Cte>(nodes.Length);
        var values = ParameterValues.Empty;
        foreach (var node in nodes)
        {
            var inputs = captured.SelectCaptured(QueryExpressions.CapturedSlots(node));
            handles.Add(new ModelDefinition(node, inputs));
            values = ParameterValues.MergeCaptured(values, inputs);
        }
        return new(nodes[0].ExplicitRecursiveKeyword, handles.MoveToImmutable(), nodes, values);
    }

    private sealed class ModelDefinition(CteDefinitionNode node, ParameterValues captured) : Cte(node, captured);

    /// <summary>Gets the common table handles in declaration order.</summary>
    public ImmutableArray<Cte> GetCommonTableExpressions() => declarations;

    /// <summary>Replaces the entire common table list and its captured values.</summary>
    public WithClause WithCommonTableExpressions(IEnumerable<Cte> definitions) =>
        new WithClause(recursiveKeyword, [], [], ParameterValues.Empty).With(definitions);

    /// <summary>Gets the explicit request for a recursive WITH header.</summary>
    public bool GetRecursive() => recursiveKeyword;

    /// <summary>Changes the explicit recursive header while preserving each CTE's own recursion rules.</summary>
    public WithClause WithRecursive(bool recursive) =>
        new WithClause(recursive, [], [], ParameterValues.Empty).With(declarations);

    /// <summary>Appends a snapshot of the supplied common table expressions in declaration order.</summary>
    public WithClause With(params Cte[] definitions)
    {
        var (nodes, captured) = SqlSemanticBuilder.AppendCtes(Definitions, Captured, definitions);
        if (recursiveKeyword && Definitions.IsEmpty && !nodes.IsEmpty)
            nodes = nodes.SetItem(0, nodes[0] with { ExplicitRecursiveKeyword = true });
        return new(recursiveKeyword, declarations.AddRange(definitions), nodes, captured);
    }

    /// <summary>Appends a collection of common table expressions.</summary>
    public WithClause With(IEnumerable<Cte> definitions) => With(definitions.ToArray());

    /// <summary>Appends a definition and retains its typed reference for the next clause.</summary>
    public WithClause<T> With<T>(Cte<T> definition) => new(With(new Cte[] { definition }), definition);

    /// <summary>Selects an explicitly declared projection under this WITH clause.</summary>
    public Query<T> Select<T>(Projection<T> projection) => Bind(Sql.Select(projection));

    /// <summary>Selects a runtime sequence of fields and statically declared asterisks.</summary>
    public Query<DynamicRecord> Select(params ISelectFieldOrAsterisk[] fields) =>
        Bind(Sql.SelectDynamic(SqlSemanticBuilder.ExpandSelectFields(fields)));

    /// <summary>Selects a collection of fields and statically declared asterisks.</summary>
    public Query<DynamicRecord> Select(IEnumerable<ISelectFieldOrAsterisk> fields) => Select(fields.ToArray());

    /// <summary>Selects distinct records from a runtime field list.</summary>
    public Query<DynamicRecord> SelectDistinct(params ISelectFieldOrAsterisk[] fields) => Select(fields).Distinct();

    /// <summary>Selects distinct records from a field collection.</summary>
    public Query<DynamicRecord> SelectDistinct(IEnumerable<ISelectFieldOrAsterisk> fields) => Select(fields).Distinct();

    /// <summary>Selects the ordered static declaration of a table, derived table or CTE reference.</summary>
    public Query<DynamicRecord> SelectFrom(TableLike table, params IField[] columns) =>
        Select(table.Asterisk(columns)).From(table);

    /// <summary>Selects the SQL integer constant one.</summary>
    public Query<int> SelectOne() => Select(Sql.Literal(1));

    /// <summary>Selects the SQL integer constant zero.</summary>
    public Query<int> SelectZero() => Select(Sql.Literal(0));

    /// <summary>Selects the row count using Korda's 64-bit result type.</summary>
    public Query<long> SelectCount() => Select(Sql.Count());

    /// <summary>Begins an update following the common table expressions.</summary>
    public UpdateBuilder Update(Table target)
    {
        var update = Sql.Update(target);
        return new(((UpdateNode)update.Node) with { Ctes = Definitions }, Captured);
    }

    /// <summary>Begins a delete following the common table expressions.</summary>
    public DeleteBuilder DeleteFrom(Table target)
    {
        var delete = Sql.DeleteFrom(target);
        return new(((DeleteNode)delete.Node) with { Ctes = Definitions }, Captured);
    }

    /// <summary>Begins an insert whose target columns can be declared in the next step.</summary>
    public InsertBuilder InsertInto(Table target)
    {
        var insert = Sql.InsertInto(target);
        return new(((InsertNode)insert.Node) with { Ctes = Definitions }, Captured);
    }

    /// <summary>Begins an insert for a runtime sequence of target columns.</summary>
    public InsertRowsN InsertInto(Table target, params IField[] columns) => InsertInto(target).Columns(columns);

    /// <summary>Begins an insert for a collection of target columns.</summary>
    public InsertRowsN InsertInto(Table target, IEnumerable<IField> columns) => InsertInto(target).Columns(columns);

    /// <summary>Begins a MERGE whose source and actions may refer to the declared CTEs.</summary>
    public WithMergeTarget MergeInto(Table target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new(target, this);
    }

    private Query<T> Bind<T>(Query<T> fresh) =>
        new(fresh.Projection, SqlSemanticBuilder.WithSelect(Definitions, (SelectNode)fresh.Node),
            ParameterValues.MergeCaptured(Captured, fresh.Captured));
}

/// <summary>A WITH clause carrying the row type and identity of its last definition.</summary>
public sealed class WithClause<T> : WithClause
{
    /// <summary>The last definition, available for creating scoped relation aliases.</summary>
    public Cte<T> Definition { get; }
    internal WithClause(WithClause prefix, Cte<T> definition) : base(prefix) => Definition = definition;
}

internal static partial class SqlSemanticBuilder
{
    internal static IField[] ExpandSelectFields(IEnumerable<ISelectFieldOrAsterisk> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var expanded = new List<IField>();
        foreach (var item in fields)
        {
            switch (item)
            {
                case IField field: expanded.Add(field); break;
                case Asterisk star:
                    star.RequireKnown();
                    expanded.AddRange(star.Fields);
                    break;
                default: throw new KordaOrmException("KORM-QUERY-002", "Select", "Expected a field or declared asterisk.");
            }
        }
        return [.. expanded];
    }

    internal static SelectNode WithSelect(ImmutableArray<CteDefinitionNode> definitions, SelectNode statement) =>
        statement with { Ctes = definitions };
}

/// <summary>The target of a WITH-prefixed SQL-standard MERGE awaiting its USING relation.</summary>
public sealed class WithMergeTarget
{
    private readonly Table target;
    private readonly WithClause prefix;

    internal WithMergeTarget(Table target, WithClause prefix) => (this.target, this.prefix) = (target, prefix);

    /// <summary>Binds the source relation under the enclosing WITH clause.</summary>
    public MergeSource Using(TableLike source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new(target, source, prefix);
    }
}
