using D = Korda.Orm.Ddl;

namespace Korda.Orm;

// Identifier overloads in the pinned jOOQ 3.21.10 DDL step interfaces.

public static partial class DdlOperations
{
    internal static SqlName NamedConstraint(SqlConstraint constraint) =>
        constraint.Node.Name ?? throw Invalid("A named constraint is required in this DDL clause.");

    /// <summary>Declares that the constraint is not enforced.</summary>
    public static SqlConstraint NotEnforced(this SqlConstraint constraint) => constraint.Enforced(false);

    /// <summary>Applies After to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> After(this DdlBuilder<D.Alter, D.Table> b, IField other) =>
        b.After(DdlOperations.ColumnNodeOf(other).Name);

    /// <summary>Applies After to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> After(this DdlBuilder<D.Alter, D.Table> b, string other) =>
        b.After(new SqlName([other]));

    /// <summary>Applies Alter to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Alter(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint name) =>
        b.AlterConstraint(DdlOperations.NamedConstraint(name));

    /// <summary>Applies Alter to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Alter(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.Alter(new SqlName([name]));

    /// <summary>Applies AlterColumn to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> AlterColumn(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.AlterColumn(new SqlName([name]));

    /// <summary>Applies AlterColumnIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> AlterColumnIfExists(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.AlterColumnIfExists(new SqlName([name]));

    /// <summary>Applies AlterConstraint to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> AlterConstraint(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint name) =>
        b.AlterConstraint(DdlOperations.NamedConstraint(name));

    /// <summary>Applies AlterConstraint to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> AlterConstraint(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.AlterConstraint(new SqlName([name]));

    /// <summary>Applies AlterIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> AlterIfExists(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.AlterIfExists(new SqlName([name]));

    /// <summary>Applies Before to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Before(this DdlBuilder<D.Alter, D.Table> b, IField other) =>
        b.Before(DdlOperations.ColumnNodeOf(other).Name);

    /// <summary>Applies Before to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Before(this DdlBuilder<D.Alter, D.Table> b, string other) =>
        b.Before(new SqlName([other]));

    /// <summary>Applies Change to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Change(this DdlBuilder<D.Alter, D.Table> b, string oldName, string newName) =>
        b.Change(new SqlName([oldName]), new SqlName([newName]));

    /// <summary>Applies ChangeColumn to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> ChangeColumn(this DdlBuilder<D.Alter, D.Table> b, string oldName, string newName) =>
        b.ChangeColumn(new SqlName([oldName]), new SqlName([newName]));

    /// <summary>Applies ChangeColumnIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> ChangeColumnIfExists(this DdlBuilder<D.Alter, D.Table> b, string oldName, string newName) =>
        b.ChangeColumnIfExists(new SqlName([oldName]), new SqlName([newName]));

    /// <summary>Applies ChangeIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> ChangeIfExists(this DdlBuilder<D.Alter, D.Table> b, string oldName, string newName) =>
        b.ChangeIfExists(new SqlName([oldName]), new SqlName([newName]));

    /// <summary>Applies Drop to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Drop(this DdlBuilder<D.Alter, D.Table> b, IField name) =>
        b.Drop(DdlOperations.ColumnNodeOf(name).Name);

    /// <summary>Applies Drop to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Drop(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint name) =>
        b.DropConstraint(DdlOperations.NamedConstraint(name));

    /// <summary>Applies Drop to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Drop(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.Drop(new SqlName([name]));

    /// <summary>Applies DropColumn to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropColumn(this DdlBuilder<D.Alter, D.Table> b, IField name) =>
        b.DropColumn(DdlOperations.ColumnNodeOf(name).Name);

    /// <summary>Applies DropColumn to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropColumn(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.DropColumn(new SqlName([name]));

    /// <summary>Applies DropColumnIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropColumnIfExists(this DdlBuilder<D.Alter, D.Table> b, IField name) =>
        b.DropColumnIfExists(DdlOperations.ColumnNodeOf(name).Name);

    /// <summary>Applies DropColumnIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropColumnIfExists(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.DropColumnIfExists(new SqlName([name]));

    /// <summary>Applies DropConstraint to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Domain> DropConstraint(this DdlBuilder<D.Alter, D.Domain> b, SqlConstraint name) =>
        b.DropConstraint(DdlOperations.NamedConstraint(name)).WithDropConstraint(new SqlConstraintReference(name));

    /// <summary>Applies DropConstraint to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Domain> DropConstraint(this DdlBuilder<D.Alter, D.Domain> b, string name) =>
        b.DropConstraint(new SqlName([name]));

    /// <summary>Applies DropConstraint to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropConstraint(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint name) =>
        b.DropConstraint(DdlOperations.NamedConstraint(name));

    /// <summary>Applies DropConstraint to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropConstraint(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.DropConstraint(new SqlName([name]));

