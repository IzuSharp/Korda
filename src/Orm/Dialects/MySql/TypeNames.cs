namespace Korda.Orm;

internal static class MySqlTypeNames
{
    internal static void Validate(SqlNode node, SqlProfile profile)
    {
        var type = SqlSemanticBuilder.RelationalFieldType(node);
        if (type is not null && (type.Id.Value.StartsWith("pg.", StringComparison.Ordinal) ||
            type.Id.Value.StartsWith("postgresql.", StringComparison.Ordinal) || type.Id.Value == "array" ||
            type.Facets.Domain is not null ||
            type.Id.Value == "timetz" && node is ParameterNode or ColumnNode))
            throw new KordaOrmException("KORM-DIALECT-001", "mysql.type",
                $"MySQL cannot preserve SQL type '{type.Id.Value}'.") { Profile = profile };
        if (node is CastNode { ValuesParameterType: false, SerializeJsonResult: false } cast && SqlTypeSpellings.Cast(cast.ResultType, DatabaseFamily.MySql) is null)
            throw new KordaOrmException("KORM-DIALECT-001", "mysql.cast",
                $"MySQL has no CAST target for '{cast.ResultType.Id.Value}'.") { Profile = profile };
    }
}
