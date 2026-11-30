using D = Korda.Orm.Ddl;

namespace Korda.Orm;

/// <summary>The explicit dependency behavior of a DDL operation.</summary>
public enum SqlDependencyMode
{
    /// <summary>The clause is omitted.</summary>
    Default,
    /// <summary>Drop dependent objects.</summary>
    Cascade,
    /// <summary>Require dependents to be removed first.</summary>
    Restrict
}

/// <summary>Inspects and replaces individual operands of immutable data-definition declarations.</summary>
public static partial class DdlModel
{
    private static DdlBuilder<V, O> Copy<V, O>(DdlBuilder<V, O> b, DdlCommandNode node) =>
        new(node, b.Captured, b.ViewOutputName, b.SourceDeclaration);

    private static DdlBuilder<V, O> Target<V, O>(DdlBuilder<V, O> b, SqlName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var actions = b.Node.Actions;
        // RenameObject stores the old name as an independently validated structural target.
        if (actions is [RenameObject rename]) actions = [rename with { OldName = name }];
        return Copy(b, b.Node with { Name = name, Actions = actions });
    }

    private static DdlBuilder<V, O> Existence<V, O>(DdlBuilder<V, O> b, DdlExistence choice, bool enabled)
    {
        if (!enabled && b.Node.Existence != choice) return b;
        if (enabled && b.Node.Existence != DdlExistence.Default && b.Node.Existence != choice)
            throw DdlOperations.Invalid("The requested existence clause conflicts with another selection.");
        return Copy(b, b.Node with { Existence = enabled ? choice : DdlExistence.Default });
    }

    /// <summary>Gets the conditional-presence flag of an ALTER statement.</summary>
    public static bool GetIfExists<O>(this DdlBuilder<D.Alter, O> b) => b.Node.Existence == DdlExistence.IfExists;

    /// <summary>Replaces the conditional-presence flag of an ALTER statement.</summary>
    public static DdlBuilder<D.Alter, O> WithIfExists<O>(this DdlBuilder<D.Alter, O> b, bool enabled) =>
        Existence(b, DdlExistence.IfExists, enabled);

    /// <summary>Gets the conditional-presence flag of a DROP statement.</summary>
    public static bool GetIfExists<O>(this DdlBuilder<D.Drop, O> b) => b.Node.Existence == DdlExistence.IfExists;

    /// <summary>Replaces the conditional-presence flag of a DROP statement.</summary>
    public static DdlBuilder<D.Drop, O> WithIfExists<O>(this DdlBuilder<D.Drop, O> b, bool enabled) =>
        Existence(b, DdlExistence.IfExists, enabled);

    /// <summary>Gets the conditional-absence flag of a CREATE statement.</summary>
    public static bool GetIfNotExists<O>(this DdlBuilder<D.Create, O> b) => IsView(b.Node) ? ViewState(b).IfNotExists : b.Node.Existence == DdlExistence.IfNotExists;

    /// <summary>Replaces the conditional-absence flag of a CREATE statement.</summary>
    public static DdlBuilder<D.Create, O> WithIfNotExists<O>(this DdlBuilder<D.Create, O> b, bool enabled) =>
        IsView(b.Node) ? ViewCopy(b, ViewState(b) with { IfNotExists = enabled }) : Existence(b, DdlExistence.IfNotExists, enabled);

    private static SqlName? RenameTarget<O>(DdlBuilder<D.Alter, O> b) =>
        b.Node.Actions is [RenameObject rename] ? rename.NewName : null;

    private static DdlBuilder<D.Alter, O> RenameTarget<O>(DdlBuilder<D.Alter, O> b, SqlName? target)
    {
        if (b.Node.Actions.IsEmpty || b.Node.Actions is [RenameObject])
            return Copy(b, b.Node with { Actions = target is null ? [] : [new RenameObject(b.Node.Name!, target)] });
        if (target is null) return b;
        throw DdlOperations.Invalid("A rename conflicts with the current ALTER action.");
    }

