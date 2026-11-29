using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>One ordered input row of typed scalar expressions.</summary>
public sealed class MutationRow
{
    /// <summary>Gets each input expression in physical order.</summary>
    public ImmutableArray<MutationField> Fields { get; }
    internal MutationRow(ImmutableArray<MutationField> fields) => Fields = fields;
    /// <summary>Defines a row with a frozen input order.</summary>
    public static MutationRow From(params IField[] fields) => new([.. fields.Select(MutationField.From)]);
}

/// <summary>A query embedded in a mutation, with its original child expressions and frozen inputs.</summary>
public sealed class MutationSelect
{
    internal QueryNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<ProjectionItem> Items { get; }
    /// <summary>Gets the physical fields in output order.</summary>
    public ImmutableArray<MutationField> Fields => [.. Items.Select(p => new MutationField(p.Expression, p.Type, Captured))];
    /// <summary>Gets the output names in projection order.</summary>
    public ImmutableArray<string> Aliases => [.. Items.Select(p => p.Alias)];
    internal MutationSelect(QueryNode node, ParameterValues captured)
    {
        Node = node;
        Captured = MutationModel.Captures(node, captured);
        while (node is SetNode set) node = set.Left;
        Items = ((SelectNode)node).Projection;
    }
    /// <summary>Wraps a query without evaluating its values.</summary>
    public static MutationSelect From<T>(Query<T> query) => new(query.Node, query.Captured);
}

public static partial class MutationModel
{
    /// <summary>Gets the ordered INSERT target fields.</summary>
    public static ImmutableArray<MutationField> GetColumns(this InsertBuilder command) =>
        [.. ((InsertNode)command.Node).Columns.Select(c => new MutationField(c, c.Type, ParameterValues.Empty))];

    /// <summary>Reorders and replaces the target columns, retaining cells by column name and filling new nullable cells with NULL.</summary>
    public static InsertBuilder WithColumns(this InsertBuilder command, IEnumerable<MutationField> fields)
    {
        var n = (InsertNode)command.Node;
        var columns = ColumnNodes(n.Target, fields);
        var source = n.Source;
        if (source is ValuesSource v)
            source = new ValuesSource([.. v.Rows.Select(row => ReorderRow(n.Columns, row, columns))]);
        if (source is QuerySource q)
            DmlValidator.RequireRow(columns, [.. new MutationSelect(q.Query, command.Captured).Items.Select(p => p.Type)], "WithColumns");
        var next = n with { Columns = columns, Source = source };
        return new(next, Captures(next, command.Captured));
    }

    internal static ImmutableArray<SqlNode> ReorderRow(ImmutableArray<ColumnNode> oldColumns, ImmutableArray<SqlNode> row,
        ImmutableArray<ColumnNode> newColumns)
    {
        var indexes = oldColumns.Select((c, i) => (c.Name.Segments[0], i)).ToDictionary(x => x.Item1, x => x.i, StringComparer.Ordinal);
        return [.. newColumns.Select(c =>
        {
            if (indexes.TryGetValue(c.Name.Segments[0],out int i))
            {
                InsertAssignments.RequireSameColumn(oldColumns[i],c);
                return row[i];
            }
            if (c.Type.Nullability != SqlNullability.Nullable)
                throw DmlValidator.Invalid("WithColumns","A new column in a populated row must be nullable.");
            return SqlSemanticBuilder.Literal(new TypedLiteral.NullValue(), c.Type);
        })];
    }

    /// <summary>Gets the ordered explicit insert rows.</summary>
    public static ImmutableArray<MutationRow> GetValues(this InsertBuilder command)
    {
        var n = (InsertNode)command.Node;
        return n.Source is ValuesSource v ? [.. v.Rows.Select(r => ModelRow(n.Columns, r, command.Captured))] : [];
    }

    internal static MutationRow ModelRow(ImmutableArray<ColumnNode> columns, ImmutableArray<SqlNode> values, ParameterValues captures) =>
        new([.. values.Select((v, i) => new MutationField(v, columns[i].Type, captures))]);

    /// <summary>Replaces the value source, retaining slot ownership for the new rows only.</summary>
    public static InsertBuilder WithValues(this InsertBuilder command, IEnumerable<MutationRow> rows)
    {
        var kept = ((InsertNode)command.Node) with { Source = null };
        var frozen = rows.ToImmutableArray();
        var values = new ValuesSource([.. frozen.Select(r => InputRow(kept.Columns, r))]);
        return new(kept with { Source = frozen.IsEmpty ? null : values },
            ReplaceInputs(kept, command.Captured, frozen.SelectMany(r => r.Fields).Select(f => f.Captured)));
    }

    internal static ImmutableArray<SqlNode> InputRow(ImmutableArray<ColumnNode> columns, MutationRow row)
    {
        DmlValidator.RequireRow(columns, [.. row.Fields.Select(f => f.Type)], "WithValues");
        return [.. row.Fields.Select(f => f.Node)];
    }

    /// <summary>Gets the input query when SELECT supplies the rows.</summary>
    public static MutationSelect? GetSelect(this InsertBuilder command) =>
        ((InsertNode)command.Node).Source is QuerySource q ? new(q.Query, command.Captured) : null;

    /// <summary>Replaces or clears the query source after checking its input degree and descriptors.</summary>
    public static InsertBuilder WithSelect(this InsertBuilder command, MutationSelect? select)
    {
        var n = (InsertNode)command.Node;
        if (select is null && n.Source is not QuerySource) return command;
        var kept = n with { Source = null };
        if (select is not null) DmlValidator.RequireRow(n.Columns, [.. select.Items.Select(p => p.Type)], "WithSelect");
        return new(kept with { Source = select is null ? null : new QuerySource(select.Node) },
            ReplaceInputs(kept, command.Captured, [select?.Captured ?? ParameterValues.Empty]));
    }

    /// <summary>Gets whether the INSERT uses DEFAULT VALUES.</summary>
    public static bool GetDefaultValues(this InsertBuilder command) => ((InsertNode)command.Node).Source is DefaultValuesSource;

    /// <summary>Chooses the default source, or removes it when disabled.</summary>
    public static InsertBuilder WithDefaultValues(this InsertBuilder command, bool enabled)
    {
        var n = (InsertNode)command.Node;
        if (enabled == command.GetDefaultValues()) return command;
        var next = n with { Columns = [], Source = enabled ? new DefaultValuesSource() : null };
        return new(next, Captures(next, command.Captured));
    }
}
