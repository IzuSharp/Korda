namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Counts all rows or present composite values of a qualified relation.</summary>
    public static Field<long> Count(Asterisk star) => CountStar(star, false);

    /// <summary>Counts present composite values of a qualified relation after duplicate elimination.</summary>
    public static Field<long> CountDistinct(Asterisk star) => CountStar(star, true);

    /// <summary>Counts all rows or qualified composite values with an Int64 result.</summary>
    public static Field<long> CountLarge(Asterisk star) => CountStar(star, false);

    /// <summary>Counts distinct qualified composite values with an Int64 result.</summary>
    public static Field<long> CountLargeDistinct(Asterisk star) => CountStar(star, true);

    private static Field<long> CountStar(Asterisk star, bool distinct)
    {
        ArgumentNullException.ThrowIfNull(star);
        if (star.HasExclusions)
            throw new KordaOrmException("KORM-QUERY-002", "Count", "A projection exclusion cannot supply an aggregate argument.");
        if (star.Qualifier is not { } relation)
        {
            if (distinct) throw new KordaOrmException("KORM-QUERY-002", "CountDistinct", "A distinct star must identify a relation.");
            return Count();
        }
        var name = relation.Node switch
        {
            TableNode t => t.Alias is null ? t.Name : new SqlName([t.Alias]),
            DerivedTableNode t => new SqlName([t.Alias]),
            CteReferenceNode t => new SqlName([t.Alias]),
            TableFunctionNode t => new SqlName([t.Alias]),
            RelationDecorationNode t => new SqlName([t.Alias]),
            JsonTableNode t => new SqlName([t.Alias]),
            XmlTableNode t => new SqlName([t.Alias]),
            _ => throw new KordaOrmException("KORM-SCOPE-001", "Count", "A qualified star requires a bound relation name.")
        };
        var input = new QualifiedAsteriskNode(relation.Id, name);
        // The FROM declaration owns any captures in the relation body. A reference adds none.
        return new(SqlTypes.Int64, new AggregateCallNode(AggregateId.Count, [input], distinct, null, [],
            SqlTypes.Int64.Descriptor, null), ParameterValues.Empty);
    }
}
