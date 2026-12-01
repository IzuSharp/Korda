using System.Collections.Immutable;

namespace Korda.Orm;

// Exhaustive typed traversal of the Contracts graph. DDL defaults, RETURNING,
// nested queries, window offsets and MERGE conditions use the same scalar passes.
internal class SqlTreeRewriter
{
    // Preserve shared source occurrences when the same subtree is reached twice.
    private readonly Dictionary<SqlNode, SqlNode> rewritten = new(ReferenceEqualityComparer.Instance);

    internal SqlNode Visit(SqlNode node)
    {
        if (rewritten.TryGetValue(node, out var known)) return known;
        var result = RewriteNode(node);
        rewritten.Add(node, result);
        return result;
    }

    protected virtual SqlNode RewriteNode(SqlNode node) => Children(node);
    private SqlNode? Optional(SqlNode? node) => node is null ? null : Visit(node);
    private QueryNode? Optional(QueryNode? node) => node is null ? null : (QueryNode)Visit(node);

    private static ImmutableArray<T> Map<T>(ImmutableArray<T> values, Func<T, T> transform)
    {
        if (values.IsEmpty) return values;
        ImmutableArray<T>.Builder? changed = null;
        for (int i = 0; i < values.Length; i++)
        {
            var value = transform(values[i]);
            if (ReferenceEquals(value, values[i]) ||
                (typeof(T).IsValueType && EqualityComparer<T>.Default.Equals(value, values[i]))) continue;
            changed ??= values.ToBuilder();
            changed[i] = value;
        }
        return changed?.MoveToImmutable() ?? values;
    }

    private WindowBound Rewrite(WindowBound bound)
    {
        if (bound.OffsetExpression is not {} old) return bound;
        var expression = Visit(old);
        if (ReferenceEquals(expression, old)) return bound;
        var field = new Field<long>(SqlTypes.Int64, expression, bound.Captured);
        return bound.Kind == WindowBoundKind.Preceding ? WindowBound.Preceding(field) : WindowBound.Following(field);
    }

    private DdlAction Rewrite(DdlAction node) => node switch
    {
        AddColumn n => RewriteAddColumn(n),
        AddEnumExpression n => RewriteAddEnumExpression(n),
        AddConstraint n => RewriteAddConstraint(n),
        AlterIndexOn n => n,
        AlterTableActions n => RewriteAlterTableActions(n),
        ChangeColumnDefinition n => RewriteChangeColumnDefinition(n),
        ChangeColumnIdentity n => n,
        ChangeColumnType n => RewriteChangeColumnType(n),
        ChangeConstraintEnforcement n => n,
        ChangeDefault n => RewriteChangeDefault(n),
        ChangeDomainNullability n => n,
        ChangeEnumLabel n => n,
        ChangeGeneratedExpression n => RewriteChangeGeneratedExpression(n),
        ChangeNamespace n => n,
        ChangeNullability n => n,
        ChangeOwner n => n,
        ChangeTableComment n => n,
        CommentOn n => n,
        DefineComposite n => RewriteDefineComposite(n),
        DefineDomain n => RewriteDefineDomain(n),
        DefineEnum n => n,
        DefineEnumExpressions n => RewriteDefineEnumExpressions(n),
        DefineIndex n => RewriteDefineIndex(n),
        DefineNamespace n => n,
        DefineSequence n => RewriteDefineSequence(n),
        DefineTable n => RewriteDefineTable(n),
        DefineView n => RewriteDefineView(n),
        DropColumn n => n,
        DropConstraint n => n,
        DropKey n => n,
        DropObject n => n,
        PendingDdlSelection n => n,
        Privileges n => n,
        RenameColumn n => n,
        RenameConstraint n => n,
        RenameConstraintIfExists n => n,
        RenameEnumLabel n => n,
        RenameEnumExpression n => RewriteRenameEnumExpression(n),
        RenameIndex n => n,
        RenameObject n => n,
        RestartSequence n => RewriteRestartSequence(n),
        TruncateTables n => n,
        _ => throw new KordaOrmException("KORM-MODEL-001", "Expansion", "Unrecognised DdlAction variant.")
    };

    private InsertSource Rewrite(InsertSource node) => node switch
    {
        DefaultValuesSource n => n,
        QuerySource n => RewriteQuerySource(n),
        ValuesSource n => RewriteValuesSource(n),
        _ => throw new KordaOrmException("KORM-MODEL-001", "Expansion", "Unrecognised InsertSource variant.")
    };

    private MergeAction Rewrite(MergeAction node) => node switch
    {
        MergeDelete n => n,
        MergeDoNothing n => n,
        MergeInsert n => RewriteMergeInsert(n),
        MergeUpdate n => RewriteMergeUpdate(n),
        _ => throw new KordaOrmException("KORM-MODEL-001", "Expansion", "Unrecognised MergeAction variant.")
    };

