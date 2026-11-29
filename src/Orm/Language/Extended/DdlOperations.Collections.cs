using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

// Named and variable-degree DDL grammar from jOOQ 3.21.10 ConstraintTypeStep,
// ConstraintForeignKeyReferencesStepN, AlterTableStep and the Grant/Revoke DSL.
public static partial class Sql
{
    /// <summary>Declares a primary key using unqualified column names.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint PrimaryKey(params string[] columns) =>
        PrimaryKey(DdlOperations.UnqualifiedNames(columns));

    /// <summary>Declares a primary key from columns of one table.</summary>
    public static SqlConstraint PrimaryKey(IEnumerable<IField> columns) =>
        DdlOperations.ColumnKey(DdlConstraintKind.PrimaryKey, columns);

    /// <summary>Declares an ordered primary key from typed fields.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint PrimaryKey(params IField[] columns) => PrimaryKey((IEnumerable<IField>)columns);

    /// <summary>Declares a unique key using unqualified column names.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint Unique(params string[] columns) => Unique(DdlOperations.UnqualifiedNames(columns));

    /// <summary>Declares a unique key from columns of one table.</summary>
    public static SqlConstraint Unique(IEnumerable<IField> columns) =>
        DdlOperations.ColumnKey(DdlConstraintKind.Unique, columns);

    /// <summary>Declares an ordered unique key from typed fields.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint Unique(params IField[] columns) => Unique((IEnumerable<IField>)columns);

    /// <summary>Declares a foreign key using unqualified column names.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint ForeignKey(params string[] columns) => ForeignKey(DdlOperations.UnqualifiedNames(columns));

    /// <summary>Declares a variable-degree field-list foreign key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint ForeignKey(params IField[] columns) => ForeignKey((IEnumerable<IField>)columns);

    /// <summary>Grants the privileges in original collection order.</summary>
    public static DdlBuilder<D.Grant, D.PrivilegeTarget> Grant(IEnumerable<SqlPrivilege> privileges) => Grant(privileges.ToArray());

    /// <summary>Revokes the privileges in original collection order.</summary>
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> Revoke(IEnumerable<SqlPrivilege> privileges) => Revoke(privileges.ToArray());

    /// <summary>Revokes the grant option for the supplied privileges.</summary>
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> RevokeGrantOptionFor(IEnumerable<SqlPrivilege> privileges) =>
        RevokeGrantOptionFor(privileges.ToArray());
    private static DdlBuilder<D.Truncate, D.Table> TruncateDeclared(IEnumerable<Table> tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var ordered = tables.ToArray();
        return Truncate(ordered.Select(DdlOperations.TableName).ToArray()).WithTable(ordered);
    }

    /// <summary>Truncates the supplied tables in their original order.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Truncate, D.Table> Truncate(params string[] tables) =>
        Truncate(DdlOperations.UnqualifiedNames(tables));

    /// <summary>Truncates the supplied tables in their original order.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Truncate, D.Table> Truncate(params Table[] tables) =>
        TruncateDeclared(tables);

    /// <summary>Freezes an enumerated set of table targets once.</summary>
    public static DdlBuilder<D.Truncate, D.Table> Truncate(IEnumerable<Table> tables) =>
        TruncateDeclared(tables);

    /// <summary>Truncates the supplied tables in their original order.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Truncate, D.Table> TruncateTable(params string[] tables) =>
        Truncate(DdlOperations.UnqualifiedNames(tables));

    /// <summary>Truncates the supplied tables in their original order.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Truncate, D.Table> TruncateTable(params Table[] tables) =>
        TruncateDeclared(tables);

    /// <summary>Freezes an enumerated set of table targets once.</summary>
    public static DdlBuilder<D.Truncate, D.Table> TruncateTable(IEnumerable<Table> tables) =>
        TruncateDeclared(tables);

    /// <summary>Truncates ordered qualified table names.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Truncate, D.Table> TruncateTable(params SqlName[] tables) =>
        Truncate(tables);

    /// <summary>Drops the named types as one statement.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Drop, D.Type> DropType(params SqlName[] types) =>
        DdlOperations.DropTypeList(types, DdlExistence.Default);

