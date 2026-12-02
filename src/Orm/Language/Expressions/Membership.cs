// SQL reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177), Apache-2.0.
// InList, NotInList, BetweenCondition. Independently implemented for immutable C# handles and frozen parameters.
namespace Korda.Orm;

public static partial class FieldOperations
{
    /// <summary>Captures a list once in enumeration order for this membership test.</summary>
    // Keep the existing Field<T>[] overload for In() and other field-only calls.
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static Condition In<T>(this Field<T> value, params IEnumerable<T> values)
    {
        var slot = new ListParam<T>("list", value.Type);
        return List(value, slot, ParameterValues.Empty.WithList(slot, values), false);
    }

    /// <summary>Tests membership using an explicit list parameter.</summary>
    public static Condition In<T>(this Field<T> value, ListParam<T> values) =>
        List(value, values, ParameterValues.Empty, false);

    /// <summary>Tests membership in a flat scalar query.</summary>
    public static Condition In<T>(this Field<T> value, Query<T> values) =>
        Membership(value, values, false);

    /// <summary>Captures a list once in enumeration order for this membership test.</summary>
    public static Condition NotIn<T>(this Field<T> value, IEnumerable<T> values)
    {
        var slot = new ListParam<T>("list", value.Type);
        return List(value, slot, ParameterValues.Empty.WithList(slot, values), true);
    }

    /// <summary>Tests membership using an explicit list parameter.</summary>
    public static Condition NotIn<T>(this Field<T> value, ListParam<T> values) =>
        List(value, values, ParameterValues.Empty, true);

    /// <summary>Tests membership in a flat scalar query.</summary>
    public static Condition NotIn<T>(this Field<T> value, Query<T> values) =>
        Membership(value, values, true);

    internal static Condition List<T>(Field<T> value, ListParam<T> slot, ParameterValues sidecar, bool negated)
    {
        SqlSemanticBuilder.RequireMatch(value.TypeDescriptor, slot.ElementType.Descriptor, "In.Element");
        return new(SqlSemanticBuilder.In(value.Node, slot.Id, slot.ElementType.Descriptor, negated),
            ParameterValues.MergeCaptured(value.Captured, sidecar));
    }

    private static Condition Membership<T>(Field<T> field, Query<T> query, bool negated)
    {
        var shape = query.Projection.Shape;
        SqlSemanticBuilder.RequireFlat(shape, 1);
        if (shape.Columns[0].Type.ClrIdentity != field.TypeDescriptor.ClrIdentity)
            throw new KordaOrmException("KORM-QUERY-002", "Membership", "The scalar member must match the query carrier.");
        SqlSemanticBuilder.RequireMatch(field.TypeDescriptor, shape.Columns[0].Type, "In.Subquery");
        return new(SqlSemanticBuilder.InSubquery(field.Node, query.Node, negated),
            ParameterValues.MergeCaptured(field.Captured, query.Captured));
    }

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition Between<T>(this Field<T> value, T lower, T upper) =>
        Range(value, ExpressionOperand.Capture(lower, value.Type), ExpressionOperand.Capture(upper, value.Type), false);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition Between<T>(this Field<T> value, T lower, Param<T> upper) =>
        Range(value, ExpressionOperand.Capture(lower, value.Type), ExpressionOperand.Parameter(upper), false);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition Between<T>(this Field<T> value, T lower, Field<T> upper) =>
        Range(value, ExpressionOperand.Capture(lower, value.Type), upper, false);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition Between<T>(this Field<T> value, Param<T> lower, T upper) =>
        Range(value, ExpressionOperand.Parameter(lower), ExpressionOperand.Capture(upper, value.Type), false);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition Between<T>(this Field<T> value, Param<T> lower, Param<T> upper) =>
        Range(value, ExpressionOperand.Parameter(lower), ExpressionOperand.Parameter(upper), false);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition Between<T>(this Field<T> value, Param<T> lower, Field<T> upper) =>
        Range(value, ExpressionOperand.Parameter(lower), upper, false);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition Between<T>(this Field<T> value, Field<T> lower, T upper) =>
        Range(value, lower, ExpressionOperand.Capture(upper, value.Type), false);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition Between<T>(this Field<T> value, Field<T> lower, Param<T> upper) =>
        Range(value, lower, ExpressionOperand.Parameter(upper), false);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition Between<T>(this Field<T> value, Field<T> lower, Field<T> upper) =>
        Range(value, lower, upper, false);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition NotBetween<T>(this Field<T> value, T lower, T upper) =>
        Range(value, ExpressionOperand.Capture(lower, value.Type), ExpressionOperand.Capture(upper, value.Type), true);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition NotBetween<T>(this Field<T> value, T lower, Param<T> upper) =>
        Range(value, ExpressionOperand.Capture(lower, value.Type), ExpressionOperand.Parameter(upper), true);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition NotBetween<T>(this Field<T> value, T lower, Field<T> upper) =>
        Range(value, ExpressionOperand.Capture(lower, value.Type), upper, true);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition NotBetween<T>(this Field<T> value, Param<T> lower, T upper) =>
        Range(value, ExpressionOperand.Parameter(lower), ExpressionOperand.Capture(upper, value.Type), true);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition NotBetween<T>(this Field<T> value, Param<T> lower, Param<T> upper) =>
        Range(value, ExpressionOperand.Parameter(lower), ExpressionOperand.Parameter(upper), true);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition NotBetween<T>(this Field<T> value, Param<T> lower, Field<T> upper) =>
        Range(value, ExpressionOperand.Parameter(lower), upper, true);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition NotBetween<T>(this Field<T> value, Field<T> lower, T upper) =>
        Range(value, lower, ExpressionOperand.Capture(upper, value.Type), true);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition NotBetween<T>(this Field<T> value, Field<T> lower, Param<T> upper) =>
        Range(value, lower, ExpressionOperand.Parameter(upper), true);

    /// <summary>Tests an inclusive SQL range with a single evaluation of the receiver.</summary>
    public static Condition NotBetween<T>(this Field<T> value, Field<T> lower, Field<T> upper) =>
        Range(value, lower, upper, true);

    private static Condition Range<T>(Field<T> value, Field<T> lower, Field<T> upper, bool negated) =>
        new(SqlSemanticBuilder.CheckedBetween(value.Node, value.TypeDescriptor, lower.Node, lower.TypeDescriptor,
            upper.Node, upper.TypeDescriptor, negated),
            ParameterValues.MergeCaptured(ParameterValues.MergeCaptured(value.Captured, lower.Captured), upper.Captured));
}
