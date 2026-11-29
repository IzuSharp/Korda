using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Comments on the fully qualified identity of a directly declared physical table column.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Comment, D.CommentTarget> CommentOnColumn(IField column)
    {
        if (column is not IFieldPayload { PhysicalColumnOwner: { } owner, Node: ColumnNode { Name.Segments: [var name] } })
            throw new KordaOrmException("KORM-SCOPE-001", "CommentOnColumn", "The field requires an unaliased physical table owner.");
        return CommentOnColumn(new SqlName(owner.Segments.Add(name))).WithField(column);
    }

    /// <summary>Drops the supplied qualified type identities in order.</summary>
    public static DdlBuilder<D.Drop, D.Type> DropType(IEnumerable<SqlName> types) =>
        DdlOperations.DropTypeList(types.ToArray(), DdlExistence.Default);

    /// <summary>Drops each supplied type if present.</summary>
    public static DdlBuilder<D.Drop, D.Type> DropTypeIfExists(IEnumerable<SqlName> types) =>
        DdlOperations.DropTypeList(types.ToArray(), DdlExistence.IfExists);

    /// <summary>Declares the output names to use when replacing this view definition.</summary>
    public static DdlBuilder<D.Alter, D.View> AlterView(Table view, params IField[] fields) =>
        AlterView(view, (IEnumerable<IField>)fields);

    /// <summary>Freezes the output names of an existing view in declaration order.</summary>
    public static DdlBuilder<D.Alter, D.View> AlterView(Table view, IEnumerable<IField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var start = AlterView(DdlOperations.TableName(view));
        var names = DdlOperations.Names(fields.Select(ViewFieldName));
        return new(start.Node with { Actions = [new DefineView(names, null)] }, start.Captured);
    }
}

public static partial class DdlOperations
{
    /// <summary>Adds one complete column or constraint using its single-action transitions.</summary>
    public static DdlBuilder<D.Alter, D.Table> Add(this DdlBuilder<D.Alter, D.Table> b, SqlTableElement element) =>
        element switch
        {
            SqlColumnDefinition column => b.AddColumn(column),
            SqlConstraint constraint => b.Add(constraint),
            _ => throw Invalid("ALTER TABLE ADD requires a column or constraint definition.")
        };

    /// <summary>Adds complete table elements in statement order.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Alter, D.Table> Add(this DdlBuilder<D.Alter, D.Table> b, params SqlTableElement[] elements) =>
        b.Add((IEnumerable<SqlTableElement>)elements);

    /// <summary>Freezes an ordered sequence of column and constraint additions.</summary>
    public static DdlBuilder<D.Alter, D.Table> Add(this DdlBuilder<D.Alter, D.Table> b, IEnumerable<SqlTableElement> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        var items = elements.ToArray();
        if (items.Length == 1) return b.Add(items[0]);
        Require(items.Length != 0, "An action list must be nonempty.");
        var actions = new List<DdlAction>(items.Length);
        var captures = b.Captured;
        foreach (var item in items)
        {
            switch (item)
            {
                case SqlColumnDefinition column: actions.Add(new AddColumn(column.Column, null, DdlExistence.Default)); break;
                case SqlConstraint constraint:
                    CompletedConstraint(constraint);
                    actions.Add(new AddConstraint(constraint.Node, DdlValidation.Default));
                    break;
                default: throw Invalid("ALTER TABLE ADD requires complete column or constraint definitions.");
            }
            captures = ParameterValues.MergeCaptured(captures, item.Captured);
        }
        Require(b.Node.Actions.IsEmpty, "A single-action ALTER already has a selected action.");
        return new(b.Node with { Actions = [new AlterTableActions([.. actions])] }, captures);
    }

    /// <summary>Embeds complete index definitions in the order supplied.</summary>
    public static DdlBuilder<D.Create, D.Table> Indexes(this DdlBuilder<D.Create, D.Table> b,
        IEnumerable<DdlBuilder<D.Create, D.Index>> indexes) => b.Indexes(indexes.ToArray());

