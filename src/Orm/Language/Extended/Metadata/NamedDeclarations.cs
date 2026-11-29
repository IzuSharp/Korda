using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>An explicitly declared schema object's SQL name and structural comment.</summary>
public class SqlNamedDeclaration
{
    internal SqlNamedDeclaration(SqlName name, SqlComment comment) => (Name, Comment) =
        (name ?? throw new ArgumentNullException(nameof(name)), comment);

    /// <summary>The ordered identifier segments used for this declaration.</summary>
    public SqlName Name { get; }
    /// <summary>The declared structural comment.</summary>
    public SqlComment Comment { get; }
    /// <summary>Returns the final name segment.</summary>
    public string GetName() => Name.Segments[^1];
    /// <summary>Returns the full SQL identifier.</summary>
    public SqlName GetQualifiedName() => Name;
    /// <summary>Returns an identifier containing only the final segment.</summary>
    public SqlName GetUnqualifiedName() => Name.UnqualifiedName();
    /// <summary>Returns the declared comment text.</summary>
    public string GetComment() => Comment.Text;
    /// <summary>Returns the structural comment handle.</summary>
    public SqlComment GetCommentPart() => Comment;
}

/// <summary>A named database character set.</summary>
public sealed class SqlCharacterSet : SqlNamedDeclaration
{
    internal SqlCharacterSet(SqlName name) : base(name,Sql.Comment("")) { }
}

/// <summary>A named SQL domain and its ordered check constraints.</summary>
public class SqlDomain : SqlNamedDeclaration
{
    private readonly ImmutableArray<SqlConstraint> checks;
    internal SqlDomain(SqlName name, SqlTypeDescriptor? type, IEnumerable<SqlConstraint> checks) : base(name,Sql.Comment(""))
    {
        BaseType = type;
        this.checks = [.. checks];
        foreach (var check in this.checks)
        {
            if (check?.Node.Check is not { } condition)
                throw SchemaMetadata.Invalid("A domain check requires a declared CHECK constraint.");
            QueryValidator.ValidateExpression(condition, [], [], "Domain.Check", domainBaseType: type);
        }
    }

    /// <summary>The declared base descriptor, when type evidence was supplied.</summary>
    public SqlTypeDescriptor? BaseType { get; }
    /// <summary>Returns domain CHECKs in declaration order.</summary>
    public ImmutableArray<SqlConstraint> GetChecks() => checks;
}

/// <summary>A SQL domain with a closed CLR carrier and its base SQL type.</summary>
public sealed class SqlDomain<T> : SqlDomain
{
    internal SqlDomain(SqlName name, SqlType<T> type, IEnumerable<SqlConstraint> checks) : base(name,type.Descriptor,checks) => Type = type;
    /// <summary>The SQL descriptor and snapshot operation of the base carrier.</summary>
    public SqlType<T> Type { get; }
    /// <summary>Replaces the domain's constraints with their frozen declaration order.</summary>
    public SqlDomain<T> WithChecks(params SqlConstraint[] constraints) => new(Name,Type,constraints);
}

/// <summary>The name and descriptor shared by statically typed SQL sequences.</summary>
public interface ISqlSequenceDeclaration
{
    /// <summary>The sequence's qualified SQL identifier.</summary>
    SqlName Name { get; }
    /// <summary>The exact SQL result descriptor.</summary>
    SqlTypeDescriptor Descriptor { get; }
}

public static partial class Sql
{
    /// <summary>Declares a named object with its explicit SQL comment.</summary>
    public static SqlNamedDeclaration Named(SqlName name, SqlComment comment) => new(name,comment);
    /// <summary>Declares a character set from an SQL identifier.</summary>
    public static SqlCharacterSet CharacterSet(SqlName name) => new(name);
    /// <summary>Declares a character set from one unquoted identifier segment.</summary>
    public static SqlCharacterSet CharacterSet(string name) => CharacterSet(Name(name));
    /// <summary>Declares a domain without asserting its base type.</summary>
    public static SqlDomain Domain(SqlName name) => new(name,null,[]);
    /// <summary>Declares a domain with an unqualified name and unspecified base type.</summary>
    public static SqlDomain Domain(string name) => Domain(Name(name));
    /// <summary>Declares a domain with a known SQL base descriptor.</summary>
    public static SqlDomain<T> Domain<T>(SqlName name, SqlType<T> type) => new(name,type,[]);
    /// <summary>Declares an unqualified domain with a known SQL base descriptor.</summary>
    public static SqlDomain<T> Domain<T>(string name, SqlType<T> type) => Domain(Name(name),type);
    /// <summary>Declares a domain with its predefined closed CLR carrier type.</summary>
    public static SqlDomain<T> Domain<T>(SqlName name) => Domain(name,GetDataType<T>());
    /// <summary>Declares an unqualified domain with its predefined closed CLR carrier type.</summary>
    public static SqlDomain<T> Domain<T>(string name) => Domain<T>(Name(name));
}

/// <summary>Inspects statically declared schema objects and their typed components.</summary>
public static partial class SchemaMetadata
{
    /// <summary>Returns a qualified object's enclosing schema when its name declares one.</summary>
    public static SqlSchema? GetSchema(this SqlNamedDeclaration declaration) =>
        DeclaredNames.Qualifier(declaration.Name) is { } qualifier ? Sql.Schema(qualifier) : null;
    /// <summary>Returns a qualified object's catalog through its enclosing schema.</summary>
    public static SqlCatalog? GetCatalog(this SqlNamedDeclaration declaration) => declaration.GetSchema()?.GetCatalog();

    /// <summary>Gets the simple SQL collation name.</summary>
    public static string GetName(this Collation collation) => collation.Name.Segments[^1];
    /// <summary>Gets the bound relation of a declared physical table column.</summary>
    public static Table GetTable<T>(this Field<T> field) => QueryProjection.Payload(field).ColumnSource as Table ??
        throw new KordaOrmException("KORM-SCOPE-001","TableField","The field has no declared physical table.");
}

internal static class DeclaredNames
{
    internal static SqlName? Qualifier(SqlName name) => name.Segments.Length < 2 ? null : new(name.Segments.RemoveAt(name.Segments.Length - 1));
    internal static SqlName Qualify(SqlName parent, SqlName name) => name.Segments.Length == 1 ? parent.Append(name) : name;

    internal static T? First<T>(ImmutableArray<T> entries, Func<T,SqlName> nameOf, string simpleName) where T : class =>
        entries.FirstOrDefault(entry => string.Equals(nameOf(entry).Segments[^1],simpleName,StringComparison.Ordinal));

    // AbstractNamed.find prefers an exact match and then the first matching unqualified segment.
    internal static T? Find<T>(ImmutableArray<T> entries, Func<T,SqlName> nameOf, SqlName name) where T : class
    {
        ArgumentNullException.ThrowIfNull(name);
        T? first = null;
        foreach (var entry in entries)
        {
            var candidate = nameOf(entry);
            if (candidate.Segments.SequenceEqual(name.Segments, StringComparer.Ordinal)) return entry;
            if (candidate.Segments[^1] == name.Segments[^1]) first ??= entry;
        }
        return first;
    }

    // AbstractNamed.findAll never falls back from a nonmatching qualifier to an unqualified name.
    internal static ImmutableArray<T> All<T>(IEnumerable<T> entries, Func<T,SqlName?> nameOf, SqlName name) =>
        [.. entries.Where(entry => nameOf(entry) is { } n && (n.Segments.SequenceEqual(name.Segments,StringComparer.Ordinal) ||
            name.Segments.Length == 1 && name.Segments[0] == n.Segments[^1]))];
}
