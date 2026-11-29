using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

/// <summary>A qualified user-defined SQL type and its optional schema-provided result descriptor.</summary>
public sealed class SqlNamedType
{
    /// <summary>The declared name.</summary>
    public SqlName Name { get; }
    /// <summary>The complete descriptor when a schema declared the carrier.</summary>
    public SqlTypeDescriptor? DataType { get; }

    /// <summary>Declares the name and any available static type information.</summary>
    public SqlNamedType(SqlName name, SqlTypeDescriptor? dataType = null) =>
        (Name, DataType) = (name ?? throw new ArgumentNullException(nameof(name)), dataType);
}

/// <summary>A SQL domain declaration with its base type and ordered schema checks.</summary>
public sealed class SqlDomainDeclaration
{
    /// <summary>The qualified domain identity.</summary>
    public SqlName Name { get; }
    /// <summary>The declared base type, when known.</summary>
    public SqlTypeDescriptor? BaseType { get; }
    /// <summary>The checks supplied by schema metadata.</summary>
    public ImmutableArray<SqlConstraint> Checks { get; }

    /// <summary>Declares a domain and its known schema metadata.</summary>
    public SqlDomainDeclaration(SqlName name, SqlTypeDescriptor? baseType = null, params SqlConstraint[] checks)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(checks);
        if (checks.Any(c => c is null || c.Node.Kind != DdlConstraintKind.Check))
            throw DdlOperations.Invalid("A domain declaration accepts only CHECK constraints.");
        (Name, BaseType, Checks) = (name, baseType, [.. checks]);
    }
}

/// <summary>A named constraint reference and the full typed definition, if supplied.</summary>
public sealed class SqlConstraintReference
{
    /// <summary>The unqualified name of the constraint.</summary>
    public SqlName Name { get; }
    /// <summary>The declaration when the operand was a typed constraint.</summary>
    public SqlConstraint? Definition { get; }

    /// <summary>References a constraint by name.</summary>
    public SqlConstraintReference(SqlName name) => Name = DdlOperations.One(name);
    /// <summary>References a named constraint without discarding its source declaration.</summary>
    public SqlConstraintReference(SqlConstraint definition) =>
        (Name, Definition) = (DdlOperations.NamedConstraint(definition), definition);
}

public static partial class DdlModel
{
    private sealed record TypeSource(SqlDomainDeclaration? Domain = null, SqlNamedType? Type = null,
        ImmutableArray<SqlNamedType> Types = default, DomainAlter? DomainAlter = null, TypeAlter? TypeAlter = null,
        TypeCreate? TypeCreate = null, DdlAction? Active = null) : IDdlSourceDeclaration;

    private sealed record DomainAlter(SqlConstraint? Add = null, SqlConstraintReference? Drop = null, bool DropIfExists = false,
        SqlDependencyMode Cascade = SqlDependencyMode.Default, SqlName? RenameTo = null,
        SqlConstraintReference? Rename = null, bool RenameIfExists = false, SqlConstraintReference? RenameTarget = null,
        SqlFieldOperand? Default = null, bool DropDefault = false, bool SetNotNull = false, bool DropNotNull = false);

    private sealed record TypeAlter(SqlName? RenameTo = null, SqlName? Schema = null, Field<string>? Add = null,
        Field<string>? Rename = null, Field<string>? Destination = null, string? Before = null, string? After = null);

    private sealed record TypeCreate(ImmutableArray<SqlColumnDefinition> Attributes, ImmutableArray<Field<string>> Values, bool Enum);

    private static TypeSource TypeState<V, O>(DdlBuilder<V, O> b) => b.SourceDeclaration as TypeSource ?? new();

    private static DdlBuilder<V, O> TargetSource<V, O>(DdlBuilder<V, O> b, DdlCommandNode command, TypeSource source) =>
        new(command, b.Captured, b.ViewOutputName, source);

    private static DdlBuilder<V, O> ActiveSource<V, O>(DdlBuilder<V, O> b, TypeSource source, DdlAction? action, ParameterValues? captures = null) =>
        new(b.Node with { Actions = action is null ? [] : [action] }, captures ?? ParameterValues.Empty,
            sourceDeclaration: source with { Active = action });

