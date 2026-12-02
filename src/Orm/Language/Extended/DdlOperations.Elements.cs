using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

/// <summary>Privileges accepted by the SQL GRANT and REVOKE builders.</summary>
public enum SqlPrivilege
{
    /// <summary>Select.</summary>
    Select,
    /// <summary>Insert.</summary>
    Insert,
    /// <summary>Update.</summary>
    Update,
    /// <summary>Delete.</summary>
    Delete,
    /// <summary>References.</summary>
    References,
    /// <summary>Usage.</summary>
    Usage,
    /// <summary>Execute.</summary>
    Execute,
    /// <summary>All.</summary>
    All
}

/// <summary>Referential action of a declared foreign key.</summary>
public enum ReferentialAction
{
    /// <summary>NoAction.</summary>
    NoAction,
    /// <summary>Restrict.</summary>
    Restrict,
    /// <summary>Cascade.</summary>
    Cascade,
    /// <summary>SetNull.</summary>
    SetNull,
    /// <summary>SetDefault.</summary>
    SetDefault
}

/// <summary>One typed element in an ordered table declaration.</summary>
public abstract class SqlTableElement
{
    internal abstract TableElement Definition { get; }
    internal abstract ParameterValues Captured { get; }
    internal SqlTableElement() { }
}

/// <summary>A declared column with a closed SQL descriptor and structural definition.</summary>
public sealed class SqlColumnDefinition : SqlTableElement
{
    /// <summary>The unqualified declared column name.</summary>
    public SqlName Name => Column.Name;
    /// <summary>The SQL descriptor of the declared column.</summary>
    public SqlTypeDescriptor DataType => Column.Type;
    /// <summary>The original relation-bound column when the declaration came from a typed field.</summary>
    public SqlFieldOperand? SourceField => Column.SourceField is { } declaration ? new(declaration, ParameterValues.Empty) : null;

    internal override TableElement Definition => new TableColumnElement(Column);
    internal DdlColumn Column { get; }
    internal override ParameterValues Captured { get; }
    internal object? Generator { get; }
    internal SqlColumnDefinition(DdlColumn column, ParameterValues captured, object? generator = null) =>
        (Column, Captured, Generator) = (column, captured, generator);
    internal SqlColumnDefinition Derive(DdlColumn column) => new(column, Captured, Generator);
}

/// <summary>An immutable, named or unnamed SQL constraint.</summary>
public sealed class SqlConstraint : SqlTableElement
{
    internal override TableElement Definition => new TableConstraintElement(Node);
    internal DdlConstraint Node { get; }
    internal override ParameterValues Captured { get; }
    internal SqlConstraint(DdlConstraint node, ParameterValues captured) => (Node, Captured) = (node, captured);
}

/// <summary>A named user or role in a SQL privilege statement.</summary>
public sealed class SqlPrincipal
{
    /// <summary>The declared SQL name of the role or user.</summary>
    public SqlName Name { get; }
    /// <summary>Indicates that this declaration explicitly identifies a role.</summary>
    public bool IsRole => Kind == DdlPrincipalKind.Role;
    internal DdlPrincipalKind Kind { get; }
    internal SqlPrincipal(SqlName name, DdlPrincipalKind kind) => (Name, Kind) = (name ?? throw new ArgumentNullException(nameof(name)), kind);
}

public static partial class Sql
{
    /// <summary>Declares a column with its exact SQL type and nullability.</summary>
    public static SqlColumnDefinition Column<T>(SqlName name, SqlType<T> type) => DeclareColumn(name, type.Descriptor);

    internal static SqlColumnDefinition DeclareColumn(SqlName name, SqlTypeDescriptor type) =>
        new(new(DdlOperations.One(name), type, null, DdlIdentity.Default, DdlGeneration.Default, null), ParameterValues.Empty);

    /// <summary>Declares a column with a typed default expression.</summary>
    public static SqlColumnDefinition Column<T>(SqlName name, SqlType<T> type, Field<T> defaultValue) =>
        Column(name, type).Default(defaultValue);

    /// <summary>Declares an ordered primary key.</summary>
    public static SqlConstraint PrimaryKey(params SqlName[] columns) => DdlOperations.Key(DdlConstraintKind.PrimaryKey, columns);

    /// <summary>Declares an ordered unique key.</summary>
    public static SqlConstraint Unique(params SqlName[] columns) => DdlOperations.Key(DdlConstraintKind.Unique, columns);

    /// <summary>Declares the referencing columns of a foreign key.</summary>
    public static SqlConstraint ForeignKey(params SqlName[] columns) => DdlOperations.Key(DdlConstraintKind.ForeignKey, columns);

    /// <summary>Declares a CHECK predicate.</summary>
    public static SqlConstraint Check(Condition condition) => new(new(null, DdlConstraintKind.Check, [], condition.Node,
        null, [], DdlReferenceAction.Default, DdlReferenceAction.Default), condition.Captured);