    internal SqlNode Children(SqlNode node) => node switch
    {
        QualifiedAsteriskNode or NoConditionNode or DomainValueNode => node,
        DataChangeDeltaNode n => RewriteDelta(n),
        DefaultNode n => n,
        TryCastNode n => RewriteTryCast(n),
        CollatedNode n => RewriteCollated(n),
        SqlFragmentTableNode n => RewriteFragmentTable(n),
        SqlFragmentQueryNode n => RewriteFragmentQuery(n),
        SqlFragmentNode n => RewriteFragment(n),
        SqlPartListNode n => RewriteParts(n),
        SqlFragmentCommandNode n => RewriteCommandFragment(n),
        SqlFragmentStorageNode n => RewriteStorageFragment(n),
        AggregateCallNode n => RewriteAggregateCallNode(n),
        AliasNode n => RewriteAliasNode(n),
        ArithmeticNode n => RewriteArithmeticNode(n),
        ArrayContainsNode n => RewriteArrayContainsNode(n),
        ArrayElementNode n => RewriteArrayElementNode(n),
        BetweenNode n => RewriteBetweenNode(n),
        CaseNode n => RewriteCaseNode(n),
        CastNode n => RewriteCastNode(n),
        PhysicalLocatorNode n => RewriteLocator(n),
        ColumnNode n => n,
        CompareNode n => RewriteCompareNode(n),
        ControlStatementNode n => RewriteControl(n),
        CteDefinitionNode n => RewriteCteDefinitionNode(n),
        CteReferenceNode n => n,
        DdlCommandNode n => RewriteDdlCommandNode(n),
        DeleteNode n => RewriteDeleteNode(n),
        TableProjectionNode n => RewriteTableProjection(n),
        DerivedTableNode n => RewriteDerivedTableNode(n),
        ExcludedNode n => n,
        ExistsNode n => RewriteExistsNode(n),
        SelectNullTestNode n => RewriteSelectNullTest(n),
        FunctionNode n => RewriteFunctionNode(n),
        GroupingNode n => RewriteGroupingNode(n),
        InNode n => RewriteInNode(n),
        InSubqueryNode n => RewriteInSubqueryNode(n),
        InsertNode n => RewriteInsertNode(n),
        JoinedRelationNode n => RewriteJoinedRelation(n),
        JoinNode n => RewriteJoinNode(n),
        JsonConstructionNode n => RewriteJsonConstructionNode(n),
        JsonExistsNode n => RewriteJsonExistsNode(n),
        JsonPathNode n => n,
        JsonTableNode n => RewriteJsonTableNode(n),
        JsonTextNode n => RewriteJsonTextNode(n),
        JsonValueNode n => RewriteJsonValueNode(n),
        JunctionNode n => RewriteJunctionNode(n),
        KeyedMergeNode n => RewriteKeyedMergeNode(n),
        LikeNode n => RewriteLikeNode(n),
        IdentifierPartNode or KeywordPartNode => node,
        LiteralNode n => n,
        MergeNode n => RewriteMergeNode(n),
        NamedFunctionNode n => RewriteNamedFunctionNode(n),
        NamedWindowNode n => RewriteNamedWindowNode(n),
        NestedMultisetNode n => RewriteNestedMultisetNode(n),
        NestedOptionalRowNode n => RewriteNestedOptionalRowNode(n),
        NestedRowNode n => RewriteNestedRowNode(n),
        NotNode n => RewriteNotNode(n),
        NullTestNode n => RewriteNullTestNode(n),
        NullabilityNode n => RewriteNullabilityNode(n),
        OverNode n => RewriteOverNode(n),
        ParameterNode n => n,
        PredicateNode n => RewritePredicateNode(n),
        QuantifiedComparisonNode n => RewriteQuantifiedComparisonNode(n),
        RangeContainsNode n => RewriteRangeContainsNode(n),
        NoTableNode n => n,
        RelationDecorationNode n => RewriteRelationDecorationNode(n),
        ReturningProjectionNode n => RewriteReturningProjectionNode(n),
        RowCompareNode n => RewriteRowCompareNode(n),
        RowInNode n => RewriteRowInNode(n),
        RowNullTestNode n => RewriteRowNullTestNode(n),
        RowValueNode n => RewriteRowValueNode(n),
        SQLLambdaNode n => RewriteSQLLambdaNode(n),
        ScalarSubqueryNode n => RewriteScalarSubqueryNode(n),
        SeekNode n => RewriteSeekNode(n),
        SelectNode n => RewriteSelectNode(n),
        SequenceValueNode n => n,
        SetNode n => RewriteSetNode(n),
        SqlVariableNode n => n,
        StatementBlockNode n => RewriteBlock(n),
        StatementSequenceNode n => RewriteStatementSequenceNode(n),
        TableFunctionNode n => RewriteTableFunctionNode(n),
        TableNode n => n,
        TruthNode n => n,
        UdtConstructorNode n => RewriteUdtConstructorNode(n),
        UdtMemberNode n => RewriteUdtMemberNode(n),
        UpdateNode n => RewriteUpdateNode(n),
        WindowCallNode n => RewriteWindowCallNode(n),
        WindowNode n => RewriteWindowNode(n),
        XmlConstructionNode n => RewriteXmlConstructionNode(n),
        XmlTableNode n => RewriteXmlTableNode(n),
        _ => Unknown(node)
    };

    protected virtual SqlNode Unknown(SqlNode node) =>
        throw new KordaOrmException("KORM-MODEL-001", "Expansion", "Unrecognised SqlNode variant.");

    private DataChangeDeltaNode RewriteDelta(DataChangeDeltaNode node)
    {
        var changed = (DmlNode)Visit(node.Mutation);
        return ReferenceEquals(changed, node.Mutation) ? node : node with { Mutation = changed };
    }

    private CollatedNode RewriteCollated(CollatedNode node)
    {
        var value = Visit(node.Value);
        return ReferenceEquals(value, node.Value) ? node : node with { Value = value };
    }

    private TryCastNode RewriteTryCast(TryCastNode node)
    {
        var value = Visit(node.Value);
        return ReferenceEquals(value, node.Value) ? node : node with { Value = value };
    }

    private TableProjectionNode RewriteTableProjection(TableProjectionNode node)
    {
        var source = Visit(node.Source);
        var predicate = Optional(node.Predicate);
        return ReferenceEquals(source, node.Source) && ReferenceEquals(predicate, node.Predicate)
            ? node : node with { Source = source, Predicate = predicate };
    }

    private SqlFragmentQueryNode RewriteFragmentQuery(SqlFragmentQueryNode node)
    {
        var fragment = (SqlFragmentNode)Visit(node.Fragment);
        return ReferenceEquals(fragment, node.Fragment) ? node : node with { Fragment = fragment };
    }

    private SqlNode RewriteLocator(PhysicalLocatorNode node)
    {
        var value = Visit(node.Column);
        if (ReferenceEquals(value, node.Column)) return node;
        // A derived projection already contains the physical value and carries its own qualifier.
        return value is ColumnNode column && column.Relation == node.Table.Relation
            ? node with { Column = column } : value;
    }

    private SqlFragmentTableNode RewriteFragmentTable(SqlFragmentTableNode node)
    {
        var fragment = (SqlFragmentNode)Visit(node.Fragment);
        return ReferenceEquals(fragment, node.Fragment) ? node : node with { Fragment = fragment };
    }

    private SqlFragmentCommandNode RewriteCommandFragment(SqlFragmentCommandNode node)
    {
        var fragment = (SqlFragmentNode)Visit(node.Fragment);
        return ReferenceEquals(fragment,node.Fragment) ? node : node with { Fragment = fragment };
    }

    private SqlFragmentStorageNode RewriteStorageFragment(SqlFragmentStorageNode node)
    {
        var fragment = (SqlFragmentNode)Visit(node.Fragment);
        return ReferenceEquals(fragment,node.Fragment) ? node : node with { Fragment = fragment };
    }

    private SqlPartListNode RewriteParts(SqlPartListNode node)
    {
        var items = Map(node.Parts, item => Visit(item));
        return items == node.Parts ? node : node with { Parts = items };
    }

    private SqlFragmentNode RewriteFragment(SqlFragmentNode node)
    {
        var children = Map(node.Children, Visit);
        return children == node.Children ? node : node with { Children = children };
    }

    private TableElement Rewrite(TableElement node) => node switch
    {
        TableColumnElement n => RewriteTableColumnElement(n),
        TableConstraintElement n => RewriteTableConstraintElement(n),
        TableIndexElement n => RewriteTableIndexElement(n),
        TableOutputName n => n,
        _ => throw new KordaOrmException("KORM-MODEL-001", "Expansion", "Unrecognised TableElement variant.")
    };

    private AssignmentNode Rewrite(AssignmentNode n) => RewriteAssignmentNode(n);

    private UpdateAssignment Rewrite(UpdateAssignment n) => n switch
    {
        AssignmentNode scalar => Rewrite(scalar),
        RowAssignmentNode row => RewriteRowAssignment(row),
        _ => throw new KordaOrmException("KORM-MODEL-001", "UpdateAssignment", "Unknown assignment kind.")
    };

    private RowAssignmentNode RewriteRowAssignment(RowAssignmentNode row)
    {
        var target = (RowValueNode)Visit(row.Target);
        var value = Visit(row.Value);
        return ReferenceEquals(target, row.Target) && ReferenceEquals(value, row.Value) ? row :
            row with { Target = target, Value = value };
    }


