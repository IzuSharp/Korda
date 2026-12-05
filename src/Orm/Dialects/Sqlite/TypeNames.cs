namespace Korda.Orm;

// SQL casts use the shared SqlTypeSpellings.Cast table. SQLite's canonical
// decimal TEXT representation has no exact SQL arithmetic or numeric ordering.
internal static class SqliteTypeNames
{
    internal static void Validate(SqlNode node, SqlProfile profile)
    {
        if (SqlSemanticBuilder.RelationalFieldType(node)?.Id.Value == "pg.jsonb")
            throw SqliteCapabilityTable.Unsupported(profile, "Sqlite.Type", "pg.jsonb", node.Kind + ".Type");
        bool rejected = node switch
        {
            CompareNode n => Decimal(n.Left) || Decimal(n.Right),
            QuantifiedComparisonNode n => n.ComparisonTypes.Any(DecimalType),
            BetweenNode n => Decimal(n.Value),
            InNode n => DecimalType(n.ElementType),
            RowCompareNode n => n.Left.Types.Any(DecimalType),
            RowInNode n => n.Row.Types.Any(DecimalType),
            InSubqueryNode n => Decimal(n.Value),
            ArithmeticNode n => DecimalType(n.ResultType),
            CastNode n => DecimalType(n.ResultType),
            TryCastNode n => DecimalType(n.ResultType),
            CaseNode { Operand: { } value } => Decimal(value),
            FunctionNode { Function: FunctionId.Greatest or FunctionId.Least or FunctionId.NullIf or
                FunctionId.Decode or FunctionId.FieldPosition, Arguments: [var compared, ..] } => Decimal(compared),
            FunctionNode n => DecimalAggregate(n.ConversionId) ||
                n.Function is FunctionId.Min or FunctionId.Max && n.Arguments.Any(Decimal),
            AggregateCallNode n => DecimalAggregate(n.ConversionId) || n.WithinGroup.Any(DecimalSort) ||
                n.Operation is AggregateId.Sum or AggregateId.SumDistinct or AggregateId.Avg or AggregateId.AvgDistinct or
                    AggregateId.Min or AggregateId.MinDistinct or AggregateId.Max or AggregateId.MaxDistinct && n.Arguments.Any(Decimal),
            SelectNode n => n.OrderBy.Any(DecimalSort),
            SetNode n => n.OrderBy.Any(DecimalSort),
            WindowNode n => n.Order.Any(DecimalSort),
            UpdateNode n => n.OrderBy.Any(DecimalSort),
            DeleteNode n => n.OrderBy.Any(DecimalSort),
            _ => false
        };
        if (rejected)
            throw new KordaOrmException("KORM-TYPE-004", "Sqlite.Decimal", "SQLite cannot preserve exact decimal semantics for this operation.")
                { Profile = profile, ExpressionPath = node.Kind.ToString() };
    }

    private static bool DecimalAggregate(string? conversion) =>
        conversion is "aggregate.numeric-avg.decimal" or "aggregate.decimal-sum.decimal";
    private static bool DecimalSort(SortNode sort) => Decimal(sort.Expression);
    private static bool Decimal(SqlNode expression) => SqlSemanticBuilder.RelationalFieldType(expression)?.Id.Value == "decimal";
    private static bool DecimalType(SqlTypeDescriptor type) => type.Id.Value == "decimal";
}
