using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

public static partial class DdlOperations
{
    private static DdlBuilder<D.Alter, O> FinishRename<O>(DdlBuilder<D.Alter, O> b, SqlName name)
    {
        var p = State<PendingDdlSelection>(b.Node);
        name = One(name);
        DdlAction action = p.Selection switch
        {
            DdlSelection.RenameColumn => new RenameColumn(p.Name!, name),
            DdlSelection.RenameIndex => new RenameIndex(p.Name!, name),
            DdlSelection.RenameConstraint when p.Existence == DdlExistence.IfExists => new RenameConstraintIfExists(p.Name!, name),
            DdlSelection.RenameConstraint => new RenameConstraint(p.Name!, name),
            _ => throw Invalid("To requires a pending rename operation.")
        };
        return With(b, action with { IfColumnExists = p.Existence == DdlExistence.IfExists && p.Selection == DdlSelection.RenameColumn });
    }

    private static DdlBuilder<D.Alter, D.Table> Position(DdlBuilder<D.Alter, D.Table> b, DdlPosition position)
    {
        var add = State<AddColumn>(b.Node);
        Require(add.Position is null, "A column position already exists.");
        return With(b, add with { Position = position });
    }

    private static DdlBuilder<D.Alter, D.Table> FinishColumn(DdlBuilder<D.Alter, D.Table> b,
        Func<PendingDdlSelection, DdlAction> makeAction, ParameterValues? captures = null)
    {
        var p = State<PendingDdlSelection>(b.Node);
        Require(p.Selection == DdlSelection.AlterColumn, "This operation requires a selected column.");
        return With(b, makeAction(p) with { IfColumnExists = p.Existence == DdlExistence.IfExists }, captures);
    }

    /// <summary>Changes the SQL type of the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> Set<T>(this DdlBuilder<D.Alter, D.Table> b, SqlType<T> type) => SetColumnType(b, type.Descriptor);

    internal static DdlBuilder<D.Alter, D.Table> SetColumnType(DdlBuilder<D.Alter, D.Table> b, SqlTypeDescriptor type) =>
        State<PendingDdlSelection>(b.Node) is { Selection: DdlSelection.ChangeColumn, ReplacementName: { } newName } change
            ? change.SelectedType is null || change.SelectedType.ClrIdentity == type.ClrIdentity
                ? With(b, new ChangeColumnDefinition(change.Name!, Sql.DeclareColumn(newName, type).Column, change.Existence))
                : throw Invalid("The replacement type requires the declared CLR carrier of the new column.")
            : FinishColumn(b, p => new ChangeColumnType(p.Name!, type, null));

    /// <summary>Sets the default expression of the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> SetDefault<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> value) =>
        FinishColumn(b, p => p.SelectedType is null || p.SelectedType == value.TypeDescriptor
            ? new ChangeDefault(p.Name, value.Node) : throw Invalid("The column default has an incompatible SQL type."), value.Captured);

    /// <summary>Drops the selected column's default.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropDefault(this DdlBuilder<D.Alter, D.Table> b) =>
        FinishColumn(b, p => new ChangeDefault(p.Name, null));

    /// <summary>Sets the generated expression of the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> SetGeneratedAlwaysAs<T>(this DdlBuilder<D.Alter, D.Table> b, Field<T> value) =>
        FinishColumn(b, p => new ChangeGeneratedExpression(p.Name!, value.Node, p.Existence), value.Captured);

    /// <summary>Removes the selected column's generated expression.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropGenerated(this DdlBuilder<D.Alter, D.Table> b) =>
        FinishColumn(b, p => new ChangeGeneratedExpression(p.Name!, null, p.Existence));

    private static DdlBuilder<D.Alter, D.Table> Enforcement(DdlBuilder<D.Alter, D.Table> b, bool enforce)
    {
        var pending = State<PendingDdlSelection>(b.Node);
        Require(pending.Selection == DdlSelection.AlterConstraint, "Enforcement requires a selected constraint.");
        return With(b, new ChangeConstraintEnforcement(pending.Name!, enforce));
    }

