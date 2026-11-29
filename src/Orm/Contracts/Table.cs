using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A physical or derived SQL relation with its own lexical identity.</summary>
public abstract class TableLike
{
    /// <summary>The identity used to bind or resolve this handle independently of its name.</summary>
    public RelationId Id { get; internal init; }
    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }

    internal TableLike(RelationId id, SqlNode node, ParameterValues captured) =>
        (Id, Node, Captured) = (id, node, captured);
}

/// <summary>An ordered column key asserted by schema metadata or a caller.</summary>
public sealed record TableKeyDefinition(ImmutableArray<string> Columns,
    bool IsPrimary, bool AllNotNull, bool IsPartial = false)
{
    /// <summary>The ordered columns of this declaration.</summary>
    public ImmutableArray<string> Columns { get; init => field = Validate(value); } = Validate(Columns);

    private static ImmutableArray<string> Validate(ImmutableArray<string> columns)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (columns.IsDefaultOrEmpty || columns.Any(column =>
            string.IsNullOrEmpty(column) || column.Contains('\0') || !seen.Add(column)))
            throw Diagnostics.Argument("KORM-TYPE-001", nameof(columns), "Key columns must be nonempty and unique.");
        return Frozen.Copy(columns);
    }
}

/// <summary>A physical table declaration and its immutable key metadata.</summary>
public sealed class Table : TableLike
{
    internal new TableNode Node => (TableNode)base.Node;

    internal Table(RelationId id, SqlName name, string? alias, ImmutableArray<TableKeyDefinition> keys)
        : this(CreateNode(id, name, alias, keys)) { }

    private static TableNode CreateNode(RelationId id, SqlName name, string? alias, ImmutableArray<TableKeyDefinition> keys)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (keys.IsDefault || keys.Any(key => key is null) || keys.Count(key => key.IsPrimary) > 1)
            throw Diagnostics.Argument("KORM-TYPE-001", nameof(keys), "A table may have only one primary key.");
        return new(id, name, alias is null ? null : SqlName.Segment(alias), keys);
    }

    private Table(TableNode node) : base(node.Relation, node, ParameterValues.Empty) { }

    /// <summary>Declares a table without querying the database.</summary>
    public static Table Define(SqlName name) => Define(name, []);
    /// <summary>Declares a table without querying the database.</summary>
    public static Table Define(SqlName name, ImmutableArray<TableKeyDefinition> keys) =>
        new(RelationId.Allocate(), name, null, keys);
    /// <summary>Creates an alias with fresh relation identity and the same declared keys.</summary>
    public Table As(string alias) =>
        new(Node with { Relation = RelationId.Allocate(), Alias = SqlName.Segment(alias) });
    /// <summary>Gets a typed column bound to this relation instance.</summary>
    public Field<T> Column<T>(string name, SqlType<T> type) => Column(name, type, null);
    /// <summary>Gets a typed column bound to this relation instance.</summary>
    public Field<T> Column<T>(string name, SqlType<T> type, string? conversionId) =>
        new(type, new ColumnNode(Id, new SqlName([name]), type.Descriptor, conversionId), Captured,
            Node.Alias is null ? Node.Name : null);
}
