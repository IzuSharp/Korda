namespace Korda.Orm;

/// <summary>A comparison grammar token with its source-declared logical properties.</summary>
public enum SqlComparator
{
    /// <summary>The SQL IN comparison.</summary>
    In,
    /// <summary>The SQL NOT IN comparison.</summary>
    NotIn,
    /// <summary>The SQL = comparison.</summary>
    Equal,
    /// <summary>The SQL &lt;&gt; comparison.</summary>
    NotEqual,
    /// <summary>The SQL &lt; comparison.</summary>
    Less,
    /// <summary>The SQL &lt;= comparison.</summary>
    LessOrEqual,
    /// <summary>The SQL &gt; comparison.</summary>
    Greater,
    /// <summary>The SQL &gt;= comparison.</summary>
    GreaterOrEqual,
    /// <summary>The SQL IS DISTINCT FROM comparison.</summary>
    IsDistinctFrom,
    /// <summary>The SQL IS NOT DISTINCT FROM comparison.</summary>
    IsNotDistinctFrom,
    /// <summary>The SQL LIKE comparison.</summary>
    Like,
    /// <summary>The SQL NOT LIKE comparison.</summary>
    NotLike,
    /// <summary>The SQL SIMILAR TO comparison.</summary>
    SimilarTo,
    /// <summary>The SQL NOT SIMILAR TO comparison.</summary>
    NotSimilarTo,
    /// <summary>The SQL ILIKE comparison.</summary>
    LikeIgnoreCase,
    /// <summary>The SQL NOT ILIKE comparison.</summary>
    NotLikeIgnoreCase
}

/// <summary>Inspects closed logical and comparison grammar.</summary>
public static class OperatorMetadata
{
    /// <summary>Returns the SQL Boolean identity under the chosen connective.</summary>
    public static Condition Identity(this ConditionOperator op)=>op switch {
        ConditionOperator.And=>Sql.True(),ConditionOperator.Or or ConditionOperator.Xor=>Sql.False(),_=>throw Invalid()
    };
    /// <summary>Returns the canonical lower-case connective spelling.</summary>
    public static string ToSql(this ConditionOperator op)=>op switch {
        ConditionOperator.And=>"and",ConditionOperator.Or=>"or",ConditionOperator.Xor=>"xor",_=>throw Invalid()
    };
    /// <summary>Returns the closed grammar token for this connective.</summary>
    public static SqlKeyword ToKeyword(this ConditionOperator op)=>new(op.ToSql());
    /// <summary>Returns the canonical comparison spelling.</summary>
    public static string ToSql(this SqlComparator comparison)=>comparison switch {
        SqlComparator.In=>"in",
        SqlComparator.NotIn=>"not in",
        SqlComparator.Equal=>"=",
        SqlComparator.NotEqual=>"<>",
        SqlComparator.Less=>"<",
        SqlComparator.LessOrEqual=>"<=",
        SqlComparator.Greater=>">",
        SqlComparator.GreaterOrEqual=>">=",
        SqlComparator.IsDistinctFrom=>"is distinct from",
        SqlComparator.IsNotDistinctFrom=>"is not distinct from",
        SqlComparator.Like=>"like",
        SqlComparator.NotLike=>"not like",
        SqlComparator.SimilarTo=>"similar to",
        SqlComparator.NotSimilarTo=>"not similar to",
        SqlComparator.LikeIgnoreCase=>"ilike",
        SqlComparator.NotLikeIgnoreCase=>"not ilike",
        _=>throw Invalid()
    };
    /// <summary>Returns the closed grammar token for this comparison.</summary>
    public static SqlKeyword ToKeyword(this SqlComparator comparison)=>new(comparison.ToSql());
    /// <summary>Returns the inverse comparison under SQL NOT.</summary>
    public static SqlComparator Inverse(this SqlComparator comparison)=>comparison switch {
        SqlComparator.In=>SqlComparator.NotIn,
        SqlComparator.NotIn=>SqlComparator.In,
        SqlComparator.Equal=>SqlComparator.NotEqual,
        SqlComparator.NotEqual=>SqlComparator.Equal,
        SqlComparator.Less=>SqlComparator.GreaterOrEqual,
        SqlComparator.LessOrEqual=>SqlComparator.Greater,
        SqlComparator.Greater=>SqlComparator.LessOrEqual,
        SqlComparator.GreaterOrEqual=>SqlComparator.Less,
        SqlComparator.IsDistinctFrom=>SqlComparator.IsNotDistinctFrom,
        SqlComparator.IsNotDistinctFrom=>SqlComparator.IsDistinctFrom,
        SqlComparator.Like=>SqlComparator.NotLike,
        SqlComparator.NotLike=>SqlComparator.Like,
        SqlComparator.SimilarTo=>SqlComparator.NotSimilarTo,
        SqlComparator.NotSimilarTo=>SqlComparator.SimilarTo,
        SqlComparator.LikeIgnoreCase=>SqlComparator.NotLikeIgnoreCase,
        SqlComparator.NotLikeIgnoreCase=>SqlComparator.LikeIgnoreCase,
        _=>throw Invalid()
    };
    /// <summary>Returns the comparison obtained by swapping both arguments, when defined.</summary>
    public static SqlComparator? Mirror(this SqlComparator comparison)=>comparison switch {
        SqlComparator.Greater=>SqlComparator.Less,SqlComparator.Less=>SqlComparator.Greater,
        SqlComparator.GreaterOrEqual=>SqlComparator.LessOrEqual,SqlComparator.LessOrEqual=>SqlComparator.GreaterOrEqual,
        SqlComparator.Equal or SqlComparator.NotEqual or SqlComparator.IsDistinctFrom or SqlComparator.IsNotDistinctFrom=>comparison,
        _ when Enum.IsDefined(comparison)=>null,_=>throw Invalid()
    };
    /// <summary>Reads the source comparator's quantified right-hand-side flag.</summary>
    public static bool SupportsQuantifier(this SqlComparator comparison)=>comparison is >=SqlComparator.Equal and <=SqlComparator.GreaterOrEqual;
    /// <summary>Reads the source comparator's subquery right-hand-side flag.</summary>
    public static bool SupportsSubselect(this SqlComparator comparison)=>comparison is >=SqlComparator.In and <=SqlComparator.GreaterOrEqual;
    /// <summary>Reads the source comparator's NULL-aware flag.</summary>
    public static bool SupportsNulls(this SqlComparator comparison)=>comparison is SqlComparator.IsDistinctFrom or SqlComparator.IsNotDistinctFrom;

    private static ArgumentOutOfRangeException Invalid()=>new("operation","Unknown SQL grammar token.");
}
