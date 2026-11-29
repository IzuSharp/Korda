// Adapted from jOOQ 3.21.10 Lateral, HintedTable, WithOrdinalityTable and PostgresDSL.only.
namespace Korda.Orm;

/// <summary>A relation with an explicit access mode and its underlying column bindings.</summary>
public sealed class ModifiedTable : TableLike
{
    internal ModifiedTable(TableLike source, bool lateral) : base(source.Id, Create(source, lateral), source.Captured) { }
    internal new RelationDecorationNode Node => (RelationDecorationNode)base.Node;
    /// <summary>The columns exposed by the original relation.</summary>
    public ResultShape Shape => Node.Shape;
    /// <summary>Resolves a declared column on the original lexical relation.</summary>
    public Field<T> Column<T>(string name, SqlType<T> type) => ProjectedColumn.Create(this, Node.Alias, Shape, name, type);

    private static RelationDecorationNode Create(TableLike source, bool lateral)
    {
        var (alias, shape) = SampleTable.SourceShape(source);
        return new(source.Node, shape, lateral, null, false, null, source.Id, alias, []) { Only = !lateral };
    }
}

public static partial class Sql
{
    /// <summary>Allows a relation to reference columns of the relations to its left.</summary>
    public static ModifiedTable Lateral(TableLike table) => new(table ?? throw new ArgumentNullException(nameof(table)), true);
    /// <summary>Scans the physical PostgreSQL parent table and excludes inherited rows.</summary>
    public static ModifiedTable Only(Table table) => new(table ?? throw new ArgumentNullException(nameof(table)), false);
}

/// <summary>Reads and replaces the input of an immutable table modifier.</summary>
public static class TableModifierOperands
{
    /// <summary>Reads the table beneath the most recently applied index hint.</summary>
    public static Table GetHintedTable(this Table table)
    {
        var hints = table.Node.IndexHints;
        if (hints.IsEmpty) throw new KordaOrmException("KORM-QUERY-002", "HintedTable", "The table has no index hint.");
        return new(table.Node with { IndexHints = hints.RemoveAt(hints.Length - 1) });
    }

    /// <summary>Applies the outermost hint to a replacement table while preserving its own hints.</summary>
    public static Table WithHintedTable(this Table table, Table replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        var hints = table.Node.IndexHints;
        if (hints.IsEmpty) throw new KordaOrmException("KORM-QUERY-002", "HintedTable", "The table has no index hint.");
        return new(replacement.Node with { IndexHints = replacement.Node.IndexHints.Add(hints[^1]) });
    }

    /// <summary>Reads the input function before ordinality was added.</summary>
    public static TableFunction GetOrdinalityTable(this TableFunction source) => source.OrdinalityInput ??
        throw new KordaOrmException("KORM-QUERY-002", "WithOrdinality", "The function has no declared ordinality source.");

    /// <summary>Recreates the ordinal column over a replacement table function.</summary>
    public static TableFunction WithOrdinalityTable(this TableFunction source, TableFunction replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        _ = source.GetOrdinalityTable();
        return replacement.WithOrdinality(source.Node.OrdinalityColumn!);
    }
}