    /// <summary>Drops the named types as one statement.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Drop, D.Type> DropType(params string[] types) =>
        DdlOperations.DropTypeList(DdlOperations.UnqualifiedNames(types), DdlExistence.Default);

    /// <summary>Drops the named types as one statement.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Drop, D.Type> DropTypeIfExists(params SqlName[] types) =>
        DdlOperations.DropTypeList(types, DdlExistence.IfExists);

    /// <summary>Drops the named types as one statement.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Drop, D.Type> DropTypeIfExists(params string[] types) =>
        DdlOperations.DropTypeList(DdlOperations.UnqualifiedNames(types), DdlExistence.IfExists);

}

public static partial class DdlOperations
{
    internal static SqlName[] UnqualifiedNames(IEnumerable<string> names) =>
        names.Select(name => new SqlName([name])).ToArray();

    internal static SqlConstraint ColumnKey(DdlConstraintKind kind, IEnumerable<IField> fields)
    {
        var columns = fields.Select(ColumnNodeOf).ToImmutableArray();
        Require(!columns.IsEmpty && columns.All(column => column.Relation == columns[0].Relation),
            "A key requires columns from one table.");
        var key = Key(kind, columns.Select(column => column.Name).ToArray());
        return new(key.Node with { SourceRelation = columns[0].Relation, SourceFields = [.. columns], ColumnTypes = [.. columns.Select(column => column.Type)] },
            ParameterValues.Empty);
    }

    /// <summary>References an unqualified table and its implicit primary key.</summary>
    public static SqlConstraint References(this SqlConstraint key, string table) => key.References(new SqlName([table]));

    /// <summary>References an unqualified table and the listed unqualified columns.</summary>
    public static SqlConstraint References(this SqlConstraint key, string table, params string[] columns) =>
        key.References(new SqlName([table]), UnqualifiedNames(columns));

    /// <summary>References a table and the ordered, enumerated column names.</summary>
    public static SqlConstraint References(this SqlConstraint key, SqlName table, IEnumerable<SqlName> columns) =>
        key.References(table, columns.ToArray());

    /// <summary>References an unqualified table and its enumerated columns.</summary>
    public static SqlConstraint References(this SqlConstraint key, string table, IEnumerable<string> columns) =>
        key.References(new SqlName([table]), UnqualifiedNames(columns));

    /// <summary>References a physical table and a variable-degree list of declared fields.</summary>
    public static SqlConstraint References(this SqlConstraint key, Table table, params IField[] columns) =>
        key.References(table, (IEnumerable<IField>)columns);

    /// <summary>References the named target of a typed key in source-column order.</summary>
    public static SqlConstraint References<TRow>(this SqlForeignKey<TRow> key, string table, params string[] columns) =>
        key.References(new SqlName([table]), UnqualifiedNames(columns));

    /// <summary>Declares the ordered columns of this named key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint PrimaryKey(this SqlConstraintName name, params string[] columns) =>
        BindConstraintName(name, Sql.PrimaryKey(columns));

    /// <summary>Declares the ordered columns of this named key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint PrimaryKey(this SqlConstraintName name, IEnumerable<IField> columns) =>
        BindConstraintName(name, Sql.PrimaryKey(columns));

    /// <summary>Declares the ordered columns of this named key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint PrimaryKey(this SqlConstraintName name, params IField[] columns) =>
        BindConstraintName(name, Sql.PrimaryKey((IEnumerable<IField>)columns));

    /// <summary>Declares the ordered columns of this named key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint Unique(this SqlConstraintName name, params string[] columns) =>
        BindConstraintName(name, Sql.Unique(columns));

    /// <summary>Declares the ordered columns of this named key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint Unique(this SqlConstraintName name, IEnumerable<IField> columns) =>
        BindConstraintName(name, Sql.Unique(columns));

    /// <summary>Declares the ordered columns of this named key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint Unique(this SqlConstraintName name, params IField[] columns) =>
        BindConstraintName(name, Sql.Unique((IEnumerable<IField>)columns));