    /// <summary>Gets the domain declaration independently of the CREATE or ALTER options.</summary>
    public static SqlDomainDeclaration GetDomain<V>(this DdlBuilder<V, D.Domain> b) =>
        TypeState(b).Domain ?? new(b.Node.Name!, b.Node.DeclaredDomainBaseType);

    /// <summary>Replaces the target domain without importing schema checks into the statement.</summary>
    public static DdlBuilder<V, D.Domain> WithDomain<V>(this DdlBuilder<V, D.Domain> b, SqlDomainDeclaration domain)
    {
        ArgumentNullException.ThrowIfNull(domain);
        var command = Target(b, domain.Name).Node with { DeclaredDomainBaseType = domain.BaseType };
        if (command.Verb == DdlVerb.Alter && command.Actions is [ChangeDefault { DefaultValue: { } value }] &&
            domain.BaseType is { } t && SqlSemanticBuilder.RelationalFieldType(value) != t)
            throw DdlOperations.Invalid("The replacement domain has a different default type.");
        return TargetSource(b, command, TypeState(b) with { Domain = domain, Active = command.Actions.SingleOrDefault() });
    }

    /// <summary>Gets the user-defined type named by CREATE.</summary>
    public static SqlNamedType GetNamedType(this DdlBuilder<D.Create, D.Type> b) => TypeState(b).Type ?? new(b.Node.Name!);

    /// <summary>Gets the user-defined type named by ALTER.</summary>
    public static SqlNamedType GetNamedType(this DdlBuilder<D.Alter, D.Type> b) => TypeState(b).Type ?? new(b.Node.Name!);

    /// <summary>Replaces the name and descriptor of the type being created.</summary>
    public static DdlBuilder<D.Create, D.Type> WithType(this DdlBuilder<D.Create, D.Type> b, SqlNamedType type) => NamedTarget(b, type);

    /// <summary>Replaces the name and descriptor of the type being altered.</summary>
    public static DdlBuilder<D.Alter, D.Type> WithType(this DdlBuilder<D.Alter, D.Type> b, SqlNamedType type) => NamedTarget(b, type);

    private static DdlBuilder<V, D.Type> NamedTarget<V>(DdlBuilder<V, D.Type> b, SqlNamedType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var command = Target(b, type.Name).Node;
        return TargetSource(b, command, TypeState(b) with { Type = type, Active = command.Actions.SingleOrDefault() });
    }

    /// <summary>Gets every named type in the DROP declaration.</summary>
    public static ImmutableArray<SqlNamedType> GetTypes(this DdlBuilder<D.Drop, D.Type> b)
    {
        var captured = TypeState(b).Types;
        return !captured.IsDefault ? captured : [new(b.Node.Name!), .. ((DropObject)b.Node.Actions[0]).AdditionalTypes.Select(n => new SqlNamedType(n))];
    }

    /// <summary>Replaces the ordered named type list.</summary>
    public static DdlBuilder<D.Drop, D.Type> WithTypes(this DdlBuilder<D.Drop, D.Type> b, IEnumerable<SqlNamedType> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        var result = types.ToImmutableArray();
        if (result.IsEmpty || result.Any(t => t is null)) throw DdlOperations.Invalid("DROP TYPE requires at least one named type.");
        var drop = (DropObject)b.Node.Actions[0];
        return TargetSource(b, b.Node with { Name = result[0].Name,
            Actions = [drop with { AdditionalTypes = [.. result.Skip(1).Select(t => t.Name)] }] }, TypeState(b) with { Types = result });
    }

    private static DefineDomain DomainDefinition(DdlBuilder<D.Create, D.Domain> b) => (DefineDomain)b.Node.Actions[0];

    private static DdlBuilder<D.Create, D.Domain> DomainCopy(DdlBuilder<D.Create, D.Domain> b, DefineDomain d, ParameterValues? values = null)
    {
        var nodes = d.Constraints.Select(c => c.Check).Append(d.Default).OfType<SqlNode>();
        return new(b.Node with { Actions = [d] }, ModelCaptures.From(values ?? b.Captured, nodes), sourceDeclaration: b.SourceDeclaration);
    }