    /// <summary>Applies DropConstraintIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Domain> DropConstraintIfExists(this DdlBuilder<D.Alter, D.Domain> b, SqlConstraint name) =>
        b.DropConstraintIfExists(DdlOperations.NamedConstraint(name)).WithDropConstraint(new SqlConstraintReference(name));

    /// <summary>Applies DropConstraintIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Domain> DropConstraintIfExists(this DdlBuilder<D.Alter, D.Domain> b, string name) =>
        b.DropConstraintIfExists(new SqlName([name]));

    /// <summary>Applies DropConstraintIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropConstraintIfExists(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint name) =>
        b.DropConstraintIfExists(DdlOperations.NamedConstraint(name));

    /// <summary>Applies DropConstraintIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropConstraintIfExists(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.DropConstraintIfExists(new SqlName([name]));

    /// <summary>Applies DropForeignKey to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropForeignKey(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint name) =>
        b.DropForeignKey(DdlOperations.NamedConstraint(name));

    /// <summary>Applies DropForeignKey to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropForeignKey(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.DropForeignKey(new SqlName([name]));

    /// <summary>Applies DropIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropIfExists(this DdlBuilder<D.Alter, D.Table> b, IField name) =>
        b.DropIfExists(DdlOperations.ColumnNodeOf(name).Name);

    /// <summary>Applies DropIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropIfExists(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint name) =>
        b.DropConstraintIfExists(DdlOperations.NamedConstraint(name));

    /// <summary>Applies DropIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropIfExists(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.DropIfExists(new SqlName([name]));

    /// <summary>Applies DropPrimaryKey to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropPrimaryKey(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint name) =>
        b.DropPrimaryKey(DdlOperations.NamedConstraint(name));

    /// <summary>Applies DropPrimaryKey to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropPrimaryKey(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.DropPrimaryKey(new SqlName([name]));

    /// <summary>Applies DropUnique to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropUnique(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint name) =>
        b.DropUnique(DdlOperations.NamedConstraint(name));

    /// <summary>Applies DropUnique to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> DropUnique(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.DropUnique(new SqlName([name]));

