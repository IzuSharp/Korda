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
            var type = node.Returning ?? node.ResultType;
            bool bytes = JsonConstructorResult.Binary(type);
            bool serialize = bytes || JsonConstructorResult.CharacterLimit(type) is not null;
            if (!bytes && type.Id.Value is not ("json" or "pg.jsonb" or "text")) throw Unsupported("returning");
            string target = JsonConstructorResult.PostgresType(type);
            if (node.NullPolicy != DocumentNullPolicy.Null)
            {
                writer.Write("COALESCE(JSON_ARRAY(");
                writer.Visit(query, 0);
                writer.Write(" RETURNING " + target + "), " + (serialize ? "JSON_SERIALIZE('[]'::json RETURNING " : "CAST('[]' AS ") + target + "))");
                return;
            }
            if (item.Type.Id.Value == "array") throw Unsupported("nullable-array-input");
            writer.Write((serialize ? "JSON_SERIALIZE(" : "CAST(") + (binary ? "to_jsonb" : "to_json") + "(ARRAY(");
            writer.Visit(query, 0);
            writer.Write((serialize ? ")) RETURNING " : ")) AS ") + target + ")");
            return;
        }
        if (binary || node.Returning != null) throw Unsupported("returning");
        bool maria = writer.Profile.Family == DatabaseFamily.MariaDb;
        if (maria && QuantifiedComparisons.OuterReferences(query).Count != 0) throw Unsupported("correlated-materialization");
        bool single = maria && RelationalValidator.ProvesAtMostOne(query);
        bool sqlite = writer.Profile.Family == DatabaseFamily.Sqlite;
        if (!sqlite && !maria && writer.Profile.Family != DatabaseFamily.MySql) throw Unsupported("profile");
        ImmutableArray<SortNode> order = query switch { SelectNode select => select.OrderBy, SetNode set => set.OrderBy, _ => [] };
        foreach (var sort in single ? ImmutableArray<SortNode>.Empty : order)
            if (!(sort.Expression is AliasNode alias && alias.Alias == item.Alias) &&
                !QueryExpressions.Equivalent(SqlSemanticBuilder.Unalias(sort.Expression), SqlSemanticBuilder.Unalias(item.Expression)))
                throw Unsupported("unprojected-order");
        var names = new ExpansionNames(query);
        var relationName = names.Take("json_rows");
        var column = writer.Quote(new([relationName, item.Alias]));
        string value = item.Type.Id.Value switch
        {
            "json" => sqlite ? "json(" + column + ")" : maria ? "JSON_EXTRACT(" + column + ", '$')" : "CAST(" + column + " AS JSON)",
            "boolean" => (sqlite ? "json(" : maria ? "JSON_EXTRACT(" : "CAST(") + "CASE WHEN " + column + " IS NULL THEN 'null' WHEN " +
                column + " THEN 'true' ELSE 'false' END" + (sqlite ? ")" : maria ? ", '$')" : " AS JSON)"),
            "int16" or "int32" or "int64" or "float32" or "float64" or "text" => column,
            _ => throw Unsupported("scalar-encoding")
        };
        void MariaValue() => MariaJsonAggregateWriter.WriteValue(item.Type.Id.Value, () => writer.Write(column), writer);
        if (single)
        {
            writer.Write("COALESCE((SELECT JSON_ARRAY("); MariaValue(); writer.Write(")");
        }
        else if (maria)
        {
            if (item.Type.Id.Value is "float32" or "float64") throw Unsupported("scalar-encoding");
            writer.Write("COALESCE((SELECT ");
            MariaJsonAggregateWriter.WriteArray(MariaValue, Order, writer);
        }
        else if (sqlite)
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
        if (maria)
        {
            // A LIMIT barrier prevents derived_merge even when the inner query is
            // otherwise mergeable. The value and sort/NULL checks read a single cell.
            writer.Write("SELECT * FROM (");
            writer.Visit(query, 0);
            writer.Write(") AS " + writer.Quote(new([names.Take("json_input")])) + " LIMIT 18446744073709551615");
        }
        else writer.Visit(query, 0);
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