    /// <summary>Gets the CREATE DOMAIN AS type.</summary>
    public static SqlTypeDescriptor? GetDataType(this DdlBuilder<D.Create, D.Domain> b) => DomainDefinition(b).BaseType;

    /// <summary>Replaces or clears the CREATE DOMAIN AS type.</summary>
    public static DdlBuilder<D.Create, D.Domain> WithDataType(this DdlBuilder<D.Create, D.Domain> b, SqlTypeDescriptor? type) =>
        DomainCopy(b, DomainDefinition(b) with { BaseType = type });

    /// <summary>Gets the structural or bound domain default.</summary>
    public static SqlFieldOperand? GetDefault(this DdlBuilder<D.Create, D.Domain> b) =>
        DomainDefinition(b).Default is { } expr ? new(expr, b.Captured) : null;

    /// <summary>Replaces the domain default. Its declared type must match the base at completion.</summary>
    public static DdlBuilder<D.Create, D.Domain> WithDefault(this DdlBuilder<D.Create, D.Domain> b, IField? value)
    {
        var field = value is null ? null : value as IFieldPayload ?? throw DdlOperations.Invalid("A typed SQL default is required.");
        return DomainCopy(b, DomainDefinition(b) with { Default = field?.Node, DefaultType = value?.TypeDescriptor },
            field is null ? b.Captured : ParameterValues.MergeCaptured(b.Captured, field.Captured));
    }

    /// <summary>Gets the ordered checks explicitly declared in CREATE DOMAIN.</summary>
    public static ImmutableArray<SqlConstraint> GetConstraints(this DdlBuilder<D.Create, D.Domain> b) =>
        [.. DomainDefinition(b).Constraints.Select(c => new SqlConstraint(c, ModelCaptures.From(b.Captured, new[] { c.Check }.OfType<SqlNode>())))];

    /// <summary>Replaces the ordered checks of CREATE DOMAIN.</summary>
    public static DdlBuilder<D.Create, D.Domain> WithConstraints(this DdlBuilder<D.Create, D.Domain> b, IEnumerable<SqlConstraint> constraints)
    {
        ArgumentNullException.ThrowIfNull(constraints);
        var result = constraints.ToImmutableArray();
        if (result.Any(c => c is null || c.Node.Kind != DdlConstraintKind.Check))
            throw DdlOperations.Invalid("A domain declaration accepts only CHECK constraints.");
        var captured = result.Aggregate(b.Captured, (values, c) => ParameterValues.MergeCaptured(values, c.Captured));
        return DomainCopy(b, DomainDefinition(b) with { Constraints = [.. result.Select(c => c.Node)] }, captured);
    }

    private static DomainAlter DomainOptions(DdlBuilder<D.Alter, D.Domain> b)
    {
        var source = TypeState(b);
        var action = b.Node.Actions.SingleOrDefault();
        if (source.DomainAlter is { } known && ReferenceEquals(source.Active, action)) return known;
        return action switch
        {
            null => new(),
            AddConstraint a => new(Add: new(a.Constraint, b.Captured)),
            DropConstraint c => new(Drop: new(c.Constraint), DropIfExists: c.Existence == DdlExistence.IfExists, Cascade: (SqlDependencyMode)c.Dependencies),
            RenameObject r => new(RenameTo: r.NewName),
            RenameConstraint r => new(Rename: new(r.Constraint), RenameTarget: new(r.NewName)),
            RenameConstraintIfExists r => new(Rename: new(r.OldName), RenameTarget: new(r.NewName), RenameIfExists: true),
            PendingDdlSelection { Selection: DdlSelection.RenameConstraint, Name: { } name } p =>
                new(Rename: new(name), RenameIfExists: p.Existence == DdlExistence.IfExists),
            ChangeDefault { DefaultValue: { } value } => new(Default: new(value, b.Captured)),
            ChangeDefault => new(DropDefault: true),
            ChangeDomainNullability n => new(SetNotNull: n.Nullability == SqlNullability.NonNull, DropNotNull: n.Nullability == SqlNullability.Nullable),
            _ => throw DdlOperations.Invalid("Unknown ALTER DOMAIN action.")
        };
    }

