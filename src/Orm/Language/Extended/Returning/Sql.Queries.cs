using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>An immutable ordered collection of independent SQL statements and their original result contracts.</summary>
public sealed class SqlQueries : IReadOnlyList<IStatementPart>
{
    /// <summary>The original handles in source order. Repeated handles retain repeated positions.</summary>
    public ImmutableArray<IStatementPart> Statements { get; }
    /// <summary>The number of independent command entries.</summary>
    public int Count => Statements.Length;
    /// <summary>Gets a typed command handle using its zero-based execution order.</summary>
    public IStatementPart this[int index] => Statements[index];
    internal StatementSequenceNode Node { get; }

    internal SqlQueries(IEnumerable<IStatementPart> statements)
    {
        ArgumentNullException.ThrowIfNull(statements);
        Statements = statements.ToImmutableArray();
        var nodes = ImmutableArray.CreateBuilder<SqlNode>(Statements.Length);
        StatementResultEffect result = StatementResultEffect.NoRows;
        StatementTransactionEffect effect = StatementTransactionEffect.None;
        foreach (var part in Statements)
        {
            ArgumentNullException.ThrowIfNull(part);
            var item = part.StatementNode;
            var itemResult = part.DeclaredResult is not null ? StatementResultEffect.Rows :
                item is DmlNode ? StatementResultEffect.AffectedCount : StatementResultEffect.NoRows;
            result = nodes.Count == 0 || result == itemResult ? itemResult : StatementResultEffect.Mixed;
            var itemEffect = item switch
            {
                DmlNode => StatementTransactionEffect.Transactional,
                QueryNode => StatementTransactionEffect.None,
                _ => StatementTransactionEffect.MayAutoCommit
            };
            if (itemEffect > effect) effect = itemEffect;
            nodes.Add(item);
        }
        Node = new(nodes.MoveToImmutable(), result, effect, StatementPlanKind.Sequence);
    }

    /// <summary>Appends another collection, preserving each command's own captures and row contract.</summary>
    public SqlQueries Concat(SqlQueries other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new(Statements.AddRange(other.Statements));
    }

    /// <summary>Copies the statement handles into a fresh array in execution order.</summary>
    public IStatementPart[] Queries() => Statements.ToArray();

    /// <summary>Enumerates the frozen handles in their original order.</summary>
    public IEnumerable<IStatementPart> QueryStream() => Statements;

    /// <summary>Enumerates command handles in their declared order.</summary>
    public IEnumerator<IStatementPart> GetEnumerator() => ((IEnumerable<IStatementPart>)Statements).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Constructs a static control block when every entry is a block-compatible statement.</summary>
    public SqlBlock Block()
    {
        var controls = new SqlStatement[Count];
        for (int i = 0; i < Count; i++)
            controls[i] = Statements[i] switch
            {
                SqlStatement original => original,
                DdlCommand ddl => Sql.Statement(ddl),
                Mutation mutation => Sql.Statement(mutation),
                _ => throw new KordaOrmException("KORM-QUERY-002", "Queries.Block",
                    "A block entry must be a nonreturning mutation, DDL or control statement.") { ExpressionPath = $"Queries[{i}]" }
            };
        return Sql.Begin(controls);
    }
}

public static partial class Sql
{
    /// <summary>Stores separately typed queries and mutations as ordered independent statements.</summary>
    public static SqlQueries Queries(params IStatementPart[] statements) => new(statements);

    /// <summary>Enumerates the source once and freezes each independent command and result contract.</summary>
    public static SqlQueries Queries(IEnumerable<IStatementPart> statements) => new(statements);
}
