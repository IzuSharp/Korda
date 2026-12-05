using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;

namespace Korda.Orm;

// The v2 envelope carries portable SQL and CLR metadata, never runtime Type, process-local
// identity counters or bound values. BinaryWriter writes fixed-width integers little-endian.
internal sealed class TemplateFingerprint(BinaryWriter output)
{
    private readonly Dictionary<SlotId, int> slots = [];
    private readonly Dictionary<NestedShapeDescriptor, byte[]> nestedHashes = new(ReferenceEqualityComparer.Instance);
    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal static string TableRoutine(TableRoutineDeclaration routine)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes, Utf8);
        var signature = new TemplateFingerprint(writer);
        signature.Text("declared-table-routine-v1");
        signature.Fields(routine.Name, routine.ParameterTypes, routine.Columns, routine.Volatility, routine.CapabilityId);
        return Convert.ToHexStringLower(SHA256.HashData(bytes.GetBuffer().AsSpan(0, checked((int)bytes.Length))));
    }

    internal static string Routine(SqlName name, FunctionCategory category, bool distinct, ImmutableArray<SqlTypeDescriptor> parameters,
        SqlTypeDescriptor result, SqlVolatility volatility, string capability)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes, Utf8);
        var signature = new TemplateFingerprint(writer);
        signature.Text("declared-native-routine-v1");
        signature.Fields(name, category, distinct, parameters, result, volatility, capability);
        return Convert.ToHexStringLower(SHA256.HashData(bytes.GetBuffer().AsSpan(0, checked((int)bytes.Length))));
    }

    internal static TemplateId Declared(string sql, SqlProfile profile, TemplateLayout layout, ResultShape? result)
    {
        if (result is not null) ValidateResult(result);
        using var bytes = new MemoryStream();
        using var output = new BinaryWriter(bytes, Utf8, leaveOpen: true);
        var shape = new TemplateFingerprint(output);
        shape.Text("declared-sql-v2");
        shape.Text(sql);
        shape.Profile(profile);
        shape.Layout(layout);
        output.Write(result is not null);
        if (result is not null) shape.Result(result.Columns, result.Members);
        return new(Convert.ToHexStringLower(SHA256.HashData(bytes.GetBuffer().AsSpan(0, checked((int)bytes.Length)))));
    }

    private void Text(string text)
    {
        var bytes = Utf8.GetBytes(text);
        output.Write((uint)bytes.Length);
        output.Write(bytes);
    }

    private void Optional(string? text)
    {
        output.Write(text is not null);
        if (text is not null) Text(text);
    }

    private void Optional(int? number)
    {
        output.Write(number.HasValue);
        if (number is { } value) output.Write(value);
    }

    private void Type(SqlTypeDescriptor type)
    {
        Text(type.Id.Value);
        Text(type.ClrIdentity.CanonicalName);
        output.Write((int)type.Nullability);
        Optional(type.Facets.Length);
        Optional(type.Facets.Precision);
        Optional(type.Facets.Scale);
        Optional(type.Facets.ElementType?.Value);
        Optional(type.Facets.Domain);
    }

    private void Profile(SqlProfile profile)
    {
        output.Write((int)profile.Family);
        Version(profile.MinimumVersion);
        Version(profile.MaximumExclusive);
        output.Write((int)profile.Placeholders);
        output.Write(profile.Settings.Count);
        foreach (var (name, value) in profile.Settings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            Text(name);
            Text(value);
        }
    }

    private void Version(Version version)
    {
        output.Write(version.Major);
        output.Write(version.Minor);
        output.Write(version.Build);
        output.Write(version.Revision);
    }

    private int Slot(SlotId slot)
    {
        if (!slots.TryGetValue(slot, out var ordinal))
            slots.Add(slot, ordinal = slots.Count);
        return ordinal;
    }

    private void Layout(TemplateLayout layout)
    {
        output.Write(layout.Parameters.Length);
        foreach (var occurrence in layout.Parameters)
        {
            output.Write(Slot(occurrence.Slot));
            output.Write(occurrence.ElementIndex);
            output.Write(occurrence.Ordinal);
            Text(occurrence.Name);
            Type(occurrence.Type);
            output.Write((int)occurrence.Constraint);
            if (occurrence.JsonTemporalMember is { } member)
            {
                if (member.PathSlot is { } path) { output.Write(-1); output.Write(Slot(path)); }
                else if (member.LiteralPath is { } literalPath) { output.Write(-2); Text(literalPath); }
                else if (member.Name is { } name) Text(name);
                else output.Write(-3); // The physical row supplies this selector.
                Type(member.ResultType);
                output.Write(member.IsQuery);
                output.Write(member.UnwrappedQuery);
            }
        }
        output.Write(layout.ListParameters.Length);
        foreach (var list in layout.ListParameters)
        {
            output.Write(Slot(list.Slot));
            Type(list.ElementType);
            output.Write(list.Count);
        }
    }

    private void Column(ResultColumn column)
    {
        output.Write(column.Ordinal);
        Text(column.Alias);
        Type(column.Type);
        Optional(column.ConversionId);
    }

    private void Result(ImmutableArray<ResultColumn> columns, ImmutableArray<ResultMember> members)
    {
        output.Write(columns.Length);
        foreach (var column in columns) Column(column);
        output.Write(members.Length);
        foreach (var member in members)
        {
            Text(member.Name);
            output.Write(member.FirstOrdinal);
            output.Write(member.Width);
            output.Write((int)member.Kind);
            Type(member.LogicalType);
            Nested(member.Nested);
        }
    }

    private void Nested(NestedShapeDescriptor? nested)
    {
        output.Write(nested is not null);
        if (nested is null) return;
        if (!nestedHashes.TryGetValue(nested, out var digest))
        {
            // Row and JSON layouts can reference the very same child. Hashing a complete
            // child once keeps work linear in distinct descriptors and independent of sharing.
            using var bytes = new MemoryStream();
            using var childOutput = new BinaryWriter(bytes, Utf8, leaveOpen: true);
            var child = new TemplateFingerprint(childOutput, nestedHashes);
            child.Text(nested.Id);
            child.Text(nested.MappingId);
            childOutput.Write((int)nested.Presence);
            childOutput.Write(nested.Budget.MaxBytes);
            childOutput.Write(nested.Budget.MaxItems);
            childOutput.Write(nested.Budget.MaxDepth);
            child.Result(nested.RowColumns, nested.RowMembers);
            childOutput.Write(nested.JsonMembers.Length);
            foreach (var cell in nested.JsonMembers)
            {
                childOutput.Write(cell.CellIndex);
                child.Text(cell.Name);
                childOutput.Write((int)cell.Kind);
                child.Type(cell.LogicalType);
                child.Optional(cell.ConversionId);
                child.Nested(cell.Nested);
            }
            digest = SHA256.HashData(bytes.GetBuffer().AsSpan(0, checked((int)bytes.Length)));
            nestedHashes.Add(nested, digest);
        }
        output.Write(digest);
    }

    private TemplateFingerprint(BinaryWriter output, Dictionary<NestedShapeDescriptor, byte[]> known) : this(output) =>
        nestedHashes = known;


    private readonly Dictionary<RelationId, int> relations = [];
    private readonly Dictionary<CteId, int> ctes = [];
    private readonly Dictionary<SqlVariableId, int> variables = [];

    internal static TemplateId Fluent(SqlNode root, SqlNode lowered, SqlProfile profile,
        DialectCapabilitySet snapshot, TemplateLayout layout, ResultShape? result, StatementSessionRequirement? requirement)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes, Utf8, leaveOpen: true);
        var shape = new TemplateFingerprint(writer);
        shape.Text("korda-sql-shape-v2");
        shape.Part(root);
        shape.Part(lowered);
        shape.Profile(profile);
        // The host and renderer validate the complete catalogue before reaching this point.
        // Provenance-only changes in other families do not alter this query's semantic identity.
        shape.Text(snapshot.RulesVersion);
        writer.Write(layout.AppliedRuleIds.Length);
        foreach (var rule in layout.AppliedRuleIds) shape.Text(rule);
        shape.Layout(layout);
        writer.Write(result is not null);
        if (result is not null)
        {
            ValidateResult(result);
            shape.Result(result.Columns, result.Members);
        }
        if (root is SqlFragmentCommandNode) shape.Text("declared-dml-zero-rowsets-v1");
        if (requirement is { } policy) StatementSessionPolicy.WriteFingerprintSuffix(writer, policy);
        return new(Convert.ToHexStringLower(SHA256.HashData(bytes.GetBuffer().AsSpan(0, checked((int)bytes.Length)))));
    }

    private static int Normalize<T>(Dictionary<T, int> ordinals, T value) where T : notnull
    {
        if (!ordinals.TryGetValue(value, out var ordinal))
            ordinals.Add(value, ordinal = ordinals.Count);
        return ordinal;
    }

    // Each record has a fixed, ordered schema. These explicit fields keep runtime and metadata-only
    // compiler models on the same path without reflection or loading an application CLR type.
    private void Fields(params ReadOnlySpan<object?> fields)
    {
        foreach (var field in fields) Part(field);
    }

    private void Part(object? value)
    {
        output.Write(value is not null);
        if (value is null) return;
        if (value is SqlNode node) output.Write((int)node.Kind);
        switch (value)
        {
            case string text: Text(text); return;
            case int number: output.Write(number); return;
            case long number: output.Write(number); return;
            case bool flag: output.Write(flag); return;
            case char character: output.Write((ushort)character); return;
            case Enum discriminator:
                output.Write(Convert.ToInt32(discriminator, System.Globalization.CultureInfo.InvariantCulture));
                return;
            case SlotId id: output.Write(Slot(id)); return;
            case RelationId id: output.Write(Normalize(relations, id)); return;
            case CteId id: output.Write(Normalize(ctes, id)); return;
            case SqlVariableId id: output.Write(Normalize(variables, id)); return;
            case SqlTypeDescriptor type: Type(type); return;
            case SqlName name:
                output.Write(name.Segments.Length);
                for (int i = 0; i < name.Segments.Length; i++)
                {
                    Text(name.Segments[i]);
                    output.Write((int)name.Mode(i));
                }
                return;
            case SqlProfile profile: Profile(profile); return;
            case TypedLiteral literal: output.Write(LiteralValue.CanonicalBytes(literal)); return;
            case NestedShapeDescriptor shape: Nested(shape); return;
            case ResultColumn column: Column(column); return;
            case ResultShape shape: Result(shape.Columns, shape.Members); return;
            case WindowBound bound:
                Part(bound.Kind);
                output.Write(bound.IsLiteralOffset);
                if (bound.IsLiteralOffset) output.Write(bound.Offset);
                else Part(bound.OffsetExpression);
                return;
            case System.Collections.ICollection items:
                output.Write(items.Count);
                foreach (var item in items) Part(item);
                return;
            case AddColumn n:
                Fields(nameof(AddColumn), n.Column, n.Position, n.Existence, n.IfColumnExists);
                return;
            case AddConstraint n:
                Fields(nameof(AddConstraint), n.Constraint, n.Validation, n.IfColumnExists);
                return;
            case AddEnumExpression n:
                Fields(nameof(AddEnumExpression), n.Label, n.IfColumnExists);
                return;
            case AggregateCallNode n:
                Fields(n.Operation, n.Arguments, n.WithinGroup, n.Filter, n.Distinct, n.ResultType,
                    n.ConversionId, n.CollectionShape, n.DocumentNulls, n.Returning);
                return;
            case AliasNode n:
                Fields(n.Expression, n.Alias);
                return;
            case AlterIndexOn n:
                Fields(nameof(AlterIndexOn), n.Table, n.NewName, n.IfColumnExists);
                return;
            case AlterTableActions n:
                Fields(nameof(AlterTableActions), n.Actions, n.IfColumnExists);
                return;
            case ArithmeticNode n:
                Fields(n.Operation, n.Left, n.Right, n.ResultType, n.ConversionId);
                return;
            case ArrayContainsNode n:
                Fields(n.Array, n.Value);
                return;
            case ArrayElementNode n:
                Fields(n.Array, n.Index, n.ResultType, n.ConversionId);
                return;
            case AssignmentNode n:
                Fields(nameof(AssignmentNode), n.Target, n.Value);
                return;
            case BetweenNode n:
                Fields(n.Value, n.Lower, n.Upper, n.Negated);
                return;
            case CaseBranchNode n:
                Fields(n.Test, n.Result);
                return;
            case CaseNode n:
                Fields(n.CaseKind, n.Operand, n.Branches, n.Else, n.ResultType, n.ConversionId);
                return;
            case CastNode n:
                Fields(n.Value, n.ResultType, n.ConversionId, n.ValuesParameterType);
                if (n.SerializeJsonResult) Fields(nameof(n.SerializeJsonResult));
                return;
            case ChangeColumnDefinition n:
                Fields(nameof(ChangeColumnDefinition), n.OldName, n.Column, n.Existence, n.IfColumnExists);
                return;
            case ChangeColumnIdentity n:
                Fields(nameof(ChangeColumnIdentity), n.Column, n.Identity, n.Existence, n.IfColumnExists);
                return;
            case ChangeColumnType n:
                Fields(nameof(ChangeColumnType), n.Column, n.Type, n.Using, n.IfColumnExists);
                return;
            case ChangeConstraintEnforcement n:
                Fields(nameof(ChangeConstraintEnforcement), n.Constraint, n.Enforced, n.IfColumnExists);
                return;
            case ChangeDefault n:
                Fields(nameof(ChangeDefault), n.Column, n.DefaultValue, n.IfColumnExists);
                return;
            case ChangeDomainNullability n:
                Fields(nameof(ChangeDomainNullability), n.Nullability, n.IfColumnExists);
                return;
            case ChangeEnumLabel n:
                Fields(nameof(ChangeEnumLabel), n.Label, n.Before, n.After, n.IfColumnExists);
                return;
            case ChangeGeneratedExpression n:
                Fields(nameof(ChangeGeneratedExpression), n.Column, n.Generation, n.Existence,
                    n.IfColumnExists);
                return;
            case ChangeNamespace n:
                Fields(nameof(ChangeNamespace), n.NewNamespace, n.IfColumnExists);
                return;
            case ChangeNullability n:
                Fields(nameof(ChangeNullability), n.Column, n.Nullability, n.IfColumnExists);
                return;
            case ChangeOwner n:
                Fields(nameof(ChangeOwner), n.NewOwner, n.IfColumnExists);
                return;
            case ChangeTableComment n:
                Fields(nameof(ChangeTableComment), n.Comment, n.IfColumnExists);
                return;
            case CollatedNode n:
                Fields(n.Value, n.Collation, n.Type);
                return;
            case ColumnNode n:
                Fields(n.Relation, n.Name, n.Type, n.ConversionId);
                if (n.DocumentOrdinality is { } source) Fields(nameof(n.DocumentOrdinality), source);
                return;
            case CommentOn n:
                Fields(nameof(CommentOn), n.Target, n.HasValue, n.Comment, n.ModelTargets,
                    n.ParametersSpecified, n.RoutineParameters, n.ParameterTypes, n.IfColumnExists);
                return;
            case CompareNode n:
                Fields(n.Comparison, n.Left, n.Right);
                return;
            case ConflictNode n:
                Fields(n.Target, n.Action, n.UpdateWhere, n.Assignments);
                return;
            case ConflictTargetNode n:
                Fields(n.Kind, n.Constraint, n.Predicate, n.Columns);
                return;
            case ControlStatementNode n:
                Fields(n.Operation, n.Name, n.Value);
                return;
            case CteDefinitionNode n:
                Fields(n.Id, n.Name, n.Columns, n.Body, n.Recursive, n.Materialization,
                    n.HasDeclaredColumnNames, n.ExplicitRecursiveKeyword);
                return;
            case CteReferenceNode n:
                Fields(n.Cte, n.Relation, n.Alias, n.Columns);
                return;
            case DataChangeDeltaNode n:
                Fields(n.Change, n.Relation, n.Alias, n.Image, n.Mutation, n.Shape);
                return;
            case DdlColumn n:
                Fields(n.Name, n.Type, n.Default, n.Identity, n.Generation, n.GeneratedExpression,
                    n.SourceField, n.GenerationLocation, n.GeneratorStatements, n.Hidden, n.Redacted,
                    n.ReadOnly, n.CharacterSet, n.Collation);
                return;
            case DdlCommandNode n:
                Fields(n.Verb, n.Object, n.Name, n.Actions, n.Existence, n.Requirement, n.IndexOwnerTable,
                    n.DeclaredDomainBaseType, n.DeclaredSequenceType);
                return;
            case DdlCommentTargets n:
                Fields(n.ObjectType, n.Table, n.Column, n.Field, n.Function, n.Procedure);
                return;
            case DdlConstraint n:
                Fields(n.Name, n.Kind, n.Check, n.ReferencedTable, n.OnUpdate, n.OnDelete, n.ColumnTypes,
                    n.ReferencedTypes, n.SourceFields, n.TargetFields, n.SourceRelation, n.ReferencedRelation,
                    n.Enforced, n.Deferrable, n.Timing, n.Columns, n.ReferencedColumns);
                return;
            case DdlPosition n:
                Fields(n.Kind, n.RelativeTo);
                return;
            case DdlRoutineParameter n:
                Fields(n.Name, n.Type, n.Mode, n.IsDefaulted, n.IsUnnamed);
                return;
            case DefaultNode n:
                Fields(n.Type);
                return;
            case DefaultValuesSource n:
                Fields(nameof(DefaultValuesSource));
                return;
            case DefineComposite n:
                Fields(nameof(DefineComposite), n.AllowEmptyAttributes, n.Attributes, n.IfColumnExists);
                return;
            case DefineDomain n:
                Fields(nameof(DefineDomain), n.BaseType, n.Default, n.DefaultType, n.Constraints,
                    n.IfColumnExists);
                return;
            case DefineEnum n:
                Fields(nameof(DefineEnum), n.Labels, n.IfColumnExists);
                return;
            case DefineEnumExpressions n:
                Fields(nameof(DefineEnumExpressions), n.Labels, n.IfColumnExists);
                return;
            case DefineIndex n:
                Fields(nameof(DefineIndex), n.Table, n.Predicate, n.Unique, n.ExcludeNullKeys, n.SourceTable,
                    n.IncludeFields, n.KeyIsNamed, n.TargetRelation, n.NamedKeys, n.Keys, n.Include,
                    n.IfColumnExists);
                return;
            case DefineNamespace n:
                Fields(nameof(DefineNamespace), n.Authorization, n.IfColumnExists);
                return;
            case DefineSequence n:
                Fields(nameof(DefineSequence), n.Type, n.Start, n.Increment, n.Min, n.Max, n.Cache, n.Cycle,
                    n.Owner, n.RenameTo, n.Restart, n.RestartWith, n.IfColumnExists);
                return;
            case DefineTable n:
                Fields(nameof(DefineTable), n.As, n.Data, n.OnCommit, n.Comment, n.Scope, n.Storage,
                    n.SourceShape, n.Elements, n.IfColumnExists);
                return;
            case DefineView n:
                Fields(nameof(DefineView), n.As, n.SourceShape, n.Data, n.OutputNames, n.IfColumnExists);
                return;
            case DeleteNode n:
                Fields(n.Target, n.Where, n.AllowAllRows, n.Returning, n.OrderBy, n.Limit, n.Using, n.Ctes);
                return;
            case DerivedTableNode n:
                Fields(n.Query, n.Relation, n.Alias, n.IsTableAlias, n.Columns);
                return;
            case DistinctSpecNode n:
                Fields(n.Kind, n.PlainDistinct, n.Keys);
                return;
            case DocumentMemberNode n:
                Fields(n.Key, n.Value);
                return;
            case DocumentOutcome n:
                Fields(n.Policy, n.DefaultValue);
                return;
            case DocumentTableColumn n:
                Fields(n.Name, n.Type, n.Path, n.Ordinality, n.OnEmpty, n.OnError);
                return;
            case DomainValueNode n:
                Fields(n.Type);
                return;
            case DropColumn n:
                Fields(nameof(DropColumn), n.Column, n.Dependencies, n.Existence, n.IfColumnExists);
                return;
            case DropConstraint n:
                Fields(nameof(DropConstraint), n.Constraint, n.Dependencies, n.Existence, n.IfColumnExists);
                return;
            case DropKey n:
                Fields(nameof(DropKey), n.Kind, n.Name, n.Dependencies, n.IfColumnExists);
                return;
            case DropObject n:
                Fields(nameof(DropObject), n.OnTable, n.Dependencies, n.Scope, n.AdditionalTypes,
                    n.IfColumnExists);
                return;
            case ExcludedNode n:
                Fields(n.Target, n.Column, n.Type, n.ColumnConversionId, n.InputAlias);
                return;
            case ExistsNode n:
                Fields(n.Query);
                return;
            case FixedSelectText n:
                Fields(n.Profile, n.Text);
                return;
            case FunctionNode n:
                Fields(n.Function, n.Arguments, n.ResultType, n.ConversionId, n.Distinct,
                    n.DecodeHasImplicitElse);
                return;
            case GroupingNode n:
                Fields(n.Grouping, n.Sets);
                return;
            case IdentifierPartNode n:
                Fields(n.Name);
                return;
            case InNode n:
                Fields(n.Value, n.ListSlot, n.ElementType, n.Negated);
                return;
            case InsertNode n:
                Fields(n.Target, n.Columns, n.Source, n.Conflict, n.Returning, n.Ctes);
                return;
            case InSubqueryNode n:
                Fields(n.Value, n.Query, n.Negated);
                return;
            case JoinConstraintNode n:
                Fields(n.Constraint, n.Predicate, n.Using, n.Keys);
                return;
            case JoinedRelationNode n:
                Fields(n.Left, n.Join, n.Filter);
                return;
            case JoinNode n:
                Fields(n.JoinKind, n.Right, n.On, n.Hint, n.LeftPartition, n.RightPartition, n.Constraint);
                return;
            case JsonConstructionNode n:
                Fields(n.Operation, n.NullPolicy, n.ResultType, n.Wrapper, n.OnEmpty, n.OnError, n.BaseType,
                    n.Returning, n.Members, n.Arguments);
                return;
            case JsonExistsNode n:
                Fields(n.Document, n.Path);
                return;
            case JsonPathNode n:
                Fields(n.Segments);
                return;
            case JsonPathSegment.Index n:
                Fields(nameof(JsonPathSegment.Index), n.Value);
                return;
            case JsonPathSegment.Property n:
                Fields(nameof(JsonPathSegment.Property), n.Name);
                return;
            case JsonTableNode n:
                Fields(n.Input, n.Path, n.Relation, n.Alias, n.Shape, n.Columns);
                return;
            case JsonTextNode n:
                Fields(n.Document, n.Path, n.ResultType, n.ConversionId);
                return;
            case JsonValueNode n:
                Fields(n.Document, n.Path, n.ResultType, n.ConversionId);
                return;
            case JunctionNode n:
                Fields(n.Operation, n.Left, n.Right);
                return;
            case KeyedMergeNode n:
                Fields(n.Target, n.Ctes, n.Columns, n.Keys, n.Source);
                return;
            case KeywordPartNode n:
                Fields(n.Text);
                return;
            case LikeNode n:
                Fields(n.Value, n.Pattern, n.Escape, n.Negated);
                return;
            case LiteralNode n:
                Fields(n.Value, n.Type, n.IsOmittedField);
                return;
            case LockClauseNode n:
                Fields(n.Strength, n.Wait, n.WaitSeconds, n.Of);
                return;
            case MergeClause n:
                Fields(n.Match, n.Condition, n.Action);
                return;
            case MergeDelete n:
                Fields(nameof(MergeDelete), n.Kind);
                return;
            case MergeDoNothing n:
                Fields(nameof(MergeDoNothing), n.Kind);
                return;
            case MergeInsert n:
                Fields(nameof(MergeInsert), n.DefaultValues, n.Override, n.Columns, n.Values, n.Kind);
                return;
            case MergeNode n:
                Fields(n.Target, n.Source, n.On, n.Returning, n.Ctes, n.Clauses);
                return;
            case MergeUpdate n:
                Fields(nameof(MergeUpdate), n.Assignments, n.Kind);
                return;
            case NamedFunctionNode n:
                Fields(n.Name, n.Category, n.ResultType, n.Volatility, n.CapabilityId, n.Distinct,
                    n.ParameterTypes, n.Arguments);
                return;
            case NamedWindowNode n:
                Fields(n.Name, n.Definition);
                return;
            case NestedMultisetNode n:
                Fields(n.Query, n.Ordered, n.Shape, n.Order);
                return;
            case NestedOptionalRowNode n:
                Fields(n.PresenceKey, n.Shape, n.Items);
                return;
            case NestedRowNode n:
                Fields(n.Shape, n.Items);
                return;
            case NoConditionNode: return;
            case NoTableNode: return;
            case NotNode n:
                Fields(n.Expression);
                return;
            case NullabilityNode n:
                Fields(n.Value, n.ResultType, n.ConversionId);
                return;
            case NullTestNode n:
                Fields(n.Expression, n.Negated);
                return;
            case OverNode n:
                Fields(n.Function, n.InlineWindow, n.WindowName, n.ResultType, n.ConversionId,
                    n.DeclaredWindow);
                return;
            case ParameterNode n:
                Fields(n.Slot, n.Type, n.Constraint);
                if (n.ConversionId is not null) Fields(n.ConversionId);
                return;
            case PendingDdlSelection n:
                Fields(nameof(PendingDdlSelection), n.Selection, n.Name, n.Label, n.Existence,
                    n.LabelExpression, n.ReplacementName, n.SelectedType, n.IfColumnExists);
                return;
            case PhysicalLocatorNode n:
                Fields(n.Locator, n.Table, n.Column);
                return;
            case PredicateNode n:
                Fields(n.Operation, n.Quantifier, n.Escape, n.Arguments);
                return;
            case Privileges n:
                Fields(nameof(Privileges), n.Target, n.PrincipalKind, n.Principal, n.WithGrantOption,
                    n.AlsoPublic, n.PrivilegeList, n.IfColumnExists);
                return;
            case ProjectionItem n:
                Fields(n.Expression, n.Alias, n.Type);
                return;
            case QualifiedAsteriskNode n:
                Fields(n.Relation, n.Name);
                return;
            case QuantifiedComparisonNode n:
                Fields(n.Comparison, n.Left, n.Quantifier, n.Source, n.Right, n.Degree, n.ComparisonTypes);
                return;
            case QuerySource n:
                Fields(nameof(QuerySource), n.Query);
                return;
            case RangeContainsNode n:
                Fields(n.Range, n.Value);
                return;
            case RelationDecorationNode n:
                Fields(n.Source, n.Shape, n.Lateral, n.Sample, n.WithOrdinality, n.OrdinalityColumn,
                    n.Relation, n.Alias, n.Only, n.Hints);
                return;
            case RenameColumn n:
                Fields(nameof(RenameColumn), n.Column, n.NewName, n.IfColumnExists);
                return;
            case RenameConstraint n:
                Fields(nameof(RenameConstraint), n.Constraint, n.NewName, n.IfColumnExists);
                return;
            case RenameConstraintIfExists n:
                Fields(nameof(RenameConstraintIfExists), n.OldName, n.NewName, n.IfColumnExists);
                return;
            case RenameEnumExpression n:
                Fields(nameof(RenameEnumExpression), n.OldLabel, n.NewLabel, n.IfColumnExists);
                return;
            case RenameEnumLabel n:
                Fields(nameof(RenameEnumLabel), n.OldLabel, n.NewLabel, n.IfColumnExists);
                return;
            case RenameIndex n:
                Fields(nameof(RenameIndex), n.OldName, n.NewName, n.IfColumnExists);
                return;
            case RenameObject n:
                Fields(nameof(RenameObject), n.OldName, n.NewName, n.IfColumnExists);
                return;
            case RestartSequence n:
                Fields(nameof(RestartSequence), n.WithValue, n.IfColumnExists);
                return;
            case ReturningProjectionNode n:
                Fields(n.Target, n.Items, n.Image, n.ImageAlias, n.MergeActionAlias, n.NestedResult);
                return;
            case RowAssignmentNode n:
                Fields(nameof(RowAssignmentNode), n.Target, n.Value);
                return;
            case RowCompareNode n:
                Fields(n.Comparison, n.Left, n.Right);
                return;
            case RowInNode n:
                Fields(n.Row, n.Query, n.Negated);
                return;
            case RowNullTestNode n:
                Fields(n.Row, n.Negated);
                return;
            case RowValueNode n:
                Fields(n.Items, n.Types, n.ConversionIds);
                return;
            case SampleNode n:
                Fields(n.Method, n.Size, n.Unit, n.Seed);
                return;
            case ScalarSubqueryNode n:
                Fields(n.Query, n.ResultType, n.ConversionId);
                return;
            case SeekNode n:
                Fields(n.Direction, n.Inclusive, n.Order, n.Keys);
                return;
            case SelectNode n:
                Fields(n.Projection, n.From, n.Joins, n.Where, n.GroupBy, n.Having, n.Windows, n.Qualify,
                    n.OrderBy, n.Limit, n.Offset, n.Distinct, n.Ctes, n.LockClause, n.Hint, n.ViewAccess,
                    n.LimitPercent, n.LimitWithTies, n.Seek, n.OmittedFrom, n.GroupByDistinct, n.SelectOption,
                    n.NestedResult);
                return;
            case SelectNullTestNode n:
                Fields(n.Query, n.Negated, n.Columns);
                return;
            case SequenceOption n:
                Fields(n.Choice, n.Value, n.AlsoNo);
                return;
            case SequenceValueNode n:
                Fields(n.Sequence, n.Action, n.ResultType, n.Volatility);
                return;
            case SetNode n:
                Fields(n.Operation, n.Left, n.Right, n.OrderBy, n.Limit, n.Offset, n.Ctes, n.ViewAccess,
                    n.LimitPercent, n.LimitWithTies, n.SelectOption);
                return;
            case SortNode n:
                Fields(n.Expression, n.Direction, n.Nulls, n.Type);
                return;
            case SqlFragmentCommandNode n:
                Fields(n.Fragment, n.Command, n.AllowAllRows);
                return;
            case SqlFragmentNode n:
                Fields(n.TextSegments, n.Slots, n.Children, n.Profile, n.ResultType, n.CommandKind,
                    n.HasOuterWhere, n.EndsWithLineComment, n.ConversionId, n.HasResultQueryRole);
                return;
            case SqlFragmentQueryNode n:
                Fields(n.Fragment, n.OutputRelation, n.Shape, n.SelectOption);
                return;
            case SqlFragmentStorageNode n:
                Fields(n.Fragment);
                return;
            case SqlFragmentTableNode n:
                Fields(n.Fragment, n.Relation, n.Alias, n.Shape);
                return;
            case SQLLambdaNode n:
                Fields(n.Parameters, n.Body, n.CapturedSlots, n.ResultType);
                return;
            case SqlPartListNode n:
                Fields(n.Parts);
                return;
            case SqlVariable n:
                Fields(n.Id, n.Name, n.Type);
                return;
            case SqlVariableNode n:
                Fields(n.Id, n.Type, n.DeclaredName);
                return;
            case StatementBlockNode n:
                Fields(n.Statements);
                return;
            case StatementSequenceNode n:
                Fields(n.Result, n.Transaction, n.PlanKind, n.Statements);
                return;
            case TableColumnElement n:
                Fields(nameof(TableColumnElement), n.Column);
                return;
            case TableConstraintElement n:
                Fields(nameof(TableConstraintElement), n.Constraint);
                return;
            case TableFunctionNode n:
                Fields(n.Name, n.Operation, n.WithOrdinality, n.OrdinalityColumn, n.Lateral, n.Alias,
                    n.Relation, n.CapabilityId, n.Arguments, n.Columns);
                if (n.Routine is { } declaration) Text(TableRoutine(declaration));
                return;
            case TableIndexElement n:
                Fields(nameof(TableIndexElement), n.Name, n.Definition);
                return;
            case TableIndexHint n:
                Fields(n.Kind, n.Scope, n.Indexes);
                return;
            case TableKeyDefinition n:
                Fields(n.IsPrimary, n.AllNotNull, n.IsPartial, n.Columns);
                return;
            case TableNode n:
                Fields(n.Relation, n.Name, n.Alias, n.SqliteRowIdTable, n.PostgresHeap, n.DeclaredComment,
                    n.DeclaredColumns, n.DeclarationRelation, n.IndexHints, n.InsertImageIsFinal,
                    n.UpdateImageIsFinal, n.Keys);
                return;
            case TableOutputName n:
                Fields(nameof(TableOutputName), n.Name);
                return;
            case TableProjectionNode n:
                Fields(n.Source, n.Predicate, n.SelectOption);
                return;
            case TruncateTables n:
                Fields(nameof(TruncateTables), n.Identity, n.Dependencies, n.Tables, n.IfColumnExists);
                return;
            case TruthNode n:
                Fields(n.Value);
                return;
            case TryCastNode n:
                Fields(n.Value, n.SourceType, n.ResultType, n.ConversionId);
                return;
            case UdtConstructorNode n:
                Fields(n.Identity, n.ResultType, n.ConversionId, n.Members, n.Arguments);
                return;
            case UdtMemberDescriptor n:
                Fields(n.Name, n.Type, n.ConversionId);
                return;
            case UdtMemberNode n:
                Fields(n.Identity, n.Source, n.ResultType, n.ConversionId, n.Path);
                return;
            case UpdateNode n:
                Fields(n.Target, n.Assignments, n.From, n.Where, n.AllowAllRows, n.Returning, n.Ctes,
                    n.OrderBy, n.Limit);
                return;
            case ValuesSource n:
                Fields(nameof(ValuesSource), n.Rows);
                return;
            case WindowCallNode n:
                Fields(n.Function, n.WindowName, n.InlineWindow, n.NullTreatment, n.Origin, n.Offset,
                    n.Default, n.ResultType, n.ConversionId, n.DeclaredWindow);
                return;
            case WindowFrameNode n:
                Fields(n.Unit, n.Start, n.End, n.Exclusion);
                return;
            case WindowNode n:
                Fields(n.Partition, n.Order, n.Frame, n.BaseWindowName);
                return;
            case XmlConstructionNode n:
                Fields(n.Operation, n.Name, n.Passing, n.ResultType, n.Members, n.Arguments);
                return;
            case XmlTableNode n:
                Fields(n.Input, n.Path, n.Passing, n.Relation, n.Alias, n.Shape, n.Columns);
                return;
            default:
                throw new KordaOrmException("KORM-MODEL-001", "Fingerprint", "Unknown structural metadata in the SQL graph.");
        }
    }

    internal static void ValidateResult(ResultShape result)
    {
        var visited = new HashSet<NestedShapeDescriptor>(ReferenceEqualityComparer.Instance);
        foreach (var member in result.Members) Validate(member.Kind, member.Nested, member.Width);

        void Validate(ResultMemberKind kind, NestedShapeDescriptor? nested, int? width)
        {
            if (!Enum.IsDefined(kind) || (kind == ResultMemberKind.Scalar) != (nested is null))
                throw Diagnostics.Conflict();
            if (nested is null) return;
            if ((kind is ResultMemberKind.RequiredRow or ResultMemberKind.OptionalRow && width.HasValue &&
                    nested.RowColumns.Length != width) ||
                (kind == ResultMemberKind.RequiredRow && nested.Presence != NestedPresencePolicy.Required) ||
                (kind == ResultMemberKind.OptionalRow && nested.Presence == NestedPresencePolicy.Required))
                throw Diagnostics.Conflict();
            if (!visited.Add(nested)) return;
            var end = nested.RowMembers.IsEmpty ? (nested.Presence == NestedPresencePolicy.Required ? 0 : 1)
                : (long)nested.RowMembers[^1].FirstOrdinal + nested.RowMembers[^1].Width;
            if (end != nested.RowColumns.Length || nested.Budget is null || string.IsNullOrWhiteSpace(nested.Id) ||
                string.IsNullOrWhiteSpace(nested.MappingId))
                throw Diagnostics.Conflict();
            foreach (var member in nested.RowMembers) Validate(member.Kind, member.Nested, member.Width);
            foreach (var cell in nested.JsonMembers)
            {
                if (string.IsNullOrEmpty(cell.Name) || cell.LogicalType is null) throw Diagnostics.Conflict();
                Validate(cell.Kind, cell.Nested, null);
            }
        }
    }
}
