using System.Globalization;

namespace Korda.Orm;

// jOOQ MultisetAgg.acceptDefaultJSONEmulation and JSONArrayAgg.accept0, 3.21.10.
// Keep rows positional and preserve the difference between [] and [[null]].
internal static class MultisetAggregateWriter
{
    internal static void Write(AggregateCallNode call, ISqlWriter writer, bool mysqlWindow = false)
    {
        var shape = SqlSemanticBuilder.RequireCollectionShape(call);
        var family = writer.Profile.Family;
        bool pg = family == DatabaseFamily.PostgreSql, sqlite = family == DatabaseFamily.Sqlite;
        bool maria = family == DatabaseFamily.MariaDb, mysql = family == DatabaseFamily.MySql;
        if (shape.JsonMembers.Any(m => m.Kind != ResultMemberKind.Scalar))
            throw Error("KORM-NESTED-006", "A nested child requires its recursively declared cell encoder.");
        if (call.Filter is not null && (maria || mysql))
            throw Error("KORM-DIALECT-001", "This profile requires a filtered collection input before positional aggregation.");
        if (call.Distinct && (mysql || maria || !call.WithinGroup.IsEmpty || shape.JsonMembers.Any(m =>
                m.LogicalType.Id.Value is not ("int16" or "int32" or "int64" or "boolean"))))
            throw Error("KORM-DIALECT-001", "The declared row equality and order require a DISTINCT input relation.");
        if (mysql && !mysqlWindow && !call.WithinGroup.IsEmpty)
            throw Error("KORM-DIALECT-001", "An ordered MySQL collection requires a complete row-source window.");
        if (maria)
        {
            if (call.Arguments.Any(a => !SqlSemanticBuilder.Effects(a).CanDuplicate))
                throw Error("KORM-NESTED-004", "The MariaDB byte-budget guard requires repeatable nested cells.");
            writer.Write("CASE WHEN COUNT(*) = 0 THEN JSON_ARRAY() WHEN SUM(OCTET_LENGTH(");
            Row(); writer.Write(")) + COUNT(*) + 1 > LEAST(");
            writer.Write(shape.Budget.MaxBytes.ToString(CultureInfo.InvariantCulture));
            writer.Write(", @@session.group_concat_max_len) THEN JSON_OBJECT('$korda_error', 'nested-budget') ELSE ");
        }
        if (pg || mysql && !mysqlWindow) writer.Write("COALESCE(");
        writer.Write(pg ? "jsonb_agg(" : sqlite ? "json_group_array(" : "JSON_ARRAYAGG(");
        if (call.Distinct) writer.Write("DISTINCT ");
        Row();
        if (!mysqlWindow) Order();
        writer.Write(")");
        if (mysqlWindow)
        {
            writer.Write(" OVER ("); Order(); writer.Write(" ROWS BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING)");
        }
        if (call.Filter is not null) { writer.Write(" FILTER (WHERE "); writer.Visit(call.Filter, 0); writer.Write(")"); }
        if (pg) writer.Write(", '[]'::jsonb)"); else if (mysql && !mysqlWindow) writer.Write(", JSON_ARRAY())");
        if (maria) writer.Write(" END");

        void Order()
        {
            for (int i = 0; i < call.WithinGroup.Length; i++)
            {
                var key = call.WithinGroup[i];
                if ((maria || mysql) && key.Nulls != NullOrder.Unspecified)
                    throw Error("KORM-DIALECT-001", "This aggregate order needs explicit NULL-order lowering.");
                writer.Write(i == 0 ? " ORDER BY " : ", "); writer.Visit(key.Expression, 0);
                writer.Write(key.Direction == SortDirection.Ascending ? " ASC" : " DESC");
                if (key.Nulls != NullOrder.Unspecified) writer.Write(key.Nulls == NullOrder.First ? " NULLS FIRST" : " NULLS LAST");
            }
        }
        void Row()
        {
            writer.Write(pg ? "jsonb_build_array(" : "JSON_ARRAY(");
            for (int i = 0; i < shape.JsonMembers.Length; i++)
            {
                if (i > 0) writer.Write(", ");
                Cell(call.Arguments[i], shape.JsonMembers[i]);
            }
            writer.Write(")");
        }
        void Cell(SqlNode value, NestedJsonMember c)
        {
            var id = c.LogicalType.Id.Value;
            if (c.LogicalType.Facets.Domain is not null || c.LogicalType.Facets.ElementType is not null ||
                c.ConversionId is not (null or "cast.int32.checked" or "aggregate.int-sum.decimal" or "aggregate.numeric-avg.decimal"
                    or "aggregate.decimal-sum.decimal" or "aggregate.floating.double"))
                throw Error("KORM-NESTED-006", "The cell has no static encoding for its type and conversion.");
            void Visit() => writer.Visit(value, 0);
            switch (id)
            {
                case "int16": case "int32": case "int64": case "text": case "float32": case "float64": Visit(); break;
                case "boolean":
                    if (pg) { Visit(); break; }
                    StartJson(); writer.Write("CASE "); Visit(); writer.Write(" WHEN 1 THEN 'true' WHEN 0 THEN 'false' ELSE NULL END"); EndJson(); break;
                case "uuid":
                    writer.Write(pg ? "lower(CAST(" : "lower("); Visit(); writer.Write(pg ? " AS text))" : ")"); break;
                case "decimal":
                    writer.Write("CAST("); Visit();
                    writer.Write(pg || sqlite ? " AS text)" : " AS CHAR CHARACTER SET utf8mb4)"); break;
                case "binary":
                    if (pg) { writer.Write("upper(encode("); Visit(); writer.Write(", 'hex'))"); }
                    else if (sqlite)
                    {
                        if (!SqlSemanticBuilder.Effects(value).CanDuplicate) throw Error("KORM-NESTED-004", "The binary NULL guard requires a repeatable cell.");
                        writer.Write("CASE WHEN "); Visit(); writer.Write(" IS NULL THEN NULL ELSE hex("); Visit(); writer.Write(") END");
                    }
                    else { writer.Write("HEX("); Visit(); writer.Write(")"); }
                    break;
                case "json": case "pg.jsonb":
                    if (id == "pg.jsonb" && !pg) throw Error("KORM-DIALECT-001", "The cell's JSONB identity requires PostgreSQL.");
                    if (!SqlSemanticBuilder.Effects(value).CanDuplicate) throw Error("KORM-NESTED-004", "A JSON presence discriminator requires a repeatable cell.");
                    if (!pg) StartJson();
                    writer.Write(pg ? "jsonb_build_array(CASE WHEN " : "JSON_ARRAY(CASE WHEN "); Visit(); writer.Write(" IS NULL THEN 0 ELSE 1 END, ");
                    if (!pg) StartJson(); Visit(); if (!pg) EndJson(); writer.Write(")"); if (!pg) EndJson(); break;
                default: throw Error("KORM-NESTED-006", "The collection cell requires its selected closed transport conversion.");
            }
        }
        void StartJson() => writer.Write(sqlite ? "json(" : mysql ? "CAST(" : "JSON_EXTRACT(");
        void EndJson() => writer.Write(sqlite ? ")" : mysql ? " AS JSON)" : ", '$')");
        KordaOrmException Error(string code, string detail) => new(code, "MultisetAgg", detail) { Profile = writer.Profile };
    }
}
