using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

// Independent C# adaptation of the DSL Create/Alter/Drop entry points in jOOQ 3.21.10
// (3c58109e7ab69772de75e640852935ee7e284177). Every overload builds typed data only.
public static partial class Sql
{
    /// <summary>Starts the CreateTable declaration for the named table.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTable(SqlName name) =>
        DdlOperations.Start<D.Create, D.Table>(DdlVerb.Create, DdlObject.Table, name, DdlExistence.Default);

    /// <summary>Starts CreateTable for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTable(string name) => CreateTable(new SqlName([name]));

    /// <summary>Starts the CreateTableIfNotExists declaration for the named table.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTableIfNotExists(SqlName name) =>
        DdlOperations.Start<D.Create, D.Table>(DdlVerb.Create, DdlObject.Table, name, DdlExistence.IfNotExists);

    /// <summary>Starts CreateTableIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTableIfNotExists(string name) => CreateTableIfNotExists(new SqlName([name]));

    /// <summary>Starts the CreateTemporaryTable declaration for the named table.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTemporaryTable(SqlName name) =>
        DdlOperations.Start<D.Create, D.Table>(DdlVerb.Create, DdlObject.Table, name, DdlExistence.Default, DdlTableScope.Temporary);

    /// <summary>Starts CreateTemporaryTable for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTemporaryTable(string name) => CreateTemporaryTable(new SqlName([name]));

    /// <summary>Starts the CreateTemporaryTableIfNotExists declaration for the named table.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTemporaryTableIfNotExists(SqlName name) =>
        DdlOperations.Start<D.Create, D.Table>(DdlVerb.Create, DdlObject.Table, name, DdlExistence.IfNotExists, DdlTableScope.Temporary);

    /// <summary>Starts CreateTemporaryTableIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateTemporaryTableIfNotExists(string name) => CreateTemporaryTableIfNotExists(new SqlName([name]));

    /// <summary>Starts the CreateGlobalTemporaryTable declaration for the named table.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateGlobalTemporaryTable(SqlName name) =>
        DdlOperations.Start<D.Create, D.Table>(DdlVerb.Create, DdlObject.Table, name, DdlExistence.Default, DdlTableScope.GlobalTemporary);

    /// <summary>Starts CreateGlobalTemporaryTable for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateGlobalTemporaryTable(string name) => CreateGlobalTemporaryTable(new SqlName([name]));

    /// <summary>Starts the CreateGlobalTemporaryTableIfNotExists declaration for the named table.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateGlobalTemporaryTableIfNotExists(SqlName name) =>
        DdlOperations.Start<D.Create, D.Table>(DdlVerb.Create, DdlObject.Table, name, DdlExistence.IfNotExists, DdlTableScope.GlobalTemporary);

    /// <summary>Starts CreateGlobalTemporaryTableIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateGlobalTemporaryTableIfNotExists(string name) => CreateGlobalTemporaryTableIfNotExists(new SqlName([name]));

    /// <summary>Starts the CreateLocalTemporaryTable declaration for the named table.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateLocalTemporaryTable(SqlName name) =>
        DdlOperations.Start<D.Create, D.Table>(DdlVerb.Create, DdlObject.Table, name, DdlExistence.Default, DdlTableScope.LocalTemporary);

    /// <summary>Starts CreateLocalTemporaryTable for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateLocalTemporaryTable(string name) => CreateLocalTemporaryTable(new SqlName([name]));

    /// <summary>Starts the CreateLocalTemporaryTableIfNotExists declaration for the named table.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateLocalTemporaryTableIfNotExists(SqlName name) =>
        DdlOperations.Start<D.Create, D.Table>(DdlVerb.Create, DdlObject.Table, name, DdlExistence.IfNotExists, DdlTableScope.LocalTemporary);

    /// <summary>Starts CreateLocalTemporaryTableIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Table> CreateLocalTemporaryTableIfNotExists(string name) => CreateLocalTemporaryTableIfNotExists(new SqlName([name]));

    /// <summary>Starts the AlterTable declaration for the named table.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterTable(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Table>(DdlVerb.Alter, DdlObject.Table, name, DdlExistence.Default);

    /// <summary>Starts AlterTable for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterTable(string name) => AlterTable(new SqlName([name]));

    /// <summary>Starts the AlterTableIfExists declaration for the named table.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterTableIfExists(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Table>(DdlVerb.Alter, DdlObject.Table, name, DdlExistence.IfExists);

