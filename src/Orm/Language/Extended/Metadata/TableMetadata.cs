using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

/// <summary>A declared identity column and its physical table.</summary>
public sealed class SqlIdentity
{
    internal SqlIdentity(Table table, IField field) => (Table, Field) = (table,field);
    /// <summary>The physical table of the identity.</summary>
    public Table Table { get; }
    /// <summary>The original strongly typed column handle.</summary>
    public IField Field { get; }
}

/// <summary>A constraint's declared fields, table and immutable DDL expression.</summary>
public sealed class SqlConstraintMetadata
{
    private readonly SqlTableMetadata table;
    private readonly ImmutableArray<IField> fields;
    /// <summary>The original CHECK or key definition, including its predicates and captures.</summary>
    public SqlConstraint Constraint { get; }
    /// <summary>The SQL name, or null for an anonymous declaration.</summary>
    public SqlName? Name => Constraint.Node.Name;

    internal SqlConstraintMetadata(SqlTableMetadata table, SqlConstraint constraint)
    {
        this.table = table;
        Constraint = constraint;
        var node = constraint.Node;
        if (node.SourceRelation is { } id && id != table.Table.Id) throw SchemaMetadata.WrongTable();
        if (node.Check is { } predicate) QueryValidator.ValidateExpression(predicate,[table.Table.Id],[],"Metadata.Check");
        fields = [.. node.Columns.Select((name,i) => table.Resolve(name, node.SourceFields.IsEmpty ? null : node.SourceFields[i]))];
    }

    /// <summary>Returns the physical table where the constraint was declared.</summary>
    public Table GetTable() => table.Table;
    /// <summary>Returns whether the constraint is enforced.</summary>
    public bool Enforced() => Constraint.GetEnforced();
    /// <summary>Returns this CHECK constraint's original typed predicate and values.</summary>
    public Condition Condition() => Constraint.GetCondition();
    /// <summary>Gets the parent-to-child constraint metadata.</summary>
    public InverseForeignKey GetInverseKey() => Constraint.Inverse();
    /// <summary>Gets the declared foreign-key delete action when specified.</summary>
    public ReferentialAction? GetDeleteRule() => Constraint.GetDeleteRule();
    /// <summary>Gets the declared foreign-key update action when specified.</summary>
    public ReferentialAction? GetUpdateRule() => Constraint.GetUpdateRule();
    /// <summary>Returns its ordered key fields and their SQL descriptors.</summary>
    public ImmutableArray<IField> GetFields() => fields;
    /// <summary>Copies the key fields into an independently mutable array.</summary>
    public IField[] GetFieldsArray() => [.. fields];
    /// <summary>Reports whether any participating column allows NULL.</summary>
    public bool Nullable() => fields.Any(field => field.TypeDescriptor.Nullability != SqlNullability.NonNull);
    /// <summary>Reports whether this key is its table's primary key.</summary>
    public bool IsPrimary() => Constraint.Node.Kind == DdlConstraintKind.PrimaryKey;
    /// <summary>Reports whether the foreign columns are exactly a declared unique key of the child.</summary>
    public bool Unique()
    {
        if (Constraint.Node.Kind != DdlConstraintKind.ForeignKey) throw SchemaMetadata.Invalid("Expected a foreign key.");
        var names = Names(Constraint.Node.Columns);
        return table.GetKeys().Any(key => names.SetEquals(Names(key.Constraint.Node.Columns)));
    }

    /// <summary>Resolves the concrete unique key referenced by this foreign key.</summary>
    public SqlConstraintMetadata GetKey(SqlTableMetadata parent)
    {
        var fk = Constraint.Node;
        if (fk.Kind != DdlConstraintKind.ForeignKey || fk.ReferencedRelation != parent.Table.Id)
            throw SchemaMetadata.WrongTable();
        var names = Names(fk.ReferencedColumns);
        var choices = parent.GetKeys().Where(key => fk.ReferencedColumns.IsEmpty ? key.IsPrimary() :
            names.SetEquals(Names(key.Constraint.Node.Columns.Take(names.Count)))).ToArray();
        return choices.Length == 1 ? choices[0] : throw SchemaMetadata.Invalid("The referenced unique key is missing or ambiguous.");
    }