    /// <summary>Identifies the routine using its declared parameter roles and types.</summary>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static DdlBuilder<D.Comment, D.CommentTarget> Parameters(this DdlBuilder<D.Comment, D.CommentTarget> b,
        params RoutineParameterMetadata[] parameters) => b.Parameters((IEnumerable<RoutineParameterMetadata>)parameters);

    /// <summary>Freezes the ordered signature and retains the original routine declaration flags.</summary>
    public static DdlBuilder<D.Comment, D.CommentTarget> Parameters(this DdlBuilder<D.Comment, D.CommentTarget> b,
        IEnumerable<RoutineParameterMetadata> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var list = RoutineParameters(parameters);
        var typed = b.Parameters(list.Select(p => p.Type).ToArray());
        return With(typed, State<CommentOn>(typed.Node) with { RoutineParameters = list });
    }

    internal static ImmutableArray<DdlRoutineParameter> RoutineParameters(IEnumerable<RoutineParameterMetadata> parameters) =>
        [.. parameters.Select(p => p is null ? throw Invalid("A routine argument requires its declaration.") :
            new DdlRoutineParameter(p.Name, p.Type, p.Mode switch
            {
                RoutineParameterMode.Input => DdlParameterMode.Input,
                RoutineParameterMode.Output => DdlParameterMode.Output,
                RoutineParameterMode.InputOutput => DdlParameterMode.InputOutput,
                _ => throw Invalid("Unknown routine parameter mode.")
            }, p.IsDefaulted, p.IsUnnamed))];

    /// <summary>Uses a nullable Boolean field as the index predicate.</summary>
    public static DdlBuilder<D.Create, D.Index> Where(this DdlBuilder<D.Create, D.Index> b, Field<bool?> predicate) =>
        b.Where(Sql.Condition(predicate));

    /// <summary>Uses a profile-specific typed SQL fragment as the index predicate.</summary>
    public static DdlBuilder<D.Create, D.Index> Where(this DdlBuilder<D.Create, D.Index> b, SqlFragment predicate) =>
        b.Where(predicate.AsCondition());

    /// <summary>Constructs a profile-specific index predicate with ordered typed holes.</summary>
    public static DdlBuilder<D.Create, D.Index> Where(this DdlBuilder<D.Create, D.Index> b, SqlProfile profile, string predicate,
        params SqlTemplatePart[] parts) => b.Where(Sql.Fragment(profile, predicate, parts));

    private static SqlType<T> LiteralType<T>(SqlTypeDescriptor? declared) => declared is null
        ? Sql.StandardSqlType<T>() : new SqlType<T>(declared);

    /// <summary>Uses the standard SQL type of the declared domain carrier.</summary>
    public static DdlBuilder<D.Create, D.Domain> As<T>(this DdlBuilder<D.Create, D.Domain> b) => b.As(Sql.StandardSqlType<T>());

    /// <summary>Uses the selected domain base for a structural default value.</summary>
    public static DdlBuilder<D.Create, D.Domain> Default<T>(this DdlBuilder<D.Create, D.Domain> b, T value) =>
        b.Default(value, LiteralType<T>(State<DefineDomain>(b.Node).BaseType));

    /// <summary>Uses the declared domain base type for a structural default.</summary>
    public static DdlBuilder<D.Alter, D.Domain> SetDefault<T>(this DdlBuilder<D.Alter, D.Domain> b, T value) =>
        b.SetDefault(Sql.Literal(value, LiteralType<T>(b.Node.DeclaredDomainBaseType)));

    /// <summary>Sets the structural default of the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> SetDefault<T>(this DdlBuilder<D.Alter, D.Table> b, T value) =>
        b.SetDefault(value, LiteralType<T>(State<PendingDdlSelection>(b.Node).SelectedType));

    /// <summary>Sets the structural default of the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> Default<T>(this DdlBuilder<D.Alter, D.Table> b, T value) => b.SetDefault(value);

    /// <summary>Sets the structural default of the selected column.</summary>
    public static DdlBuilder<D.Alter, D.Table> DefaultValue<T>(this DdlBuilder<D.Alter, D.Table> b, T value) => b.SetDefault(value);

    /// <summary>Uses the selected column type for its generated structural value.</summary>
    public static DdlBuilder<D.Alter, D.Table> SetGeneratedAlwaysAs<T>(this DdlBuilder<D.Alter, D.Table> b, T value) =>
        b.SetGeneratedAlwaysAs(value, LiteralType<T>(State<PendingDdlSelection>(b.Node).SelectedType));

    private static DdlBuilder<D.Alter, D.Table> ChangeField<T>(DdlBuilder<D.Alter, D.Table> b, IField oldName,
        Field<T> newName, DdlExistence existence) =>
        AlterAction(b, new PendingDdlSelection(DdlSelection.ChangeColumn, ColumnNodeOf(oldName).Name, null, existence)
            { ReplacementName = ColumnNodeOf(newName).Name, SelectedType = newName.TypeDescriptor });

    /// <summary>Changes the named column using the declared replacement column's carrier.</summary>
    public static DdlBuilder<D.Alter, D.Table> Change<T>(this DdlBuilder<D.Alter, D.Table> b, IField oldName, Field<T> newName) =>
        ChangeField(b, oldName, newName, DdlExistence.Default);

    /// <summary>Changes the named column using the declared replacement column's carrier.</summary>
    public static DdlBuilder<D.Alter, D.Table> ChangeColumn<T>(this DdlBuilder<D.Alter, D.Table> b, IField oldName, Field<T> newName) =>
        ChangeField(b, oldName, newName, DdlExistence.Default);

    /// <summary>Changes the named column using the declared replacement column's carrier.</summary>
    public static DdlBuilder<D.Alter, D.Table> ChangeIfExists<T>(this DdlBuilder<D.Alter, D.Table> b, IField oldName, Field<T> newName) =>
        ChangeField(b, oldName, newName, DdlExistence.IfExists);

    /// <summary>Changes the named column using the declared replacement column's carrier.</summary>
    public static DdlBuilder<D.Alter, D.Table> ChangeColumnIfExists<T>(this DdlBuilder<D.Alter, D.Table> b, IField oldName, Field<T> newName) =>
        ChangeField(b, oldName, newName, DdlExistence.IfExists);
}
