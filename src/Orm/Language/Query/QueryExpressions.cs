namespace Korda.Orm;

internal static partial class QueryExpressions
{
    // List bindings own a logical slot even when SQL rendering eliminates all physical occurrences.
    internal static IEnumerable<SlotId> CapturedSlots(SqlNode node)
    {
        if (node is ParameterNode parameter) yield return parameter.Slot;
        if (node is InNode list) yield return list.ListSlot;
        if (node is InsertNode { Conflict: { } conflict })
            foreach (var assignment in conflict.Assignments)
                if (assignment.Previous is { } previous)
                    foreach (var slot in AssignmentSlots(previous)) yield return slot;
        foreach (var child in Children(node))
            foreach (var slot in CapturedSlots(child)) yield return slot;
    }

    internal static IEnumerable<SlotId> AssignmentSlots(UpdateAssignment assignment)
    {
        for (UpdateAssignment? current = assignment; current is not null; current = (current as AssignmentNode)?.Previous)
            foreach (var slot in CapturedSlots(current.Value)) yield return slot;
    }

    // Subqueries introduce new grouping contexts. An aggregate evaluated OVER a
    // window is not an ordinary grouping aggregate in the enclosing SELECT.
    internal static bool IsAggregate(SqlNode node) => node is AggregateCallNode
        or NamedFunctionNode { Category: FunctionCategory.Aggregate }
        or FunctionNode { Function: FunctionId.Count or FunctionId.Sum or FunctionId.Avg or FunctionId.Min or FunctionId.Max or FunctionId.Grouping };

    internal static bool IsWindow(SqlNode node) => node is OverNode or WindowCallNode;
    internal static bool ContainsAggregate(SqlNode node) =>
        node is not (QueryNode or NestedMultisetNode) && !IsWindow(node) && (IsAggregate(node) || Children(node).Any(ContainsAggregate));
    internal static bool ContainsWindow(SqlNode node) =>
        node is not (QueryNode or NestedMultisetNode) && (IsWindow(node) || Children(node).Any(ContainsWindow));

    // Repeated declarations of a column allocate fresh SqlName arrays. Match the
    // relation ID and identifier segments, and never identify columns by spelling alone.
    internal static bool Equivalent(SqlNode left, SqlNode right)
    {
        left = SqlSemanticBuilder.Unalias(left);
        right = SqlSemanticBuilder.Unalias(right);
        if (Equals(left, right)) return true;
        bool metadata = (left, right) switch
        {
            (SqlFragmentNode a, SqlFragmentNode b) => a.Profile == b.Profile && a.ResultType == b.ResultType && a.ConversionId == b.ConversionId &&
                a.TextSegments.SequenceEqual(b.TextSegments, StringComparer.Ordinal),
            (ColumnNode a, ColumnNode b) => a.Relation == b.Relation && a.Type == b.Type &&
                a.ConversionId == b.ConversionId && a.Name == b.Name,
            (ArithmeticNode a, ArithmeticNode b) => a.Operation == b.Operation && a.ResultType == b.ResultType && a.ConversionId == b.ConversionId,
            (FunctionNode a, FunctionNode b) => a.Function == b.Function && a.Distinct == b.Distinct && a.ResultType == b.ResultType && a.ConversionId == b.ConversionId,
            (CastNode a, CastNode b) => a.ResultType == b.ResultType && a.ConversionId == b.ConversionId,
            (NullabilityNode a, NullabilityNode b) => a.ResultType == b.ResultType && a.ConversionId == b.ConversionId,
            (CompareNode a, CompareNode b) => a.Comparison == b.Comparison,
            (JunctionNode a, JunctionNode b) => a.Operation == b.Operation,
            (NotNode, NotNode) => true,
            (NullTestNode a, NullTestNode b) => a.Negated == b.Negated,
            (InNode a, InNode b) => a.Negated == b.Negated && a.ListSlot == b.ListSlot && a.ElementType == b.ElementType,
            (BetweenNode a, BetweenNode b) => a.Negated == b.Negated,
            (LikeNode a, LikeNode b) => a.Negated == b.Negated && a.Escape == b.Escape,
            (CaseNode a, CaseNode b) => a.CaseKind == b.CaseKind && a.Branches.Length == b.Branches.Length &&
                (a.Operand is null) == (b.Operand is null) && (a.Else is null) == (b.Else is null) &&
                a.ResultType == b.ResultType && a.ConversionId == b.ConversionId,
            (LiteralNode { Value: TypedLiteral.BytesValue a } x, LiteralNode { Value: TypedLiteral.BytesValue b } y) =>
                x.Type == y.Type && a.Value.AsSpan().SequenceEqual(b.Value.AsSpan()),
            _ => false
        };
        if (!metadata) return false;
        using var first = Children(left).GetEnumerator();
        using var second = Children(right).GetEnumerator();
        while (first.MoveNext())
            if (!second.MoveNext() || !Equivalent(first.Current, second.Current)) return false;
        return !second.MoveNext();
    }

