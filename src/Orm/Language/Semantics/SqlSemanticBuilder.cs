using System.Collections.Immutable;

namespace Korda.Orm;

// Both frontends construct the same non-generic nodes. Values and Roslyn symbols
// stay with the caller and cannot enter these structural factories.
internal static partial class SqlSemanticBuilder
{
    internal static ParameterNode Parameter(SlotId slot, SqlTypeDescriptor type) => new(slot, type);

    internal static ParameterNode Parameter<T>(Param<T> slot) => new(slot.Id, slot.Type.Descriptor)
    { DeclaredName = slot.IsNamed ? slot.Name : null };

    internal static LiteralNode Literal(TypedLiteral value, SqlTypeDescriptor type) => new(value, type);

    internal static AliasNode Alias(SqlNode expression, string alias) => new(expression, SqlName.Segment(alias));

    internal static ColumnNode Column(RelationId relation, SqlName name, SqlTypeDescriptor type,
        string? conversionId = null) => new(relation, name, type, conversionId);

    internal static TruthNode Truth(bool? value) => new(value);

    internal static CompareNode Compare(ComparisonKind comparison, SqlNode left, SqlNode right) =>
        new(comparison, left, right);

    internal static JunctionNode Junction(BooleanKind operation, SqlNode left, SqlNode right) =>
        new(operation, left, right);

    internal static NotNode Not(SqlNode value) => new(value);

    internal static NullTestNode NullTest(SqlNode value, bool negated) => new(value, negated);

    internal static InNode In(SqlNode value, SlotId listSlot, SqlTypeDescriptor elementType, bool negated) =>
        new(value, listSlot, elementType, negated);

    internal static InSubqueryNode InSubquery(SqlNode value, QueryNode query, bool negated) =>
        new(value, query, negated);

    internal static BetweenNode Between(SqlNode value, SqlNode lower, SqlNode upper, bool negated) =>
        new(value, lower, upper, negated);

    internal static CastNode Cast(SqlNode value, SqlTypeDescriptor resultType, string? conversionId) =>
        new(value, resultType, conversionId);

    internal static NullabilityNode Nullability(SqlNode value, SqlTypeDescriptor resultType, string? conversionId) =>
        new(value, resultType, conversionId);

    // Expressions.
    internal static AggregateCallNode AggregateCall(
        AggregateId operation, ImmutableArray<SqlNode> arguments, bool distinct, SqlNode? filter,
        ImmutableArray<SortNode> withinGroup, SqlTypeDescriptor resultType, string? conversionId) =>
        new(operation, arguments, distinct, filter, withinGroup, resultType, conversionId);

    internal static ArithmeticNode Arithmetic(
        ArithmeticKind operation, SqlNode left, SqlNode? right, SqlTypeDescriptor resultType,
        string? conversionId) =>
        new(operation, left, right, resultType, conversionId);

    internal static CaseNode Case(
        CaseKind caseKind, SqlNode? operand, ImmutableArray<CaseBranchNode> branches, SqlNode? @else,
        SqlTypeDescriptor resultType, string? conversionId) =>
        new(caseKind, operand, branches, @else, resultType, conversionId);

    internal static FunctionNode Function(
        FunctionId function, ImmutableArray<SqlNode> arguments, SqlTypeDescriptor resultType,
        string? conversionId, bool distinct) =>
        new(function, arguments, resultType, conversionId, distinct);

    internal static NamedFunctionNode NamedFunction(
        SqlName name, FunctionCategory category, ImmutableArray<SqlTypeDescriptor> parameterTypes,
        SqlTypeDescriptor resultType, ImmutableArray<SqlNode> arguments, SqlVolatility volatility,
        string capabilityId) =>
        new(name, category, parameterTypes, resultType, arguments, volatility, capabilityId);

    internal static RowValueNode RowValue(
        ImmutableArray<SqlNode> items, ImmutableArray<SqlTypeDescriptor> types,
        ImmutableArray<string?> conversionIds) =>
        new(items, types, conversionIds);

    internal static SQLLambdaNode SqlLambda(
        ImmutableArray<SqlVariable> parameters, SqlNode body, ImmutableArray<SlotId> capturedSlots,
        SqlTypeDescriptor resultType) =>
        new(parameters, body, capturedSlots, resultType);

    // Queries and relations.
    internal static DerivedTableNode DerivedTable(
        QueryNode query, RelationId relation, string alias) =>
        new(query, relation, alias);

