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
        return new(key.Node with { SourceRelation = columns[0].Relation, ColumnTypes = [.. columns.Select(column => column.Type)] },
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
}