    private CaseBranchNode Rewrite(CaseBranchNode n) => RewriteCaseBranchNode(n);

    private ConflictNode Rewrite(ConflictNode n) => RewriteConflictNode(n);

    private ConflictTargetNode Rewrite(ConflictTargetNode n) => RewriteConflictTargetNode(n);

    private DdlColumn Rewrite(DdlColumn n) => RewriteDdlColumn(n);

    private DdlConstraint Rewrite(DdlConstraint n) => RewriteDdlConstraint(n);

    private DistinctSpecNode Rewrite(DistinctSpecNode n) => RewriteDistinctSpecNode(n);

    private DocumentMemberNode Rewrite(DocumentMemberNode n) => RewriteDocumentMemberNode(n);

    private DocumentOutcome Rewrite(DocumentOutcome n) => RewriteDocumentOutcome(n);

    private DocumentTableColumn Rewrite(DocumentTableColumn n) => RewriteDocumentTableColumn(n);

    private JoinConstraintNode Rewrite(JoinConstraintNode n) => RewriteJoinConstraintNode(n);

    private MergeClause Rewrite(MergeClause n) => RewriteMergeClause(n);

    private ProjectionItem Rewrite(ProjectionItem n) => RewriteProjectionItem(n);

    private SampleNode Rewrite(SampleNode n) => RewriteSampleNode(n);

    private SequenceOption Rewrite(SequenceOption n) => RewriteSequenceOption(n);

    private SortNode Rewrite(SortNode n) => RewriteSortNode(n);

    private WindowFrameNode Rewrite(WindowFrameNode n) => RewriteWindowFrameNode(n);

    private AddColumn RewriteAddColumn(AddColumn n)
    {
        var newColumn = Rewrite(n.Column);
        if (ReferenceEquals(newColumn, n.Column)) return n;
        return n with { Column = newColumn };
    }

    private AddConstraint RewriteAddConstraint(AddConstraint n)
    {
        var newConstraint = Rewrite(n.Constraint);
        if (ReferenceEquals(newConstraint, n.Constraint)) return n;
        return n with { Constraint = newConstraint };
    }

    private AggregateCallNode RewriteAggregateCallNode(AggregateCallNode n)
    {
        var newArguments = Map(n.Arguments, item => Visit(item));
        var newFilter = Optional(n.Filter);
        var newWithinGroup = Map(n.WithinGroup, item => Rewrite(item));
        if (newArguments == n.Arguments &&
            ReferenceEquals(newFilter, n.Filter) &&
            newWithinGroup == n.WithinGroup) return n;
        return n with { Arguments = newArguments, Filter = newFilter, WithinGroup = newWithinGroup };
    }

    private AliasNode RewriteAliasNode(AliasNode n)
    {
        var newExpression = Visit(n.Expression);
        if (ReferenceEquals(newExpression, n.Expression)) return n;
        return n with { Expression = newExpression };
    }

    private AddEnumExpression RewriteAddEnumExpression(AddEnumExpression action)
    {
        var label = Visit(action.Label);
        return ReferenceEquals(label, action.Label) ? action : action with { Label = label };
    }

    private DefineEnumExpressions RewriteDefineEnumExpressions(DefineEnumExpressions action)
    {
        var labels = Map(action.Labels, Visit);
        return labels == action.Labels ? action : action with { Labels = labels };
    }

    private RenameEnumExpression RewriteRenameEnumExpression(RenameEnumExpression action)
    {
        var oldLabel = Visit(action.OldLabel);
        var newLabel = Visit(action.NewLabel);
        return ReferenceEquals(oldLabel, action.OldLabel) && ReferenceEquals(newLabel, action.NewLabel)
            ? action : action with { OldLabel = oldLabel, NewLabel = newLabel };
    }

    private AlterTableActions RewriteAlterTableActions(AlterTableActions n)
    {
        var newActions = Map(n.Actions, item => Rewrite(item));
        if (newActions == n.Actions) return n;
        return n with { Actions = newActions };
    }

    private ArithmeticNode RewriteArithmeticNode(ArithmeticNode n)
    {
        var newLeft = Visit(n.Left);
        var newRight = Optional(n.Right);
        if (ReferenceEquals(newLeft, n.Left) &&
            ReferenceEquals(newRight, n.Right)) return n;
        return n with { Left = newLeft, Right = newRight };
    }

    private ArrayContainsNode RewriteArrayContainsNode(ArrayContainsNode n)
    {
        var newArray = Visit(n.Array);
        var newValue = Visit(n.Value);
        if (ReferenceEquals(newArray, n.Array) &&
            ReferenceEquals(newValue, n.Value)) return n;
        return n with { Array = newArray, Value = newValue };
    }

    private ArrayElementNode RewriteArrayElementNode(ArrayElementNode n)
    {
        var newArray = Visit(n.Array);
        var newIndex = Visit(n.Index);
        if (ReferenceEquals(newArray, n.Array) &&
            ReferenceEquals(newIndex, n.Index)) return n;
        return n with { Array = newArray, Index = newIndex };
    }

    private AssignmentNode RewriteAssignmentNode(AssignmentNode n)
    {
        var newTarget = (ColumnNode)Visit(n.Target);
        var newValue = Visit(n.Value);
        if (ReferenceEquals(newTarget, n.Target) &&
            ReferenceEquals(newValue, n.Value)) return n;
        return n with { Target = newTarget, Value = newValue };
    }

    private BetweenNode RewriteBetweenNode(BetweenNode n)
    {
        var newValue = Visit(n.Value);
        var newLower = Visit(n.Lower);
        var newUpper = Visit(n.Upper);
        if (ReferenceEquals(newValue, n.Value) &&
            ReferenceEquals(newLower, n.Lower) &&
            ReferenceEquals(newUpper, n.Upper)) return n;
        return n with { Value = newValue, Lower = newLower, Upper = newUpper };
    }

    private CaseBranchNode RewriteCaseBranchNode(CaseBranchNode n)
    {
        var newTest = Visit(n.Test);
        var newResult = Visit(n.Result);
        if (ReferenceEquals(newTest, n.Test) &&
            ReferenceEquals(newResult, n.Result)) return n;
        return n with { Test = newTest, Result = newResult };
    }

    private CaseNode RewriteCaseNode(CaseNode n)
    {
        var newOperand = Optional(n.Operand);
        var newBranches = Map(n.Branches, item => Rewrite(item));
        var newElse = Optional(n.Else);
        if (ReferenceEquals(newOperand, n.Operand) &&
            newBranches == n.Branches &&
            ReferenceEquals(newElse, n.Else)) return n;
        return n with { Operand = newOperand, Branches = newBranches, Else = newElse };
    }

    private CastNode RewriteCastNode(CastNode n)
    {
        var newValue = Visit(n.Value);
        if (ReferenceEquals(newValue, n.Value)) return n;
        return n with { Value = newValue };
    }

    private ChangeColumnDefinition RewriteChangeColumnDefinition(ChangeColumnDefinition n)
    {
        var newColumn = Rewrite(n.Column);
        if (ReferenceEquals(newColumn, n.Column)) return n;
        return n with { Column = newColumn };
    }

