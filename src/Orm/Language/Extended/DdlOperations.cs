using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

/// <summary>Immutable transitions and completion of typed SQL data-definition builders.</summary>
public static partial class DdlOperations
{
    internal static KordaOrmException Invalid(string message) => new("KORM-QUERY-002", "DDL", message);

    internal static ImmutableArray<SqlName> Names(IEnumerable<SqlName> names, bool simple = true)
    {
        ArgumentNullException.ThrowIfNull(names);
        var result = names.ToImmutableArray();
        foreach (var name in result)
        {
            ArgumentNullException.ThrowIfNull(name);
            if (simple && name.Segments.Length != 1)
                throw Invalid("A column or output name must be unqualified.");
        }
        return result;
    }

    private static void DistinctNames(IEnumerable<SqlName> names)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
            if (name.Segments.Length != 1 || !seen.Add(name.Segments[0]))
                throw Invalid("A column or output name is qualified or duplicated.");
    }

    internal static DdlBuilder<V, O> Initial<V, O>(DdlVerb verb, DdlObject kind, SqlName? name,
        DdlExistence existence, ImmutableArray<DdlAction> actions) =>
        new(SqlSemanticBuilder.DdlCommand(verb, kind, name, existence, actions, DdlCommandRequirement.Native), ParameterValues.Empty,
            sourceDeclaration: name is not null && kind is DdlObject.Table or DdlObject.View or DdlObject.MaterializedView
                ? new DdlModel.RelationSource(actions is [TruncateTables t] ? [.. t.Tables.Select(n => Table.Define(n))] : [Table.Define(name)]) : null);

    internal static DdlBuilder<V, O> Start<V, O>(DdlVerb verb, DdlObject kind, SqlName? name, DdlExistence existence,
        DdlTableScope scope = DdlTableScope.Persistent, bool unique = false, SqlName[]? columns = null)
    {
        if (name is null && (verb != DdlVerb.Create || kind != DdlObject.Index))
            throw Invalid("This DDL operation requires an object name.");
        var actions = SqlSemanticBuilder.StartDdl(verb, kind, scope, unique, Names(columns ?? []));
        return Initial<V, O>(verb, kind, name, existence, actions);
    }

    internal static DdlBuilder<D.Comment, D.CommentTarget> CommentTarget(SqlName name, DdlTargetKind kind,
        ImmutableArray<SqlTypeDescriptor> parameters)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (parameters.Any(p => p is null)) throw Invalid("A routine identity requires its declared parameter types.");
        return Initial<D.Comment, D.CommentTarget>(DdlVerb.Comment, DdlObject.CommentTarget, name, DdlExistence.Default,
            [new CommentOn(kind, parameters, false, null)
            {
                ParametersSpecified = !parameters.IsEmpty,
                ModelTargets = new(kind, kind is DdlTargetKind.Table or DdlTargetKind.View or DdlTargetKind.MaterializedView ? Table.Define(name).Node : null,
                    kind == DdlTargetKind.Column ? name : null, null, kind == DdlTargetKind.Function ? name : null,
                    kind == DdlTargetKind.Procedure ? name : null)
            }]);
    }

    internal static DdlBuilder<V, D.PrivilegeTarget> PrivilegeTarget<V>(DdlVerb verb, SqlPrivilege[] privileges, bool option)
    {
        ArgumentNullException.ThrowIfNull(privileges);
        if (privileges.Length == 0 || privileges.Any(p => !Enum.IsDefined(p)) || privileges.Distinct().Count() != privileges.Length)
            throw Invalid("Privileges must be defined, unique and nonempty.");
        return Initial<V, D.PrivilegeTarget>(verb, DdlObject.PrivilegeTarget, null, DdlExistence.Default,
            [new Privileges(privileges.Select(p => (DdlPrivilege)p).ToImmutableArray(), DdlTargetKind.Table,
                DdlPrincipalKind.User, null, option)]);
    }

    private static T State<T>(DdlCommandNode node) where T : DdlAction =>
        node.Actions is [T action] ? action : throw Invalid("This transition is unavailable in the selected DDL state.");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw Invalid(message);
    }

    private static DdlBuilder<V, O> With<V, O>(DdlBuilder<V, O> builder, DdlAction action,
        ParameterValues? captures = null, SqlName? target = null) =>
        new(builder.Node with { Actions = [action], Name = target ?? builder.Node.Name },
            captures is null ? builder.Captured : ParameterValues.MergeCaptured(builder.Captured, captures), sourceDeclaration: builder.SourceDeclaration);

    private static DdlBuilder<D.Alter, O> AlterAction<O>(DdlBuilder<D.Alter, O> builder, DdlAction action,
        ParameterValues? captures = null)
    {
        Require(builder.Node.Actions.IsEmpty || builder.Node.Object == DdlObject.View &&
            builder.Node.Actions is [DefineView { As: null }], "A single-action ALTER already has a selected action.");
        return With(builder, action, captures);
    }

    /// <summary>Validates profile-independent completion of a data-definition statement.</summary>
    public static DdlCommand ToCommand<TVerb, TObject>(this DdlBuilder<TVerb, TObject> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (!PairMatches(builder))
            throw Invalid("The DDL node does not match its closed builder type.");
        if (builder.Node.Object is DdlObject.View or DdlObject.MaterializedView) DdlModel.ValidateViewSelection(builder);
        SqlSemanticBuilder.CompleteDdl(builder.Node);
        return new(builder.Node, builder.Captured);
    }

    private static bool PairMatches<V, O>(DdlBuilder<V, O> builder)
    {
        var node = builder.Node;
        Type verb = node.Verb switch
        {
            DdlVerb.Create => typeof(D.Create), DdlVerb.Alter => typeof(D.Alter), DdlVerb.Drop => typeof(D.Drop),
            DdlVerb.Truncate => typeof(D.Truncate), DdlVerb.Comment => typeof(D.Comment),
            DdlVerb.Grant => typeof(D.Grant), DdlVerb.Revoke => typeof(D.Revoke), _ => throw Invalid("Unknown DDL verb.")
        };
        var declaredKind = node.Object is DdlObject.View or DdlObject.MaterializedView &&
            builder.SourceDeclaration is DdlModel.RelationSource { View: { } v } ? v.OriginalKind : node.Object;
        Type kind = declaredKind switch
        {
            DdlObject.Table => typeof(D.Table), DdlObject.Schema => typeof(D.Schema), DdlObject.Database => typeof(D.Database),
            DdlObject.Domain => typeof(D.Domain), DdlObject.Type => typeof(D.Type), DdlObject.Index => typeof(D.Index),
            DdlObject.View => typeof(D.View), DdlObject.MaterializedView => typeof(D.MaterializedView),
            DdlObject.Sequence => typeof(D.Sequence), DdlObject.CommentTarget => typeof(D.CommentTarget),
            DdlObject.PrivilegeTarget => typeof(D.PrivilegeTarget), _ => throw Invalid("Unknown DDL object.")
        };
        return typeof(V) == verb && typeof(O) == kind;
    }

    internal static void ValidateCompleted(DdlCommandNode node)
    {
        if (node.Name is null && !(node.Verb == DdlVerb.Create && node.Object == DdlObject.Index))
            throw Invalid("A complete DDL action requires its object identity.");
        if (node.Actions.Length != 1) throw Invalid("A complete DDL action is required.");
        var complete = node.Actions[0];
        bool valid = (node.Verb, node.Object) switch
        {
            (DdlVerb.Create, DdlObject.Table) => complete is DefineTable,
            (DdlVerb.Create, DdlObject.Index) => complete is DefineIndex,
            (DdlVerb.Create, DdlObject.View or DdlObject.MaterializedView) => complete is DefineView,
            (DdlVerb.Create, DdlObject.Domain) => complete is DefineDomain,
            (DdlVerb.Create, DdlObject.Type) => complete is DefineEnum or DefineEnumExpressions or DefineComposite,
            (DdlVerb.Create, DdlObject.Sequence) => complete is DefineSequence,
            (DdlVerb.Create, DdlObject.Schema or DdlObject.Database) => complete is DefineNamespace,
            (DdlVerb.Alter, DdlObject.Table) => complete is AlterTableActions or RenameObject || CompleteAlterTableAction(complete),
            (DdlVerb.Alter, DdlObject.Index) => complete is RenameObject or AlterIndexOn { NewName: not null },
            (DdlVerb.Alter, DdlObject.View or DdlObject.MaterializedView) => complete is RenameObject or DefineView or ChangeTableComment,
            (DdlVerb.Alter, DdlObject.Schema or DdlObject.Database) => complete is RenameObject,
            (DdlVerb.Alter, DdlObject.Type) => complete is RenameObject or ChangeNamespace or ChangeEnumLabel or RenameEnumLabel or AddEnumExpression or RenameEnumExpression,
            (DdlVerb.Alter, DdlObject.Sequence) => complete is RenameObject or RestartSequence or DefineSequence,
            (DdlVerb.Alter, DdlObject.Domain) => complete is RenameObject or ChangeDefault or AddConstraint or DropConstraint { }
                or RenameConstraint { } or RenameConstraintIfExists { } or ChangeDomainNullability,
            (DdlVerb.Drop, not (DdlObject.CommentTarget or DdlObject.PrivilegeTarget)) => complete is DropObject,
            (DdlVerb.Truncate, DdlObject.Table) => complete is TruncateTables,
            (DdlVerb.Comment, DdlObject.CommentTarget) => complete is CommentOn,
            (DdlVerb.Grant or DdlVerb.Revoke, DdlObject.PrivilegeTarget) => complete is Privileges,
            _ => false
        };
        if (!valid) throw Invalid("An incomplete or incompatible action cannot form this DDL command.");
        ValidateDomainScope(complete, node.Object == DdlObject.Domain, node.DeclaredDomainBaseType);
        switch (complete)
        {
            case DefineTable t:
                Require(t.OnCommit == DdlCommitMode.Default || t.Scope != DdlTableScope.Persistent, "ON COMMIT requires a temporary table.");
                var names = t.Elements.Select(e => e switch { TableColumnElement c => c.Column.Name,
                    TableOutputName n => n.Name, _ => null }).OfType<SqlName>().ToArray();
                DistinctNames(names);
                if (t.As is not null)
                {
                    ValidateAs(t.As, t.SourceShape, names.Length);
                    if (t.Elements.OfType<TableColumnElement>().Any())
                    {
                        Require(t.Elements.OfType<TableColumnElement>().Count() == names.Length,
                            "Mixing named and typed CTAS output columns is ambiguous.");
                        var types = t.Elements.OfType<TableColumnElement>().Select(e => e.Column.Type);
                        Require(types.SequenceEqual(t.SourceShape!.Columns.Select(c => c.Type)),
                            "CTAS output types differ from the SELECT.");
                    }
                }
                else Require(t.Data == DdlDataMode.Default && !t.Elements.OfType<TableOutputName>().Any(),
                    "Names-only columns and WITH [NO] DATA require a SELECT.");
                var constraints = t.Elements.OfType<TableConstraintElement>().Select(c => c.Constraint).ToArray();
                DistinctNames(constraints.Select(c => c.Name).OfType<SqlName>());
                Require(constraints.Count(c => c.Kind == DdlConstraintKind.PrimaryKey) <= 1, "A table has only one primary key.");
                foreach (var c in constraints)
                    foreach (var column in c.Columns)
                        Require(names.Any(n => n.Segments.SequenceEqual(column.Segments)), "A constraint column is absent from the table.");
                break;
            case DefineIndex index:
                Require(index.Table is not null && index.TargetRelation is not null && (!index.Keys.IsEmpty || !index.NamedKeys.IsEmpty), "An index needs a target and keys.");
                Require(index.KeyIsNamed.IsEmpty || index.KeyIsNamed.Count(named => named) == index.NamedKeys.Length &&
                    index.KeyIsNamed.Count(named => !named) == index.Keys.Length, "The index key order is incomplete.");
                Require(index.IncludeFields.All(f => f is null || f.Relation == index.TargetRelation), "An included field belongs to another table.");
                DistinctNames(index.Include);
                DistinctNames(index.NamedKeys);
                foreach (var key in index.Keys)
                    QueryValidator.ValidateExpression(key.Expression, [index.TargetRelation!.Value], [], "DDL.Index.Key");
                if (index.Predicate is not null)
                    QueryValidator.ValidateExpression(index.Predicate, [index.TargetRelation!.Value], [], "DDL.Index.Where");
                break;
            case DefineView view:
                DistinctNames(view.OutputNames);
                ValidateAs(view.As, view.SourceShape, view.OutputNames.Length);
                break;
            case DefineDomain domain:
                Require(domain.BaseType is not null, "A domain requires its base type.");
                Require(domain.Default is null || domain.BaseType == domain.DefaultType, "The domain default must match its base type.");
                break;
            case DefineComposite composite:
                Require(composite.AllowEmptyAttributes || !composite.Attributes.IsEmpty, "A composite type requires attributes.");
                DistinctNames(composite.Attributes.Select(c => c.Name));
                break;
            case DefineEnumExpressions expressions:
                var knownLabels = expressions.Labels.OfType<LiteralNode>().Select(n => n.Value).ToArray();
                Require(knownLabels.All(v => v is TypedLiteral.TextValue) &&
                    knownLabels.OfType<TypedLiteral.TextValue>().Select(v => v.Value).Distinct(StringComparer.Ordinal).Count() == knownLabels.Length,
                    "Invalid or duplicate literal enum labels.");
                break;
            case DefineEnum e:
                Require(e.Labels.All(l => l is not null && !l.Contains('\0')) &&
                    e.Labels.Distinct(StringComparer.Ordinal).Count() == e.Labels.Length, "Invalid enum labels.");
                break;
            case DefineSequence sequence:
                ValidateSequence(sequence);
                break;
            case CommentOn c:
                Require(c.HasValue, "A comment needs a value or explicit removal.");
                break;
            case Privileges p:
                Require(!p.PrivilegeList.IsEmpty && node.Name is not null &&
                    (p.PrincipalKind == DdlPrincipalKind.Public || p.Principal is not null), "An object and principal are required.");
                break;
            case AlterTableActions list:
                Require(!list.Actions.IsEmpty && list.Actions.All(CompleteAlterTableAction),
                    "A multi-action ALTER requires complete actions.");
                break;
        }
    }

    private static bool CompleteAlterTableAction(DdlAction action) => action is AddColumn { } or AddConstraint or DropColumn { } or
        DropConstraint { } or ChangeColumnType or ChangeNullability or ChangeDefault or RenameColumn { } or RenameConstraint { }
        or ChangeConstraintEnforcement or ChangeColumnIdentity or ChangeGeneratedExpression or ChangeColumnDefinition
        or ChangeTableComment or RenameIndex { } or DropKey;

    private static void ValidateAs(QueryNode? query, ResultShape? shape, int explicitDegree)
    {
        Require(query is not null && shape is not null && shape.Members.All(m => m.Kind == ResultMemberKind.Scalar),
            "An AS body requires a SELECT with a fixed scalar projection.");
        Require(explicitDegree == 0 || explicitDegree == shape!.Columns.Length, "The output-name degree differs from the SELECT.");
        QueryValidator.Validate(query!);
    }

    internal static DefineSequence EmptySequence()
    {
        var absent = new SequenceOption(DdlSequenceChoice.Unspecified, null);
        return new(null, absent, absent, absent, absent, absent, null, null);
    }

    private static void ValidateSequence(DefineSequence sequence)
    {
        static long? Number(SequenceOption option) => option.Value is LiteralNode { Value: TypedLiteral.IntegerValue i } ? i.Value : null;
        long? start = Number(sequence.Start), min = Number(sequence.Min), max = Number(sequence.Max);
        Require(Number(sequence.Increment) != 0 && Number(sequence.Cache) is not <= 0 &&
            !(min > max || start < min || start > max), "Invalid sequence value range, increment or cache size.");
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static ImmutableArray<DdlAction> StartDdl(DdlVerb verb, DdlObject kind, DdlTableScope scope,
        bool unique, ImmutableArray<SqlName> columns)
    {
        if (verb == DdlVerb.Alter) return [];
        if (verb == DdlVerb.Drop) return [new DropObject(null, DdlDependencyMode.Default, scope)];
        DdlAction? initial = kind switch
        {
            DdlObject.Table => new DefineTable([], null, DdlDataMode.Default, DdlCommitMode.Default, null, scope),
            DdlObject.Index => new DefineIndex(null, [], [], null, unique, false),
            DdlObject.View or DdlObject.MaterializedView => new DefineView(columns, null),
            DdlObject.Domain => new DefineDomain(null, null, []),
            DdlObject.Sequence => DdlOperations.EmptySequence(),
            DdlObject.Database or DdlObject.Schema => new DefineNamespace(null),
            DdlObject.Type => null,
            _ => throw DdlOperations.Invalid("Unknown CREATE object.")
        };
        return initial is null ? [] : [initial];
    }

    internal static void CompleteDdl(DdlCommandNode node) => DdlOperations.ValidateCompleted(node);
}