    private static DdlDependencyMode Dependency(SqlDependencyMode mode) => mode switch
    {
        SqlDependencyMode.Default => DdlDependencyMode.Default,
        SqlDependencyMode.Cascade => DdlDependencyMode.Cascade,
        SqlDependencyMode.Restrict => DdlDependencyMode.Restrict,
        _ => throw DdlOperations.Invalid("Unknown dependency behavior.")
    };

    private static SqlDependencyMode DropMode<O>(DdlBuilder<D.Drop, O> b) =>
        (SqlDependencyMode)((DropObject)b.Node.Actions[0]).Dependencies;

    private static DdlBuilder<D.Drop, O> DropMode<O>(DdlBuilder<D.Drop, O> b, SqlDependencyMode mode)
    {
        var drop = (DropObject)b.Node.Actions[0];
        return Copy(b, b.Node with { Actions = [drop with { Dependencies = Dependency(mode) }] });
    }

    /// <summary>Gets the qualified database identity.</summary>
    public static SqlName GetDatabase<V>(this DdlBuilder<V, D.Database> b) => b.Node.Name!;

    /// <summary>Replaces the database identity while retaining the remaining definition.</summary>
    public static DdlBuilder<V, D.Database> WithDatabase<V>(this DdlBuilder<V, D.Database> b, SqlName name) => Target(b, name);

    /// <summary>Gets the qualified schema identity.</summary>
    public static SqlName GetSchema<V>(this DdlBuilder<V, D.Schema> b) => b.Node.Name!;

    /// <summary>Replaces the schema identity while retaining the remaining definition.</summary>
    public static DdlBuilder<V, D.Schema> WithSchema<V>(this DdlBuilder<V, D.Schema> b, SqlName name) => Target(b, name);

    /// <summary>Gets the optional destination of this database rename.</summary>
    public static SqlName? GetRenameTo(this DdlBuilder<D.Alter, D.Database> b) => RenameTarget(b);

    /// <summary>Replaces or clears the destination of this database rename.</summary>
    public static DdlBuilder<D.Alter, D.Database> WithRenameTo(this DdlBuilder<D.Alter, D.Database> b, SqlName? name) =>
        RenameTarget(b, name);

    /// <summary>Gets the optional destination of this schema rename.</summary>
    public static SqlName? GetRenameTo(this DdlBuilder<D.Alter, D.Schema> b) => RenameTarget(b);

    /// <summary>Replaces or clears the destination of this schema rename.</summary>
    public static DdlBuilder<D.Alter, D.Schema> WithRenameTo(this DdlBuilder<D.Alter, D.Schema> b, SqlName? name) =>
        RenameTarget(b, name);

    /// <summary>Gets the optional destination of this type rename.</summary>
    public static SqlName? GetRenameTo(this DdlBuilder<D.Alter, D.Type> b) => AlterTypeOptions(b).RenameTo;

    /// <summary>Replaces or clears the destination of this type rename.</summary>
    public static DdlBuilder<D.Alter, D.Type> WithRenameTo(this DdlBuilder<D.Alter, D.Type> b, SqlName? name) =>
        TypeCopy(b, AlterTypeOptions(b) with { RenameTo = name });

    /// <summary>Gets the optional destination of this domain rename.</summary>
    public static SqlName? GetRenameTo(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).RenameTo;

    /// <summary>Replaces or clears the destination of this domain rename.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithRenameTo(this DdlBuilder<D.Alter, D.Domain> b, SqlName? name) =>
        DomainCopy(b, DomainOptions(b) with { RenameTo = name });

    /// <summary>Gets the optional destination of this view rename.</summary>
    public static SqlName? GetRenameTo(this DdlBuilder<D.Alter, D.View> b) => ViewState(b).Rename;

    /// <summary>Replaces or clears the destination of this view rename.</summary>
    public static DdlBuilder<D.Alter, D.View> WithRenameTo(this DdlBuilder<D.Alter, D.View> b, SqlName? name) =>
        ViewCopy(b, ViewState(b) with { Rename = name });

    /// <summary>Gets the optional destination of this materializedview rename.</summary>
    public static SqlName? GetRenameTo(this DdlBuilder<D.Alter, D.MaterializedView> b) => ViewState(b).Rename;