    /// <summary>Returns the parent fields in the FOREIGN KEY's explicit reference order.</summary>
    public ImmutableArray<IField> GetKeyFields(SqlTableMetadata parent)
    {
        var key = GetKey(parent);
        var fk = Constraint.Node;
        return fk.ReferencedColumns.IsEmpty ? key.GetFields() :
            [.. fk.ReferencedColumns.Select((name,i) => parent.Resolve(name,fk.TargetFields.IsEmpty ? null : fk.TargetFields[i]))];
    }
    /// <summary>Copies the foreign key's ordered parent fields.</summary>
    public IField[] GetKeyFieldsArray(SqlTableMetadata parent) => [.. GetKeyFields(parent)];

    /// <summary>Lists the declared foreign keys in the supplied schema that reference this unique key.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetReferences(SqlSchema schema) =>
        [.. schema.GetForeignKeys().Where(fk => fk.Constraint.Node.ReferencedRelation == table.Table.Id && fk.GetKey(table) == this)];

    private static HashSet<string> Names(IEnumerable<SqlName> names) =>
        names.Select(n => n.Segments.Single()).ToHashSet(StringComparer.Ordinal);
}

/// <summary>An immutable declaration of a table, its record shape and its catalogued constraints and indexes.</summary>
public sealed partial class SqlTableMetadata : SqlNamedDeclaration
{
    private readonly ImmutableDictionary<string,IField> columns;
    private readonly ImmutableArray<SqlConstraintMetadata> constraints;
    private readonly ImmutableArray<DdlBuilder<D.Create,D.Index>> indexes;
    /// <summary>The structural table kind, optional creation source and transaction options.</summary>
    public SqlTableOptions Options { get; }
    /// <summary>The schema-declared table kind.</summary>
    public SqlTableType GetTableType() => Options.Type;
    /// <summary>The physical table used by queries and mutations.</summary>
    public Table Table { get; }
    /// <summary>The record's complete ordered fields and SQL type information.</summary>
    public SqlRecordType<DynamicRecord> RecordType { get; }
    /// <summary>The identity column, when one was registered.</summary>
    public SqlIdentity? Identity { get; }
    /// <summary>The optimistic-lock version column, when registered.</summary>
    public IField? RecordVersion { get; }
    /// <summary>The optimistic-lock timestamp column, when registered.</summary>
    public IField? RecordTimestamp { get; }

    internal SqlTableMetadata(Table table, IEnumerable<IField> fields, IEnumerable<SqlConstraint> definitions,
        IEnumerable<DdlBuilder<D.Create,D.Index>> indexes, IField? identity, IField? version, IField? timestamp, SqlTableOptions? options, SqlComment comment)
        : base(table.Node.Name,comment)
    {
        Table = table;
        Options = options ?? SqlTableOptions.Table();
        RecordType = Sql.RecordType(fields);
        var declared = ImmutableDictionary.CreateBuilder<string,IField>(StringComparer.Ordinal);
        foreach (var field in RecordType.Fields)
        {
            var node = Column(field);
            if (!declared.TryAdd(node.Name.Segments.Single(),field)) throw SchemaMetadata.Invalid("Duplicate physical column.");
        }
        columns = declared.ToImmutable();
        Identity = identity is null ? null : new(table,Member(identity));
        RecordVersion = version is null ? null : Member(version);
        RecordTimestamp = timestamp is null ? null : Member(timestamp);
        this.indexes = [.. indexes];
        foreach (var index in this.indexes)
            if (index.GetTable()?.Id != table.Id) throw SchemaMetadata.WrongTable();
        var all = definitions.ToList();
        // A caller may give existing portable key facts their DDL names and enforcement metadata.
        foreach (var portable in table.Node.Keys.Where(key => !key.IsPartial))
        {
            var kind = portable.IsPrimary ? DdlConstraintKind.PrimaryKey : DdlConstraintKind.Unique;
            if (all.Any(c => c.Node.Kind == kind &&
                    c.Node.Columns.Select(n => n.Segments.Single()).SequenceEqual(portable.Columns))) continue;
            var members = portable.Columns.Select(name => Resolve(new SqlName([name]),null));
            all.Add(portable.IsPrimary ? Sql.PrimaryKey(members) : Sql.Unique(members));
        }
        if (all.Count(c => c.Node.Kind == DdlConstraintKind.PrimaryKey) > 1)
            throw SchemaMetadata.Invalid("The schema declares more than one primary key for a table.");
        constraints = [.. all.Select(c => new SqlConstraintMetadata(this,c))];
    }