    /// <summary>Applies On to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Index> On(this DdlBuilder<D.Alter, D.Index> b, Table table) {
        var result = b.On(DdlOperations.TableName(table));
        return new(result.Node with { IndexOwnerTable = table.Node }, result.Captured);
    }

    /// <summary>Applies On to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Index> On(this DdlBuilder<D.Alter, D.Index> b, string table) =>
        b.On(new SqlName([table]));

    /// <summary>Applies On to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Drop, D.Index> On(this DdlBuilder<D.Drop, D.Index> b, Table table) {
        var result = b.On(DdlOperations.TableName(table));
        return new(result.Node with { IndexOwnerTable = table.Node }, result.Captured);
    }

    /// <summary>Applies On to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Drop, D.Index> On(this DdlBuilder<D.Drop, D.Index> b, string table) =>
        b.On(new SqlName([table]));

    /// <summary>Applies On to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Grant, D.PrivilegeTarget> On(this DdlBuilder<D.Grant, D.PrivilegeTarget> b, string target) =>
        b.On(new SqlName([target]));

    /// <summary>Applies On to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> On(this DdlBuilder<D.Revoke, D.PrivilegeTarget> b, string target) =>
        b.On(new SqlName([target]));

    /// <summary>Applies RenameColumn to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> RenameColumn(this DdlBuilder<D.Alter, D.Table> b, IField name) =>
        b.RenameColumn(DdlOperations.ColumnNodeOf(name).Name);

    /// <summary>Applies RenameColumn to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> RenameColumn(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.RenameColumn(new SqlName([name]));

    /// <summary>Applies RenameColumnIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> RenameColumnIfExists(this DdlBuilder<D.Alter, D.Table> b, IField name) =>
        b.RenameColumnIfExists(DdlOperations.ColumnNodeOf(name).Name);

    /// <summary>Applies RenameColumnIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> RenameColumnIfExists(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.RenameColumnIfExists(new SqlName([name]));

    /// <summary>Applies RenameConstraint to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Domain> RenameConstraint(this DdlBuilder<D.Alter, D.Domain> b, SqlConstraint name) =>
        b.RenameConstraint(DdlOperations.NamedConstraint(name)).WithRenameConstraint(new SqlConstraintReference(name));

    /// <summary>Applies RenameConstraint to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Domain> RenameConstraint(this DdlBuilder<D.Alter, D.Domain> b, string name) =>
        b.RenameConstraint(new SqlName([name]));

    /// <summary>Applies RenameConstraint to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> RenameConstraint(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint name) =>
        b.RenameConstraint(DdlOperations.NamedConstraint(name));

    /// <summary>Applies RenameConstraint to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> RenameConstraint(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.RenameConstraint(new SqlName([name]));

    /// <summary>Applies RenameConstraintIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Domain> RenameConstraintIfExists(this DdlBuilder<D.Alter, D.Domain> b, SqlConstraint name) =>
        b.RenameConstraintIfExists(DdlOperations.NamedConstraint(name)).WithRenameConstraint(new SqlConstraintReference(name));

    /// <summary>Applies RenameConstraintIfExists to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Domain> RenameConstraintIfExists(this DdlBuilder<D.Alter, D.Domain> b, string name) =>
        b.RenameConstraintIfExists(new SqlName([name]));

    /// <summary>Applies RenameIndex to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> RenameIndex(this DdlBuilder<D.Alter, D.Table> b, SqlIndex name) =>
        b.RenameIndex(name.Name);

    /// <summary>Applies RenameIndex to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> RenameIndex(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.RenameIndex(new SqlName([name]));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Database> RenameTo(this DdlBuilder<D.Alter, D.Database> b, string name) =>
        b.RenameTo(new SqlName([name]));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Domain> RenameTo(this DdlBuilder<D.Alter, D.Domain> b, string name) =>
        b.RenameTo(new SqlName([name]));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Index> RenameTo(this DdlBuilder<D.Alter, D.Index> b, SqlIndex name) =>
        b.RenameTo(name.Name);

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Index> RenameTo(this DdlBuilder<D.Alter, D.Index> b, string name) =>
        b.RenameTo(new SqlName([name]));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.MaterializedView> RenameTo(this DdlBuilder<D.Alter, D.MaterializedView> b, Table name) =>
        b.RenameTo(DdlOperations.TableName(name));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.MaterializedView> RenameTo(this DdlBuilder<D.Alter, D.MaterializedView> b, string name) =>
        b.RenameTo(new SqlName([name]));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Schema> RenameTo(this DdlBuilder<D.Alter, D.Schema> b, string name) =>
        b.RenameTo(new SqlName([name]));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Sequence> RenameTo(this DdlBuilder<D.Alter, D.Sequence> b, string name) =>
        b.RenameTo(new SqlName([name]));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> RenameTo(this DdlBuilder<D.Alter, D.Table> b, Table name) =>
        b.RenameTo(DdlOperations.TableName(name));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> RenameTo(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.RenameTo(new SqlName([name]));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Type> RenameTo(this DdlBuilder<D.Alter, D.Type> b, string name) =>
        b.RenameTo(new SqlName([name]));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.View> RenameTo(this DdlBuilder<D.Alter, D.View> b, Table name) =>
        b.RenameTo(DdlOperations.TableName(name));

    /// <summary>Applies RenameTo to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.View> RenameTo(this DdlBuilder<D.Alter, D.View> b, string name) =>
        b.RenameTo(new SqlName([name]));

    /// <summary>Applies SetSchema to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Type> SetSchema(this DdlBuilder<D.Alter, D.Type> b, string schema) =>
        b.SetSchema(new SqlName([schema]));

    /// <summary>Applies To to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Domain> To(this DdlBuilder<D.Alter, D.Domain> b, SqlConstraint name) =>
        b.To(DdlOperations.NamedConstraint(name)).WithRenameConstraintTo(new SqlConstraintReference(name));

    /// <summary>Applies To to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Domain> To(this DdlBuilder<D.Alter, D.Domain> b, string name) =>
        b.To(new SqlName([name]));

    /// <summary>Applies To to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> To(this DdlBuilder<D.Alter, D.Table> b, IField name) =>
        b.To(DdlOperations.ColumnNodeOf(name).Name);

    /// <summary>Applies To to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> To(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint name) =>
        b.To(DdlOperations.NamedConstraint(name));

    /// <summary>Applies To to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> To(this DdlBuilder<D.Alter, D.Table> b, SqlIndex name) =>
        b.To(name.Name);

    /// <summary>Applies To to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> To(this DdlBuilder<D.Alter, D.Table> b, string name) =>
        b.To(new SqlName([name]));

}

public static partial class Sql
{
    /// <summary>Applies CommentOnColumn to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnColumn(string name) =>
        CommentOnColumn(new SqlName([name]));

    /// <summary>Applies CommentOnMaterializedView to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnMaterializedView(Table name) =>
        CommentOnMaterializedView(DdlOperations.TableName(name)).WithTable(name);

    /// <summary>Applies CommentOnMaterializedView to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnMaterializedView(string name) =>
        CommentOnMaterializedView(new SqlName([name]));

    /// <summary>Applies CommentOnTable to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnTable(Table name) =>
        CommentOnTable(DdlOperations.TableName(name)).WithTable(name);

    /// <summary>Applies CommentOnTable to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnTable(string name) =>
        CommentOnTable(new SqlName([name]));

    /// <summary>Applies CommentOnView to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnView(Table name) =>
        CommentOnView(DdlOperations.TableName(name)).WithTable(name);

    /// <summary>Applies CommentOnView to the supplied identifier.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnView(string name) =>
        CommentOnView(new SqlName([name]));

    /// <summary>Applies Role to the supplied identifier.</summary>
    public static SqlPrincipal Role(string name) =>
        Role(new SqlName([name]));

    /// <summary>Applies User to the supplied identifier.</summary>
    public static SqlPrincipal User(string name) =>
        User(new SqlName([name]));

}