    /// <summary>Declares the ordered columns of this named key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint ForeignKey(this SqlConstraintName name, params string[] columns) =>
        BindConstraintName(name, Sql.ForeignKey(columns));

    /// <summary>Declares the ordered columns of this named key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static SqlConstraint ForeignKey(this SqlConstraintName name, params IField[] columns) =>
        BindConstraintName(name, Sql.ForeignKey((IEnumerable<IField>)columns));

    private static SqlConstraint BindConstraintName(SqlConstraintName name, SqlConstraint constraint) =>
        name.Name is null ? constraint : Sql.Constraint(name.Name, constraint);

    internal static DdlBuilder<D.Drop, D.Type> DropTypeList(SqlName[] types, DdlExistence existence)
    {
        var names = Names(types, simple: false);
        Require(!names.IsEmpty, "DROP TYPE requires a nonempty list.");
        var action = new DropObject(null, DdlDependencyMode.Default, DdlTableScope.Persistent) { AdditionalTypes = names.RemoveAt(0) };
        return Initial<D.Drop, D.Type>(DdlVerb.Drop, DdlObject.Type, names[0], existence, [action]);
    }

    private static SqlColumnDefinition DeclaredColumn(IField field)
    {
        var column = ColumnNodeOf(field);
        return new(new(column.Name, column.Type, null, DdlIdentity.Default, DdlGeneration.Default, null) { SourceField = column }, ParameterValues.Empty);
    }

    /// <summary>Adds the supplied constraints in declaration order.</summary>
    public static DdlBuilder<D.Create, D.Table> Constraints(this DdlBuilder<D.Create, D.Table> b, IEnumerable<SqlConstraint> constraints) =>
        b.Constraints(constraints.ToArray());

    /// <summary>Adds the supplied constraints in declaration order.</summary>
    public static DdlBuilder<D.Create, D.Domain> Constraints(this DdlBuilder<D.Create, D.Domain> b, IEnumerable<SqlConstraint> constraints) =>
        b.Constraints(constraints.ToArray());

    /// <summary>Declares the named field with an explicit SQL descriptor.</summary>
    public static DdlBuilder<D.Create, D.Table> Column<T>(this DdlBuilder<D.Create, D.Table> b, Field<T> field, SqlType<T> type) =>
        b.Column(ColumnNodeOf(field).Name, type);

    /// <summary>Declares the named field with an explicit SQL descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> Add<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> field, SqlType<T> type) =>
        b.AddColumn(ColumnNodeOf(field).Name, type);

    /// <summary>Uses the field name and its complete declared SQL descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> Add(this DdlBuilder<D.Alter, D.Table> b, IField field) =>
        b.AddColumn(DeclaredColumn(field));

    /// <summary>Adds a column with an explicit SQL descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> Add<T>(this DdlBuilder<D.Alter, D.Table> b, SqlName name, SqlType<T> type) =>
        b.AddColumn(name, type);

    /// <summary>Declares the named field with an explicit SQL descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddColumn<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> field, SqlType<T> type) =>
        b.AddColumn(ColumnNodeOf(field).Name, type);

    /// <summary>Uses the field name and its complete declared SQL descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddColumn(this DdlBuilder<D.Alter, D.Table> b, IField field) =>
        b.AddColumn(DeclaredColumn(field));

    /// <summary>Declares the named field with an explicit SQL descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddIfNotExists<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> field, SqlType<T> type) =>
        b.AddColumnIfNotExists(ColumnNodeOf(field).Name, type);

    /// <summary>Uses the field name and its complete declared SQL descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddIfNotExists(this DdlBuilder<D.Alter, D.Table> b, IField field) =>
        b.AddColumnIfNotExists(DeclaredColumn(field));

    /// <summary>Adds a column with an explicit SQL descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddIfNotExists<T>(this DdlBuilder<D.Alter, D.Table> b, SqlName name, SqlType<T> type) =>
        b.AddColumnIfNotExists(name, type);

    /// <summary>Declares the named field with an explicit SQL descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddColumnIfNotExists<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> field, SqlType<T> type) =>
        b.AddColumnIfNotExists(ColumnNodeOf(field).Name, type);