    /// <summary>Names a key or check constraint.</summary>
    public static SqlConstraint Constraint(SqlName name, SqlConstraint constraint) =>
        new(constraint.Node with { Name = DdlOperations.One(name) }, constraint.Captured);

    /// <summary>Identifies a database user.</summary>
    public static SqlPrincipal User(SqlName name) => new(name, DdlPrincipalKind.User);

    /// <summary>Identifies a database role.</summary>
    public static SqlPrincipal Role(SqlName name) => new(name, DdlPrincipalKind.Role);
}

public static partial class DdlOperations
{
    internal static SqlName One(SqlName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Require(name.Segments.Length == 1, "An unqualified identifier is required.");
        return name;
    }

    internal static SqlConstraint Key(DdlConstraintKind kind, SqlName[] columns)
    {
        var names = Names(columns);
        Require(!names.IsEmpty, "A key requires columns.");
        DistinctNames(names);
        return new(new(null, kind, names, null, null, [], DdlReferenceAction.Default, DdlReferenceAction.Default), ParameterValues.Empty);
    }

    private static void CheckColumnGenerator(SqlColumnDefinition column) =>
        Require(column.Column.Identity == DdlIdentity.Default && column.Column.GeneratedExpression is null && column.Column.Default is null,
            "A default, identity or generated expression already exists.");

    /// <summary>Sets an exact-typed column default.</summary>
    public static SqlColumnDefinition Default<T>(this SqlColumnDefinition column, Field<T> value)
    {
        CheckColumnGenerator(column);
        Require(column.Column.Type == value.TypeDescriptor, "The column default has an incompatible SQL type.");
        return new(column.Column with { Default = value.Node }, ParameterValues.MergeCaptured(column.Captured, value.Captured));
    }

    /// <summary>Declares an always-generated identity column.</summary>
    public static SqlColumnDefinition GeneratedAlwaysAsIdentity(this SqlColumnDefinition column) => Identity(column, DdlIdentity.Always);

    /// <summary>Declares an identity column that permits explicit values.</summary>
    public static SqlColumnDefinition GeneratedByDefaultAsIdentity(this SqlColumnDefinition column) => Identity(column, DdlIdentity.ByDefault);

    private static SqlColumnDefinition Identity(SqlColumnDefinition column, DdlIdentity identity)
    {
        CheckColumnGenerator(column);
        return new(column.Column with { Identity = identity }, column.Captured);
    }

    /// <summary>Stores a generated column expression.</summary>
    public static SqlColumnDefinition GeneratedStored<T>(this SqlColumnDefinition column, Field<T> expression) =>
        Generated(column, expression, DdlGeneration.Stored);

    /// <summary>Declares a virtual generated column expression.</summary>
    public static SqlColumnDefinition GeneratedVirtual<T>(this SqlColumnDefinition column, Field<T> expression) =>
        Generated(column, expression, DdlGeneration.Virtual);

    private static SqlColumnDefinition Generated<T>(SqlColumnDefinition column, Field<T> expression, DdlGeneration generation)
    {
        CheckColumnGenerator(column);
        Require(column.Column.Type == expression.TypeDescriptor, "The generated result has an incompatible SQL type.");
        return new(column.Column with { Generation = generation, GeneratedExpression = expression.Node, ReadOnly = true },
            ParameterValues.MergeCaptured(column.Captured, expression.Captured));
    }

    /// <summary>Sets a foreign key's ordered reference target.</summary>
    public static SqlConstraint References(this SqlConstraint key, SqlName table, params SqlName[] columns)
    {
        ArgumentNullException.ThrowIfNull(table);
        var names = Names(columns);
        if (names.IsEmpty) return key.References(table);
        DistinctNames(names);
        Require(key.Node.Kind == DdlConstraintKind.ForeignKey && key.Node.ReferencedTable is null &&
            names.Length == key.Node.Columns.Length, "Invalid foreign key target or reference degree.");
        return new(key.Node with { ReferencedTable = table, ReferencedColumns = names }, key.Captured);
    }

    /// <summary>Sets the foreign key's update action.</summary>
    public static SqlConstraint OnUpdate(this SqlConstraint key, ReferentialAction action) => Referential(key, action, true);

    /// <summary>Sets the foreign key's delete action.</summary>
    public static SqlConstraint OnDelete(this SqlConstraint key, ReferentialAction action) => Referential(key, action, false);

    private static SqlConstraint Referential(SqlConstraint key, ReferentialAction action, bool update)
    {
        Require(key.Node.Kind == DdlConstraintKind.ForeignKey && key.Node.ReferencedTable is not null && Enum.IsDefined(action),
            "A referential action needs a complete foreign key.");
        var value = action switch
        {
            ReferentialAction.NoAction => DdlReferenceAction.NoAction, ReferentialAction.Restrict => DdlReferenceAction.Restrict,
            ReferentialAction.Cascade => DdlReferenceAction.Cascade, ReferentialAction.SetNull => DdlReferenceAction.SetNull,
            ReferentialAction.SetDefault => DdlReferenceAction.SetDefault, _ => throw Invalid("Unknown referential action.")
        };
        Require((update ? key.Node.OnUpdate : key.Node.OnDelete) == DdlReferenceAction.Default, "Referential action already set.");
        return new(update ? key.Node with { OnUpdate = value } : key.Node with { OnDelete = value }, key.Captured);
    }