    private static DdlBuilder<D.Alter, D.Domain> DomainCopy(DdlBuilder<D.Alter, D.Domain> b, DomainAlter options)
    {
        var source = TypeState(b) with { DomainAlter = options };
        var exists = options.RenameIfExists ? DdlExistence.IfExists : DdlExistence.Default;
        // The pinned source visits the first selected action in this order.
        DdlAction? action = options switch
        {
            { Add: { } add } => new AddConstraint(add.Node, DdlValidation.Default),
            { Drop: { } drop } => new DropConstraint(drop.Name, (DdlDependencyMode)options.Cascade,
                options.DropIfExists ? DdlExistence.IfExists : DdlExistence.Default),
            { RenameTo: { } rename } => new RenameObject(b.Node.Name!, rename),
            { Rename: { } old, RenameTarget: { } target, RenameIfExists: true } => new RenameConstraintIfExists(old.Name, target.Name),
            { Rename: { } old, RenameTarget: { } target } => new RenameConstraint(old.Name, target.Name),
            { Rename: { } old } => new PendingDdlSelection(DdlSelection.RenameConstraint, old.Name, null, exists),
            { Default: { } field } => new ChangeDefault(null, field.Node),
            { DropDefault: true } => new ChangeDefault(null, null),
            { SetNotNull: true } => new ChangeDomainNullability(SqlNullability.NonNull),
            { DropNotNull: true } => new ChangeDomainNullability(SqlNullability.Nullable),
            _ => null
        };
        if (action is ChangeDefault { DefaultValue: { } expr } && b.Node.DeclaredDomainBaseType is { } type &&
            SqlSemanticBuilder.RelationalFieldType(expr) != type)
            throw DdlOperations.Invalid("The domain default requires its declared base type.");
        var captured = action is AddConstraint ? options.Add!.Captured : action is ChangeDefault ? options.Default?.Captured : null;
        return ActiveSource(b, source, action, captured);
    }

    private static Field<string> Label(SqlNode node, ParameterValues captured) =>
        new(SqlTypes.Text, node, ModelCaptures.From(captured, [node]));

    private static TypeAlter AlterTypeOptions(DdlBuilder<D.Alter, D.Type> b)
    {
        var source = TypeState(b);
        var action = b.Node.Actions.SingleOrDefault();
        if (source.TypeAlter is { } known && ReferenceEquals(source.Active, action)) return known;
        return action switch
        {
            null => new(),
            RenameObject r => new(RenameTo: r.NewName),
            ChangeNamespace n => new(Schema: n.NewNamespace),
            ChangeEnumLabel e => new(Add: Sql.Literal(e.Label), Before: e.Before, After: e.After),
            AddEnumExpression e => new(Add: Label(e.Label, b.Captured)),
            RenameEnumLabel e => new(Rename: Sql.Literal(e.OldLabel), Destination: Sql.Literal(e.NewLabel)),
            RenameEnumExpression e => new(Rename: Label(e.OldLabel, b.Captured), Destination: Label(e.NewLabel, b.Captured)),
            PendingDdlSelection { Selection: DdlSelection.RenameEnumValue } p => new(Rename: p.LabelExpression is { } value
                ? Label(value, b.Captured) : Sql.Literal(p.Label!)),
            _ => throw DdlOperations.Invalid("Unknown ALTER TYPE action.")
        };
    }