    private static IEnumerable<SqlNode> Present(params SqlNode?[] nodes) => nodes.OfType<SqlNode>();
    private static IEnumerable<SqlNode> Order(IEnumerable<SortNode> order) => order.Select(key => key.Expression);
    private static IEnumerable<SqlNode> Items(IEnumerable<ProjectionItem> items) => items.Select(item => item.Expression);
    private static IEnumerable<SqlNode> Members(IEnumerable<DocumentMemberNode> items) =>
        items.SelectMany(item => Present(item.Key, item.Value));
    private static IEnumerable<SqlNode> Defaults(IEnumerable<DocumentTableColumn> columns) =>
        columns.SelectMany(column => Present(column.OnEmpty.DefaultValue, column.OnError.DefaultValue));

    // Visit executable expressions retained by the finished DDL model. Declaration
    // identities (such as a referenced table or source field) are not expression uses.
    private static IEnumerable<SqlNode> DdlInputs(DdlAction action) => action switch
    {
        AlterTableActions a => a.Actions.SelectMany(DdlInputs),
        DefineTable a => a.Elements.SelectMany(ElementInputs).Concat(Present(a.As, a.Storage)),
        DefineIndex a => Order(a.Keys).Concat(Present(a.Predicate)),
        DefineView a => Present(a.As),
        DefineDomain a => Present(a.Default).Concat(a.Constraints.SelectMany(c => Present(c.Check))),
        DefineComposite a => a.Attributes.SelectMany(ColumnInputs),
        DefineSequence a => Present(a.Start.Value, a.Increment.Value, a.Min.Value, a.Max.Value, a.Cache.Value, a.RestartWith),
        DefineEnumExpressions a => a.Labels,
        AddEnumExpression a => [a.Label],
        RenameEnumExpression a => [a.OldLabel, a.NewLabel],
        AddColumn a => ColumnInputs(a.Column),
        ChangeColumnDefinition a => ColumnInputs(a.Column),
        AddConstraint a => Present(a.Constraint.Check),
        ChangeColumnType a => Present(a.Using),
        ChangeDefault a => Present(a.DefaultValue),
        ChangeGeneratedExpression a => Present(a.Generation),
        RestartSequence a => Present(a.WithValue),
        PendingDdlSelection a => Present(a.LabelExpression),
        DefineEnum or DefineNamespace or RenameObject or ChangeOwner or ChangeNamespace or DropColumn
            or DropConstraint or ChangeNullability or ChangeEnumLabel or RenameEnumLabel or RenameColumn
            or RenameConstraint or ChangeConstraintEnforcement or ChangeColumnIdentity or ChangeTableComment
            or RenameIndex or AlterIndexOn or ChangeDomainNullability or RenameConstraintIfExists
            or DropKey or DropObject or TruncateTables or CommentOn or Privileges => [],
        _ => throw new KordaOrmException("KORM-MODEL-001", "Children", "Unknown DDL action.")
    };

    private static IEnumerable<SqlNode> ColumnInputs(DdlColumn column) => Present(column.Default, column.GeneratedExpression);

    private static IEnumerable<SqlNode> ElementInputs(TableElement element) => element switch
    {
        TableColumnElement c => ColumnInputs(c.Column),
        TableConstraintElement c => Present(c.Constraint.Check),
        TableIndexElement i => DdlInputs(i.Definition),
        TableOutputName => [],
        _ => throw new KordaOrmException("KORM-MODEL-001", "Children", "Unknown table element.")
    };

    private static IEnumerable<SqlNode> MutationChildren(DmlNode node)
    {
        IEnumerable<SqlNode>? children = null;
        DmlChildren(node, ref children);
        return children ?? throw new KordaOrmException("KORM-MODEL-001", "Children", "Unknown mutation node.");
    }

    static partial void DmlChildren(DmlNode node, ref IEnumerable<SqlNode>? children);

