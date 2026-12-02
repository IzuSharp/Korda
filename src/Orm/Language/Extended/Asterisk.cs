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

    /// <summary>The excluded declarations in the order supplied to EXCEPT.</summary>
    public ImmutableArray<IField> ExcludedFields { get; }

    internal bool HasExclusions => !ExcludedFields.IsEmpty;

    internal Asterisk(TableLike? qualifier, ImmutableArray<IField> fields, bool known, ImmutableArray<IField> excluded = default)
    {
        Qualifier = qualifier;
        Fields = fields;
        HasKnownShape = known;
        ExcludedFields = excluded.IsDefault ? [] : excluded;
    }

    /// <summary>Returns an unmodified declared projection.</summary>
    public Asterisk Except() => Except(Array.Empty<IField>());

    /// <summary>Excludes the supplied declarations in enumeration order.</summary>
    public Asterisk Except(IEnumerable<IField> fields) => Except(fields.ToArray());

    /// <summary>Excludes unqualified output names without parsing identifier spelling.</summary>
    public Asterisk Except(params string[] names) => Except(names.Select(name => new SqlName([name])).ToArray());

    /// <summary>Excludes declared columns by their checked, optionally qualified SQL name.</summary>
    public Asterisk Except(params SqlName[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        RequireKnown();
        return Except(names.Select(name =>
        {
            var matches = Fields.Where(field => Matches(field, name)).ToArray();
            if (matches.Length != 1) throw ExclusionScope();
            return matches[0];
        }));
    }

    private bool Matches(IField field, SqlName name)
    {
        var column = AsteriskOperations.Column(field);
        if (name.Segments[^1] != column.Name.Segments[^1]) return false;
        if (name.Segments.Length == 1) return true;
        var owner = Qualifier is null ? QueryProjection.Payload(field).PhysicalColumnOwner : AsteriskOperations.QualifierName(Qualifier);
        if (owner is null || name.Segments.Length - 1 > owner.Segments.Length) return false;
        return name.Segments.AsSpan()[..^1].SequenceEqual(owner.Segments.AsSpan()[^(name.Segments.Length - 1)..]);
    }

    private static KordaOrmException ExclusionScope() =>
        new("KORM-SCOPE-001", "Asterisk.Except", "Each excluded field must identify one remaining declared column.");

    /// <summary>Excludes declared columns by relation identity and SQL name.</summary>
    public Asterisk Except(params IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        RequireKnown();
        var remaining = Fields.ToBuilder();
        var removed = ExcludedFields.ToBuilder();
        foreach (var field in fields)
        {
            var excluded = AsteriskOperations.Column(field);
            var matches = remaining.Where(item => QueryExpressions.Equivalent(AsteriskOperations.Column(item), excluded)).ToArray();
            if (matches.Length != 1)
                throw ExclusionScope();
            remaining.Remove(matches[0]);
            removed.Add(matches[0]);
        }
        if (remaining.Count == 0)
            throw new KordaOrmException("KORM-QUERY-002", "Asterisk.Except", "The exclusion removed every projected field.");
        return new(Qualifier, remaining.ToImmutable(), true, removed.ToImmutable());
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
        return Select(new ISelectFieldOrAsterisk[] { fields });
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

    internal static SqlName QualifierName(TableLike relation) => relation.Node switch
    {
        TableNode t => t.Alias is null ? t.Name : new SqlName([t.Alias]),
        DerivedTableNode t => new SqlName([t.Alias]),
        CteReferenceNode t => new SqlName([t.Alias]),
        TableFunctionNode t => new SqlName([t.Alias]),
        RelationDecorationNode t => new SqlName([t.Alias]),
        JsonTableNode t => new SqlName([t.Alias]),
        XmlTableNode t => new SqlName([t.Alias]),
        _ => throw new KordaOrmException("KORM-SCOPE-001", "Asterisk", "A qualified star requires a bound relation name.")
    };

    internal static ColumnNode Column(IField field) =>
        SqlSemanticBuilder.Unalias(QueryProjection.Payload(field).Node) as ColumnNode ??
        throw new KordaOrmException("KORM-QUERY-002", "Asterisk", "The declaration must contain named physical or projected columns.");
}
