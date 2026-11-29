namespace Korda.Orm;

/// <summary>An immutable SQL grammar token supplied by a declared operation.</summary>
public sealed class SqlKeyword
{
    /// <summary>The canonical grammar spelling.</summary>
    public string Text { get; }
    internal SqlKeyword(string text)=>Text=text;
    // Multiword tokens from org.jooq.impl.Keywords at the pinned 3.21.10 source.
    private static readonly HashSet<string> Phrases = new(StringComparer.OrdinalIgnoreCase)
    {
        "add column", "alter column", "alter constraint", "alter index",
        "alter schema", "alter table", "anti join", "as of",
        "begin catch", "begin try", "bulk collect into", "change column",
        "character set", "connect by", "current row", "current value for",
        "day to second", "default values", "distinct on", "do nothing",
        "do update", "drop column", "drop constraint", "drop default",
        "drop not null", "end catch", "end if", "end loop",
        "end try", "execute block", "execute immediate", "execute statement",
        "fetch first", "fetch next", "for portion of", "foreign key",
        "grant option for", "group by", "grouping sets", "hour to second",
        "if exists", "if not exists", "ignore nulls", "increment by",
        "is document", "is json", "is not document", "is not json",
        "is not null", "is null", "lock in share mode", "merge into",
        "next value for", "not enforced", "not in", "not null",
        "nulls first", "nulls last", "on commit delete rows", "on commit drop",
        "on commit preserve rows", "on conflict", "on constraint", "on delete",
        "on duplicate key update", "on update", "order by", "partition by",
        "previous value for", "primary key", "rename column", "rename constraint",
        "rename index", "rename object", "rename sequence", "rename table",
        "rename to", "respect nulls", "restart with", "rows from",
        "rows only", "rows with ties", "semi join", "set data type",
        "set default", "set not null", "start at", "start with",
        "time with time zone", "timestamp with time zone", "unbounded following", "unbounded preceding",
        "using index", "with check option", "with data", "with grant option",
        "with lock", "with no data", "with no datacopy", "with primary key",
        "with read only", "with rollup", "with ties", "within group",
        "year to day", "year to fraction", "year to month",
    };

    internal static SqlKeyword Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        bool word = text.Length > 0 && char.IsAsciiLetter(text[0]) &&
            text.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
        if (!word && !Phrases.Contains(text))
            throw new KordaOrmException("KORM-MODEL-001", "Keyword", "Expected one grammar token or a recognized compound SQL keyword.");
        return new(text);
    }

    /// <summary>The canonical grammar spelling.</summary>
    public override string ToString()=>Text;
}
