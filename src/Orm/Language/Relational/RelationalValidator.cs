// Independent SQL semantics informed by jOOQ 3.21.10 (Apache-2.0),
// ScalarSubquery.accept and WindowSpecificationImpl.accept at 3c58109e7ab69772de75e640852935ee7e284177.
namespace Korda.Orm;

internal static partial class SqlSemanticBuilder
{
    internal static SqlTypeDescriptor? RelationalFieldType(SqlNode expression) => expression switch
    {
        AliasNode n => RelationalFieldType(n.Expression),
        PhysicalLocatorNode n => n.Column.Type,
        ColumnNode n => n.Type,
        ParameterNode n => n.Type,
        SqlFragmentNode n => n.ResultType,
        LiteralNode n => n.Type,
        SqlVariableNode n => n.Type,
        ExcludedNode n => n.Type,
        CastNode n => n.ResultType,
        TryCastNode n => n.ResultType,
        CollatedNode n => n.Type,
        DefaultNode n => n.Type,
        DomainValueNode n => n.Type,
        NullabilityNode n => n.ResultType,
        ArithmeticNode n => n.ResultType,
        CaseNode n => n.ResultType,
        FunctionNode n => n.ResultType,
        NamedFunctionNode n => n.ResultType,
        AggregateCallNode n => n.ResultType,
        WindowCallNode n => n.ResultType,
        OverNode n => n.ResultType,
        ScalarSubqueryNode n => n.ResultType,
        JsonValueNode n => n.ResultType,
        JsonTextNode n => n.ResultType,
        ArrayElementNode n => n.ResultType,
        UdtMemberNode n => n.ResultType,
        UdtConstructorNode n => n.ResultType,
        JsonConstructionNode n => n.ResultType,
        XmlConstructionNode n => n.ResultType,
        SequenceValueNode n => n.ResultType,
        _ => null
    };

    private static bool IsNumericOrder(SqlNode expression) =>
        RelationalFieldType(expression)?.Id.Value is "int16" or "int32" or "int64" or "uint64" or "float32" or "float64" or "decimal";
}

internal static class RelationalValidator
{
    // A SQLite UNIQUE index can use a different collation from its column. Schema v1
    // records only key column names. With TEXT values its equality can match multiple
    // index keys, whereas SQLite compares INTEGER, REAL and BLOB without a collation.
    internal static bool ProvesSqliteAtMostOne(QueryNode query) =>
        ProvesAtMostOne(query, requireNonNullKeyValues: true, acceptsKeyEquality: (column, value) =>
            // Non-STRICT columns can hold collated TEXT even when exposed as integers.
            value is LiteralNode or ParameterNode && column.Type.Id.Value is
            "int8" or "uint8" or "int16" or "uint16" or "int32" or "uint32" or "int64" or "decimal-integer" or
            "float32" or "float64" or "boolean" or "interval-day-second" or "binary");

    internal static void RequireSqliteScalar(SelectNullTestNode test, SqlProfile profile) =>
        RequireSqliteScalar(test.Query, profile, test.Negated ? "Select.IsNotNull" : "Select.IsNull");

    private static void RequireSqliteScalar(QueryNode query, SqlProfile profile, string operation)
    {
        if (profile.Family == DatabaseFamily.Sqlite && !ProvesSqliteAtMostOne(query))
        {
            string path = operation + ".Query";
            throw new KordaOrmException("KORM-DIALECT-006", operation,
                $"Lowering 'ScalarCardinality' cannot preserve evaluation semantics at '{path}'.")
                { Profile = profile, ExpressionPath = path };
        }
    }

    // SQLite takes the first row of a scalar subquery. Admit it only when this
    // actual query has a structural bound independent of invocation values.
    internal static bool ProvesAtMostOne(QueryNode query, bool requireNonNullKeyValues = false,
        Func<ColumnNode, SqlNode, bool>? acceptsKeyEquality = null)
    {
        SqlNode? limit = query switch { SelectNode s => s.Limit, SetNode s => s.Limit, _ => null };
        if (limit is LiteralNode { Value: TypedLiteral.IntegerValue { Value: 0 } }) return true;
        if (limit is LiteralNode { Value: TypedLiteral.IntegerValue { Value: 1 } } &&
            query is SelectNode { LimitPercent: false, LimitWithTies: false } or SetNode { LimitPercent: false, LimitWithTies: false })
            return true;
        if (query is not SelectNode select || select.GroupBy.Any(item => item is GroupingNode))
            return false;
        if (select.From is null && select.Joins.IsEmpty) return true;
        if (select.GroupBy.IsEmpty && (select.Projection.Any(item => QueryExpressions.ContainsAggregate(item.Expression)) ||
            select.Having is not null && QueryExpressions.ContainsAggregate(select.Having) ||
            select.OrderBy.Any(item => QueryExpressions.ContainsAggregate(item.Expression))))
            return true;
        if (select.From is not TableNode table || select.Where is null || !select.Joins.IsEmpty) return false;

        var constrained = new Dictionary<string, bool>(StringComparer.Ordinal);
        FindEqualities(select.Where, table.Relation, constrained, acceptsKeyEquality);
        return table.Keys.Any(key => !key.IsPartial && key.Columns.All(name =>
            constrained.TryGetValue(name, out var nonNullValue) && (key.AllNotNull || !requireNonNullKeyValues || nonNullValue)));
    }