    /// <summary>Sets constraint enforcement.</summary>
    public static SqlConstraint Enforced(this SqlConstraint constraint, bool enforce = true)
    {
        Require(constraint.Node.Enforced is null, "Constraint enforcement was already set.");
        return new(constraint.Node with { Enforced = enforce }, constraint.Captured);
    }

    /// <summary>Sets the SQL deferrability and initial timing of a constraint.</summary>
    public static SqlConstraint Deferrable(this SqlConstraint constraint, bool initiallyDeferred = false)
    {
        Require(constraint.Node.Deferrable is null, "Deferrability was already set.");
        return new(constraint.Node with { Deferrable = true, Timing = initiallyDeferred ? DdlTiming.InitiallyDeferred : DdlTiming.InitiallyImmediate },
            constraint.Captured);
    }

    private static void CompletedConstraint(SqlConstraint constraint)
    {
        ArgumentNullException.ThrowIfNull(constraint);
        Require(constraint.Node.Kind != DdlConstraintKind.ForeignKey || constraint.Node.ReferencedTable is not null,
            "FOREIGN KEY requires REFERENCES.");
    }

    /// <summary>Appends a typed column to CREATE TABLE.</summary>
    public static DdlBuilder<D.Create, D.Table> Column<T>(this DdlBuilder<D.Create, D.Table> b, SqlName name, SqlType<T> type) =>
        b.Columns(Sql.Column(name, type));

    /// <summary>Appends a typed column with its options and captured defaults.</summary>
    public static DdlBuilder<D.Create, D.Table> Column(this DdlBuilder<D.Create, D.Table> b, SqlColumnDefinition column) =>
        b.Columns(column);

    /// <summary>Appends typed columns in declaration order.</summary>
    public static DdlBuilder<D.Create, D.Table> Columns(this DdlBuilder<D.Create, D.Table> b, params SqlColumnDefinition[] columns)
    {
        var table = State<DefineTable>(b.Node);
        var captures = b.Captured;
        var elements = table.Elements.ToBuilder();
        foreach (var c in columns)
        {
            elements.Add(new TableColumnElement(c.Column));
            captures = ParameterValues.MergeCaptured(captures, c.Captured);
        }
        return new(b.Node with { Actions = [table with { Elements = elements.ToImmutable() }] }, captures, sourceDeclaration: b.SourceDeclaration);
    }

    /// <summary>Appends output names to a CREATE TABLE AS declaration.</summary>
    public static DdlBuilder<D.Create, D.Table> Columns(this DdlBuilder<D.Create, D.Table> b, params SqlName[] columns)
    {
        var table = State<DefineTable>(b.Node);
        return With(b, table with { Elements = table.Elements.AddRange(Names(columns).Select(n => new TableOutputName(n))) });
    }

    /// <summary>Appends constraints in declaration order.</summary>
    public static DdlBuilder<D.Create, D.Table> Constraints(this DdlBuilder<D.Create, D.Table> b, params SqlConstraint[] constraints)
    {
        var table = State<DefineTable>(b.Node);
        var captures = b.Captured;
        var elements = table.Elements.ToBuilder();
        foreach (var c in constraints)
        {
            CompletedConstraint(c);
            elements.Add(new TableConstraintElement(c.Node));
            captures = ParameterValues.MergeCaptured(captures, c.Captured);
        }
        return new(b.Node with { Actions = [table with { Elements = elements.ToImmutable() }] }, captures, sourceDeclaration: b.SourceDeclaration);
    }

    /// <summary>Appends one constraint.</summary>
    public static DdlBuilder<D.Create, D.Table> Constraint(this DdlBuilder<D.Create, D.Table> b, SqlConstraint constraint) => b.Constraints(constraint);

    /// <summary>Appends a primary key constraint.</summary>
    public static DdlBuilder<D.Create, D.Table> PrimaryKey(this DdlBuilder<D.Create, D.Table> b, params SqlName[] columns) => b.Constraint(Sql.PrimaryKey(columns));

    /// <summary>Appends a unique-key constraint.</summary>
    public static DdlBuilder<D.Create, D.Table> Unique(this DdlBuilder<D.Create, D.Table> b, params SqlName[] columns) => b.Constraint(Sql.Unique(columns));

    /// <summary>Appends a check constraint.</summary>
    public static DdlBuilder<D.Create, D.Table> Check(this DdlBuilder<D.Create, D.Table> b, Condition condition) => b.Constraint(Sql.Check(condition));
}
