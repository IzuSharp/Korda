// Adapted from pinned QualifiedRowid, SQLiteDSL.rowid and PostgresDSL.oid in jOOQ 3.21.10.
namespace Korda.Orm;

/// <summary>Physical tuple and rowid expressions with explicit schema evidence.</summary>
public static class PhysicalRowLocators
{
    /// <summary>Declares whether this SQLite physical table has the hidden integer rowid.</summary>
    public static Table WithSqliteRowId(this Table table, bool present) =>
        new(table.Node with { SqliteRowIdTable = present });

    /// <summary>Declares that a PostgreSQL physical heap exposes the system tuple identifier.</summary>
    public static Table WithPostgresHeap(this Table table) => new(table.Node with { PostgresHeap = true });

    /// <summary>Reads the table-qualified SQLite rowid using its exact integer carrier.</summary>
    public static Field<long> RowId(this Table table, SqlType<long> type)
    {
        if (type.Descriptor != SqlTypes.Int64.Descriptor) throw SqlSemanticBuilder.TypeMismatch("Table.RowId");
        RequireSqlite(table.Node, "rowid");
        return Field(table, PhysicalLocatorKind.SqliteQualified, "rowid", type);
    }

    /// <summary>Reads PostgreSQL's physical tuple identifier from a declared heap.</summary>
    public static Field<SqlTupleId> RowId(this Table table, SqlType<SqlTupleId> type)
    {
        if (type.Descriptor != SqlTypes.TupleId.Descriptor) throw SqlSemanticBuilder.TypeMismatch("Table.TupleId");
        return Tuple(table, type, null);
    }

    /// <summary>Uses an explicitly registered closed conversion for the PostgreSQL tid wire type.</summary>
    public static Field<T> PostgresTupleId<T>(this Table table, SqlType<T> type, string conversionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(conversionId);
        return Tuple(table, type, conversionId);
    }

    private static Field<T> Tuple<T>(Table table, SqlType<T> type, string? conversion)
    {
        if (!table.Node.PostgresHeap || !Equals(type.Descriptor.Facets, new TypeFacets()))
            throw new KordaOrmException("KORM-QUERY-002", "Postgres.TupleId", "The field requires a declared heap and an unfaceted tuple identifier mapping.");
        return Field(table, PhysicalLocatorKind.PostgresTid, "ctid", type, conversion);
    }

    /// <summary>Reads the unqualified SQLite _rowid_ when this is the sole physical source.</summary>
    public static Field<long> SqliteRowId(Table table)
    {
        RequireSqlite(table.Node, "_rowid_");
        return Field(table, PhysicalLocatorKind.SqliteUnqualified, "_rowid_", SqlTypes.Int64);
    }

    /// <summary>Reads a declared PostgreSQL oid column as an unsigned identifier widened to Int64.</summary>
    public static Field<long> PostgresOid(Table table)
    {
        if (!table.Node.DeclaredColumns.Any(column => column.Name.Segments is ["oid"] &&
            column.Type.Id.Value == "postgresql.oid" && column.Type.ClrType == typeof(uint)))
            throw new KordaOrmException("KORM-QUERY-002", "Postgres.Oid", "Declare a physical oid column with the PostgreSQL oid descriptor.");
        return Field(table, PhysicalLocatorKind.PostgresOid, "oid", SqlTypes.Int64);
    }

    /// <summary>Reads the underlying physical table of a qualified row locator.</summary>
    public static Table GetRowIdTable<T>(this Field<T> value) => value.Node is PhysicalLocatorNode
        { Locator: PhysicalLocatorKind.SqliteQualified or PhysicalLocatorKind.PostgresTid } locator
        ? new Table(locator.Table) : throw SqlSemanticBuilder.TypeMismatch("QualifiedRowid.Table");

    /// <summary>Rebinds a qualified SQLite locator to another proven physical table.</summary>
    public static Field<long> WithRowIdTable(this Field<long> value, Table replacement) =>
        value.Node is PhysicalLocatorNode { Locator: PhysicalLocatorKind.SqliteQualified }
            ? replacement.RowId(value.Type) : throw SqlSemanticBuilder.TypeMismatch("QualifiedRowid.Table");

    /// <summary>Rebinds a PostgreSQL tuple identifier with its original result mapping.</summary>
    public static Field<T> WithPostgresRowIdTable<T>(this Field<T> value, Table replacement) =>
        value.Node is PhysicalLocatorNode { Locator: PhysicalLocatorKind.PostgresTid } locator
            ? Tuple(replacement, value.Type, locator.Column.ConversionId) : throw SqlSemanticBuilder.TypeMismatch("QualifiedRowid.Table");

    internal static void RequireSqlite(TableNode table, string name)
    {
        if (table.SqliteRowIdTable != true || table.DeclaredColumns.IsEmpty ||
            table.DeclaredColumns.Any(column => string.Equals(column.Name.Segments[0], name, StringComparison.OrdinalIgnoreCase)))
            throw new KordaOrmException("KORM-QUERY-002", "SQLite.RowId", "A complete rowid-table declaration without a shadowing column is required.");
    }

    private static Field<T> Field<T>(Table table, PhysicalLocatorKind kind, string name, SqlType<T> type, string? conversion = null)
    {
        var column = new ColumnNode(table.Id, new SqlName([name]), type.Descriptor, conversion);
        return new(type, new PhysicalLocatorNode(kind, table.Node, column), table.Captured, null, table,
            table.Node.Alias is { } alias ? new SqlName([alias]) : table.Node.Name);
    }
}
