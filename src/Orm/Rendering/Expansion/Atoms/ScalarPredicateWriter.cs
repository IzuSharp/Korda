namespace Korda.Orm;

/// <summary>The rendering context records logical list shapes independently of physical occurrences.</summary>
internal interface IListPredicateWriter : ISqlWriter
{
    void WriteListParameters(ListParameterShape list) => ScalarPredicateWriter.WriteListParameters(list, this);
    ListParameterShape RequireList(SlotId slot, SqlTypeDescriptor element);
}

// SQL comparator spelling follows jOOQ Eq, IsDistinctFrom, CompareCondition, BetweenCondition and InList.
internal static class ScalarPredicateWriter
{
    internal static bool TryWrite(SqlNode node, ISqlWriter writer)
    {
        switch (node)
        {
            case CompareNode { Left: not RowValueNode, Right: not RowValueNode and not QueryNode } compare:
                WriteComparison(compare, writer);
                return true;
            case NullTestNode { Expression: not RowValueNode } test:
                writer.Write("(");
                writer.Visit(test.Expression, 0);
                writer.Write(test.Negated ? " IS NOT NULL)" : " IS NULL)");
                return true;
            case BetweenNode between when between.Value is not RowValueNode ||
                writer.Profile.Family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite:
                writer.Write("(");
                writer.Visit(between.Value, 0);
                writer.Write(between.Negated ? " NOT BETWEEN " : " BETWEEN ");
                writer.Visit(between.Lower, 0);
                writer.Write(" AND ");
                writer.Visit(between.Upper, 0);
                writer.Write(")");
                return true;
            case InNode list when writer is IListPredicateWriter shapes:
                WriteList(list, shapes.RequireList(list.ListSlot, list.ElementType), shapes);
                return true;
            case QuantifiedComparisonNode { Source: ComparisonSource.Query, Right: QueryNode query } quantified:
                if (writer.Profile.Family != DatabaseFamily.PostgreSql)
                    throw ExpansionSelect.Unsupported(writer.Profile, "quantifier.indicators-required");
                writer.Write("(");
                writer.Visit(quantified.Left, 0);
                writer.Write(ComparisonToken(quantified.Comparison));
                writer.Write(quantified.Quantifier == Quantifier.Any ? "ANY (" : "ALL (");
                writer.Visit(query, 0);
                writer.Write("))");
                return true;
            default:
                return false;
        }
    }

    private static void WriteComparison(CompareNode compare, ISqlWriter writer)
    {
        bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        bool negate = mysql && compare.Comparison == ComparisonKind.IsDistinctFrom;
        string token = compare.Comparison switch
        {
            ComparisonKind.IsDistinctFrom => mysql ? " <=> " : " IS DISTINCT FROM ",
            ComparisonKind.IsNotDistinctFrom => mysql ? " <=> " : " IS NOT DISTINCT FROM ",
            _ => ComparisonToken(compare.Comparison)
        };
        writer.Write(negate ? "(NOT (" : "(");
        writer.Visit(compare.Left, 0);
        writer.Write(token);
        writer.Visit(compare.Right, 0);
        writer.Write(negate ? "))" : ")");
    }

    internal static string ComparisonToken(ComparisonKind comparison) => comparison switch
    {
        ComparisonKind.Eq => " = ", ComparisonKind.Ne => " <> ", ComparisonKind.Lt => " < ",
        ComparisonKind.Le => " <= ", ComparisonKind.Gt => " > ", ComparisonKind.Ge => " >= ",
        _ => throw new KordaOrmException("KORM-QUERY-002", "Comparison", "An ordinary comparator is required.")
    };

    private static void WriteList(InNode list, ListParameterShape shape, IListPredicateWriter writer)
    {
        if (shape.Slot != list.ListSlot || shape.ElementType != list.ElementType || shape.Count < 0)
            throw new KordaOrmException("KORM-BIND-002", "In", "The list shape differs from the declared slot or element type.");
        if (shape.Count == 0)
        {
            writer.Write(list.Negated ? "(1 = 1)" : "(1 = 0)");
            return;
        }
        writer.Write("(");
        writer.Visit(list.Value, 0);
        writer.Write(list.Negated ? " NOT IN (" : " IN (");
        writer.WriteListParameters(shape);
        writer.Write("))");
    }

    internal static void WriteListParameters(ListParameterShape shape, ISqlWriter writer)
    {
        for (int i = 0; i < shape.Count; i++)
        {
            if (i != 0) writer.Write(", ");
            writer.Write(writer.NextParameter(shape.Slot, i, shape.ElementType));
        }
    }
}
