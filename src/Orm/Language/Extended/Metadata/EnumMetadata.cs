using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>An explicit database enum label and its closed CLR value.</summary>
public sealed class SqlEnumLabel<T> where T : struct, Enum
{
    internal SqlEnumLabel(SqlName? typeName, SqlSchema? schema, T value, string literal)
        => (Value,Literal,TypeName,Schema) = (value,literal,typeName,schema);
    /// <summary>The closed CLR enum constant registered for this database literal.</summary>
    public T Value { get; }
    /// <summary>The original SQL enum literal.</summary>
    public string Literal { get; }
    private SqlName? TypeName { get; }
    private SqlSchema? Schema { get; }
    /// <summary>The database type name, when this is a named SQL enum.</summary>
    public string? GetName() => TypeName?.Segments[^1];
    /// <summary>The declared schema for a schema-scoped enum.</summary>
    public SqlSchema? GetSchema() => Schema;
    /// <summary>The declared catalog for a database-scoped enum.</summary>
    public SqlCatalog? GetCatalog() => Schema?.GetCatalog();
}

/// <summary>A reflection-free lookup from exact database literals to their closed enum constants.</summary>
public sealed class SqlEnumLabels<T> where T : struct, Enum
{
    private readonly ImmutableDictionary<string,SqlEnumLabel<T>> labels;
    internal SqlEnumLabels(SqlName? name, SqlSchema? schema, (T Value,string Literal)[] values)
    {
        var items = ImmutableDictionary.CreateBuilder<string,SqlEnumLabel<T>>(StringComparer.Ordinal);
        foreach (var (value,literal) in values)
        {
            ArgumentNullException.ThrowIfNull(literal);
            if (!items.TryAdd(literal,new(name,schema,value,literal))) throw SchemaMetadata.Invalid("Duplicate database enum label.");
        }
        labels = items.ToImmutable();
    }
    /// <summary>Finds an exact database literal or returns null when no registered label matches.</summary>
    public SqlEnumLabel<T>? LookupLiteral(string? literal) => literal is null ? null : labels.GetValueOrDefault(literal);
}

public static partial class Sql
{
    /// <summary>Freezes explicit database enum labels without enumerating CLR members at runtime.</summary>
    public static SqlEnumLabels<T> EnumLabels<T>(SqlName? name, SqlSchema? schema, params (T Value,string Literal)[] values)
        where T : struct, Enum => new(name,schema,values);
}