    private static void FindEqualities(SqlNode condition, RelationId relation, Dictionary<string, bool> columns, Func<ColumnNode, SqlNode, bool>? acceptsKeyEquality)
    {
        if (condition is JunctionNode { Operation: BooleanKind.And } conjunction)
        {
            FindEqualities(conjunction.Left, relation, columns, acceptsKeyEquality);
            FindEqualities(conjunction.Right, relation, columns, acceptsKeyEquality);
        }
        else if (condition is CompareNode { Comparison: ComparisonKind.Eq } eq)
        {
            Include(eq.Left, eq.Right);
            Include(eq.Right, eq.Left);
        }

        void Include(SqlNode key, SqlNode value)
        {
            if (key is ColumnNode column && column.Relation == relation && column.Name.Segments.Length == 1 && (acceptsKeyEquality?.Invoke(column, value) ?? true) &&
                (value is LiteralNode or ParameterNode || value is ColumnNode outer && outer.Relation != relation))
            {
                string name = column.Name.Segments[0];
                bool nonNull = value is LiteralNode { Value: not TypedLiteral.NullValue } ||
                    SqlSemanticBuilder.RelationalFieldType(value)?.Nullability == SqlNullability.NonNull;
                columns[name] = columns.GetValueOrDefault(name) || nonNull;
            }
        }
    }

    // Called before the profile publishes a SQL template. Unsupported features
    // keep their original node and never disappear as a default clause.
    internal static void ValidateProfile(SqlNode node, SqlProfile profile)
    {
        switch (node)
        {
            case SelectNullTestNode { Columns.Length: 1 } test:
                RequireSqliteScalar(test, profile);
                break;
            case ScalarSubqueryNode scalar:
                RequireSqliteScalar(scalar.Query, profile, "Scalar");
                break;
            case CteDefinitionNode { Materialization: not CteMaterialization.Default } cte
                when cte.Body is DmlNode || profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb:
                Unsupported("Cte.Materialize", "Cte.Materialization");
                break;
            case SetNode { Operation: SetOperationKind.IntersectAll or SetOperationKind.ExceptAll } set
                when profile.Family == DatabaseFamily.Sqlite:
                Unsupported(set.Operation.ToString(), "Set.Operation");
                break;
            case WindowNode { Frame: { } frame }:
                if ((frame.Unit == WindowFrameUnit.Groups || frame.Exclusion.HasValue) &&
                    profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
                    Unsupported("Window.Frame", frame.Unit == WindowFrameUnit.Groups ? "Window.Frame.Unit" : "Window.Frame.Exclusion");
                CheckOffset(frame.Start.OffsetExpression, "Window.Frame.Start.OffsetExpression");
                CheckOffset(frame.End.OffsetExpression, "Window.Frame.End.OffsetExpression");
                break;
        }
        foreach (var child in QueryExpressions.Children(node))
            ValidateProfile(child, profile);

        void Unsupported(string operation, string path) =>
            throw new KordaOrmException("KORM-DIALECT-001", operation,
                $"Feature '{operation}' is not supported by profile '{profile.Family}'.")
                { Profile = profile, ExpressionPath = path };

        void CheckOffset(SqlNode? expression, string path)
        {
            if (expression is null or LiteralNode) return;
            if (expression is ParameterNode)
            {
                if (profile.Family == DatabaseFamily.MariaDb &&
                    (!profile.Settings.TryGetValue("command_transport", out var transport) || transport != "mysqlconnector.text"))
                    Unsupported("Window.Frame.ParameterTransport", path);
                return;
            }
            if (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb || !ConstantOffset(expression))
                Unsupported("Window.Frame.OffsetExpression", path);
        }
    }

    private static bool ConstantOffset(SqlNode expression) => expression switch
    {
        LiteralNode or ParameterNode => true,
        ArithmeticNode n => ConstantOffset(n.Left) && (n.Right is null || ConstantOffset(n.Right)),
        CastNode n => ConstantOffset(n.Value),
        NullabilityNode n => ConstantOffset(n.Value),
        _ => false
    };
}
