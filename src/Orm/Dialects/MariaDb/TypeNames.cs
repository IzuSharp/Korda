namespace Korda.Orm;

internal static class MariaDbTypeNames
{
    internal static void Validate(SqlNode node, SqlProfile profile)
    {
        var type = SqlSemanticBuilder.RelationalFieldType(node);
        if (type is not null && (type.Id.Value.StartsWith("pg.", StringComparison.Ordinal) ||
            type.Id.Value.StartsWith("postgresql.", StringComparison.Ordinal) ||
            type.Id.Value is "array" or "timetz" || type.Facets.Domain is not null))
            throw MariaDbLowering.Unsupported(profile, "mariadb.type", type.Id.Value, node.Kind + ".Type");
        if (node is CastNode { ValuesParameterType: false, SerializeJsonResult: false } cast && SqlTypeSpellings.Cast(cast.ResultType, DatabaseFamily.MariaDb) is null)
            throw MariaDbLowering.Unsupported(profile, "mariadb.cast", $"CAST({cast.ResultType.Id.Value})", "Cast.Type");
    }
}