    private static DdlBuilder<D.Alter, D.Type> TypeCopy(DdlBuilder<D.Alter, D.Type> b, TypeAlter options)
    {
        var source = TypeState(b) with { TypeAlter = options };
        DdlAction? action = options switch
        {
            { RenameTo: { } rename } => new RenameObject(b.Node.Name!, rename),
            { Schema: { } schema } => new ChangeNamespace(schema),
            { Add.Node: LiteralNode { Value: TypedLiteral.TextValue text } } => new ChangeEnumLabel(text.Value, options.Before, options.After),
            { Add: { } value } => new AddEnumExpression(value.Node),
            { Rename: { } old, Destination: { } target } => new RenameEnumExpression(old.Node, target.Node),
            { Rename: { } old } => new PendingDdlSelection(DdlSelection.RenameEnumValue, null, null, DdlExistence.Default) { LabelExpression = old.Node },
            _ => null
        };
        var captured = action switch
        {
            ChangeEnumLabel or AddEnumExpression => options.Add!.Captured,
            RenameEnumExpression => ParameterValues.MergeCaptured(options.Rename!.Captured, options.Destination!.Captured),
            PendingDdlSelection => options.Rename!.Captured, _ => ParameterValues.Empty
        };
        return ActiveSource(b, source, action, captured);
    }

    private static TypeCreate CreateTypeOptions(DdlBuilder<D.Create, D.Type> b)
    {
        var source = TypeState(b);
        var action = b.Node.Actions.SingleOrDefault();
        if (source.TypeCreate is { } known && ReferenceEquals(source.Active, action)) return known;
        return action switch
        {
            null => new([], [], false),
            DefineComposite c => new([.. c.Attributes.Select(a => new SqlColumnDefinition(a, ParameterValues.Empty))], [], false),
            DefineEnum e => new([], [.. e.Labels.Select(text => Sql.Literal(text))], true),
            DefineEnumExpressions e => new([], [.. e.Labels.Select(n => Label(n, b.Captured))], true),
            _ => throw DdlOperations.Invalid("Unknown CREATE TYPE declaration.")
        };
    }

    private static DdlBuilder<D.Create, D.Type> TypeCopy(DdlBuilder<D.Create, D.Type> b, TypeCreate options)
    {
        var source = TypeState(b) with { TypeCreate = options };
        if (!options.Values.IsEmpty || options.Enum && options.Attributes.IsEmpty)
        {
            var captures = options.Values.Aggregate(ParameterValues.Empty, (p, f) => ParameterValues.MergeCaptured(p, f.Captured));
            return ActiveSource(b, source, new DefineEnumExpressions([.. options.Values.Select(v => v.Node)]), captures);
        }
        return ActiveSource(b, source, new DefineComposite([.. options.Attributes.Select(a => a.Column)]) { AllowEmptyAttributes = true });
    }

    /// <summary>Gets the ordered typed attribute declarations independently of the enum labels.</summary>
    public static ImmutableArray<SqlColumnDefinition> GetAttributes(this DdlBuilder<D.Create, D.Type> b) => CreateTypeOptions(b).Attributes;

    /// <summary>Replaces the complete ordered attributes for the composite form.</summary>
    public static DdlBuilder<D.Create, D.Type> WithAttributes(this DdlBuilder<D.Create, D.Type> b, IEnumerable<SqlColumnDefinition> attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        var list = attributes.ToImmutableArray();
        if (list.Any(a => a is null || a.Column.Default is not null || a.Column.GeneratedExpression is not null || a.Column.Identity != DdlIdentity.Default))
            throw DdlOperations.Invalid("A composite attribute requires a plain typed column declaration.");
        return TypeCopy(b, CreateTypeOptions(b) with { Attributes = list, Enum = false });
    }

    /// <summary>Gets the ordered enum label fields.</summary>
    public static ImmutableArray<Field<string>> GetValues(this DdlBuilder<D.Create, D.Type> b) => CreateTypeOptions(b).Values;

    /// <summary>Replaces the enum labels, exposing any independently declared attributes when labels are cleared.</summary>
    public static DdlBuilder<D.Create, D.Type> WithValues(this DdlBuilder<D.Create, D.Type> b, IEnumerable<Field<string>> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var list = values.ToImmutableArray();
        if (list.Any(f => f is null || f.TypeDescriptor != SqlTypes.Text.Descriptor))
            throw DdlOperations.Invalid("Enum labels require typed nonnullable text fields.");
        return TypeCopy(b, CreateTypeOptions(b) with { Values = list, Enum = false });
    }