    internal static ExistsNode Exists(
        QueryNode query) =>
        new(query);

    internal static JoinNode Join(
        JoinKind joinKind, SqlNode right, SqlNode? @on) =>
        new(joinKind, right, @on);

    internal static OverNode Over(
        SqlNode function, WindowNode? inlineWindow, string? windowName, SqlTypeDescriptor resultType,
        string? conversionId) =>
        new(function, inlineWindow, windowName, resultType, conversionId);

    internal static ScalarSubqueryNode ScalarSubquery(
        QueryNode query, SqlTypeDescriptor resultType, string? conversionId) =>
        new(query, resultType, conversionId);

    internal static SelectNode Select(
        ImmutableArray<ProjectionItem> projection, SqlNode? @from, ImmutableArray<JoinNode> joins,
        SqlNode? @where, ImmutableArray<SqlNode> groupBy, SqlNode? having,
        ImmutableArray<NamedWindowNode> windows, SqlNode? qualify, ImmutableArray<SortNode> orderBy,
        SqlNode? limit, SqlNode? offset, DistinctSpecNode distinct,
        ImmutableArray<CteDefinitionNode> ctes, LockClauseNode? lockClause) =>
        new(projection, @from, joins, @where, groupBy, having, windows, qualify, orderBy, limit, offset,
            distinct, ctes, lockClause);

    internal static SetNode Set(
        SetOperationKind operation, QueryNode left, QueryNode right, ImmutableArray<SortNode> orderBy,
        SqlNode? limit, SqlNode? offset, ImmutableArray<CteDefinitionNode> ctes) =>
        new(operation, left, right, orderBy, limit, offset, ctes);

    internal static TableFunctionNode TableFunction(
        SqlName? name, TableFunctionKind operation, ImmutableArray<SqlNode> arguments,
        ImmutableArray<ResultColumn> columns, bool withOrdinality, string? ordinalityColumn, bool lateral,
        string alias, RelationId relation, string capabilityId) =>
        new(name, operation, arguments, columns, withOrdinality, ordinalityColumn, lateral, alias,
            relation, capabilityId);

    internal static WindowNode Window(
        ImmutableArray<SqlNode> partition, ImmutableArray<SortNode> order, WindowFrameNode? frame,
        string? baseWindowName) =>
        new(partition, order, frame, baseWindowName);

    // Mutations and DDL.
    internal static DdlCommandNode DdlCommand(
        DdlVerb verb, DdlObject @object, SqlName? name, DdlExistence existence,
        ImmutableArray<DdlAction> actions, DdlCommandRequirement requirement) =>
        new(verb, @object, name, existence, actions, requirement);

    internal static DeleteNode Delete(
        TableNode target, ImmutableArray<SqlNode> @using, SqlNode? @where, bool allowAllRows,
        ReturningProjectionNode? returning, ImmutableArray<CteDefinitionNode> ctes) =>
        new(target, @using, @where, allowAllRows, returning, ctes);

    internal static InsertNode Insert(
        TableNode target, ImmutableArray<ColumnNode> columns, InsertSource? source, ConflictNode? conflict,
        ReturningProjectionNode? returning, ImmutableArray<CteDefinitionNode> ctes) =>
        new(target, columns, source, conflict, returning, ctes);

    internal static MergeNode Merge(
        ImmutableArray<CteDefinitionNode> ctes, TableNode target, SqlNode source, SqlNode @on,
        ImmutableArray<MergeClause> clauses, ReturningProjectionNode? returning) =>
        new(ctes, target, source, @on, clauses, returning);

    internal static UpdateNode Update(
        TableNode target, ImmutableArray<AssignmentNode> assignments, ImmutableArray<SqlNode> @from,
        SqlNode? @where, bool allowAllRows, ReturningProjectionNode? returning,
        ImmutableArray<CteDefinitionNode> ctes) =>
        new(target, ImmutableArray<UpdateAssignment>.CastUp(assignments), @from, @where, allowAllRows, returning, ctes);
}

// Generated catalogue entries carry this metadata next to their strongly typed factory.
// Family implementations extend the partial builder; no application code dispatches on IDs.
internal sealed record SemanticOperation(
    string OperationId, string SemanticRecipeId, ImmutableArray<string> OrderedChildRoles,
    string ResultRuleId, NodeKind ResultKind)
{
    public ImmutableArray<string> OrderedChildRoles { get; } = ImmutableArray.Create(OrderedChildRoles.AsSpan());
}