    private ChangeColumnType RewriteChangeColumnType(ChangeColumnType n)
    {
        var newUsing = Optional(n.Using);
        if (ReferenceEquals(newUsing, n.Using)) return n;
        return n with { Using = newUsing };
    }

    private ChangeDefault RewriteChangeDefault(ChangeDefault n)
    {
        var newDefaultValue = Optional(n.DefaultValue);
        if (ReferenceEquals(newDefaultValue, n.DefaultValue)) return n;
        return n with { DefaultValue = newDefaultValue };
    }

    private ChangeGeneratedExpression RewriteChangeGeneratedExpression(ChangeGeneratedExpression n)
    {
        var newGeneration = Optional(n.Generation);
        if (ReferenceEquals(newGeneration, n.Generation)) return n;
        return n with { Generation = newGeneration };
    }

    private CompareNode RewriteCompareNode(CompareNode n)
    {
        var newLeft = Visit(n.Left);
        var newRight = Visit(n.Right);
        if (ReferenceEquals(newLeft, n.Left) &&
            ReferenceEquals(newRight, n.Right)) return n;
        return n with { Left = newLeft, Right = newRight };
    }

    private ConflictNode RewriteConflictNode(ConflictNode n)
    {
        var newTarget = Rewrite(n.Target);
        var newAssignments = Map(n.Assignments, item => Rewrite(item));
        var newUpdateWhere = Optional(n.UpdateWhere);
        if (ReferenceEquals(newTarget, n.Target) &&
            newAssignments == n.Assignments &&
            ReferenceEquals(newUpdateWhere, n.UpdateWhere)) return n;
        return n with { Target = newTarget, Assignments = newAssignments, UpdateWhere = newUpdateWhere };
    }

    private ConflictTargetNode RewriteConflictTargetNode(ConflictTargetNode n)
    {
        var newColumns = Map(n.Columns, item => (ColumnNode)Visit(item));
        var newPredicate = Optional(n.Predicate);
        if (newColumns == n.Columns &&
            ReferenceEquals(newPredicate, n.Predicate)) return n;
        return n with { Columns = newColumns, Predicate = newPredicate };
    }

    private CteDefinitionNode RewriteCteDefinitionNode(CteDefinitionNode n)
    {
        var newBody = Visit(n.Body);
        if (ReferenceEquals(newBody, n.Body)) return n;
        return n with { Body = newBody };
    }

    private DdlColumn RewriteDdlColumn(DdlColumn n)
    {
        var newDefault = Optional(n.Default);
        var newGeneratedExpression = Optional(n.GeneratedExpression);
        if (ReferenceEquals(newDefault, n.Default) &&
            ReferenceEquals(newGeneratedExpression, n.GeneratedExpression)) return n;
        return n with { Default = newDefault, GeneratedExpression = newGeneratedExpression };
    }

    private ControlStatementNode RewriteControl(ControlStatementNode node)
    {
        var value = Optional(node.Value);
        return ReferenceEquals(node.Value, value) ? node : new(node.Operation, node.Name, value);
    }

    private StatementBlockNode RewriteBlock(StatementBlockNode node)
    {
        var statements = Map(node.Statements, Visit);
        return statements == node.Statements ? node : new(statements);
    }

    private DdlCommandNode RewriteDdlCommandNode(DdlCommandNode n)
    {
        var newActions = Map(n.Actions, item => Rewrite(item));
        if (newActions == n.Actions) return n;
        return n with { Actions = newActions };
    }

    private DdlConstraint RewriteDdlConstraint(DdlConstraint n)
    {
        var newCheck = Optional(n.Check);
        if (ReferenceEquals(newCheck, n.Check)) return n;
        return n with { Check = newCheck };
    }

    private DefineComposite RewriteDefineComposite(DefineComposite n)
    {
        var newAttributes = Map(n.Attributes, item => Rewrite(item));
        if (newAttributes == n.Attributes) return n;
        return n with { Attributes = newAttributes };
    }

    private DefineDomain RewriteDefineDomain(DefineDomain n)
    {
        var newDefault = Optional(n.Default);
        var newConstraints = Map(n.Constraints, item => Rewrite(item));
        if (ReferenceEquals(newDefault, n.Default) &&
            newConstraints == n.Constraints) return n;
        return n with { Default = newDefault, Constraints = newConstraints };
    }

    private DefineIndex RewriteDefineIndex(DefineIndex n)
    {
        var newKeys = Map(n.Keys, item => Rewrite(item));
        var newPredicate = Optional(n.Predicate);
        if (newKeys == n.Keys &&
            ReferenceEquals(newPredicate, n.Predicate)) return n;
        return n with { Keys = newKeys, Predicate = newPredicate };
    }

    private DefineSequence RewriteDefineSequence(DefineSequence n)
    {
        var newStart = Rewrite(n.Start);
        var newIncrement = Rewrite(n.Increment);
        var newMin = Rewrite(n.Min);
        var newMax = Rewrite(n.Max);
        var newCache = Rewrite(n.Cache);
        var restartWith = Optional(n.RestartWith);
        if (ReferenceEquals(newStart, n.Start) &&
            ReferenceEquals(newIncrement, n.Increment) &&
            ReferenceEquals(newMin, n.Min) &&
            ReferenceEquals(newMax, n.Max) &&
            ReferenceEquals(newCache, n.Cache) && ReferenceEquals(restartWith, n.RestartWith)) return n;
        return n with { Start = newStart, Increment = newIncrement, Min = newMin, Max = newMax, Cache = newCache, RestartWith = restartWith };
    }

    private DefineTable RewriteDefineTable(DefineTable n)
    {
        var newElements = Map(n.Elements, item => Rewrite(item));
        var newAs = Optional(n.As);
        var storage = (SqlFragmentStorageNode?)Optional(n.Storage);
        if (newElements == n.Elements && ReferenceEquals(storage,n.Storage) &&
            ReferenceEquals(newAs, n.As)) return n;
        return n with { Elements = newElements, As = newAs, Storage = storage };
    }

    private DefineView RewriteDefineView(DefineView n)
    {
        var newAs = Optional(n.As);
        if (ReferenceEquals(newAs, n.As)) return n;
        return n with { As = newAs };
    }

    private DeleteNode RewriteDeleteNode(DeleteNode n)
    {
        var newTarget = (TableNode)Visit(n.Target);
        var newUsing = Map(n.Using, item => Visit(item));
        var newWhere = Optional(n.Where);
        var newOrder = Map(n.OrderBy, Rewrite);
        var newLimit = Optional(n.Limit);
        var newReturning = n.Returning is null ? null : (ReturningProjectionNode)Visit(n.Returning);
        var newCtes = Map(n.Ctes, item => (CteDefinitionNode)Visit(item));
        if (ReferenceEquals(newTarget, n.Target) &&
            newUsing == n.Using &&
            ReferenceEquals(newWhere, n.Where) &&
            newOrder == n.OrderBy && ReferenceEquals(newLimit, n.Limit) &&
            ReferenceEquals(newReturning, n.Returning) &&
            newCtes == n.Ctes) return n;
        return n with {
            Target = newTarget,
            Using = newUsing,
            Where = newWhere,
            OrderBy = newOrder,
            Limit = newLimit,
            Returning = newReturning,
            Ctes = newCtes
        };
    }