    /// <summary>Gets the independent ALTER DOMAIN AddConstraint operand.</summary>
    public static SqlConstraint? GetAddConstraint(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).Add;

    /// <summary>Replaces the ALTER DOMAIN AddConstraint operand.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithAddConstraint(this DdlBuilder<D.Alter, D.Domain> b, SqlConstraint? value)
    {
        if (value is not null && value.Node.Kind != DdlConstraintKind.Check)
            throw DdlOperations.Invalid("A domain accepts only CHECK constraints.");
        return DomainCopy(b, DomainOptions(b) with { Add = value });
    }

    /// <summary>Gets the independent ALTER DOMAIN DropConstraint operand.</summary>
    public static SqlConstraintReference? GetDropConstraint(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).Drop;

    /// <summary>Replaces the ALTER DOMAIN DropConstraint operand.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithDropConstraint(this DdlBuilder<D.Alter, D.Domain> b, SqlConstraintReference? value) =>
        DomainCopy(b, DomainOptions(b) with { Drop = value });

    /// <summary>Gets the independent ALTER DOMAIN DropConstraintIfExists operand.</summary>
    public static bool GetDropConstraintIfExists(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).DropIfExists;

    /// <summary>Replaces the ALTER DOMAIN DropConstraintIfExists operand.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithDropConstraintIfExists(this DdlBuilder<D.Alter, D.Domain> b, bool value) =>
        DomainCopy(b, DomainOptions(b) with { DropIfExists = value });

    /// <summary>Gets the independent ALTER DOMAIN DropDefault operand.</summary>
    public static bool GetDropDefault(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).DropDefault;

    /// <summary>Replaces the ALTER DOMAIN DropDefault operand.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithDropDefault(this DdlBuilder<D.Alter, D.Domain> b, bool value) =>
        DomainCopy(b, DomainOptions(b) with { DropDefault = value });

    /// <summary>Gets the independent ALTER DOMAIN DropNotNull operand.</summary>
    public static bool GetDropNotNull(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).DropNotNull;

    /// <summary>Replaces the ALTER DOMAIN DropNotNull operand.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithDropNotNull(this DdlBuilder<D.Alter, D.Domain> b, bool value) =>
        DomainCopy(b, DomainOptions(b) with { DropNotNull = value });

    /// <summary>Gets the independent ALTER DOMAIN SetNotNull operand.</summary>
    public static bool GetSetNotNull(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).SetNotNull;

    /// <summary>Replaces the ALTER DOMAIN SetNotNull operand.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithSetNotNull(this DdlBuilder<D.Alter, D.Domain> b, bool value) =>
        DomainCopy(b, DomainOptions(b) with { SetNotNull = value });

    /// <summary>Gets the independent ALTER DOMAIN RenameConstraint operand.</summary>
    public static SqlConstraintReference? GetRenameConstraint(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).Rename;

    /// <summary>Replaces the ALTER DOMAIN RenameConstraint operand.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithRenameConstraint(this DdlBuilder<D.Alter, D.Domain> b, SqlConstraintReference? value) =>
        DomainCopy(b, DomainOptions(b) with { Rename = value });

    /// <summary>Gets the independent ALTER DOMAIN RenameConstraintIfExists operand.</summary>
    public static bool GetRenameConstraintIfExists(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).RenameIfExists;

    /// <summary>Replaces the ALTER DOMAIN RenameConstraintIfExists operand.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithRenameConstraintIfExists(this DdlBuilder<D.Alter, D.Domain> b, bool value) =>
        DomainCopy(b, DomainOptions(b) with { RenameIfExists = value });

    /// <summary>Gets the independent ALTER DOMAIN RenameConstraintTo operand.</summary>
    public static SqlConstraintReference? GetRenameConstraintTo(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).RenameTarget;

    /// <summary>Replaces the ALTER DOMAIN RenameConstraintTo operand.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithRenameConstraintTo(this DdlBuilder<D.Alter, D.Domain> b, SqlConstraintReference? value) =>
        DomainCopy(b, DomainOptions(b) with { RenameTarget = value });

