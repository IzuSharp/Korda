namespace Korda.Orm;

/// <summary>Typed SQL Boolean conjunctions and existence tests.</summary>
public static partial class ConditionOperations
{
    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition And(this Condition left, Field<bool> right) =>
        left.And(Sql.Condition(right));

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition And(this Condition left, Field<bool?> right) =>
        left.And(Sql.Condition(right));

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition AndNot(this Condition left, Condition right) =>
        left.And(right.Not());

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition AndNot(this Condition left, Field<bool> right) =>
        left.And(Sql.Condition(right).Not());

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition AndNot(this Condition left, Field<bool?> right) =>
        left.And(Sql.Condition(right).Not());

    /// <summary>Combines an existence test with the existing predicate.</summary>
    public static Condition AndExists<T>(this Condition left, Query<T> query) =>
        left.And(Sql.Exists(query));

    /// <summary>Combines an existence test with the existing predicate.</summary>
    public static Condition AndNotExists<T>(this Condition left, Query<T> query) =>
        left.And(Sql.NotExists(query));

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition Or(this Condition left, Field<bool> right) =>
        left.Or(Sql.Condition(right));

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition Or(this Condition left, Field<bool?> right) =>
        left.Or(Sql.Condition(right));

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition OrNot(this Condition left, Condition right) =>
        left.Or(right.Not());

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition OrNot(this Condition left, Field<bool> right) =>
        left.Or(Sql.Condition(right).Not());

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition OrNot(this Condition left, Field<bool?> right) =>
        left.Or(Sql.Condition(right).Not());

    /// <summary>Combines an existence test with the existing predicate.</summary>
    public static Condition OrExists<T>(this Condition left, Query<T> query) =>
        left.Or(Sql.Exists(query));

    /// <summary>Combines an existence test with the existing predicate.</summary>
    public static Condition OrNotExists<T>(this Condition left, Query<T> query) =>
        left.Or(Sql.NotExists(query));

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition Xor(this Condition left, Field<bool> right) =>
        left.Xor(Sql.Condition(right));

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition Xor(this Condition left, Field<bool?> right) =>
        left.Xor(Sql.Condition(right));

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition XorNot(this Condition left, Condition right) =>
        left.Xor(right.Not());

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition XorNot(this Condition left, Field<bool> right) =>
        left.Xor(Sql.Condition(right).Not());

    /// <summary>Combines conditions in SQL operand order.</summary>
    public static Condition XorNot(this Condition left, Field<bool?> right) =>
        left.Xor(Sql.Condition(right).Not());

    /// <summary>Combines an existence test with the existing predicate.</summary>
    public static Condition XorExists<T>(this Condition left, Query<T> query) =>
        left.Xor(Sql.Exists(query));

    /// <summary>Combines an existence test with the existing predicate.</summary>
    public static Condition XorNotExists<T>(this Condition left, Query<T> query) =>
        left.Xor(Sql.NotExists(query));
}

public static partial class Sql
{
    /// <summary>Omits an optional search condition from a clause or a combined predicate.</summary>
    public static Condition NoCondition() => new(new NoConditionNode(), ParameterValues.Empty);
}