    private ColumnNode Column(IField field) => QueryProjection.Payload(field).Node is ColumnNode c && c.Relation == Table.Id
        ? c : throw SchemaMetadata.WrongTable();

    private IField Member(IField field) => Resolve(Column(field).Name,Column(field));

    internal IField Resolve(SqlName name, ColumnNode? witness)
    {
        if (!columns.TryGetValue(name.Segments.Single(),out var field))
            throw SchemaMetadata.Invalid("A referenced column is missing from the physical table's declaration.");
        var actual = Column(field);
        if (witness is not null && (witness.Relation != actual.Relation || witness.Type != actual.Type ||
            witness.ConversionId != actual.ConversionId)) throw SchemaMetadata.WrongTable();
        return field;
    }

    /// <summary>Gets all table CHECKs in declaration order.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetChecks() => OfKind(DdlConstraintKind.Check);
    /// <summary>Gets the table's registered index definitions.</summary>
    public ImmutableArray<DdlBuilder<D.Create,D.Index>> GetIndexes() => indexes;
    /// <summary>Gets the primary key when declared.</summary>
    public SqlConstraintMetadata? GetPrimaryKey() => constraints.FirstOrDefault(c => c.IsPrimary());
    /// <summary>Gets ordinary unique keys in declaration order, excluding the primary key.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetUniqueKeys() => OfKind(DdlConstraintKind.Unique);
    /// <summary>Gets the primary key first, followed by all ordinary unique keys.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetKeys() => [.. OfKind(DdlConstraintKind.PrimaryKey), .. GetUniqueKeys()];
    /// <summary>Gets all outgoing foreign keys.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetReferences() => OfKind(DdlConstraintKind.ForeignKey);
    /// <summary>Gets outgoing foreign keys to the supplied physical table, including its aliases.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetReferencesTo(Table other) =>
        [.. GetReferences().Where(c => c.Constraint.Node.ReferencedRelation == (other.Node.DeclarationRelation ?? other.Id))];
    /// <summary>Gets the foreign keys from the other declared table to this table.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetReferencesFrom(SqlTableMetadata other) => other.GetReferencesTo(Table);

    private ImmutableArray<SqlConstraintMetadata> OfKind(DdlConstraintKind kind) =>
        [.. constraints.Where(c => c.Constraint.Node.Kind == kind)];
}

public static partial class SchemaMetadata
{
    internal static KordaOrmException Invalid(string message) => new("KORM-QUERY-002","SchemaMetadata",message);
    internal static KordaOrmException WrongTable() => new("KORM-SCOPE-001","SchemaMetadata","The declared field, index or relationship has a different physical table.");

    /// <summary>Describes a physical table from its ordered projection and declared metadata.</summary>
    public static SqlTableMetadata Describe<T>(this SqlTableRow<T> row, IEnumerable<SqlConstraint>? constraints = null,
        IEnumerable<DdlBuilder<D.Create,D.Index>>? indexes = null, IField? identity = null, IField? recordVersion = null,
        IField? recordTimestamp = null, SqlTableOptions? options = null, string comment = "")
    {
        var query = row.Query();
        if (row.Relation is not Table table) throw WrongTable();
        return new(table,query.Projection.Fields,constraints ?? [],indexes ?? [],identity,recordVersion,recordTimestamp,options,Sql.Comment(comment));
    }
}