    private DerivedTableNode RewriteDerivedTableNode(DerivedTableNode n)
    {
        var newQuery = (QueryNode)Visit(n.Query);
        if (ReferenceEquals(newQuery, n.Query)) return n;
        return n with { Query = newQuery };
    }

    private DistinctSpecNode RewriteDistinctSpecNode(DistinctSpecNode n)
    {
        var newKeys = Map(n.Keys, item => Visit(item));
        if (newKeys == n.Keys) return n;
        return n with { Keys = newKeys };
    }

    private DocumentMemberNode RewriteDocumentMemberNode(DocumentMemberNode n)
    {
        var newKey = Visit(n.Key);
        var newValue = Visit(n.Value);
        if (ReferenceEquals(newKey, n.Key) &&
            ReferenceEquals(newValue, n.Value)) return n;
        return n with { Key = newKey, Value = newValue };
    }

    private DocumentOutcome RewriteDocumentOutcome(DocumentOutcome n)
    {
        var newDefaultValue = Optional(n.DefaultValue);
        if (ReferenceEquals(newDefaultValue, n.DefaultValue)) return n;
        return n with { DefaultValue = newDefaultValue };
    }

    private DocumentTableColumn RewriteDocumentTableColumn(DocumentTableColumn n)
    {
        var newOnEmpty = Rewrite(n.OnEmpty);
        var newOnError = Rewrite(n.OnError);
        if (ReferenceEquals(newOnEmpty, n.OnEmpty) &&
            ReferenceEquals(newOnError, n.OnError)) return n;
        return n with { OnEmpty = newOnEmpty, OnError = newOnError };
    }

    private SelectNullTestNode RewriteSelectNullTest(SelectNullTestNode test)
    {
        var query = (QueryNode)Visit(test.Query);
        return ReferenceEquals(query, test.Query) ? test : test with { Query = query };
    }

    private ExistsNode RewriteExistsNode(ExistsNode n)
    {
        var newQuery = (QueryNode)Visit(n.Query);
        if (ReferenceEquals(newQuery, n.Query)) return n;
        return n with { Query = newQuery };
    }

    private FunctionNode RewriteFunctionNode(FunctionNode n)
    {
        var newArguments = Map(n.Arguments, item => Visit(item));
        if (newArguments == n.Arguments) return n;
        return n with { Arguments = newArguments };
    }

    private GroupingNode RewriteGroupingNode(GroupingNode n)
    {
        var newSets = Map(n.Sets, row => Map(row, item => Visit(item)));
        if (newSets == n.Sets) return n;
        return n with { Sets = newSets };
    }

    private InNode RewriteInNode(InNode n)
    {
        var newValue = Visit(n.Value);
        if (ReferenceEquals(newValue, n.Value)) return n;
        return n with { Value = newValue };
    }

    private InSubqueryNode RewriteInSubqueryNode(InSubqueryNode n)
    {
        var newValue = Visit(n.Value);
        var newQuery = (QueryNode)Visit(n.Query);
        if (ReferenceEquals(newValue, n.Value) &&
            ReferenceEquals(newQuery, n.Query)) return n;
        return n with { Value = newValue, Query = newQuery };
    }

    private InsertNode RewriteInsertNode(InsertNode n)
    {
        var newTarget = (TableNode)Visit(n.Target);
        var newColumns = Map(n.Columns, item => (ColumnNode)Visit(item));
        var newSource = n.Source is null ? null : Rewrite(n.Source);
        var newConflict = n.Conflict is null ? null : Rewrite(n.Conflict);
        var newReturning = n.Returning is null ? null : (ReturningProjectionNode)Visit(n.Returning);
        var newCtes = Map(n.Ctes, item => (CteDefinitionNode)Visit(item));
        if (ReferenceEquals(newTarget, n.Target) &&
            newColumns == n.Columns &&
            ReferenceEquals(newSource, n.Source) &&
            ReferenceEquals(newConflict, n.Conflict) &&
            ReferenceEquals(newReturning, n.Returning) &&
            newCtes == n.Ctes) return n;
        return n with {
            Target = newTarget,
            Columns = newColumns,
            Source = newSource,
            Conflict = newConflict,
            Returning = newReturning,
            Ctes = newCtes
        };
    }

    private JoinConstraintNode RewriteJoinConstraintNode(JoinConstraintNode n)
    {
        var newPredicate = Optional(n.Predicate);
        var newUsing = Map(n.Using, item => (ColumnNode)Visit(item));
        var newKeys = Map(n.Keys, item => Rewrite(item));
        if (ReferenceEquals(newPredicate, n.Predicate) &&
            newUsing == n.Using &&
            newKeys == n.Keys) return n;
        return n with { Predicate = newPredicate, Using = newUsing, Keys = newKeys };
    }

    private JoinedRelationNode RewriteJoinedRelation(JoinedRelationNode node)
    {
        var left = Visit(node.Left);
        var join = (JoinNode)Visit(node.Join);
        var filter = Optional(node.Filter);
        return ReferenceEquals(left, node.Left) && ReferenceEquals(join, node.Join) && ReferenceEquals(filter, node.Filter)
            ? node : node with { Left = left, Join = join, Filter = filter };
    }

    private JoinNode RewriteJoinNode(JoinNode n)
    {
        var newRight = Visit(n.Right);
        var newOn = Optional(n.On);
        var newConstraint = n.Constraint is null ? null : Rewrite(n.Constraint);
        var leftPartition = Map(n.LeftPartition, Visit);
        var rightPartition = Map(n.RightPartition, Visit);
        if (ReferenceEquals(newRight, n.Right) && ReferenceEquals(newOn, n.On) &&
            ReferenceEquals(newConstraint, n.Constraint) && leftPartition == n.LeftPartition && rightPartition == n.RightPartition) return n;
        return n with { Right = newRight, On = newOn, Constraint = newConstraint,
            LeftPartition = leftPartition, RightPartition = rightPartition };
    }

    private JsonConstructionNode RewriteJsonConstructionNode(JsonConstructionNode n)
    {
        var newMembers = Map(n.Members, item => Rewrite(item));
        var newArguments = Map(n.Arguments, item => Visit(item));
        var newOnEmpty = Rewrite(n.OnEmpty);
        var newOnError = Rewrite(n.OnError);
        if (newMembers == n.Members &&
            newArguments == n.Arguments &&
            ReferenceEquals(newOnEmpty, n.OnEmpty) &&
            ReferenceEquals(newOnError, n.OnError)) return n;
        return n with { Members = newMembers, Arguments = newArguments, OnEmpty = newOnEmpty, OnError = newOnError };
    }

    private JsonExistsNode RewriteJsonExistsNode(JsonExistsNode n)
    {
        var newDocument = Visit(n.Document);
        var newPath = (JsonPathNode)Visit(n.Path);
        if (ReferenceEquals(newDocument, n.Document) &&
            ReferenceEquals(newPath, n.Path)) return n;
        return n with { Document = newDocument, Path = newPath };
    }