    /// <summary>Starts AlterTableIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterTableIfExists(string name) => AlterTableIfExists(new SqlName([name]));

    /// <summary>Starts the DropTable declaration for the named table.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTable(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Table>(DdlVerb.Drop, DdlObject.Table, name, DdlExistence.Default);

    /// <summary>Starts DropTable for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTable(string name) => DropTable(new SqlName([name]));

    /// <summary>Starts the DropTableIfExists declaration for the named table.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTableIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Table>(DdlVerb.Drop, DdlObject.Table, name, DdlExistence.IfExists);

    /// <summary>Starts DropTableIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTableIfExists(string name) => DropTableIfExists(new SqlName([name]));

    /// <summary>Starts the DropTemporaryTable declaration for the named table.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTemporaryTable(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Table>(DdlVerb.Drop, DdlObject.Table, name, DdlExistence.Default, DdlTableScope.Temporary);

    /// <summary>Starts DropTemporaryTable for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTemporaryTable(string name) => DropTemporaryTable(new SqlName([name]));

    /// <summary>Starts the DropTemporaryTableIfExists declaration for the named table.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTemporaryTableIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Table>(DdlVerb.Drop, DdlObject.Table, name, DdlExistence.IfExists, DdlTableScope.Temporary);

    /// <summary>Starts DropTemporaryTableIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropTemporaryTableIfExists(string name) => DropTemporaryTableIfExists(new SqlName([name]));

    /// <summary>Starts the DropGlobalTemporaryTable declaration for the named table.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropGlobalTemporaryTable(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Table>(DdlVerb.Drop, DdlObject.Table, name, DdlExistence.Default, DdlTableScope.GlobalTemporary);

    /// <summary>Starts DropGlobalTemporaryTable for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropGlobalTemporaryTable(string name) => DropGlobalTemporaryTable(new SqlName([name]));

    /// <summary>Starts the DropGlobalTemporaryTableIfExists declaration for the named table.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropGlobalTemporaryTableIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Table>(DdlVerb.Drop, DdlObject.Table, name, DdlExistence.IfExists, DdlTableScope.GlobalTemporary);

    /// <summary>Starts DropGlobalTemporaryTableIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropGlobalTemporaryTableIfExists(string name) => DropGlobalTemporaryTableIfExists(new SqlName([name]));

    /// <summary>Starts the DropLocalTemporaryTable declaration for the named table.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropLocalTemporaryTable(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Table>(DdlVerb.Drop, DdlObject.Table, name, DdlExistence.Default, DdlTableScope.LocalTemporary);

    /// <summary>Starts DropLocalTemporaryTable for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropLocalTemporaryTable(string name) => DropLocalTemporaryTable(new SqlName([name]));

    /// <summary>Starts the DropLocalTemporaryTableIfExists declaration for the named table.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropLocalTemporaryTableIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Table>(DdlVerb.Drop, DdlObject.Table, name, DdlExistence.IfExists, DdlTableScope.LocalTemporary);

    /// <summary>Starts DropLocalTemporaryTableIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Table> DropLocalTemporaryTableIfExists(string name) => DropLocalTemporaryTableIfExists(new SqlName([name]));

    /// <summary>Starts the CreateSchema declaration for the named schema.</summary>
    public static DdlBuilder<D.Create, D.Schema> CreateSchema(SqlName name) =>
        DdlOperations.Start<D.Create, D.Schema>(DdlVerb.Create, DdlObject.Schema, name, DdlExistence.Default);

    /// <summary>Starts CreateSchema for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Schema> CreateSchema(string name) => CreateSchema(new SqlName([name]));

    /// <summary>Starts the CreateSchemaIfNotExists declaration for the named schema.</summary>
    public static DdlBuilder<D.Create, D.Schema> CreateSchemaIfNotExists(SqlName name) =>
        DdlOperations.Start<D.Create, D.Schema>(DdlVerb.Create, DdlObject.Schema, name, DdlExistence.IfNotExists);

    /// <summary>Starts CreateSchemaIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Schema> CreateSchemaIfNotExists(string name) => CreateSchemaIfNotExists(new SqlName([name]));