    /// <summary>Replaces or clears the destination of this materializedview rename.</summary>
    public static DdlBuilder<D.Alter, D.MaterializedView> WithRenameTo(this DdlBuilder<D.Alter, D.MaterializedView> b, SqlName? name) =>
        ViewCopy(b, ViewState(b) with { Rename = name });

    /// <summary>Gets the optional destination of this sequence rename.</summary>
    public static SqlName? GetRenameTo(this DdlBuilder<D.Alter, D.Sequence> b) => SequenceState(b).RenameTo;

    /// <summary>Replaces or clears the destination of this sequence rename.</summary>
    public static DdlBuilder<D.Alter, D.Sequence> WithRenameTo(this DdlBuilder<D.Alter, D.Sequence> b, SqlName? name) =>
        SequenceCopy(b, SequenceState(b) with { RenameTo = name });

    /// <summary>Gets the dependency behavior of the table drop.</summary>
    public static SqlDependencyMode GetCascade(this DdlBuilder<D.Drop, D.Table> b) => DropMode(b);

    /// <summary>Replaces or clears the dependency behavior of the table drop.</summary>
    public static DdlBuilder<D.Drop, D.Table> WithCascade(this DdlBuilder<D.Drop, D.Table> b, SqlDependencyMode mode) =>
        DropMode(b, mode);

    /// <summary>Gets the dependency behavior of the schema drop.</summary>
    public static SqlDependencyMode GetCascade(this DdlBuilder<D.Drop, D.Schema> b) => DropMode(b);

    /// <summary>Replaces or clears the dependency behavior of the schema drop.</summary>
    public static DdlBuilder<D.Drop, D.Schema> WithCascade(this DdlBuilder<D.Drop, D.Schema> b, SqlDependencyMode mode) =>
        DropMode(b, mode);

    /// <summary>Gets the dependency behavior of the type drop.</summary>
    public static SqlDependencyMode GetCascade(this DdlBuilder<D.Drop, D.Type> b) => DropMode(b);

    /// <summary>Replaces or clears the dependency behavior of the type drop.</summary>
    public static DdlBuilder<D.Drop, D.Type> WithCascade(this DdlBuilder<D.Drop, D.Type> b, SqlDependencyMode mode) =>
        DropMode(b, mode);

    /// <summary>Gets the dependency behavior of the domain drop.</summary>
    public static SqlDependencyMode GetCascade(this DdlBuilder<D.Drop, D.Domain> b) => DropMode(b);

    /// <summary>Replaces or clears the dependency behavior of the domain drop.</summary>
    public static DdlBuilder<D.Drop, D.Domain> WithCascade(this DdlBuilder<D.Drop, D.Domain> b, SqlDependencyMode mode) =>
        DropMode(b, mode);

    /// <summary>Gets the dependency behavior of the view drop.</summary>
    public static SqlDependencyMode GetCascade(this DdlBuilder<D.Drop, D.View> b) => DropMode(b);

    /// <summary>Replaces or clears the dependency behavior of the view drop.</summary>
    public static DdlBuilder<D.Drop, D.View> WithCascade(this DdlBuilder<D.Drop, D.View> b, SqlDependencyMode mode) =>
        DropMode(b, mode);

    /// <summary>Gets the dependency behavior of the materializedview drop.</summary>
    public static SqlDependencyMode GetCascade(this DdlBuilder<D.Drop, D.MaterializedView> b) => DropMode(b);

    /// <summary>Replaces or clears the dependency behavior of the materializedview drop.</summary>
    public static DdlBuilder<D.Drop, D.MaterializedView> WithCascade(this DdlBuilder<D.Drop, D.MaterializedView> b, SqlDependencyMode mode) =>
        DropMode(b, mode);

    /// <summary>Gets the dependency behavior of the index drop.</summary>
    public static SqlDependencyMode GetCascade(this DdlBuilder<D.Drop, D.Index> b) => DropMode(b);

    /// <summary>Replaces or clears the dependency behavior of the index drop.</summary>
    public static DdlBuilder<D.Drop, D.Index> WithCascade(this DdlBuilder<D.Drop, D.Index> b, SqlDependencyMode mode) =>
        DropMode(b, mode);
}