    private JsonTableNode RewriteJsonTableNode(JsonTableNode n)
    {
        var newInput = Visit(n.Input);
        var newColumns = Map(n.Columns, item => Rewrite(item));
        if (ReferenceEquals(newInput, n.Input) &&
            newColumns == n.Columns) return n;
        return n with { Input = newInput, Columns = newColumns };
    }

    private JsonTextNode RewriteJsonTextNode(JsonTextNode n)
    {
        var newDocument = Visit(n.Document);
        var newPath = (JsonPathNode)Visit(n.Path);
        if (ReferenceEquals(newDocument, n.Document) &&
            ReferenceEquals(newPath, n.Path)) return n;
        return n with { Document = newDocument, Path = newPath };
    }

    private JsonValueNode RewriteJsonValueNode(JsonValueNode n)
    {
        var newDocument = Visit(n.Document);
        var newPath = (JsonPathNode)Visit(n.Path);
        if (ReferenceEquals(newDocument, n.Document) &&
            ReferenceEquals(newPath, n.Path)) return n;
        return n with { Document = newDocument, Path = newPath };
    }

    private JunctionNode RewriteJunctionNode(JunctionNode n)
    {
        var newLeft = Visit(n.Left);
        var newRight = Visit(n.Right);
        if (ReferenceEquals(newLeft, n.Left) &&
            ReferenceEquals(newRight, n.Right)) return n;
        return n with { Left = newLeft, Right = newRight };
    }

    private KeyedMergeNode RewriteKeyedMergeNode(KeyedMergeNode n)
    {
        var definitions = Map(n.Ctes, cte => (CteDefinitionNode)Visit(cte));
        var newTarget = (TableNode)Visit(n.Target);
        var newColumns = Map(n.Columns, item => (ColumnNode)Visit(item));
        var newKeys = Map(n.Keys, item => (ColumnNode)Visit(item));
        var newSource = Rewrite(n.Source);
        if (definitions == n.Ctes && ReferenceEquals(newTarget, n.Target) &&
            newColumns == n.Columns &&
            newKeys == n.Keys &&
            ReferenceEquals(newSource, n.Source)) return n;
        return n with { Ctes = definitions, Target = newTarget, Columns = newColumns, Keys = newKeys, Source = newSource };
    }

    private LikeNode RewriteLikeNode(LikeNode n)
    {
        var newValue = Visit(n.Value);
        var newPattern = Visit(n.Pattern);
        if (ReferenceEquals(newValue, n.Value) &&
            ReferenceEquals(newPattern, n.Pattern)) return n;
        return n with { Value = newValue, Pattern = newPattern };
    }

    private MergeClause RewriteMergeClause(MergeClause n)
    {
        var newCondition = Optional(n.Condition);
        var newAction = Rewrite(n.Action);
        if (ReferenceEquals(newCondition, n.Condition) &&
            ReferenceEquals(newAction, n.Action)) return n;
        return n with { Condition = newCondition, Action = newAction };
    }

    private MergeInsert RewriteMergeInsert(MergeInsert n)
    {
        var newColumns = Map(n.Columns, item => (ColumnNode)Visit(item));
        var newValues = Map(n.Values, item => Visit(item));
        if (newColumns == n.Columns &&
            newValues == n.Values) return n;
        return n with { Columns = newColumns, Values = newValues };
    }

    private MergeNode RewriteMergeNode(MergeNode n)
    {
        var newCtes = Map(n.Ctes, item => (CteDefinitionNode)Visit(item));
        var newTarget = (TableNode)Visit(n.Target);
        var newSource = Visit(n.Source);
        var newOn = Visit(n.On);
        var newClauses = Map(n.Clauses, item => Rewrite(item));
        var newReturning = n.Returning is null ? null : (ReturningProjectionNode)Visit(n.Returning);
        if (newCtes == n.Ctes &&
            ReferenceEquals(newTarget, n.Target) &&
            ReferenceEquals(newSource, n.Source) &&
            ReferenceEquals(newOn, n.On) &&
            newClauses == n.Clauses &&
            ReferenceEquals(newReturning, n.Returning)) return n;
        return n with {
            Ctes = newCtes,
            Target = newTarget,
            Source = newSource,
            On = newOn,
            Clauses = newClauses,
            Returning = newReturning
        };
    }

    private MergeUpdate RewriteMergeUpdate(MergeUpdate n)
    {
        var newAssignments = Map(n.Assignments, item => Rewrite(item));
        if (newAssignments == n.Assignments) return n;
        return n with { Assignments = newAssignments };
    }

    private NamedFunctionNode RewriteNamedFunctionNode(NamedFunctionNode n)
    {
        var newArguments = Map(n.Arguments, item => Visit(item));
        if (newArguments == n.Arguments) return n;
        return n with { Arguments = newArguments };
    }

    private NamedWindowNode RewriteNamedWindowNode(NamedWindowNode n)
    {
        var newDefinition = (WindowNode)Visit(n.Definition);
        if (ReferenceEquals(newDefinition, n.Definition)) return n;
        return n with { Definition = newDefinition };
    }

    private NestedMultisetNode RewriteNestedMultisetNode(NestedMultisetNode n)
    {
        var newQuery = (QueryNode)Visit(n.Query);
        if (ReferenceEquals(newQuery, n.Query)) return n;
        // A rewrite can move the ordering into a new relation. The aggregate must
        // consume the same keys as its completed source, including their new IDs.
        var newOrder = newQuery switch { SelectNode select => select.OrderBy, SetNode set => set.OrderBy, _ => [] };
        return n with { Query = newQuery, Order = newOrder };
    }

    private NestedOptionalRowNode RewriteNestedOptionalRowNode(NestedOptionalRowNode n)
    {
        var newItems = Map(n.Items, item => Rewrite(item));
        var newPresenceKey = Optional(n.PresenceKey);
        if (newItems == n.Items &&
            ReferenceEquals(newPresenceKey, n.PresenceKey)) return n;
        return n with { Items = newItems, PresenceKey = newPresenceKey };
    }

    private NestedRowNode RewriteNestedRowNode(NestedRowNode n)
    {
        var newItems = Map(n.Items, item => Rewrite(item));
        if (newItems == n.Items) return n;
        return n with { Items = newItems };
    }

    private NotNode RewriteNotNode(NotNode n)
    {
        var newExpression = Visit(n.Expression);
        if (ReferenceEquals(newExpression, n.Expression)) return n;
        return n with { Expression = newExpression };
    }

    private NullTestNode RewriteNullTestNode(NullTestNode n)
    {
        var newExpression = Visit(n.Expression);
        if (ReferenceEquals(newExpression, n.Expression)) return n;
        return n with { Expression = newExpression };
    }

    private NullabilityNode RewriteNullabilityNode(NullabilityNode n)
    {
        var newValue = Visit(n.Value);
        if (ReferenceEquals(newValue, n.Value)) return n;
        return n with { Value = newValue };
    }