    /// <summary>Uses the field name and its complete declared SQL descriptor.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddColumnIfNotExists(this DdlBuilder<D.Alter, D.Table> b, IField field) =>
        b.AddColumnIfNotExists(DeclaredColumn(field));

    /// <summary>Applies the supplied structural comment text.</summary>
    public static DdlBuilder<D.Alter, D.Table> Comment(this DdlBuilder<D.Alter, D.Table> b, SqlComment comment) =>
        b.Comment(comment.Text);

    /// <summary>Applies the supplied structural comment text.</summary>
    public static DdlBuilder<D.Alter, D.View> Comment(this DdlBuilder<D.Alter, D.View> b, SqlComment comment) =>
        b.Comment(comment.Text);

    /// <summary>Applies the supplied structural comment text.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> Comment(this DdlBuilder<D.Alter, D.MaterializedView> b, SqlComment comment) =>
        b.Comment(comment.Text);

    /// <summary>Drops these columns as an ordered multi-action ALTER.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Drop(this DdlBuilder<D.Alter, D.Table> b, params string[] columns) =>
        b.DropColumns(UnqualifiedNames(columns));

    /// <summary>Drops these columns as an ordered multi-action ALTER.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Drop(this DdlBuilder<D.Alter, D.Table> b, params IField[] columns) =>
        b.DropColumns(columns.Select(field => ColumnNodeOf(field).Name).ToArray());

    /// <summary>Drops the enumerated columns in their supplied order.</summary>
    public static DdlBuilder<D.Alter, D.Table> Drop(this DdlBuilder<D.Alter, D.Table> b, IEnumerable<IField> columns) =>
        b.DropColumns(columns.Select(field => ColumnNodeOf(field).Name).ToArray());

    /// <summary>Drops these columns as an ordered multi-action ALTER.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropColumns(this DdlBuilder<D.Alter, D.Table> b, params string[] columns) =>
        b.DropColumns(UnqualifiedNames(columns));

    /// <summary>Drops these columns as an ordered multi-action ALTER.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropColumns(this DdlBuilder<D.Alter, D.Table> b, params IField[] columns) =>
        b.DropColumns(columns.Select(field => ColumnNodeOf(field).Name).ToArray());

    /// <summary>Drops the enumerated columns in their supplied order.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropColumns(this DdlBuilder<D.Alter, D.Table> b, IEnumerable<IField> columns) =>
        b.DropColumns(columns.Select(field => ColumnNodeOf(field).Name).ToArray());

    /// <summary>Drops ordered column identifiers as an explicit action list.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Drop(this DdlBuilder<D.Alter, D.Table> b, params SqlName[] columns) =>
        b.DropColumns(columns);

    /// <summary>Adds an ordered set of columns to the table key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.Table> PrimaryKey(this DdlBuilder<D.Create, D.Table> b, params string[] columns) =>
        b.Constraint(Sql.PrimaryKey(columns));

    /// <summary>Adds an ordered set of columns to the table key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.Table> PrimaryKey(this DdlBuilder<D.Create, D.Table> b, params IField[] columns) =>
        b.Constraint(Sql.PrimaryKey(columns));

    /// <summary>Adds an ordered set of columns to the table key.</summary>
    public static DdlBuilder<D.Create, D.Table> PrimaryKey(this DdlBuilder<D.Create, D.Table> b, IEnumerable<IField> columns) =>
        b.Constraint(Sql.PrimaryKey(columns));

    /// <summary>Adds an ordered set of columns to the table key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.Table> Unique(this DdlBuilder<D.Create, D.Table> b, params string[] columns) =>
        b.Constraint(Sql.Unique(columns));

    /// <summary>Adds an ordered set of columns to the table key.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.Table> Unique(this DdlBuilder<D.Create, D.Table> b, params IField[] columns) =>
        b.Constraint(Sql.Unique(columns));

    /// <summary>Adds an ordered set of columns to the table key.</summary>
    public static DdlBuilder<D.Create, D.Table> Unique(this DdlBuilder<D.Create, D.Table> b, IEnumerable<IField> columns) =>
        b.Constraint(Sql.Unique(columns));

