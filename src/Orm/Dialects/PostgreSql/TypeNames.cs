namespace Korda.Orm;

internal static class PostgreSqlTypeNames
{
    internal static string ForCast(SqlTypeDescriptor type, ISqlWriter writer)
    {
        var facets = type.Facets;
        string id = type.Id.Value;
        if (id == "array" && facets is { ElementType: { } element, Domain: null, Precision: null, Scale: null, Length: null })
            return Name(element.Value, new TypeFacets(), writer) + "[]";
        return Name(id, facets, writer);
    }

    private static string Name(string id, TypeFacets facets, ISqlWriter writer)
    {
        int separator = id.IndexOf('|');
        if (separator >= 0 && id[..separator] is "pg.domain" or "pg.enum" or "pg.range" or "pg.composite")
            return writer.Quote(SqlSemanticBuilder.DecodeQualifiedTypeName(id.AsSpan(separator)) ?? throw Invalid());

        if (facets.Domain is not null || facets.ElementType is not null) throw Invalid();
        if (id == "decimal" && facets is { Length: null, Precision: >= 1 and <= 1000 })
            return FormattableString.Invariant($"numeric({facets.Precision},{facets.Scale ?? 0})");
        if (id == "text" && facets is { Precision: null, Scale: null, Length: > 0 and <= 10485760 })
            return FormattableString.Invariant($"varchar({facets.Length})");
        if (id is "timestamp" or "timestamptz" or "time" or "timetz")
        {
            if (facets.Length.HasValue || facets.Scale.HasValue || facets.Precision > 6) throw Invalid();
            return (id is "time" or "timetz" ? "time" : "timestamp") +
                (facets.Precision is int p ? FormattableString.Invariant($"({p})") : "") +
                (id is "timestamptz" or "timetz" ? " with time zone" : "");
        }
        if (facets != new TypeFacets()) throw Invalid();
        return id switch
        {
            "boolean" => "boolean", "int8" or "uint8" or "int16" => "smallint",
            "uint16" or "int32" => "integer", "uint32" or "int64" => "bigint",
            "decimal" or "decimal-integer" => "numeric", "float32" => "real", "float64" => "double precision",
            "text" => "text", "binary" => "bytea", "uuid" => "uuid", "date" => "date",
            "json" => "json", "pg.jsonb" => "jsonb", "xml" => "xml", "postgresql.tid" => "pg_catalog.tid",
            _ => throw Invalid()
        };
    }

    private static KordaOrmException Invalid() =>
        new("KORM-TYPE-006", "Cast.Type", "The SQL type or its facets have no exact PostgreSQL cast spelling.");
}
