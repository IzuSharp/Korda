namespace Korda.Orm;

internal static class MariaDbTypeNames
{
    internal static void Validate(SqlNode node, SqlProfile profile)
    {
        var type = SqlSemanticBuilder.RelationalFieldType(node);
        if (type is not null && (type.Id.Value.StartsWith("pg.", StringComparison.Ordinal) ||
            type.Id.Value.StartsWith("postgresql.", StringComparison.Ordinal) ||
            type.Id.Value is "array" or "timetz" || type.Facets.Domain is not null))
            throw new KordaOrmException("KORM-DIALECT-001", "mariadb.type",
                $"MariaDB cannot preserve SQL type '{type.Id.Value}'.") { Profile = profile };
        if (node is CastNode { ValuesParameterType: false, SerializeJsonResult: false } cast && SqlTypeSpellings.Cast(cast.ResultType, DatabaseFamily.MariaDb) is null)
            throw new KordaOrmException("KORM-DIALECT-001", "mariadb.cast",
                $"MariaDB has no CAST target for '{cast.ResultType.Id.Value}'.") { Profile = profile };
    }
}