    private OverNode RewriteOverNode(OverNode n)
    {
        var newFunction = Visit(n.Function);
        var newInlineWindow = n.InlineWindow is null ? null : (WindowNode)Visit(n.InlineWindow);
        if (ReferenceEquals(newFunction, n.Function) &&
            ReferenceEquals(newInlineWindow, n.InlineWindow)) return n;
        return n with { Function = newFunction, InlineWindow = newInlineWindow };
    }

    private PredicateNode RewritePredicateNode(PredicateNode n)
    {
        var newArguments = Map(n.Arguments, item => Visit(item));
        if (newArguments == n.Arguments) return n;
        return n with { Arguments = newArguments };
    }

    private ProjectionItem RewriteProjectionItem(ProjectionItem n)
    {
        var newExpression = Visit(n.Expression);
        if (ReferenceEquals(newExpression, n.Expression)) return n;
        return n with { Expression = newExpression };
    }

    private QuantifiedComparisonNode RewriteQuantifiedComparisonNode(QuantifiedComparisonNode n)
    {
        var newLeft = Visit(n.Left);
        var newRight = Visit(n.Right);
        if (ReferenceEquals(newLeft, n.Left) &&
            ReferenceEquals(newRight, n.Right)) return n;
        return n with { Left = newLeft, Right = newRight };
    }

    private QuerySource RewriteQuerySource(QuerySource n)
    {
        var newQuery = (QueryNode)Visit(n.Query);
        if (ReferenceEquals(newQuery, n.Query)) return n;
        return n with { Query = newQuery };
    }

    private RangeContainsNode RewriteRangeContainsNode(RangeContainsNode n)
    {
        var newRange = Visit(n.Range);
        var newValue = Visit(n.Value);
        if (ReferenceEquals(newRange, n.Range) &&
            ReferenceEquals(newValue, n.Value)) return n;
        return n with { Range = newRange, Value = newValue };
    }

    private RelationDecorationNode RewriteRelationDecorationNode(RelationDecorationNode n)
    {
        var newSource = Visit(n.Source);
        var newSample = n.Sample is null ? null : Rewrite(n.Sample);
        if (ReferenceEquals(newSource, n.Source) &&
            ReferenceEquals(newSample, n.Sample)) return n;
        return n with { Source = newSource, Sample = newSample };
    }

    private RestartSequence RewriteRestartSequence(RestartSequence n)
    {
        var newWithValue = Optional(n.WithValue);
        if (ReferenceEquals(newWithValue, n.WithValue)) return n;
        return n with { WithValue = newWithValue };
    }

    private ReturningProjectionNode RewriteReturningProjectionNode(ReturningProjectionNode n)
    {
        var newItems = Map(n.Items, item => Rewrite(item));
        if (newItems == n.Items) return n;
        return n with { Items = newItems };
    }

    private RowCompareNode RewriteRowCompareNode(RowCompareNode n)
    {
        var newLeft = (RowValueNode)Visit(n.Left);
        var newRight = (RowValueNode)Visit(n.Right);
        if (ReferenceEquals(newLeft, n.Left) &&
            ReferenceEquals(newRight, n.Right)) return n;
        return n with { Left = newLeft, Right = newRight };
    }

    private RowInNode RewriteRowInNode(RowInNode n)
    {
        var newRow = (RowValueNode)Visit(n.Row);
        var newQuery = (QueryNode)Visit(n.Query);
        if (ReferenceEquals(newRow, n.Row) &&
            ReferenceEquals(newQuery, n.Query)) return n;
        return n with { Row = newRow, Query = newQuery };
    }

    private RowNullTestNode RewriteRowNullTestNode(RowNullTestNode n)
    {
        var newRow = (RowValueNode)Visit(n.Row);
        if (ReferenceEquals(newRow, n.Row)) return n;
        return n with { Row = newRow };
    }

    private RowValueNode RewriteRowValueNode(RowValueNode n)
    {
        var newItems = Map(n.Items, item => Visit(item));
        if (newItems == n.Items) return n;
        return n with { Items = newItems };
    }

    private SQLLambdaNode RewriteSQLLambdaNode(SQLLambdaNode n)
    {
        var newBody = Visit(n.Body);
        if (ReferenceEquals(newBody, n.Body)) return n;
        return n with { Body = newBody };
    }

    private SampleNode RewriteSampleNode(SampleNode n)
    {
        var newSize = Visit(n.Size);
        var newSeed = Optional(n.Seed);
        if (ReferenceEquals(newSize, n.Size) &&
            ReferenceEquals(newSeed, n.Seed)) return n;
        return n with { Size = newSize, Seed = newSeed };
    }

    private ScalarSubqueryNode RewriteScalarSubqueryNode(ScalarSubqueryNode n)
    {
        var newQuery = (QueryNode)Visit(n.Query);
        if (ReferenceEquals(newQuery, n.Query)) return n;
        return n with { Query = newQuery };
    }

    private SeekNode RewriteSeekNode(SeekNode n)
    {
        var newOrder = Map(n.Order, item => Rewrite(item));
        var newKeys = Map(n.Keys, item => Visit(item));
        if (newOrder == n.Order &&
            newKeys == n.Keys) return n;
        return n with { Order = newOrder, Keys = newKeys };
    }

    private SelectNode RewriteSelectNode(SelectNode n)
    {
        var newProjection = Map(n.Projection, item => Rewrite(item));
        var newFrom = Optional(n.From);
        var newJoins = Map(n.Joins, item => (JoinNode)Visit(item));
        var newWhere = Optional(n.Where);
        var newGroupBy = Map(n.GroupBy, item => Visit(item));
        var newHaving = Optional(n.Having);
        var newWindows = Map(n.Windows, item => (NamedWindowNode)Visit(item));
        var newQualify = Optional(n.Qualify);
        var newOrderBy = Map(n.OrderBy, item => Rewrite(item));
        var newLimit = Optional(n.Limit);
        var newOffset = Optional(n.Offset);
        var newDistinct = Rewrite(n.Distinct);
        var newCtes = Map(n.Ctes, item => (CteDefinitionNode)Visit(item));
        var newSeek = n.Seek is null ? null : (SeekNode)Visit(n.Seek);
        if (newProjection == n.Projection &&
            ReferenceEquals(newFrom, n.From) &&
            newJoins == n.Joins &&
            ReferenceEquals(newWhere, n.Where) &&
            newGroupBy == n.GroupBy &&
            ReferenceEquals(newHaving, n.Having) &&
            newWindows == n.Windows &&
            ReferenceEquals(newQualify, n.Qualify) &&
            newOrderBy == n.OrderBy &&
            ReferenceEquals(newLimit, n.Limit) &&
            ReferenceEquals(newOffset, n.Offset) &&
            ReferenceEquals(newDistinct, n.Distinct) &&
            newCtes == n.Ctes &&
            ReferenceEquals(newSeek, n.Seek)) return n;
        return n with {
            Projection = newProjection,
            From = newFrom,
            Joins = newJoins,
            Where = newWhere,
            GroupBy = newGroupBy,
            Having = newHaving,
            Windows = newWindows,
            Qualify = newQualify,
            OrderBy = newOrderBy,
            Limit = newLimit,
            Offset = newOffset,
            Distinct = newDistinct,
            Ctes = newCtes,
            Seek = newSeek
        };
    }

