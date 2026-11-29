namespace Korda.Orm;

/// <summary>SQL three-valued operation used to append a group of mutation conditions.</summary>
public enum ConditionOperator
{
    /// <summary>Requires every operand to be true.</summary>
    And,
    /// <summary>Requires at least one true operand.</summary>
    Or,
    /// <summary>Combines operands by SQL exclusive-or, propagating UNKNOWN.</summary>
    Xor
}

internal static class MutationPredicates
{
    internal static Condition? Combine(SqlNode? previous, ParameterValues captures, ConditionOperator kind,
        IEnumerable<Condition> conditions)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        if (kind is not (ConditionOperator.And or ConditionOperator.Or or ConditionOperator.Xor))
            throw new ArgumentOutOfRangeException(nameof(kind));
        Condition? group = null;
        foreach (var item in conditions)
        {
            ArgumentNullException.ThrowIfNull(item);
            group = group is null ? item : Join(kind, group, item);
        }
        if (group is null || previous is null) return group;
        return Join(kind, new(previous, captures), group);
    }

    private static Condition Join(ConditionOperator kind, Condition left, Condition right) => kind switch
    {
        ConditionOperator.And => left.And(right),
        ConditionOperator.Or => left.Or(right),
        ConditionOperator.Xor => left.Xor(right),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static Condition Exists(TableLike table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return Sql.Exists(Sql.Select(Sql.Literal(1, SqlTypes.Int32)).From(table));
    }
}
