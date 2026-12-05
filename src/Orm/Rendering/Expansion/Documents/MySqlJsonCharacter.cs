using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonCharacter
{
    internal static int? Width(JsonConstructionNode node)
    {
        if (node is not { Operation: FunctionId.JsonValue or FunctionId.JsonQuery, Arguments: [ParameterNode or LiteralNode, _] })
            return null;
        var type = node.Returning ?? node.ResultType;
        return type.Nullability == SqlNullability.Nullable && JsonConstructorResult.CharacterLimit(type) is int width and <= 10485760
            ? width : null;
    }

    internal static void Require(ISqlWriter writer, bool query)
    {
        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", query ? "json-query.bound-or-literal.varchar" : "json-value.bound-or-literal.varchar",
                "document.json-table-path.varchar", ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
    }

    internal static void Default(SqlNode fallback, int width, string alias, ISqlWriter writer)
    {
        string limit = width.ToString(CultureInfo.InvariantCulture);
        string value = alias + ".v";
        // A selected DEFAULT undergoes its own assignment to varchar(n). Its
        // conversion failure propagates even when the original outcome was ON ERROR.
        writer.Write("(SELECT CASE WHEN CHAR_LENGTH(RTRIM(" + value + "))>" + limit +
            " THEN (SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS invalid_width WHERE " + value +
            " IS NOT NULL) ELSE LEFT(" + value + "," + limit + ") END FROM JSON_TABLE(JSON_ARRAY(");
        writer.Visit(fallback, 0);
        writer.Write("), '$' COLUMNS(v LONGTEXT PATH '$[0]')) AS " + alias + ")");
    }
}