    internal static IEnumerable<SqlNode> Children(SqlNode node) => node switch
    {
        ParameterNode or DomainValueNode or LiteralNode or ColumnNode or TruthNode or TableNode or CteReferenceNode or ExcludedNode
            or JsonPathNode or SqlVariableNode or SequenceValueNode or DefaultNode or QualifiedAsteriskNode or NoConditionNode or NoTableNode or IdentifierPartNode or KeywordPartNode => [],
        ControlStatementNode n => Present(n.Value),
        StatementSequenceNode n => n.Statements,
        StatementBlockNode n => n.Statements,
        DdlCommandNode n => n.Actions.SelectMany(DdlInputs),
        TryCastNode n => [n.Value],
        SqlFragmentCommandNode n => [n.Fragment],
        SqlFragmentStorageNode n => [n.Fragment],
        SqlPartListNode n => n.Parts,
        PhysicalLocatorNode n => [n.Column],
        SqlFragmentTableNode n => [n.Fragment],
        SqlFragmentQueryNode n => [n.Fragment],
        SqlFragmentNode n => n.Slots.Select(slot => n.Children[slot]),
        CollatedNode n => [n.Value],
        AliasNode n => [n.Expression],
        CompareNode n => [n.Left, n.Right],
        JunctionNode n => [n.Left, n.Right],
        NotNode n => [n.Expression],
        NullTestNode n => [n.Expression],
        InNode n => [n.Value],
        InSubqueryNode n => [n.Value, n.Query],
        BetweenNode n => [n.Value, n.Lower, n.Upper],
        ArithmeticNode n => Present(n.Left, n.Right),
        FunctionNode n => n.Arguments,
        CastNode n => [n.Value],
        NullabilityNode n => [n.Value],
        CaseNode n => Present(n.Operand).Concat(n.Branches.SelectMany(b => Present(b.Test, b.Result))).Concat(Present(n.Else)),
        LikeNode n => [n.Value, n.Pattern],
        RowValueNode n => n.Items,
        RowCompareNode n => [n.Left, n.Right],
        RowNullTestNode n => [n.Row],
        RowInNode n => [n.Row, n.Query],
        ScalarSubqueryNode n => [n.Query],
        ExistsNode n => [n.Query],
        SelectNullTestNode n => [n.Query],
        NamedWindowNode n => [n.Definition],
        WindowNode n => n.Partition.Concat(Order(n.Order)).Concat(Present(n.Frame?.Start.OffsetExpression, n.Frame?.End.OffsetExpression)),
        OverNode n => Present(n.Function, n.InlineWindow),
        DataChangeDeltaNode n => [n.Mutation],
        ReturningProjectionNode n => Items(n.Items),
        DmlNode n => MutationChildren(n),
        SelectNode n => n.Ctes.Cast<SqlNode>().Concat(Items(n.Projection)).Concat(Present(n.From)).Concat(n.Joins)
            .Concat(Present(n.Where)).Concat(n.GroupBy).Concat(Present(n.Having)).Concat(n.Windows)
            .Concat(Present(n.Qualify)).Concat(n.Distinct.Keys).Concat(Order(n.OrderBy)).Concat(Present(n.Seek, n.Limit, n.Offset)),
        SetNode n => n.Ctes.Cast<SqlNode>().Append(n.Left).Append(n.Right).Concat(Order(n.OrderBy)).Concat(Present(n.Limit, n.Offset)),
        CteDefinitionNode n => [n.Body],
        TableProjectionNode n => Present(n.Source, n.Predicate),
        DerivedTableNode n => [n.Query],
        JoinedRelationNode n => Present(n.Left, n.Join, n.Filter),
        JoinNode n => Present(n.Right, n.On, n.Constraint?.Predicate).Concat(n.LeftPartition).Concat(n.RightPartition)
            .Concat(n.Constraint?.Using ?? []).Concat(n.Constraint?.Keys.SelectMany(k => Present(k.Target, k.Value)) ?? []),
        AggregateCallNode n => n.Arguments.Concat(Present(n.Filter)).Concat(Order(n.WithinGroup)),
        WindowCallNode n => Present(n.Function, n.InlineWindow, n.Offset, n.Default),
        NamedFunctionNode n => n.Arguments,
        TableFunctionNode n => n.Arguments,
        QuantifiedComparisonNode n => [n.Left, n.Right],
        PredicateNode n => n.Arguments,
        GroupingNode n => n.Sets.SelectMany(set => set),
        SeekNode n => Order(n.Order).Concat(n.Keys),
        RelationDecorationNode n => Present(n.Source, n.Sample?.Size, n.Sample?.Seed),
        SQLLambdaNode n => [n.Body],
        JsonConstructionNode n => Members(n.Members).Concat(n.Arguments).Concat(Present(n.OnEmpty.DefaultValue, n.OnError.DefaultValue)),
        XmlConstructionNode n => Members(n.Members).Concat(n.Arguments),
        JsonTableNode n => Present(n.Input).Concat(Defaults(n.Columns)),
        XmlTableNode n => Present(n.Input).Concat(Defaults(n.Columns)),
        UdtConstructorNode n => n.Arguments,
        UdtMemberNode n => [n.Source],
        JsonValueNode n => [n.Document, n.Path],
        JsonTextNode n => [n.Document, n.Path],
        JsonExistsNode n => [n.Document, n.Path],
        ArrayElementNode n => [n.Array, n.Index],
        ArrayContainsNode n => [n.Array, n.Value],
        RangeContainsNode n => [n.Range, n.Value],
        NestedRowNode n => Items(n.Items),
        NestedOptionalRowNode n => Present(n.PresenceKey).Concat(Items(n.Items)),
        NestedMultisetNode n => Present(n.Query).Concat(Order(n.Order)),
        _ => throw new KordaOrmException("KORM-MODEL-001", "Children", "Unknown scalar or query node.")
    };
}
