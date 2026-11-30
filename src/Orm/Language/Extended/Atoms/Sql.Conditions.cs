using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Captures a runtime Boolean as a parameter-backed predicate.</summary>
    public static Condition Condition(bool? value) => Condition(ExpressionOperand.Capture(value, SqlTypes.NullableBoolean));

    /// <summary>Uses a SQL Boolean field as a predicate.</summary>
    public static Condition Condition(Field<bool> field) => new(field.Node, field.Captured) { SourceField = field };

    /// <summary>Uses a nullable SQL Boolean field, preserving UNKNOWN.</summary>
    public static Condition Condition(Field<bool?> field) => new(field.Node, field.Captured) { SourceField = field };

    /// <summary>Projects a three-valued SQL condition as a nullable Boolean field.</summary>
    public static Field<bool?> Field(Condition condition) => new(SqlTypes.NullableBoolean, condition.Node is NoConditionNode
        ? new LiteralNode(new TypedLiteral.NullValue(), SqlTypes.NullableBoolean.Descriptor) : condition.Node, condition.Captured) { SourceCondition = condition };

    /// <summary>Combines all conditions with SQL AND. The empty conjunction is TRUE.</summary>
    public static Condition And(params Condition[] conditions) => Fold(conditions, BooleanKind.And);

    /// <summary>Combines all conditions with SQL OR. The empty disjunction is FALSE.</summary>
    public static Condition Or(params Condition[] conditions) => Fold(conditions, BooleanKind.Or);

    /// <summary>Combines conditions using SQL exclusive-or, preserving UNKNOWN.</summary>
    public static Condition Xor(params Condition[] conditions)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        if (conditions.Length == 0) return False();
        var result = conditions[0];
        for (int i = 1; i < conditions.Length; i++) result = result.Xor(conditions[i]);
        return result;
    }

    /// <summary>Tests that a query returns no rows.</summary>
    public static Condition NotExists<T>(Query<T> query) => Exists(query).Not();

    /// <summary>Tests that the query has no duplicate rows consisting entirely of non-NULL values.</summary>
    public static Condition Unique<T>(Query<T> query)
    {
        var built=NotUnique(query).Not();
        return new(built.Node,built.Captured) { UniqueSource=query.Node, NegatedCondition=built.NegatedCondition };
    }

    /// <summary>Tests for a repeated all-non-NULL row, comparing every column of the supplied query.</summary>
    public static Condition NotUnique<T>(Query<T> query)
    {
        var shape = query.Projection.Shape;
        SqlSemanticBuilder.RequireFlat(shape, shape.Columns.Length);
        var relation = RelationId.Allocate();
        var source = SqlSemanticBuilder.DerivedTable(query.Node, relation, "unique_rows");
        var columns = shape.Columns.Select(c => (SqlNode)new ColumnNode(relation, new SqlName([c.Alias]), c.Type, c.ConversionId))
            .ToImmutableArray();
        SqlNode filter = new NullTestNode(columns[0], true);
        foreach (var column in columns.AsSpan(1..))
            filter = SqlSemanticBuilder.Junction(BooleanKind.And, filter, new NullTestNode(column, true));
        var one = Literal(1L, SqlTypes.Int64).Node;
        var duplicates = SqlSemanticBuilder.SelectProjection([new(one, "one", SqlTypes.Int64.Descriptor)]) with
        {
            From = source, Where = filter, GroupBy = columns, Having = new CompareNode(ComparisonKind.Gt, Count().Node, one)
        };
        return new(SqlSemanticBuilder.Exists(duplicates), query.Captured);
    }

    private static Condition Fold(Condition[] conditions, BooleanKind kind)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        if (conditions.Length == 0) return kind == BooleanKind.And ? True() : False();
        var result = conditions[0];
        for (int i = 1; i < conditions.Length; i++)
            result = kind == BooleanKind.And ? result.And(conditions[i]) : result.Or(conditions[i]);
        return result;
    }
}

public static partial class ConditionOperations
{
    /// <summary>Applies SQL exclusive-or, with UNKNOWN whenever either operand is UNKNOWN.</summary>
    public static Condition Xor(this Condition left, Condition right)
    {
        if (left.Node is NoConditionNode) return right;
        if (right.Node is NoConditionNode) return left;
        if (left.Node is TruthNode l && right.Node is TruthNode r)
            return new(SqlSemanticBuilder.Truth(l.Value ^ r.Value), ParameterValues.Empty);
        return new(new PredicateNode(PredicateOperation.Xor, [left.Node, right.Node], PatternQuantifier.One, null),
            ParameterValues.MergeCaptured(left.Captured, right.Captured));
    }
}
