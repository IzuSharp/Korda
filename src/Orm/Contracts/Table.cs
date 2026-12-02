using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A physical or derived SQL relation with its own lexical identity.</summary>
public abstract class TableLike
{
    /// <summary>The identity used to bind or resolve this handle independently of its name.</summary>
    public RelationId Id { get; internal init; }
    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }
    internal virtual ResultShape? ProjectedShape => null;
    internal TableLike? AliasSource { get; init; }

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
    /// <summary>The optional comment supplied in the physical table declaration.</summary>
    public string? Comment => Node.DeclaredComment;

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

    internal Table(TableNode node) : base(node.Relation, node, ParameterValues.Empty) { }

    /// <summary>Declares a table without querying the database.</summary>
    public static Table Define(SqlName name) => Define(name, []);
    /// <summary>Declares a table without querying the database.</summary>
    public static Table Define(SqlName name, ImmutableArray<TableKeyDefinition> keys) =>
        new(RelationId.Allocate(), name, null, keys);
    /// <summary>Creates an alias with fresh relation identity and the same declared keys.</summary>
    public Table As(string alias) => WithAlias(alias, RelationId.Allocate());

    internal Table WithAlias(string alias, RelationId relation)
    {
        return new(Node with { DeclarationRelation = Node.DeclarationRelation ?? Node.Relation, Relation = relation, Alias = SqlName.Segment(alias),
            DeclaredColumns = [.. Node.DeclaredColumns.Select(column => column with { Relation = relation })] }) { AliasSource = AliasSource ?? this };
    }

    /// <summary>Declares all physical columns in schema order for whole-row projections.</summary>
    public Table WithColumns(params IField[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var names = new HashSet<string>(StringComparer.Ordinal);
        var declaration = ImmutableArray.CreateBuilder<ColumnNode>(columns.Length);
        foreach (var item in columns)
        {
            if (item is not IFieldPayload { Node: ColumnNode column } || column.Relation != Id ||
                column.Name.Segments.Length != 1 || !names.Add(column.Name.Segments[0]))
                throw new KordaOrmException("KORM-QUERY-002", nameof(WithColumns), "Expected unique physical columns of the declared table.");
            declaration.Add(column);
        }
        if (declaration.Count == 0)
            throw new KordaOrmException("KORM-QUERY-002", nameof(WithColumns), "A complete column declaration must be nonempty.");
        return WithDeclaration(Node with { DeclaredColumns = declaration.MoveToImmutable() });
    }

    /// <summary>Declares schema evidence that AFTER triggers or rules for the given events cannot change or remove the returned row.</summary>
    public Table WithFinalRowImage(bool afterInsert, bool afterUpdate) =>
        WithDeclaration(Node with { InsertImageIsFinal = afterInsert, UpdateImageIsFinal = afterUpdate });

    private Table WithDeclaration(TableNode updated)
    {
        if (updated.DeclarationRelation is not { } original) return new(updated);
        var declaration = new Table(updated with { Relation = original, Alias = null, DeclarationRelation = null,
            DeclaredColumns = [.. updated.DeclaredColumns.Select(c => c with { Relation = original })] });
        return new(updated) { AliasSource = declaration };
    }
    /// <summary>Gets a typed column bound to this relation instance.</summary>
    public Field<T> Column<T>(string name, SqlType<T> type) => Column(name, type, null);
    /// <summary>Gets a typed column bound to this relation instance.</summary>
    public Field<T> Column<T>(string name, SqlType<T> type, string? conversionId) =>
        new(type, new ColumnNode(Id, new SqlName([name]), type.Descriptor, conversionId), Captured,
            Node.Alias is null ? Node.Name : null, this, Node.Alias is { } alias ? new SqlName([alias]) : Node.Name);
}
