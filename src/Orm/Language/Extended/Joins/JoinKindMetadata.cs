namespace Korda.Orm;

/// <summary>Finite grammar spellings and qualification rules of a SQL join operation.</summary>
public static class JoinKindMetadata
{
    /// <summary>Whether the join takes an explicit condition or USING list.</summary>
    public static bool Qualified(this JoinKind kind) => kind switch
    {
        JoinKind.Inner or JoinKind.Left or JoinKind.Right or JoinKind.Full or JoinKind.Straight or JoinKind.LeftSemi or JoinKind.LeftAnti => true,
        JoinKind.Cross or JoinKind.LateralInner or JoinKind.LateralLeft or JoinKind.NaturalInner or JoinKind.NaturalLeft or JoinKind.NaturalRight or JoinKind.NaturalFull => false,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>Whether the right side can reference preceding relations through APPLY.</summary>
    public static bool Correlated(this JoinKind kind) => Enum.IsDefined(kind) ? kind is JoinKind.LateralInner or JoinKind.LateralLeft :
        throw new ArgumentOutOfRangeException(nameof(kind));

    /// <summary>Gets the canonical join spelling used by the source grammar.</summary>
    public static string ToSql(this JoinKind kind) => Spell(kind, null);
    /// <summary>Gets the default source grammar keyword.</summary>
    public static SqlKeyword ToKeyword(this JoinKind kind) => new(Spell(kind, null));
    /// <summary>Includes or excludes optional INNER and OUTER grammar tokens.</summary>
    public static SqlKeyword ToKeyword(this JoinKind kind, bool includeOptionalKeywords) => new(Spell(kind, includeOptionalKeywords));

    private static string Spell(JoinKind kind, bool? optional) => kind switch
    {
        JoinKind.Inner => optional == true ? "inner join" : "join",
        JoinKind.Cross => "cross join",
        JoinKind.Left => optional == false ? "left join" : "left outer join",
        JoinKind.Right => optional == false ? "right join" : "right outer join",
        JoinKind.Full => optional == false ? "full join" : "full outer join",
        JoinKind.NaturalInner => optional == true ? "natural inner join" : "natural join",
        JoinKind.NaturalLeft => optional == false ? "natural left join" : "natural left outer join",
        JoinKind.NaturalRight => optional == false ? "natural right join" : "natural right outer join",
        JoinKind.NaturalFull => optional == false ? "natural full join" : "natural full outer join",
        JoinKind.LateralInner => "cross apply", JoinKind.LateralLeft => "outer apply",
        JoinKind.Straight => "straight_join", JoinKind.LeftSemi => "left semi join", JoinKind.LeftAnti => "left anti join",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