    /// <summary>Gets the independent ALTER DOMAIN Cascade operand.</summary>
    public static SqlDependencyMode GetCascade(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).Cascade;

    /// <summary>Replaces the ALTER DOMAIN Cascade operand.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithCascade(this DdlBuilder<D.Alter, D.Domain> b, SqlDependencyMode value) =>
        Enum.IsDefined(value) ? DomainCopy(b, DomainOptions(b) with { Cascade = value }) :
            throw DdlOperations.Invalid("Unknown domain dependency mode.");

    /// <summary>Gets the independent SET DEFAULT expression.</summary>
    public static SqlFieldOperand? GetSetDefault(this DdlBuilder<D.Alter, D.Domain> b) => DomainOptions(b).Default;

    /// <summary>Replaces the default with an expression of the declared domain base type.</summary>
    public static DdlBuilder<D.Alter, D.Domain> WithSetDefault(this DdlBuilder<D.Alter, D.Domain> b, IField? value)
    {
        if (value is not null && (value is not IFieldPayload || b.Node.DeclaredDomainBaseType is { } type && type != value.TypeDescriptor))
            throw DdlOperations.Invalid("The domain default requires its declared base type.");
        var operand = value is IFieldPayload f ? new SqlFieldOperand(f.Node, f.Captured) : null;
        return DomainCopy(b, DomainOptions(b) with { Default = operand });
    }

    /// <summary>Gets the independent ALTER TYPE AddValue operand.</summary>
    public static Field<string>? GetAddValue(this DdlBuilder<D.Alter, D.Type> b) => AlterTypeOptions(b).Add;

    /// <summary>Replaces the ALTER TYPE AddValue operand.</summary>
    public static DdlBuilder<D.Alter, D.Type> WithAddValue(this DdlBuilder<D.Alter, D.Type> b, Field<string>? value) =>
        value is null || value.TypeDescriptor == SqlTypes.Text.Descriptor ? TypeCopy(b, AlterTypeOptions(b) with { Add = value }) :
            throw DdlOperations.Invalid("An enum label requires nonnullable SQL text.");

    /// <summary>Gets the independent ALTER TYPE RenameValue operand.</summary>
    public static Field<string>? GetRenameValue(this DdlBuilder<D.Alter, D.Type> b) => AlterTypeOptions(b).Rename;

    /// <summary>Replaces the ALTER TYPE RenameValue operand.</summary>
    public static DdlBuilder<D.Alter, D.Type> WithRenameValue(this DdlBuilder<D.Alter, D.Type> b, Field<string>? value) =>
        value is null || value.TypeDescriptor == SqlTypes.Text.Descriptor ? TypeCopy(b, AlterTypeOptions(b) with { Rename = value }) :
            throw DdlOperations.Invalid("An enum label requires nonnullable SQL text.");

    /// <summary>Gets the independent ALTER TYPE RenameValueTo operand.</summary>
    public static Field<string>? GetRenameValueTo(this DdlBuilder<D.Alter, D.Type> b) => AlterTypeOptions(b).Destination;

    /// <summary>Replaces the ALTER TYPE RenameValueTo operand.</summary>
    public static DdlBuilder<D.Alter, D.Type> WithRenameValueTo(this DdlBuilder<D.Alter, D.Type> b, Field<string>? value) =>
        value is null || value.TypeDescriptor == SqlTypes.Text.Descriptor ? TypeCopy(b, AlterTypeOptions(b) with { Destination = value }) :
            throw DdlOperations.Invalid("An enum label requires nonnullable SQL text.");

    /// <summary>Gets the independent ALTER TYPE SetSchema operand.</summary>
    public static SqlName? GetSetSchema(this DdlBuilder<D.Alter, D.Type> b) => AlterTypeOptions(b).Schema;

    /// <summary>Replaces the ALTER TYPE SetSchema operand.</summary>
    public static DdlBuilder<D.Alter, D.Type> WithSetSchema(this DdlBuilder<D.Alter, D.Type> b, SqlName? value) =>
        TypeCopy(b, AlterTypeOptions(b) with { Schema = value });
}
