using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>An SQL asterisk with an optional projection known from static column metadata.</summary>
public sealed class Asterisk : ISelectFieldOrAsterisk, IFieldOrAsterisk
{
    /// <summary>Known output fields in declaration order, after exclusions.</summary>
    public ImmutableArray<IField> Fields { get; }
    /// <summary>Whether the expansion has a declared and fixed result shape.</summary>
    public bool HasKnownShape { get; }
    /// <summary>The relation qualifying this asterisk, when present.</summary>
    public TableLike? Qualifier { get; }

    internal bool HasExclusions { get; }

    internal Asterisk(TableLike? qualifier, ImmutableArray<IField> fields, bool known, bool excluded = false) =>
        (Qualifier, Fields, HasKnownShape, HasExclusions) = (qualifier, fields, known, excluded);

    /// <summary>Excludes declared columns by relation identity and SQL name.</summary>
    public Asterisk Except(params IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        RequireKnown();
        var remaining = Fields.ToBuilder();
        foreach (var field in fields)
        {
            var excluded = AsteriskOperations.Column(field);
            var matches = remaining.Where(item => QueryExpressions.Equivalent(AsteriskOperations.Column(item), excluded)).ToArray();
            if (matches.Length != 1)
                throw new KordaOrmException("KORM-SCOPE-001", "Asterisk.Except", "Each excluded field must identify one remaining declared column.");
            remaining.Remove(matches[0]);
        }
        if (remaining.Count == 0)
            throw new KordaOrmException("KORM-QUERY-002", "Asterisk.Except", "The exclusion removed every projected field.");
        return new(Qualifier, remaining.ToImmutable(), true, HasExclusions || fields.Length != 0);
    }

    internal void RequireKnown()
    {
        if (!HasKnownShape)
            throw new KordaOrmException("KORM-QUERY-002", "Asterisk", "Projection requires static column metadata for the asterisk.");
    }
}

public static partial class Sql
{
    /// <summary>Creates an unqualified SQL star for contexts such as COUNT(*).</summary>
    public static Asterisk Asterisk() => new(null, [], false);

    /// <summary>Expands a static declaration of columns in its original order.</summary>
    public static Asterisk Asterisk(params IField[] fields) => AsteriskOperations.Create(null, fields);

    /// <summary>Projects the fixed fields of a declared asterisk.</summary>
    public static Query<DynamicRecord> Select(Asterisk fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        fields.RequireKnown();
        return SelectDynamic([.. fields.Fields]);
    }
}

/// <summary>Creates relation-qualified asterisks using declared column metadata.</summary>
public static class AsteriskOperations
{
    /// <summary>Qualifies an asterisk with its relation and an optional fixed list of columns.</summary>
    public static Asterisk Asterisk(this TableLike table, params IField[] declaredColumns)
    {
        ArgumentNullException.ThrowIfNull(table);
        return Create(table, declaredColumns);
    }

    internal static Asterisk Create(TableLike? table, IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var snapshot = fields.ToImmutableArray();
        foreach (var field in snapshot)
        {
            var column = Column(field);
            if (table is not null && table.Id != column.Relation)
                throw new KordaOrmException("KORM-SCOPE-001", "Asterisk", "A qualified asterisk requires columns of the declared relation.");
        }
        return new(table, snapshot, !snapshot.IsEmpty);
    }

    internal static ColumnNode Column(IField field) =>
        SqlSemanticBuilder.Unalias(QueryProjection.Payload(field).Node) as ColumnNode ??
        throw new KordaOrmException("KORM-QUERY-002", "Asterisk", "The declaration must contain named physical or projected columns.");
}