    /// <summary>Starts the AlterSchema declaration for the named schema.</summary>
    public static DdlBuilder<D.Alter, D.Schema> AlterSchema(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Schema>(DdlVerb.Alter, DdlObject.Schema, name, DdlExistence.Default);

    /// <summary>Starts AlterSchema for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Schema> AlterSchema(string name) => AlterSchema(new SqlName([name]));

    /// <summary>Starts the AlterSchemaIfExists declaration for the named schema.</summary>
    public static DdlBuilder<D.Alter, D.Schema> AlterSchemaIfExists(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Schema>(DdlVerb.Alter, DdlObject.Schema, name, DdlExistence.IfExists);

    /// <summary>Starts AlterSchemaIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Schema> AlterSchemaIfExists(string name) => AlterSchemaIfExists(new SqlName([name]));

    /// <summary>Starts the DropSchema declaration for the named schema.</summary>
    public static DdlBuilder<D.Drop, D.Schema> DropSchema(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Schema>(DdlVerb.Drop, DdlObject.Schema, name, DdlExistence.Default);

    /// <summary>Starts DropSchema for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Schema> DropSchema(string name) => DropSchema(new SqlName([name]));

    /// <summary>Starts the DropSchemaIfExists declaration for the named schema.</summary>
    public static DdlBuilder<D.Drop, D.Schema> DropSchemaIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Schema>(DdlVerb.Drop, DdlObject.Schema, name, DdlExistence.IfExists);

    /// <summary>Starts DropSchemaIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Schema> DropSchemaIfExists(string name) => DropSchemaIfExists(new SqlName([name]));

    /// <summary>Starts the CreateDatabase declaration for the named database.</summary>
    public static DdlBuilder<D.Create, D.Database> CreateDatabase(SqlName name) =>
        DdlOperations.Start<D.Create, D.Database>(DdlVerb.Create, DdlObject.Database, name, DdlExistence.Default);

    /// <summary>Starts CreateDatabase for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Database> CreateDatabase(string name) => CreateDatabase(new SqlName([name]));

    /// <summary>Starts the CreateDatabaseIfNotExists declaration for the named database.</summary>
    public static DdlBuilder<D.Create, D.Database> CreateDatabaseIfNotExists(SqlName name) =>
        DdlOperations.Start<D.Create, D.Database>(DdlVerb.Create, DdlObject.Database, name, DdlExistence.IfNotExists);

    /// <summary>Starts CreateDatabaseIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Database> CreateDatabaseIfNotExists(string name) => CreateDatabaseIfNotExists(new SqlName([name]));

    /// <summary>Starts the AlterDatabase declaration for the named database.</summary>
    public static DdlBuilder<D.Alter, D.Database> AlterDatabase(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Database>(DdlVerb.Alter, DdlObject.Database, name, DdlExistence.Default);

    /// <summary>Starts AlterDatabase for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Database> AlterDatabase(string name) => AlterDatabase(new SqlName([name]));

    /// <summary>Starts the AlterDatabaseIfExists declaration for the named database.</summary>
    public static DdlBuilder<D.Alter, D.Database> AlterDatabaseIfExists(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Database>(DdlVerb.Alter, DdlObject.Database, name, DdlExistence.IfExists);

    /// <summary>Starts AlterDatabaseIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Database> AlterDatabaseIfExists(string name) => AlterDatabaseIfExists(new SqlName([name]));

    /// <summary>Starts the DropDatabase declaration for the named database.</summary>
    public static DdlBuilder<D.Drop, D.Database> DropDatabase(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Database>(DdlVerb.Drop, DdlObject.Database, name, DdlExistence.Default);

    /// <summary>Starts DropDatabase for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Database> DropDatabase(string name) => DropDatabase(new SqlName([name]));

    /// <summary>Starts the DropDatabaseIfExists declaration for the named database.</summary>
    public static DdlBuilder<D.Drop, D.Database> DropDatabaseIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Database>(DdlVerb.Drop, DdlObject.Database, name, DdlExistence.IfExists);

    /// <summary>Starts DropDatabaseIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Database> DropDatabaseIfExists(string name) => DropDatabaseIfExists(new SqlName([name]));

    /// <summary>Starts the CreateDomain declaration for the named domain.</summary>
    public static DdlBuilder<D.Create, D.Domain> CreateDomain(SqlName name) =>
        DdlOperations.Start<D.Create, D.Domain>(DdlVerb.Create, DdlObject.Domain, name, DdlExistence.Default);

    /// <summary>Starts CreateDomain for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Domain> CreateDomain(string name) => CreateDomain(new SqlName([name]));

    /// <summary>Starts the CreateDomainIfNotExists declaration for the named domain.</summary>
    public static DdlBuilder<D.Create, D.Domain> CreateDomainIfNotExists(SqlName name) =>
        DdlOperations.Start<D.Create, D.Domain>(DdlVerb.Create, DdlObject.Domain, name, DdlExistence.IfNotExists);

    /// <summary>Starts CreateDomainIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Domain> CreateDomainIfNotExists(string name) => CreateDomainIfNotExists(new SqlName([name]));

    /// <summary>Starts the AlterDomain declaration for the named domain.</summary>
    public static DdlBuilder<D.Alter, D.Domain> AlterDomain(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Domain>(DdlVerb.Alter, DdlObject.Domain, name, DdlExistence.Default);

    /// <summary>Starts AlterDomain for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Domain> AlterDomain(string name) => AlterDomain(new SqlName([name]));

    /// <summary>Starts the AlterDomainIfExists declaration for the named domain.</summary>
    public static DdlBuilder<D.Alter, D.Domain> AlterDomainIfExists(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Domain>(DdlVerb.Alter, DdlObject.Domain, name, DdlExistence.IfExists);

    /// <summary>Starts AlterDomainIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Domain> AlterDomainIfExists(string name) => AlterDomainIfExists(new SqlName([name]));

    /// <summary>Starts the DropDomain declaration for the named domain.</summary>
    public static DdlBuilder<D.Drop, D.Domain> DropDomain(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Domain>(DdlVerb.Drop, DdlObject.Domain, name, DdlExistence.Default);

    /// <summary>Starts DropDomain for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Domain> DropDomain(string name) => DropDomain(new SqlName([name]));

    /// <summary>Starts the DropDomainIfExists declaration for the named domain.</summary>
    public static DdlBuilder<D.Drop, D.Domain> DropDomainIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Domain>(DdlVerb.Drop, DdlObject.Domain, name, DdlExistence.IfExists);

    /// <summary>Starts DropDomainIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Domain> DropDomainIfExists(string name) => DropDomainIfExists(new SqlName([name]));

    /// <summary>Starts the CreateType declaration for the named type.</summary>
    public static DdlBuilder<D.Create, D.Type> CreateType(SqlName name) =>
        DdlOperations.Start<D.Create, D.Type>(DdlVerb.Create, DdlObject.Type, name, DdlExistence.Default);

    /// <summary>Starts CreateType for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Type> CreateType(string name) => CreateType(new SqlName([name]));

    /// <summary>Starts the CreateTypeIfNotExists declaration for the named type.</summary>
    public static DdlBuilder<D.Create, D.Type> CreateTypeIfNotExists(SqlName name) =>
        DdlOperations.Start<D.Create, D.Type>(DdlVerb.Create, DdlObject.Type, name, DdlExistence.IfNotExists);

    /// <summary>Starts CreateTypeIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Type> CreateTypeIfNotExists(string name) => CreateTypeIfNotExists(new SqlName([name]));

    /// <summary>Starts the AlterType declaration for the named type.</summary>
    public static DdlBuilder<D.Alter, D.Type> AlterType(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Type>(DdlVerb.Alter, DdlObject.Type, name, DdlExistence.Default);

    /// <summary>Starts AlterType for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Type> AlterType(string name) => AlterType(new SqlName([name]));

    /// <summary>Starts the AlterTypeIfExists declaration for the named type.</summary>
    public static DdlBuilder<D.Alter, D.Type> AlterTypeIfExists(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Type>(DdlVerb.Alter, DdlObject.Type, name, DdlExistence.IfExists);

    /// <summary>Starts AlterTypeIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Type> AlterTypeIfExists(string name) => AlterTypeIfExists(new SqlName([name]));

    /// <summary>Starts the DropType declaration for the named type.</summary>
    public static DdlBuilder<D.Drop, D.Type> DropType(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Type>(DdlVerb.Drop, DdlObject.Type, name, DdlExistence.Default);

    /// <summary>Starts DropType for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Type> DropType(string name) => DropType(new SqlName([name]));

    /// <summary>Starts the DropTypeIfExists declaration for the named type.</summary>
    public static DdlBuilder<D.Drop, D.Type> DropTypeIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Type>(DdlVerb.Drop, DdlObject.Type, name, DdlExistence.IfExists);

    /// <summary>Starts DropTypeIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Type> DropTypeIfExists(string name) => DropTypeIfExists(new SqlName([name]));

    /// <summary>Starts the CreateIndex declaration for the named index.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateIndex(SqlName name) =>
        DdlOperations.Start<D.Create, D.Index>(DdlVerb.Create, DdlObject.Index, name, DdlExistence.Default);

    /// <summary>Starts CreateIndex for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateIndex(string name) => CreateIndex(new SqlName([name]));

    /// <summary>Starts the CreateIndexIfNotExists declaration for the named index.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateIndexIfNotExists(SqlName name) =>
        DdlOperations.Start<D.Create, D.Index>(DdlVerb.Create, DdlObject.Index, name, DdlExistence.IfNotExists);

    /// <summary>Starts CreateIndexIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateIndexIfNotExists(string name) => CreateIndexIfNotExists(new SqlName([name]));

    /// <summary>Starts the CreateUniqueIndex declaration for the named index.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateUniqueIndex(SqlName name) =>
        DdlOperations.Start<D.Create, D.Index>(DdlVerb.Create, DdlObject.Index, name, DdlExistence.Default, unique: true);

    /// <summary>Starts CreateUniqueIndex for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateUniqueIndex(string name) => CreateUniqueIndex(new SqlName([name]));

    /// <summary>Starts the CreateUniqueIndexIfNotExists declaration for the named index.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateUniqueIndexIfNotExists(SqlName name) =>
        DdlOperations.Start<D.Create, D.Index>(DdlVerb.Create, DdlObject.Index, name, DdlExistence.IfNotExists, unique: true);

    /// <summary>Starts CreateUniqueIndexIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateUniqueIndexIfNotExists(string name) => CreateUniqueIndexIfNotExists(new SqlName([name]));

    /// <summary>Starts the AlterIndex declaration for the named index.</summary>
    public static DdlBuilder<D.Alter, D.Index> AlterIndex(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Index>(DdlVerb.Alter, DdlObject.Index, name, DdlExistence.Default);

    /// <summary>Starts AlterIndex for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Index> AlterIndex(string name) => AlterIndex(new SqlName([name]));

    /// <summary>Starts the AlterIndexIfExists declaration for the named index.</summary>
    public static DdlBuilder<D.Alter, D.Index> AlterIndexIfExists(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Index>(DdlVerb.Alter, DdlObject.Index, name, DdlExistence.IfExists);

    /// <summary>Starts AlterIndexIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Index> AlterIndexIfExists(string name) => AlterIndexIfExists(new SqlName([name]));

    /// <summary>Starts the DropIndex declaration for the named index.</summary>
    public static DdlBuilder<D.Drop, D.Index> DropIndex(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Index>(DdlVerb.Drop, DdlObject.Index, name, DdlExistence.Default);

    /// <summary>Starts DropIndex for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Index> DropIndex(string name) => DropIndex(new SqlName([name]));

    /// <summary>Starts the DropIndexIfExists declaration for the named index.</summary>
    public static DdlBuilder<D.Drop, D.Index> DropIndexIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Index>(DdlVerb.Drop, DdlObject.Index, name, DdlExistence.IfExists);

    /// <summary>Starts DropIndexIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Index> DropIndexIfExists(string name) => DropIndexIfExists(new SqlName([name]));

    /// <summary>Starts the CreateView declaration for the named view.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(SqlName name, params SqlName[] columns) =>
        DdlOperations.Start<D.Create, D.View>(DdlVerb.Create, DdlObject.View, name, DdlExistence.Default, columns: columns);

    /// <summary>Starts CreateView for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(string name, params SqlName[] columns) => CreateView(new SqlName([name]), columns);

    /// <summary>Starts the CreateViewIfNotExists declaration for the named view.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(SqlName name, params SqlName[] columns) =>
        DdlOperations.Start<D.Create, D.View>(DdlVerb.Create, DdlObject.View, name, DdlExistence.IfNotExists, columns: columns);

    /// <summary>Starts CreateViewIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.View> CreateViewIfNotExists(string name, params SqlName[] columns) => CreateViewIfNotExists(new SqlName([name]), columns);

    /// <summary>Starts the CreateOrReplaceView declaration for the named view.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(SqlName name, params SqlName[] columns) =>
        DdlOperations.Start<D.Create, D.View>(DdlVerb.Create, DdlObject.View, name, DdlExistence.OrReplace, columns: columns);

    /// <summary>Starts CreateOrReplaceView for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.View> CreateOrReplaceView(string name, params SqlName[] columns) => CreateOrReplaceView(new SqlName([name]), columns);

    /// <summary>Starts the AlterView declaration for the named view.</summary>
    public static DdlBuilder<D.Alter, D.View> AlterView(SqlName name) =>
        DdlOperations.Start<D.Alter, D.View>(DdlVerb.Alter, DdlObject.View, name, DdlExistence.Default);

    /// <summary>Starts AlterView for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.View> AlterView(string name) => AlterView(new SqlName([name]));

    /// <summary>Starts the AlterViewIfExists declaration for the named view.</summary>
    public static DdlBuilder<D.Alter, D.View> AlterViewIfExists(SqlName name) =>
        DdlOperations.Start<D.Alter, D.View>(DdlVerb.Alter, DdlObject.View, name, DdlExistence.IfExists);

    /// <summary>Starts AlterViewIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.View> AlterViewIfExists(string name) => AlterViewIfExists(new SqlName([name]));

    /// <summary>Starts the DropView declaration for the named view.</summary>
    public static DdlBuilder<D.Drop, D.View> DropView(SqlName name) =>
        DdlOperations.Start<D.Drop, D.View>(DdlVerb.Drop, DdlObject.View, name, DdlExistence.Default);

    /// <summary>Starts DropView for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.View> DropView(string name) => DropView(new SqlName([name]));

    /// <summary>Starts the DropViewIfExists declaration for the named view.</summary>
    public static DdlBuilder<D.Drop, D.View> DropViewIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.View>(DdlVerb.Drop, DdlObject.View, name, DdlExistence.IfExists);

    /// <summary>Starts DropViewIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.View> DropViewIfExists(string name) => DropViewIfExists(new SqlName([name]));

    /// <summary>Starts the CreateMaterializedView declaration for the named materializedview.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedView(SqlName name, params SqlName[] columns) =>
        DdlOperations.Start<D.Create, D.MaterializedView>(DdlVerb.Create, DdlObject.MaterializedView, name, DdlExistence.Default, columns: columns);

    /// <summary>Starts CreateMaterializedView for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedView(string name, params SqlName[] columns) => CreateMaterializedView(new SqlName([name]), columns);

    /// <summary>Starts the CreateMaterializedViewIfNotExists declaration for the named materializedview.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedViewIfNotExists(SqlName name, params SqlName[] columns) =>
        DdlOperations.Start<D.Create, D.MaterializedView>(DdlVerb.Create, DdlObject.MaterializedView, name, DdlExistence.IfNotExists, columns: columns);

    /// <summary>Starts CreateMaterializedViewIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateMaterializedViewIfNotExists(string name, params SqlName[] columns) => CreateMaterializedViewIfNotExists(new SqlName([name]), columns);

    /// <summary>Starts the CreateOrReplaceMaterializedView declaration for the named materializedview.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateOrReplaceMaterializedView(SqlName name, params SqlName[] columns) =>
        DdlOperations.Start<D.Create, D.MaterializedView>(DdlVerb.Create, DdlObject.MaterializedView, name, DdlExistence.OrReplace, columns: columns);

    /// <summary>Starts CreateOrReplaceMaterializedView for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> CreateOrReplaceMaterializedView(string name, params SqlName[] columns) => CreateOrReplaceMaterializedView(new SqlName([name]), columns);

    /// <summary>Starts the AlterMaterializedView declaration for the named materializedview.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> AlterMaterializedView(SqlName name) =>
        DdlOperations.Start<D.Alter, D.MaterializedView>(DdlVerb.Alter, DdlObject.MaterializedView, name, DdlExistence.Default);

    /// <summary>Starts AlterMaterializedView for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> AlterMaterializedView(string name) => AlterMaterializedView(new SqlName([name]));

    /// <summary>Starts the AlterMaterializedViewIfExists declaration for the named materializedview.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> AlterMaterializedViewIfExists(SqlName name) =>
        DdlOperations.Start<D.Alter, D.MaterializedView>(DdlVerb.Alter, DdlObject.MaterializedView, name, DdlExistence.IfExists);

    /// <summary>Starts AlterMaterializedViewIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> AlterMaterializedViewIfExists(string name) => AlterMaterializedViewIfExists(new SqlName([name]));

    /// <summary>Starts the DropMaterializedView declaration for the named materializedview.</summary>
    public static DdlBuilder<D.Drop, D.MaterializedView> DropMaterializedView(SqlName name) =>
        DdlOperations.Start<D.Drop, D.MaterializedView>(DdlVerb.Drop, DdlObject.MaterializedView, name, DdlExistence.Default);

    /// <summary>Starts DropMaterializedView for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.MaterializedView> DropMaterializedView(string name) => DropMaterializedView(new SqlName([name]));

    /// <summary>Starts the DropMaterializedViewIfExists declaration for the named materializedview.</summary>
    public static DdlBuilder<D.Drop, D.MaterializedView> DropMaterializedViewIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.MaterializedView>(DdlVerb.Drop, DdlObject.MaterializedView, name, DdlExistence.IfExists);

    /// <summary>Starts DropMaterializedViewIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.MaterializedView> DropMaterializedViewIfExists(string name) => DropMaterializedViewIfExists(new SqlName([name]));

    /// <summary>Starts the CreateSequence declaration for the named sequence.</summary>
    public static DdlBuilder<D.Create, D.Sequence> CreateSequence(SqlName name) =>
        DdlOperations.Start<D.Create, D.Sequence>(DdlVerb.Create, DdlObject.Sequence, name, DdlExistence.Default);

    /// <summary>Starts CreateSequence for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Sequence> CreateSequence(string name) => CreateSequence(new SqlName([name]));

    /// <summary>Starts the CreateSequenceIfNotExists declaration for the named sequence.</summary>
    public static DdlBuilder<D.Create, D.Sequence> CreateSequenceIfNotExists(SqlName name) =>
        DdlOperations.Start<D.Create, D.Sequence>(DdlVerb.Create, DdlObject.Sequence, name, DdlExistence.IfNotExists);

    /// <summary>Starts CreateSequenceIfNotExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Create, D.Sequence> CreateSequenceIfNotExists(string name) => CreateSequenceIfNotExists(new SqlName([name]));

    /// <summary>Starts the AlterSequence declaration for the named sequence.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> AlterSequence(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Sequence>(DdlVerb.Alter, DdlObject.Sequence, name, DdlExistence.Default);

    /// <summary>Starts AlterSequence for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> AlterSequence(string name) => AlterSequence(new SqlName([name]));

    /// <summary>Starts the AlterSequenceIfExists declaration for the named sequence.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> AlterSequenceIfExists(SqlName name) =>
        DdlOperations.Start<D.Alter, D.Sequence>(DdlVerb.Alter, DdlObject.Sequence, name, DdlExistence.IfExists);

    /// <summary>Starts AlterSequenceIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> AlterSequenceIfExists(string name) => AlterSequenceIfExists(new SqlName([name]));

    /// <summary>Starts the DropSequence declaration for the named sequence.</summary>
    public static DdlBuilder<D.Drop, D.Sequence> DropSequence(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Sequence>(DdlVerb.Drop, DdlObject.Sequence, name, DdlExistence.Default);

    /// <summary>Starts DropSequence for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Sequence> DropSequence(string name) => DropSequence(new SqlName([name]));

    /// <summary>Starts the DropSequenceIfExists declaration for the named sequence.</summary>
    public static DdlBuilder<D.Drop, D.Sequence> DropSequenceIfExists(SqlName name) =>
        DdlOperations.Start<D.Drop, D.Sequence>(DdlVerb.Drop, DdlObject.Sequence, name, DdlExistence.IfExists);

    /// <summary>Starts DropSequenceIfExists for a single unqualified identifier.</summary>
    public static DdlBuilder<D.Drop, D.Sequence> DropSequenceIfExists(string name) => DropSequenceIfExists(new SqlName([name]));

    /// <summary>Determines output identifiers from the SELECT fields in order when As is called.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(SqlName view, Func<IField, SqlName> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        var start = CreateView(view);
        return new(start.Node, start.Captured, nameOf);
    }

    /// <summary>Determines each unqualified output name when As is called.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(string view, Func<IField, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        return CreateView(new SqlName([view]), field => new SqlName([nameOf(field)]));
    }

    /// <summary>Uses each returned field's explicit column name or alias as an output identifier.</summary>
    public static DdlBuilder<D.Create, D.View> CreateView(Table view, Func<IField, IField> nameOf)
    {
        ArgumentNullException.ThrowIfNull(nameOf);
        return CreateView(DdlOperations.TableName(view), field => nameOf(field) is IFieldPayload result
            ? result.Node switch
            {
                AliasNode alias => new SqlName([alias.Alias]), ColumnNode column => column.Name,
                _ => throw DdlOperations.Invalid("A named view field needs a column name or explicit alias.")
            } : throw DdlOperations.Invalid("A named view field must be a SQL field."));
    }

    /// <summary>Starts an index without an explicit index name.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateIndex() =>
        DdlOperations.Start<D.Create, D.Index>(DdlVerb.Create, DdlObject.Index, null, DdlExistence.Default);

    /// <summary>Starts a unique index without an explicit index name.</summary>
    public static DdlBuilder<D.Create, D.Index> CreateUniqueIndex() =>
        DdlOperations.Start<D.Create, D.Index>(DdlVerb.Create, DdlObject.Index, null, DdlExistence.Default, unique: true);

    /// <summary>Truncates the named tables in the declared order.</summary>
    public static DdlBuilder<D.Truncate, D.Table> Truncate(params SqlName[] tables)
    {
        var names = DdlOperations.Names(tables, simple: false);
        if (names.IsEmpty) throw DdlOperations.Invalid("Truncate requires at least one table.");
        var action = new TruncateTables(names, DdlIdentityRestart.Default, DdlDependencyMode.Default);
        return DdlOperations.Initial<D.Truncate, D.Table>(DdlVerb.Truncate, DdlObject.Table, names[0], DdlExistence.Default, [action]);
    }

    /// <summary>Truncates one named table.</summary>
    public static DdlBuilder<D.Truncate, D.Table> TruncateTable(SqlName name) => Truncate(name);

    /// <summary>Truncates one unqualified table.</summary>
    public static DdlBuilder<D.Truncate, D.Table> TruncateTable(string name) => TruncateTable(new SqlName([name]));

    /// <summary>Starts a comment on the identified table.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnTable(SqlName name) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.Table, []);

    /// <summary>Starts a comment on the identified view.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnView(SqlName name) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.View, []);

    /// <summary>Starts a comment on the identified materializedview.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnMaterializedView(SqlName name) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.MaterializedView, []);

    /// <summary>Starts a comment on the identified column.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnColumn(SqlName name) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.Column, []);

    /// <summary>Starts a comment on the identified index.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnIndex(SqlName name) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.Index, []);

    /// <summary>Starts a comment on the identified schema.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnSchema(SqlName name) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.Schema, []);

    /// <summary>Starts a comment on the identified database.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnDatabase(SqlName name) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.Database, []);

    /// <summary>Starts a comment on the identified domain.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnDomain(SqlName name) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.Domain, []);

    /// <summary>Starts a comment on the identified type.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnType(SqlName name) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.Type, []);

    /// <summary>Starts a comment on the identified sequence.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnSequence(SqlName name) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.Sequence, []);

    /// <summary>Starts a comment on the identified constraint.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnConstraint(SqlName name) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.Constraint, []);

    /// <summary>Starts a comment on the identified function.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnFunction(SqlName name, params SqlTypeDescriptor[] parameters) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.Function, [.. parameters]);

    /// <summary>Starts a comment on the identified procedure.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnProcedure(SqlName name, params SqlTypeDescriptor[] parameters) =>
        DdlOperations.CommentTarget(name, DdlTargetKind.Procedure, [.. parameters]);

    /// <summary>Starts an ordered Grant privilege declaration.</summary>
    public static DdlBuilder<D.Grant, D.PrivilegeTarget> Grant(params SqlPrivilege[] privileges) =>
        DdlOperations.PrivilegeTarget<D.Grant>(DdlVerb.Grant, privileges, false);

    /// <summary>Starts an ordered Revoke privilege declaration.</summary>
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> Revoke(params SqlPrivilege[] privileges) =>
        DdlOperations.PrivilegeTarget<D.Revoke>(DdlVerb.Revoke, privileges, false);

    /// <summary>Starts an ordered RevokeGrantOptionFor privilege declaration.</summary>
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> RevokeGrantOptionFor(params SqlPrivilege[] privileges) =>
        DdlOperations.PrivilegeTarget<D.Revoke>(DdlVerb.Revoke, privileges, true);
}
