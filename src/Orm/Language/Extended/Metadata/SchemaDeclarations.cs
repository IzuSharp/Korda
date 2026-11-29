using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

/// <summary>A catalog backed by a frozen, registration-ordered collection of schema declarations.</summary>
public sealed class SqlCatalog : SqlNamedDeclaration
{
    private readonly ImmutableArray<SqlSchema> schemas;
    internal SqlCatalog(SqlName name, IEnumerable<SqlSchema> declarations) : base(name,Sql.Comment("")) =>
        schemas = [.. declarations.Select(schema => schema.In(this))];

    /// <summary>Replaces this catalog's declared schemas; qualified children retain their SQL identifier.</summary>
    public SqlCatalog WithSchemas(params SqlSchema[] definitions) => new(Name,definitions);
    /// <summary>Gets all registered schemas in order.</summary>
    public ImmutableArray<SqlSchema> GetSchemas() => schemas;
    /// <summary>Enumerates registered schemas in order.</summary>
    public IEnumerable<SqlSchema> SchemaStream() => schemas;
    /// <summary>Looks up a schema by unqualified name.</summary>
    public SqlSchema? GetSchema(string name) => DeclaredNames.First(schemas,s => s.Name,name);
    /// <summary>Looks up a schema by qualified name with unqualified fallback.</summary>
    public SqlSchema? GetSchema(SqlName name) => DeclaredNames.Find(schemas,s => s.Name,name);
}

/// <summary>A statically declared SQL schema and its registration-ordered contents.</summary>
public sealed class SqlSchema : SqlNamedDeclaration
{
    private readonly SqlCatalog? catalog;
    private readonly ImmutableArray<SqlTableMetadata> tables;
    private readonly ImmutableArray<SqlDomain> domains;
    private readonly ImmutableArray<ISqlSequenceDeclaration> sequences;
    private readonly ImmutableArray<SqlCompositeDeclaration> udts;

    internal SqlSchema(SqlName name, SqlCatalog? catalog, ImmutableArray<SqlTableMetadata> tables, ImmutableArray<SqlDomain> domains,
        ImmutableArray<ISqlSequenceDeclaration> sequences, ImmutableArray<SqlCompositeDeclaration> udts) : base(name,Sql.Comment(""))
        => (this.catalog,this.tables,this.domains,this.sequences,this.udts) = (catalog ?? (DeclaredNames.Qualifier(name) is { } q ? Sql.Catalog(q) : null),tables,domains,sequences,udts);

    internal SqlSchema In(SqlCatalog parent) => new(DeclaredNames.Qualify(parent.Name,Name),parent,tables,domains,sequences,udts);

    /// <summary>Replaces the schema's contents with immutable, registration-ordered snapshots.</summary>
    public SqlSchema WithContents(IEnumerable<SqlTableMetadata>? tables = null, IEnumerable<SqlDomain>? domains = null,
        IEnumerable<ISqlSequenceDeclaration>? sequences = null, IEnumerable<SqlCompositeDeclaration>? udts = null) =>
        new(Name,catalog,Freeze(tables),Freeze(domains),Freeze(sequences),Freeze(udts));

    private static ImmutableArray<T> Freeze<T>(IEnumerable<T>? source) where T : class
    {
        ImmutableArray<T> items = source is null ? [] : [.. source];
        if (items.Any(item => item is null)) throw SchemaMetadata.Invalid("A schema declaration must be non-null.");
        return items;
    }
    /// <summary>Gets this schema's declared catalog or its qualified-name catalog.</summary>
    public SqlCatalog? GetCatalog() => catalog;

    /// <summary>Gets the registered tables in declaration order.</summary>
    public ImmutableArray<SqlTableMetadata> GetTables() => tables;
    /// <summary>Enumerates the registered tables.</summary>
    public IEnumerable<SqlTableMetadata> TableStream() => tables;
    /// <summary>Looks up the first table with this simple name.</summary>
    public SqlTableMetadata? GetTable(string name) => DeclaredNames.First(tables,e => e.Name,name);
    /// <summary>Looks up a qualified table with an unqualified fallback.</summary>
    public SqlTableMetadata? GetTable(SqlName name) => DeclaredNames.Find(tables, e => e.Name, name);

    /// <summary>Gets the registered domains in declaration order.</summary>
    public ImmutableArray<SqlDomain> GetDomains() => domains;
    /// <summary>Enumerates the registered domains.</summary>
    public IEnumerable<SqlDomain> DomainStream() => domains;
    /// <summary>Looks up the first domain with this simple name.</summary>
    public SqlDomain? GetDomain(string name) => DeclaredNames.First(domains,e => e.Name,name);
    /// <summary>Looks up a qualified domain with an unqualified fallback.</summary>
    public SqlDomain? GetDomain(SqlName name) => DeclaredNames.Find(domains, e => e.Name, name);

