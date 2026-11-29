using System.Collections.Immutable;

namespace Korda.Orm;

// JSONArrayQuery.accept / acceptJSONArrayAgg at jOOQ 3.21.10. The subquery is visited once;
// outer order keys refer only to its output, so volatile expressions are never repeated.
internal static class JsonArrayQueryWriter
{
    internal static void Write(JsonConstructionNode node, QueryNode query, ISqlWriter writer)
    {
        if (SqlSemanticBuilder.QueryOutputs(query) is not [var item]) throw Unsupported("shape");
        bool binary = node.Operation == FunctionId.JsonbArray;
        if (writer.Profile.Family == DatabaseFamily.PostgreSql)
        {
            if (node.NullPolicy != DocumentNullPolicy.Null)
            {
                writer.Write("JSON_ARRAY(");
                writer.Visit(query, 0);
                writer.Write(" RETURNING " + JsonFunctionWriter.ReturningType(node.Returning ?? node.ResultType) + ")");
                return;
            }
            if (item.Type.Id.Value == "array") throw Unsupported("nullable-array-input");
            writer.Write("CAST(" + (binary ? "to_jsonb" : "to_json") + "(ARRAY(");
            writer.Visit(query, 0);
            writer.Write(")) AS " + JsonFunctionWriter.ReturningType(node.Returning ?? node.ResultType) + ")");
            return;
        }
        if (binary || node.Returning != null) throw Unsupported("returning");
        if (writer.Profile.Family == DatabaseFamily.MariaDb) throw Unsupported("group-concat-limit");
        bool sqlite = writer.Profile.Family == DatabaseFamily.Sqlite;
        if (!sqlite && writer.Profile.Family != DatabaseFamily.MySql) throw Unsupported("profile");
        ImmutableArray<SortNode> order = query switch { SelectNode select => select.OrderBy, SetNode set => set.OrderBy, _ => [] };
        foreach (var sort in order)
            if (!(sort.Expression is AliasNode alias && alias.Alias == item.Alias) &&
                !QueryExpressions.Equivalent(SqlSemanticBuilder.Unalias(sort.Expression), SqlSemanticBuilder.Unalias(item.Expression)))
                throw Unsupported("unprojected-order");
        var relationName = new ExpansionNames(query).Take("json_rows");
        var column = writer.Quote(new([relationName, item.Alias]));
        string value = item.Type.Id.Value switch
        {
            "json" => sqlite ? "json(" + column + ")" : "CAST(" + column + " AS JSON)",
            "boolean" => (sqlite ? "json(" : "CAST(") + "CASE WHEN " + column + " IS NULL THEN 'null' WHEN " +
                column + " THEN 'true' ELSE 'false' END" + (sqlite ? ")" : " AS JSON)"),
            "int16" or "int32" or "int64" or "float32" or "float64" or "text" => column,
            _ => throw Unsupported("scalar-encoding")
        };
        if (sqlite)
        {
            writer.Write("(SELECT json_group_array(" + value);
            Order();
            writer.Write(")");
        }
        else
        {
            writer.Write("COALESCE((SELECT JSON_ARRAYAGG(" + value + ")");
            if (!order.IsEmpty)
            {
                writer.Write(" OVER (");
                Order();
                writer.Write(" ROWS BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING)");
            }
        }
        writer.Write(" FROM (");
        writer.Visit(query, 0);
        writer.Write(") AS " + writer.Quote(new([relationName])));
        if (node.NullPolicy == DocumentNullPolicy.Absent) writer.Write(" WHERE " + column + " IS NOT NULL");
        writer.Write(sqlite ? ")" : " LIMIT 1), JSON_ARRAY())");

        void Order()
        {
            for (int i = 0; i < order.Length; i++)
            {
                var sort = order[i];
                writer.Write(i == 0 ? " ORDER BY " : ", ");
                if (sort.Nulls != NullOrder.Unspecified)
                    writer.Write("(" + column + " IS NULL)" + (sort.Nulls == NullOrder.First ? " DESC, " : " ASC, "));
                writer.Write(column + (sort.Direction == SortDirection.Descending ? " DESC" : " ASC"));
            }
        }

        KordaOrmException Unsupported(string reason) => new("KORM-DIALECT-001", "json.array-query." + reason,
            "This profile cannot preserve the declared JSON array query options and row shape.") { Profile = writer.Profile };
    }
}