    /// <summary>Adds a declared table constraint.</summary>
    public static DdlBuilder<D.Alter, D.Table> Add(this DdlBuilder<D.Alter, D.Table> b, SqlConstraint constraint)
    {
        CompletedConstraint(constraint);
        return AlterAction(b, new AddConstraint(constraint.Node, DdlValidation.Default), constraint.Captured);
    }

    /// <summary>Adds an ordered group of column actions as one ALTER TABLE statement.</summary>
    public static DdlBuilder<D.Alter, D.Table> Add(this DdlBuilder<D.Alter, D.Table> b, params SqlColumnDefinition[] columns)
        => b.Add((IEnumerable<SqlTableElement>)columns);


    /// <summary>Drops a nonempty ordered group of columns as one ALTER.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropColumns(this DdlBuilder<D.Alter, D.Table> b, params SqlName[] columns)
    {
        var names = Names(columns);
        Require(!names.IsEmpty, "An action list must be nonempty.");
        DistinctNames(names);
        return AlterAction(b, new AlterTableActions(names.Select(n => (DdlAction)new DropColumn(n, DdlDependencyMode.Default, DdlExistence.Default)).ToImmutableArray()));
    }

    /// <summary>Adds a domain CHECK constraint.</summary>
    public static DdlBuilder<D.Alter, D.Domain> Add(this DdlBuilder<D.Alter, D.Domain> b, SqlConstraint constraint)
    {
        Require(constraint.Node.Kind == DdlConstraintKind.Check, "A domain requires a CHECK constraint.");
        return AlterAction(b, new AddConstraint(constraint.Node, DdlValidation.Default), constraint.Captured);
    }

    /// <summary>Sets a domain default expression.</summary>
    public static DdlBuilder<D.Alter, D.Domain> SetDefault<T>(this DdlBuilder<D.Alter, D.Domain> b, Field<T> value) =>
        b.Node.DeclaredDomainBaseType is null || value.TypeDescriptor == b.Node.DeclaredDomainBaseType
            ? AlterAction(b, new ChangeDefault(null, value.Node), value.Captured)
            : throw Invalid("The domain default requires its declared base type.");

    /// <summary>Removes a domain default.</summary>
    public static DdlBuilder<D.Alter, D.Domain> DropDefault(this DdlBuilder<D.Alter, D.Domain> b) =>
        AlterAction(b, new ChangeDefault(null, null));

    /// <summary>Moves a named type into a schema.</summary>
    public static DdlBuilder<D.Alter, D.Type> SetSchema(this DdlBuilder<D.Alter, D.Type> b, SqlName schema) =>
        AlterAction(b, new ChangeNamespace(schema ?? throw new ArgumentNullException(nameof(schema))));

    /// <summary>Adds an enum label without changing existing labels.</summary>
    public static DdlBuilder<D.Alter, D.Type> AddValue(this DdlBuilder<D.Alter, D.Type> b, string label) =>
        AlterAction(b, new ChangeEnumLabel(label ?? throw new ArgumentNullException(nameof(label)), null, null));