    /// <summary>Gets the registered sequences in declaration order.</summary>
    public ImmutableArray<ISqlSequenceDeclaration> GetSequences() => sequences;
    /// <summary>Enumerates the registered sequences.</summary>
    public IEnumerable<ISqlSequenceDeclaration> SequenceStream() => sequences;
    /// <summary>Looks up the first sequence with this simple name.</summary>
    public ISqlSequenceDeclaration? GetSequence(string name) => DeclaredNames.First(sequences,e => e.Name,name);
    /// <summary>Looks up a qualified sequence with an unqualified fallback.</summary>
    public ISqlSequenceDeclaration? GetSequence(SqlName name) => DeclaredNames.Find(sequences, e => e.Name, name);

    /// <summary>Gets the registered udts in declaration order.</summary>
    public ImmutableArray<SqlCompositeDeclaration> GetUdts() => udts;
    /// <summary>Enumerates the registered udts.</summary>
    public IEnumerable<SqlCompositeDeclaration> UdtStream() => udts;
    /// <summary>Looks up the first udt with this simple name.</summary>
    public SqlCompositeDeclaration? GetUdt(string name) => DeclaredNames.First(udts,e => e.Name,name);
    /// <summary>Looks up a qualified udt with an unqualified fallback.</summary>
    public SqlCompositeDeclaration? GetUdt(SqlName name) => DeclaredNames.Find(udts, e => e.Name, name);

    /// <summary>Gets all primarykeys in table and declaration order.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetPrimaryKeys() => [.. tables.Select(t => t.GetPrimaryKey()).OfType<SqlConstraintMetadata>()];
    /// <summary>Enumerates the schema's primarykeys.</summary>
    public IEnumerable<SqlConstraintMetadata> PrimaryKeyStream() => GetPrimaryKeys();
    /// <summary>Gets all primarykeys matching an unqualified name.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetPrimaryKeys(string name) => GetPrimaryKeys(new SqlName([name]));
    /// <summary>Gets all primarykeys whose qualified or explicitly unqualified name matches.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetPrimaryKeys(SqlName name) => DeclaredNames.All(GetPrimaryKeys(), k => k.Name, name);

    /// <summary>Gets all uniquekeys in table and declaration order.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetUniqueKeys() => [.. tables.SelectMany(t => t.GetKeys())];
    /// <summary>Enumerates the schema's uniquekeys.</summary>
    public IEnumerable<SqlConstraintMetadata> UniqueKeyStream() => GetUniqueKeys();
    /// <summary>Gets all uniquekeys matching an unqualified name.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetUniqueKeys(string name) => GetUniqueKeys(new SqlName([name]));
    /// <summary>Gets all uniquekeys whose qualified or explicitly unqualified name matches.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetUniqueKeys(SqlName name) => DeclaredNames.All(GetUniqueKeys(), k => k.Name, name);

    /// <summary>Gets all foreignkeys in table and declaration order.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetForeignKeys() => [.. tables.SelectMany(t => t.GetReferences())];
    /// <summary>Enumerates the schema's foreignkeys.</summary>
    public IEnumerable<SqlConstraintMetadata> ForeignKeyStream() => GetForeignKeys();
    /// <summary>Gets all foreignkeys matching an unqualified name.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetForeignKeys(string name) => GetForeignKeys(new SqlName([name]));
    /// <summary>Gets all foreignkeys whose qualified or explicitly unqualified name matches.</summary>
    public ImmutableArray<SqlConstraintMetadata> GetForeignKeys(SqlName name) => DeclaredNames.All(GetForeignKeys(), k => k.Name, name);

    /// <summary>Gets all indexes in table and declaration order.</summary>
    public ImmutableArray<DdlBuilder<D.Create,D.Index>> GetIndexes() => [.. tables.SelectMany(t => t.GetIndexes())];
    /// <summary>Enumerates the schema's indexes.</summary>
    public IEnumerable<DdlBuilder<D.Create,D.Index>> IndexStream() => GetIndexes();
    /// <summary>Gets all indexes matching an unqualified name.</summary>
    public ImmutableArray<DdlBuilder<D.Create,D.Index>> GetIndexes(string name) => GetIndexes(new SqlName([name]));
    /// <summary>Gets all indexes whose qualified or explicitly unqualified name matches.</summary>
    public ImmutableArray<DdlBuilder<D.Create,D.Index>> GetIndexes(SqlName name) => DeclaredNames.All(GetIndexes(), k => k.GetIndex()?.Name, name);
}

public static partial class Sql
{
    /// <summary>Declares a catalog by its exact SQL identifier.</summary>
    public static SqlCatalog Catalog(SqlName name) => new(name,[]);
    /// <summary>Declares a catalog with one identifier segment.</summary>
    public static SqlCatalog Catalog(string name) => Catalog(Name(name));
    /// <summary>Declares a schema by its exact SQL identifier.</summary>
    public static SqlSchema Schema(SqlName name) => new(name,null,[],[],[],[]);
    /// <summary>Declares a schema with one identifier segment.</summary>
    public static SqlSchema Schema(string name) => Schema(Name(name));
}