    /// <summary>Appends the table columns in source order.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.Table> Columns(this DdlBuilder<D.Create, D.Table> b, params IField[] columns) =>
        b.Columns(columns.Select(DeclaredColumn).ToArray());

    /// <summary>Appends the table columns in source order.</summary>
    public static DdlBuilder<D.Create, D.Table> Columns(this DdlBuilder<D.Create, D.Table> b, IEnumerable<IField> columns) =>
        b.Columns(columns.Select(DeclaredColumn).ToArray());

    /// <summary>Appends the table columns in source order.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.Table> Columns(this DdlBuilder<D.Create, D.Table> b, params string[] columns) =>
        b.Columns(UnqualifiedNames(columns));

    /// <summary>Defines a composite type from its ordered field descriptors.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.Type> As(this DdlBuilder<D.Create, D.Type> b, params IField[] fields) =>
        b.As(fields.Select(DeclaredColumn).ToArray());

    /// <summary>Defines a composite type from its ordered field descriptors.</summary>
    public static DdlBuilder<D.Create, D.Type> As(this DdlBuilder<D.Create, D.Type> b, IEnumerable<IField> fields) =>
        b.As(fields.Select(DeclaredColumn).ToArray());

    /// <summary>Defines ordered enum labels from a typed expression array.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.Type> AsEnum(this DdlBuilder<D.Create, D.Type> b, params Field<string>[] labels) =>
        b.AsEnum((IEnumerable<Field<string>>)labels);

    /// <summary>Appends the enumerated table elements in source order.</summary>
    public static DdlBuilder<D.Create, D.Table> TableElements(this DdlBuilder<D.Create, D.Table> b, IEnumerable<SqlTableElement> elements) =>
        b.TableElements(elements.ToArray());

    /// <summary>Sets the index target and enumerated keys atomically.</summary>
    public static DdlBuilder<D.Create, D.Index> On(this DdlBuilder<D.Create, D.Index> b, SqlName table, IEnumerable<SqlName> keys) =>
        b.On(table, keys.ToArray());

    /// <summary>Sets the index target and enumerated keys atomically.</summary>
    public static DdlBuilder<D.Create, D.Index> On(this DdlBuilder<D.Create, D.Index> b, string table, IEnumerable<string> keys) =>
        b.On(table, keys.ToArray());

    /// <summary>Sets the index target and enumerated keys atomically.</summary>
    public static DdlBuilder<D.Create, D.Index> On(this DdlBuilder<D.Create, D.Index> b, Table table, IEnumerable<SortField> keys) =>
        b.On(table, keys.ToArray());

    /// <summary>Includes the enumerated fields belonging to the index target.</summary>
    public static DdlBuilder<D.Create, D.Index> Include(this DdlBuilder<D.Create, D.Index> b, IEnumerable<IField> columns) =>
        b.Include(columns.ToArray());

    /// <summary>Includes named columns using unqualified identifiers.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.Index> Include(this DdlBuilder<D.Create, D.Index> b, params string[] columns) =>
        b.Include(UnqualifiedNames(columns));

    /// <summary>Applies a typed SQL boolean condition to the index.</summary>
    public static DdlBuilder<D.Create, D.Index> Where(this DdlBuilder<D.Create, D.Index> b, Field<bool> condition) =>
        b.Where(new Condition(condition.Node, condition.Captured));

    /// <summary>Combines the supplied predicates with SQL AND in source order.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Create, D.Index> Where(this DdlBuilder<D.Create, D.Index> b, params Condition[] conditions) =>
        b.Where((IEnumerable<Condition>)conditions);

    /// <summary>Combines an ordered enumeration of predicates with SQL AND.</summary>
    public static DdlBuilder<D.Create, D.Index> Where(this DdlBuilder<D.Create, D.Index> b, IEnumerable<Condition> conditions)
    {
        using var it = conditions.GetEnumerator();
        if (!it.MoveNext()) return b.Where(Sql.True());
        var condition = it.Current;
        while (it.MoveNext()) condition = condition.And(it.Current);
        return b.Where(condition);
    }
}