    private SequenceOption RewriteSequenceOption(SequenceOption n)
    {
        var newValue = Optional(n.Value);
        if (ReferenceEquals(newValue, n.Value)) return n;
        return n with { Value = newValue };
    }

    private SetNode RewriteSetNode(SetNode n)
    {
        var newLeft = (QueryNode)Visit(n.Left);
        var newRight = (QueryNode)Visit(n.Right);
        var newOrderBy = Map(n.OrderBy, item => Rewrite(item));
        var newLimit = Optional(n.Limit);
        var newOffset = Optional(n.Offset);
        var newCtes = Map(n.Ctes, item => (CteDefinitionNode)Visit(item));
        if (ReferenceEquals(newLeft, n.Left) &&
            ReferenceEquals(newRight, n.Right) &&
            newOrderBy == n.OrderBy &&
            ReferenceEquals(newLimit, n.Limit) &&
            ReferenceEquals(newOffset, n.Offset) &&
            newCtes == n.Ctes) return n;
        return n with {
            Left = newLeft,
            Right = newRight,
            OrderBy = newOrderBy,
            Limit = newLimit,
            Offset = newOffset,
            Ctes = newCtes
        };
    }

    private SortNode RewriteSortNode(SortNode n)
    {
        var newExpression = Visit(n.Expression);
        if (ReferenceEquals(newExpression, n.Expression)) return n;
        return n with { Expression = newExpression };
    }

    private StatementSequenceNode RewriteStatementSequenceNode(StatementSequenceNode n)
    {
        var newStatements = Map(n.Statements, item => Visit(item));
        if (newStatements == n.Statements) return n;
        return n with { Statements = newStatements };
    }

    private TableColumnElement RewriteTableColumnElement(TableColumnElement n)
    {
        var newColumn = Rewrite(n.Column);
        if (ReferenceEquals(newColumn, n.Column)) return n;
        return n with { Column = newColumn };
    }

    private TableConstraintElement RewriteTableConstraintElement(TableConstraintElement n)
    {
        var newConstraint = Rewrite(n.Constraint);
        if (ReferenceEquals(newConstraint, n.Constraint)) return n;
        return n with { Constraint = newConstraint };
    }

    private TableFunctionNode RewriteTableFunctionNode(TableFunctionNode n)
    {
        var newArguments = Map(n.Arguments, item => Visit(item));
        if (newArguments == n.Arguments) return n;
        return n with { Arguments = newArguments };
    }

    private TableIndexElement RewriteTableIndexElement(TableIndexElement n)
    {
        var newDefinition = (DefineIndex)Rewrite(n.Definition);
        if (ReferenceEquals(newDefinition, n.Definition)) return n;
        return n with { Definition = newDefinition };
    }

    private UdtConstructorNode RewriteUdtConstructorNode(UdtConstructorNode n)
    {
        var newArguments = Map(n.Arguments, item => Visit(item));
        if (newArguments == n.Arguments) return n;
        return n with { Arguments = newArguments };
    }

    private UdtMemberNode RewriteUdtMemberNode(UdtMemberNode n)
    {
        var newSource = Visit(n.Source);
        if (ReferenceEquals(newSource, n.Source)) return n;
        return n with { Source = newSource };
    }

    private UpdateNode RewriteUpdateNode(UpdateNode n)
    {
        var newTarget = (TableNode)Visit(n.Target);
        var newAssignments = Map(n.Assignments, item => Rewrite(item));
        var newFrom = Map(n.From, item => Visit(item));
        var newWhere = Optional(n.Where);
        var newOrder = Map(n.OrderBy, Rewrite);
        var newLimit = Optional(n.Limit);
        var newReturning = n.Returning is null ? null : (ReturningProjectionNode)Visit(n.Returning);
        var newCtes = Map(n.Ctes, item => (CteDefinitionNode)Visit(item));
        if (ReferenceEquals(newTarget, n.Target) &&
            newAssignments == n.Assignments &&
            newFrom == n.From &&
            ReferenceEquals(newWhere, n.Where) &&
            newOrder == n.OrderBy && ReferenceEquals(newLimit, n.Limit) &&
            ReferenceEquals(newReturning, n.Returning) &&
            newCtes == n.Ctes) return n;
        return n with {
            Target = newTarget,
            Assignments = newAssignments,
            From = newFrom,
            Where = newWhere,
            OrderBy = newOrder,
            Limit = newLimit,
            Returning = newReturning,
            Ctes = newCtes
        };
    }

    private ValuesSource RewriteValuesSource(ValuesSource n)
    {
        var newRows = Map(n.Rows, row => Map(row, item => Visit(item)));
        if (newRows == n.Rows) return n;
        return n with { Rows = newRows };
    }

    private WindowCallNode RewriteWindowCallNode(WindowCallNode n)
    {
        var newFunction = Visit(n.Function);
        var newInlineWindow = n.InlineWindow is null ? null : (WindowNode)Visit(n.InlineWindow);
        var newOffset = Optional(n.Offset);
        var newDefault = Optional(n.Default);
        if (ReferenceEquals(newFunction, n.Function) &&
            ReferenceEquals(newInlineWindow, n.InlineWindow) &&
            ReferenceEquals(newOffset, n.Offset) &&
            ReferenceEquals(newDefault, n.Default)) return n;
        return n with {
            Function = newFunction,
            InlineWindow = newInlineWindow,
            Offset = newOffset,
            Default = newDefault
        };
    }

    private WindowFrameNode RewriteWindowFrameNode(WindowFrameNode n)
    {
        var newStart = Rewrite(n.Start);
        var newEnd = Rewrite(n.End);
        if (ReferenceEquals(newStart, n.Start) &&
            ReferenceEquals(newEnd, n.End)) return n;
        return n with { Start = newStart, End = newEnd };
    }

    private WindowNode RewriteWindowNode(WindowNode n)
    {
        var newPartition = Map(n.Partition, item => Visit(item));
        var newOrder = Map(n.Order, item => Rewrite(item));
        var newFrame = n.Frame is null ? null : Rewrite(n.Frame);
        if (newPartition == n.Partition &&
            newOrder == n.Order &&
            ReferenceEquals(newFrame, n.Frame)) return n;
        return n with { Partition = newPartition, Order = newOrder, Frame = newFrame };
    }

    private XmlConstructionNode RewriteXmlConstructionNode(XmlConstructionNode n)
    {
        var newMembers = Map(n.Members, item => Rewrite(item));
        var newArguments = Map(n.Arguments, item => Visit(item));
        if (newMembers == n.Members &&
            newArguments == n.Arguments) return n;
        return n with { Members = newMembers, Arguments = newArguments };
    }

    private XmlTableNode RewriteXmlTableNode(XmlTableNode n)
    {
        var newInput = Visit(n.Input);
        var newColumns = Map(n.Columns, item => Rewrite(item));
        if (ReferenceEquals(newInput, n.Input) &&
            newColumns == n.Columns) return n;
        return n with { Input = newInput, Columns = newColumns };
    }
}
