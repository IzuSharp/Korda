namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Creates an explicitly unquoted identifier from one segment.</summary>
    public static SqlName UnquotedName(string segment) => Name(segment).UnquotedName();

    /// <summary>Creates a qualified unquoted identifier from its individual segments.</summary>
    public static SqlName UnquotedName(params string[] segments) => UnquotedName((IEnumerable<string>)segments);

    /// <summary>Snapshots a sequence of bare identifier segments.</summary>
    public static SqlName UnquotedName(IEnumerable<string> segments) => Name(segments).UnquotedName();

    /// <summary>Creates a bare database system identifier.</summary>
    public static SqlName SystemName(string segment) => Name(segment).SetMode(SqlNameQuoting.System);

    /// <summary>Creates a qualified system identifier from its individual segments.</summary>
    public static SqlName SystemName(params string[] segments) => SystemName((IEnumerable<string>)segments);

    /// <summary>Snapshots the segments of a qualified system identifier.</summary>
    public static SqlName SystemName(IEnumerable<string> segments) => Name(segments).SetMode(SqlNameQuoting.System);

    /// <summary>Creates a grammar token or a known compound keyword for a declared SQL template.</summary>
    public static SqlKeyword Keyword(string text) => SqlKeyword.Parse(text);
}

public static partial class NameOperations
{
    /// <summary>Reads the common quoting instruction, or Mixed when segments use different instructions.</summary>
    public static SqlNameQuoting Quoted(this SqlName name)
    {
        var mode = name.Mode(0);
        return Enumerable.Range(1, name.Segments.Length - 1).Any(i => name.Mode(i) != mode)
            ? SqlNameQuoting.Mixed : mode;
    }

    /// <summary>Returns a name with every segment explicitly quoted.</summary>
    public static SqlName QuotedName(this SqlName name) => name.SetMode(SqlNameQuoting.Quoted);

    /// <summary>Returns a name with every segment validated for unquoted rendering.</summary>
    public static SqlName UnquotedName(this SqlName name) => name.SetMode(SqlNameQuoting.Unquoted);
}

public sealed partial class SqlTemplatePart
{
    /// <summary>Places a structured identifier in a declared SQL template.</summary>
    public static SqlTemplatePart From(SqlName name) =>
        new(new IdentifierPartNode(name ?? throw new ArgumentNullException(nameof(name))), ParameterValues.Empty);

    /// <summary>Places a validated grammar token in a declared SQL template.</summary>
    public static SqlTemplatePart From(SqlKeyword keyword) =>
        new(new KeywordPartNode((keyword ?? throw new ArgumentNullException(nameof(keyword))).Text), ParameterValues.Empty);
}