    /// <summary>Selects an enum label to rename.</summary>
    public static DdlBuilder<D.Alter, D.Type> RenameValue(this DdlBuilder<D.Alter, D.Type> b, string label) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.RenameEnumValue, null, label ?? throw new ArgumentNullException(nameof(label)), DdlExistence.Default));

    /// <summary>Completes an enum label rename.</summary>
    public static DdlBuilder<D.Alter, D.Type> To(this DdlBuilder<D.Alter, D.Type> b, string newLabel)
    {
        var pending = State<PendingDdlSelection>(b.Node);
        Require(pending.Selection == DdlSelection.RenameEnumValue, "A label rename must precede To.");
        ArgumentNullException.ThrowIfNull(newLabel);
        return pending.LabelExpression is { } expression
            ? With(b, new RenameEnumExpression(expression, SqlSemanticBuilder.Literal(new TypedLiteral.TextValue(newLabel), SqlTypes.Text.Descriptor)))
            : With(b, new RenameEnumLabel(pending.Label!, newLabel));
    }

    /// <summary>Qualifies an index rename with an owning table.</summary>
    public static DdlBuilder<D.Alter, D.Index> On(this DdlBuilder<D.Alter, D.Index> b, SqlName table)
    {
        Require(b.GetOn() is null, "The index owner was already selected.");
        return DdlModel.WithOn(b, Table.Define(table));
    }

    /// <summary>Qualifies a dropped index with its owning table.</summary>
    public static DdlBuilder<D.Drop, D.Index> On(this DdlBuilder<D.Drop, D.Index> b, SqlName table)
    {
        var drop = State<DropObject>(b.Node);
        Require(drop.OnTable is null, "The owning table was already set.");
        return DdlModel.WithOn(b, Table.Define(table));
    }

    private static DdlBuilder<V, O> Dependency<V, O>(DdlBuilder<V, O> b, DdlDependencyMode mode)
    {
        DdlAction action = b.Node.Actions.SingleOrDefault() switch
        {
            DropObject d when d.Dependencies == DdlDependencyMode.Default => d with { Dependencies = mode },
            DropColumn d when d.Dependencies == DdlDependencyMode.Default => d with { Dependencies = mode },
            DropConstraint d when d.Dependencies == DdlDependencyMode.Default => d with { Dependencies = mode },
            DropKey d when d.Dependencies == DdlDependencyMode.Default => d with { Dependencies = mode },
            TruncateTables d when d.Dependencies == DdlDependencyMode.Default => d with { Dependencies = mode },
            _ => throw Invalid("Conflicting or inapplicable dependency mode.")
        };
        return With(b, action);
    }

    private static DdlBuilder<D.Truncate, D.Table> TruncateIdentity(DdlBuilder<D.Truncate, D.Table> b, DdlIdentityRestart mode)
    {
        var t = State<TruncateTables>(b.Node);
        Require(t.Identity == DdlIdentityRestart.Default, "Identity mode was already selected.");
        return With(b, t with { Identity = mode });
    }

    /// <summary>Sets a comment value, with NULL explicitly removing the comment.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> Is(this DdlBuilder<D.Comment, D.CommentTarget> b, string? comment)
    {
        var c = State<CommentOn>(b.Node);
        Require(!c.HasValue, "A comment value already exists.");
        return With(b, c with { HasValue = true, Comment = comment });
    }

    private static DdlBuilder<V, D.PrivilegeTarget> PrivilegeObject<V>(DdlBuilder<V, D.PrivilegeTarget> b, SqlName target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var p = State<Privileges>(b.Node);
        Require(b.Node.Name is null, "The privilege target was already set.");
        return With(b, p, target: target);
    }

    private static DdlBuilder<V, D.PrivilegeTarget> Principal<V>(DdlBuilder<V, D.PrivilegeTarget> b, DdlPrincipalKind kind, SqlName? name)
    {
        var p = State<Privileges>(b.Node);
        Require(b.Node.Name is not null && p.Principal is null && p.PrincipalKind != DdlPrincipalKind.Public,
            "A privilege statement requires an object and one principal.");
        return With(b, p with { PrincipalKind = kind, Principal = name });
    }

    /// <summary>Adds the grant option to a privilege declaration.</summary>
    public static DdlBuilder<D.Grant, D.PrivilegeTarget> WithGrantOption(this DdlBuilder<D.Grant, D.PrivilegeTarget> b)
    {
        var p = State<Privileges>(b.Node);
        Require(!p.WithGrantOption && (p.Principal is not null || p.PrincipalKind == DdlPrincipalKind.Public),
            "WITH GRANT OPTION may be set once after the principal.");
        return With(b, p with { WithGrantOption = true });
    }

    /// <summary>Applies the RenameTo transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> RenameTo(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new RenameObject(b.Node.Name!, name ?? throw new ArgumentNullException(nameof(name))));

    /// <summary>Applies the RenameTo transition.</summary>
    public static DdlBuilder<D.Alter, D.Schema> RenameTo(this DdlBuilder<D.Alter, D.Schema> b, SqlName name) =>
        AlterAction(b, new RenameObject(b.Node.Name!, name ?? throw new ArgumentNullException(nameof(name))));

    /// <summary>Applies the RenameTo transition.</summary>
    public static DdlBuilder<D.Alter, D.Database> RenameTo(this DdlBuilder<D.Alter, D.Database> b, SqlName name) =>
        AlterAction(b, new RenameObject(b.Node.Name!, name ?? throw new ArgumentNullException(nameof(name))));

    /// <summary>Applies the RenameTo transition.</summary>
    public static DdlBuilder<D.Alter, D.Domain> RenameTo(this DdlBuilder<D.Alter, D.Domain> b, SqlName name) =>
        AlterAction(b, new RenameObject(b.Node.Name!, name ?? throw new ArgumentNullException(nameof(name))));

    /// <summary>Applies the RenameTo transition.</summary>
    public static DdlBuilder<D.Alter, D.Type> RenameTo(this DdlBuilder<D.Alter, D.Type> b, SqlName name) =>
        AlterAction(b, new RenameObject(b.Node.Name!, name ?? throw new ArgumentNullException(nameof(name))));

    /// <summary>Applies the RenameTo transition.</summary>
    public static DdlBuilder<D.Alter, D.Index> RenameTo(this DdlBuilder<D.Alter, D.Index> b, SqlName name)
    {
        Require(b.GetRenameTo() is null, "The index destination was already selected.");
        return b.WithRenameTo(Sql.Index(name ?? throw new ArgumentNullException(nameof(name))));
    }

    /// <summary>Applies the RenameTo transition.</summary>
    public static DdlBuilder<D.Alter, D.View> RenameTo(this DdlBuilder<D.Alter, D.View> b, SqlName name) =>
        AlterAction(b, new RenameObject(b.Node.Name!, name ?? throw new ArgumentNullException(nameof(name))));

    /// <summary>Applies the RenameTo transition.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> RenameTo(this DdlBuilder<D.Alter, D.MaterializedView> b, SqlName name) =>
        AlterAction(b, new RenameObject(b.Node.Name!, name ?? throw new ArgumentNullException(nameof(name))));

    /// <summary>Applies the RenameTo transition.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> RenameTo(this DdlBuilder<D.Alter, D.Sequence> b, SqlName name) =>
        AlterAction(b, new RenameObject(b.Node.Name!, name ?? throw new ArgumentNullException(nameof(name))));

    /// <summary>Applies the RenameColumn transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> RenameColumn(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.RenameColumn, One(name), null, DdlExistence.Default));

    /// <summary>Applies the RenameColumnIfExists transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> RenameColumnIfExists(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.RenameColumn, One(name), null, DdlExistence.IfExists));

    /// <summary>Applies the RenameConstraint transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> RenameConstraint(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.RenameConstraint, One(name), null, DdlExistence.Default));

    /// <summary>Applies the RenameIndex transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> RenameIndex(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.RenameIndex, One(name), null, DdlExistence.Default));

    /// <summary>Applies the AlterColumn transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterColumn(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.AlterColumn, One(name), null, DdlExistence.Default));

    /// <summary>Applies the AlterColumnIfExists transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterColumnIfExists(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.AlterColumn, One(name), null, DdlExistence.IfExists));

    /// <summary>Applies the AlterConstraint transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> AlterConstraint(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.AlterConstraint, One(name), null, DdlExistence.Default));

    /// <summary>Applies the RenameConstraint transition.</summary>
    public static DdlBuilder<D.Alter, D.Domain> RenameConstraint(this DdlBuilder<D.Alter, D.Domain> b, SqlName name) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.RenameConstraint, One(name), null, DdlExistence.Default));

    /// <summary>Applies the RenameConstraintIfExists transition.</summary>
    public static DdlBuilder<D.Alter, D.Domain> RenameConstraintIfExists(this DdlBuilder<D.Alter, D.Domain> b, SqlName name) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.RenameConstraint, One(name), null, DdlExistence.IfExists));

    /// <summary>Applies the To transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> To(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        FinishRename(b, name);

    /// <summary>Applies the To transition.</summary>
    public static DdlBuilder<D.Alter, D.Domain> To(this DdlBuilder<D.Alter, D.Domain> b, SqlName name)
    {
        _ = State<PendingDdlSelection>(b.Node);
        return b.WithRenameConstraintTo(new SqlConstraintReference(name));
    }

    /// <summary>Applies the DropConstraint transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropConstraint(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new DropConstraint(One(name), DdlDependencyMode.Default, DdlExistence.Default));

    /// <summary>Applies the DropConstraintIfExists transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropConstraintIfExists(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new DropConstraint(One(name), DdlDependencyMode.Default, DdlExistence.IfExists));

    /// <summary>Applies the DropConstraint transition.</summary>
    public static DdlBuilder<D.Alter, D.Domain> DropConstraint(this DdlBuilder<D.Alter, D.Domain> b, SqlName name) =>
        AlterAction(b, new DropConstraint(One(name), DdlDependencyMode.Default, DdlExistence.Default));

    /// <summary>Applies the DropConstraintIfExists transition.</summary>
    public static DdlBuilder<D.Alter, D.Domain> DropConstraintIfExists(this DdlBuilder<D.Alter, D.Domain> b, SqlName name) =>
        AlterAction(b, new DropConstraint(One(name), DdlDependencyMode.Default, DdlExistence.IfExists));

    /// <summary>Adds the specified column definition.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddColumn<T>(this DdlBuilder<D.Alter, D.Table> b, SqlName name, SqlType<T> type) =>
        b.AddColumn(Sql.Column(name, type));

    /// <summary>Applies the AddColumn transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddColumn(this DdlBuilder<D.Alter, D.Table> b, SqlColumnDefinition column) =>
        AlterAction(b, new AddColumn(column.Column, null, DdlExistence.Default), column.Captured);

    /// <summary>Applies the DropColumn transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropColumn(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new DropColumn(One(name), DdlDependencyMode.Default, DdlExistence.Default));

    /// <summary>Adds the specified column definition.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddColumnIfNotExists<T>(this DdlBuilder<D.Alter, D.Table> b, SqlName name, SqlType<T> type) =>
        b.AddColumnIfNotExists(Sql.Column(name, type));

    /// <summary>Applies the AddColumnIfNotExists transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> AddColumnIfNotExists(this DdlBuilder<D.Alter, D.Table> b, SqlColumnDefinition column) =>
        AlterAction(b, new AddColumn(column.Column, null, DdlExistence.IfNotExists), column.Captured);

    /// <summary>Applies the DropColumnIfExists transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropColumnIfExists(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new DropColumn(One(name), DdlDependencyMode.Default, DdlExistence.IfExists));

    /// <summary>Applies the First transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> First(this DdlBuilder<D.Alter, D.Table> b) =>
        Position(b, new(DdlPositionKind.First, null));

    /// <summary>Applies the Before transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> Before(this DdlBuilder<D.Alter, D.Table> b, SqlName other) =>
        Position(b, new(DdlPositionKind.Before, One(other)));

    /// <summary>Applies the After transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> After(this DdlBuilder<D.Alter, D.Table> b, SqlName other) =>
        Position(b, new(DdlPositionKind.After, One(other)));

    /// <summary>Applies the SetNotNull transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> SetNotNull(this DdlBuilder<D.Alter, D.Table> b) =>
        FinishColumn(b, p => new ChangeNullability(p.Name!, SqlNullability.NonNull));

    /// <summary>Applies the SetNotNull transition.</summary>
    public static DdlBuilder<D.Alter, D.Domain> SetNotNull(this DdlBuilder<D.Alter, D.Domain> b) =>
        AlterAction(b, new ChangeDomainNullability(SqlNullability.NonNull));

    /// <summary>Applies the DropNotNull transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropNotNull(this DdlBuilder<D.Alter, D.Table> b) =>
        FinishColumn(b, p => new ChangeNullability(p.Name!, SqlNullability.Nullable));

    /// <summary>Applies the DropNotNull transition.</summary>
    public static DdlBuilder<D.Alter, D.Domain> DropNotNull(this DdlBuilder<D.Alter, D.Domain> b) =>
        AlterAction(b, new ChangeDomainNullability(SqlNullability.Nullable));

    /// <summary>Applies the SetGeneratedAlwaysAsIdentity transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> SetGeneratedAlwaysAsIdentity(this DdlBuilder<D.Alter, D.Table> b) =>
        FinishColumn(b, p => new ChangeColumnIdentity(p.Name!, DdlIdentity.Always, p.Existence));

    /// <summary>Applies the SetGeneratedByDefaultAsIdentity transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> SetGeneratedByDefaultAsIdentity(this DdlBuilder<D.Alter, D.Table> b) =>
        FinishColumn(b, p => new ChangeColumnIdentity(p.Name!, DdlIdentity.ByDefault, p.Existence));

    /// <summary>Applies the DropIdentity transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropIdentity(this DdlBuilder<D.Alter, D.Table> b) =>
        FinishColumn(b, p => new ChangeColumnIdentity(p.Name!, DdlIdentity.Default, p.Existence));

    /// <summary>Applies the DropPrimaryKey transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropPrimaryKey(this DdlBuilder<D.Alter, D.Table> b, SqlName? name = null) =>
        AlterAction(b, new DropKey(DdlConstraintKind.PrimaryKey, name, DdlDependencyMode.Default));

    /// <summary>Applies the DropForeignKey transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropForeignKey(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new DropKey(DdlConstraintKind.ForeignKey, name, DdlDependencyMode.Default));

    /// <summary>Applies the DropUnique transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> DropUnique(this DdlBuilder<D.Alter, D.Table> b, SqlName name) =>
        AlterAction(b, new DropKey(DdlConstraintKind.Unique, name, DdlDependencyMode.Default));

    /// <summary>Applies the Enforced transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> Enforced(this DdlBuilder<D.Alter, D.Table> b) =>
        Enforcement(b, true);

    /// <summary>Applies the NotEnforced transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> NotEnforced(this DdlBuilder<D.Alter, D.Table> b) =>
        Enforcement(b, false);

    /// <summary>Applies the Comment transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> Comment(this DdlBuilder<D.Alter, D.Table> b, string? comment) =>
        AlterAction(b, new ChangeTableComment(comment));

    /// <summary>Applies the Comment transition.</summary>
    public static DdlBuilder<D.Alter, D.View> Comment(this DdlBuilder<D.Alter, D.View> b, string? comment) =>
        AlterAction(b, new ChangeTableComment(comment));

    /// <summary>Applies the Comment transition.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> Comment(this DdlBuilder<D.Alter, D.MaterializedView> b, string? comment) =>
        AlterAction(b, new ChangeTableComment(comment));

    /// <summary>Replaces the SELECT body of the view.</summary>
    public static DdlBuilder<D.Alter, D.View> As<T>(this DdlBuilder<D.Alter, D.View> b, Query<T> query)
    {
        if (!b.Node.Actions.IsEmpty && b.Node.Actions is not [DefineView { As: null }])
            throw Invalid("The ALTER view already has an action.");
        return DdlModel.ViewBody(b, query);
    }

    /// <summary>Replaces the SELECT body of the view.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> As<T>(this DdlBuilder<D.Alter, D.MaterializedView> b, Query<T> query)
    {
        if (!b.Node.Actions.IsEmpty && b.Node.Actions is not [DefineView { As: null }])
            throw Invalid("The ALTER view already has an action.");
        return DdlModel.ViewBody(b, query);
    }

    /// <summary>Applies the Cascade transition.</summary>
    public static DdlBuilder<D.Drop, D.Table> Cascade(this DdlBuilder<D.Drop, D.Table> b) =>
        Dependency(b, DdlDependencyMode.Cascade);

    /// <summary>Applies the Restrict transition.</summary>
    public static DdlBuilder<D.Drop, D.Table> Restrict(this DdlBuilder<D.Drop, D.Table> b) =>
        Dependency(b, DdlDependencyMode.Restrict);

    /// <summary>Applies the Cascade transition.</summary>
    public static DdlBuilder<D.Drop, D.Schema> Cascade(this DdlBuilder<D.Drop, D.Schema> b) =>
        Dependency(b, DdlDependencyMode.Cascade);

    /// <summary>Applies the Restrict transition.</summary>
    public static DdlBuilder<D.Drop, D.Schema> Restrict(this DdlBuilder<D.Drop, D.Schema> b) =>
        Dependency(b, DdlDependencyMode.Restrict);

    /// <summary>Applies the Cascade transition.</summary>
    public static DdlBuilder<D.Drop, D.Domain> Cascade(this DdlBuilder<D.Drop, D.Domain> b) =>
        Dependency(b, DdlDependencyMode.Cascade);

    /// <summary>Applies the Restrict transition.</summary>
    public static DdlBuilder<D.Drop, D.Domain> Restrict(this DdlBuilder<D.Drop, D.Domain> b) =>
        Dependency(b, DdlDependencyMode.Restrict);

    /// <summary>Applies the Cascade transition.</summary>
    public static DdlBuilder<D.Drop, D.Type> Cascade(this DdlBuilder<D.Drop, D.Type> b) =>
        Dependency(b, DdlDependencyMode.Cascade);

    /// <summary>Applies the Restrict transition.</summary>
    public static DdlBuilder<D.Drop, D.Type> Restrict(this DdlBuilder<D.Drop, D.Type> b) =>
        Dependency(b, DdlDependencyMode.Restrict);

    /// <summary>Applies the Cascade transition.</summary>
    public static DdlBuilder<D.Drop, D.Index> Cascade(this DdlBuilder<D.Drop, D.Index> b) =>
        Dependency(b, DdlDependencyMode.Cascade);

    /// <summary>Applies the Restrict transition.</summary>
    public static DdlBuilder<D.Drop, D.Index> Restrict(this DdlBuilder<D.Drop, D.Index> b) =>
        Dependency(b, DdlDependencyMode.Restrict);

    /// <summary>Applies the Cascade transition.</summary>
    public static DdlBuilder<D.Drop, D.View> Cascade(this DdlBuilder<D.Drop, D.View> b) =>
        Dependency(b, DdlDependencyMode.Cascade);

    /// <summary>Applies the Restrict transition.</summary>
    public static DdlBuilder<D.Drop, D.View> Restrict(this DdlBuilder<D.Drop, D.View> b) =>
        Dependency(b, DdlDependencyMode.Restrict);

    /// <summary>Applies the Cascade transition.</summary>
    public static DdlBuilder<D.Drop, D.MaterializedView> Cascade(this DdlBuilder<D.Drop, D.MaterializedView> b) =>
        Dependency(b, DdlDependencyMode.Cascade);

    /// <summary>Applies the Restrict transition.</summary>
    public static DdlBuilder<D.Drop, D.MaterializedView> Restrict(this DdlBuilder<D.Drop, D.MaterializedView> b) =>
        Dependency(b, DdlDependencyMode.Restrict);

    /// <summary>Applies the Cascade transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> Cascade(this DdlBuilder<D.Alter, D.Table> b) =>
        Dependency(b, DdlDependencyMode.Cascade);

    /// <summary>Applies the Restrict transition.</summary>
    public static DdlBuilder<D.Alter, D.Table> Restrict(this DdlBuilder<D.Alter, D.Table> b) =>
        Dependency(b, DdlDependencyMode.Restrict);

    /// <summary>Applies the Cascade transition.</summary>
    public static DdlBuilder<D.Alter, D.Domain> Cascade(this DdlBuilder<D.Alter, D.Domain> b) =>
        Dependency(b, DdlDependencyMode.Cascade);

    /// <summary>Applies the Restrict transition.</summary>
    public static DdlBuilder<D.Alter, D.Domain> Restrict(this DdlBuilder<D.Alter, D.Domain> b) =>
        Dependency(b, DdlDependencyMode.Restrict);

    /// <summary>Applies the Cascade transition.</summary>
    public static DdlBuilder<D.Truncate, D.Table> Cascade(this DdlBuilder<D.Truncate, D.Table> b) =>
        Dependency(b, DdlDependencyMode.Cascade);

    /// <summary>Applies the Restrict transition.</summary>
    public static DdlBuilder<D.Truncate, D.Table> Restrict(this DdlBuilder<D.Truncate, D.Table> b) =>
        Dependency(b, DdlDependencyMode.Restrict);

    /// <summary>Applies the RestartIdentity transition.</summary>
    public static DdlBuilder<D.Truncate, D.Table> RestartIdentity(this DdlBuilder<D.Truncate, D.Table> b) =>
        TruncateIdentity(b, DdlIdentityRestart.Restart);

    /// <summary>Applies the ContinueIdentity transition.</summary>
    public static DdlBuilder<D.Truncate, D.Table> ContinueIdentity(this DdlBuilder<D.Truncate, D.Table> b) =>
        TruncateIdentity(b, DdlIdentityRestart.Continue);

    /// <summary>Applies the On transition.</summary>
    public static DdlBuilder<D.Grant, D.PrivilegeTarget> On(this DdlBuilder<D.Grant, D.PrivilegeTarget> b, SqlName target) =>
        PrivilegeObject(b, target);

    /// <summary>Applies the On transition.</summary>
    public static DdlBuilder<D.Grant, D.PrivilegeTarget> On(this DdlBuilder<D.Grant, D.PrivilegeTarget> b, Table target) =>
        PrivilegeObject(b, target.Node.Name);

    /// <summary>Applies the To transition.</summary>
    public static DdlBuilder<D.Grant, D.PrivilegeTarget> To(this DdlBuilder<D.Grant, D.PrivilegeTarget> b, SqlPrincipal principal) =>
        Principal(b, principal.Kind, principal.Name);

    /// <summary>Applies the ToPublic transition.</summary>
    public static DdlBuilder<D.Grant, D.PrivilegeTarget> ToPublic(this DdlBuilder<D.Grant, D.PrivilegeTarget> b) =>
        Principal(b, DdlPrincipalKind.Public, null);

    /// <summary>Applies the On transition.</summary>
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> On(this DdlBuilder<D.Revoke, D.PrivilegeTarget> b, SqlName target) =>
        PrivilegeObject(b, target);

    /// <summary>Applies the On transition.</summary>
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> On(this DdlBuilder<D.Revoke, D.PrivilegeTarget> b, Table target) =>
        PrivilegeObject(b, target.Node.Name);

    /// <summary>Applies the From transition.</summary>
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> From(this DdlBuilder<D.Revoke, D.PrivilegeTarget> b, SqlPrincipal principal) =>
        Principal(b, principal.Kind, principal.Name);

    /// <summary>Applies the FromPublic transition.</summary>
    public static DdlBuilder<D.Revoke, D.PrivilegeTarget> FromPublic(this DdlBuilder<D.Revoke, D.PrivilegeTarget> b) =>
        Principal(b, DdlPrincipalKind.Public, null);
}
