// SQL reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177), Apache-2.0.
// And, Or, Not, TrueCondition, FalseCondition, NullCondition. Independently implemented for immutable C# handles and frozen parameters.
namespace Korda.Orm;

/// <summary>Constructs typed SQL expressions, queries and statements.</summary>
public static partial class Sql
{
    /// <summary>Creates the SQL TRUE condition.</summary>
    public static Condition True() => new(SqlSemanticBuilder.Truth(true), ParameterValues.Empty);
    /// <summary>Creates the SQL FALSE condition.</summary>
    public static Condition False() => new(SqlSemanticBuilder.Truth(false), ParameterValues.Empty);
    /// <summary>Creates the SQL UNKNOWN condition.</summary>
    public static Condition Unknown() => new(SqlSemanticBuilder.Truth(null), ParameterValues.Empty);
}

/// <summary>Combines conditions using SQL three-valued logic.</summary>
public static partial class ConditionOperations
{
    /// <summary>Requires both conditions to hold.</summary>
    public static Condition And(this Condition left, Condition right) => Combine(left, right, BooleanKind.And);
    /// <summary>Requires either condition to hold.</summary>
    public static Condition Or(this Condition left, Condition right) => Combine(left, right, BooleanKind.Or);
    /// <summary>Negates a condition, preserving UNKNOWN.</summary>
    public static Condition Not(this Condition value) => new(SqlSemanticBuilder.NegateTruth(value.Node), value.Captured) { NegatedCondition = value };

    private static Condition Combine(Condition left, Condition right, BooleanKind kind) =>
        new(SqlSemanticBuilder.CombineTruth(kind, left.Node, right.Node),
            ParameterValues.MergeCaptured(left.Captured, right.Captured));
}
