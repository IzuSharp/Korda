using System.Globalization;
using System.Collections.Immutable;

namespace Korda.Orm;

// jOOQ MultisetAgg.acceptDefaultJSONEmulation and JSONArrayAgg.accept0, 3.21.10.
// Keep rows positional and preserve the difference between [] and [[null]].
internal static class MultisetAggregateWriter
{
    internal static void WriteRow(NestedRowNode node, ISqlWriter writer)
    {
        var row = SqlSemanticBuilder.AggregateCall(AggregateId.MultisetAgg,
            node.Items.Select(i => i.Expression).ToImmutableArray(), false, null, [], Sql.JsonType.Descriptor, null)
            with { CollectionShape = node.Shape };
        Render(row, writer, false, true);
    }

    internal static void Write(AggregateCallNode call, ISqlWriter writer, bool mysqlWindow = false) =>
        Render(call, writer, mysqlWindow, false);

    // A scalar SELECT can be evaluated for both the row payload and its guard only
    // if cardinality is proved and its source, predicates and outputs are repeatable.
    private static bool CanRepeatCell(SqlNode node) => node switch
    {
        ScalarSubqueryNode scalar => RelationalValidator.ProvesAtMostOne(scalar.Query) && CanRepeatCell(scalar.Query),
        SelectNode { LockClause: null } or AliasNode or NullabilityNode or
            FunctionNode { Function: FunctionId.Count or FunctionId.Min or FunctionId.Max } or
            AggregateCallNode { Operation: AggregateId.Count or AggregateId.CountDistinct or AggregateId.Min or AggregateId.Max } =>
                QueryExpressions.Children(node).All(CanRepeatCell),
        TableNode or CteReferenceNode => true,
        _ => SqlSemanticBuilder.Effects(node).CanDuplicate
    };

    private static void Render(AggregateCallNode call, ISqlWriter writer, bool mysqlWindow, bool rowOnly)
    {
        var shape = SqlSemanticBuilder.RequireCollectionShape(call);
        var family = writer.Profile.Family;
        bool pg = family == DatabaseFamily.PostgreSql, sqlite = family == DatabaseFamily.Sqlite;
        bool maria = family == DatabaseFamily.MariaDb, mysql = family == DatabaseFamily.MySql;
        if (rowOnly) { Row(); return; }
        if (call.Filter is not null && (maria || mysql))
            throw Error("KORM-DIALECT-001", "This profile requires a filtered collection input before positional aggregation.");
        if (call.Distinct && (mysql || maria || !call.WithinGroup.IsEmpty || shape.JsonMembers.Any(m =>
                m.LogicalType.Id.Value is not ("int16" or "int32" or "int64" or "boolean"))))
            throw new KordaOrmException("KORM-DIALECT-001", "nested.distinct-input-relation",
                "This collection needs a distinct typed input relation that preserves its filter, tuple equality and ordering.") { Profile = writer.Profile };
        if (mysql && !mysqlWindow && !call.WithinGroup.IsEmpty)
            throw Error("KORM-DIALECT-001", "An ordered MySQL collection requires a complete row-source window.");
        if (maria)
        {
            foreach (var argument in call.Arguments)
                if (argument is NestedRowNode or NestedMultisetNode) MultisetQueryWriter.CheckStable(argument);
                else if (!CanRepeatCell(argument))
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
                writer.Write(key.Direction.SqlSuffix());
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
            if (c.Kind != ResultMemberKind.Scalar)
            {
                if (!pg) StartJson();
                if (value is NestedRowNode r) WriteRow(r, writer); else writer.Visit(value, 0);
                if (!pg) EndJson();
                return;
            }
            var id = c.LogicalType.Id.Value;
            if (c.LogicalType.Facets.Domain is not null || c.LogicalType.Facets.ElementType is not null ||
                c.ConversionId is not (null or "cast.int16.checked" or "cast.int32.checked" or "aggregate.int-sum.decimal" or "aggregate.numeric-avg.decimal"
                    or "aggregate.decimal-sum.decimal" or "aggregate.floating.double"))
                throw Error("KORM-NESTED-006", "The cell has no static encoding for its type and conversion.");
            void Visit() => writer.Visit(value, 0);
            switch (id)
            {
                case "int16": case "int32": case "int64": case "text": case "float32": case "float64": Visit(); break;
                case "boolean":
                    if (pg) { Visit(); break; }
                    if (!CanRepeatCell(value)) throw Error("KORM-NESTED-004", "The Boolean discriminator requires a repeatable cell.");
                    StartJson(); writer.Write("CASE WHEN "); Visit(); writer.Write(" IS NULL THEN NULL ELSE CASE "); Visit();
                    writer.Write(" WHEN 1 THEN 'true' WHEN 0 THEN 'false' ELSE '{\"$korda_invalid_boolean\":true}' END END"); EndJson(); break;
                case "uuid":
                    writer.Write(pg ? "lower(CAST(" : "lower("); Visit(); writer.Write(pg ? " AS text))" : ")"); break;
                case "date": case "time": case "timestamp": case "timestamptz":
                    if (c.LogicalType.Facets.Precision is > 6) throw Error("KORM-NESTED-006", "The temporal cell exceeds microsecond precision.");
                    if (sqlite) { Visit(); break; }
                    if (pg)
                    {
                        writer.Write("to_char("); Visit();
                        writer.Write(id switch { "date" => ", 'YYYY-MM-DD')", "time" => ", 'HH24:MI:SS.US')",
                            "timestamp" => ", 'YYYY-MM-DD\"T\"HH24:MI:SS.US')", _ => " AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"Z\"')" });
                    }
                    else
                    {
                        if (id == "timestamptz" && writer.Profile.Settings.GetValueOrDefault("time_zone") != "+00:00")
                            throw Error("KORM-NESTED-006", "UTC instant encoding requires a verified UTC session.");
                        writer.Write(id == "time" ? "TIME_FORMAT(" : "DATE_FORMAT("); Visit();
                        writer.Write(id switch { "date" => ", '%Y-%m-%d')", "time" => ", '%H:%i:%s.%f')",
                            "timestamp" => ", '%Y-%m-%dT%H:%i:%s.%f')", _ => ", '%Y-%m-%dT%H:%i:%s.%fZ')" });
                    }
                    break;
                case "decimal":
                    if (sqlite && c.ConversionId != "aggregate.int-sum.decimal")
                    {
                        if (c.ConversionId != null || value is not (ColumnNode or LiteralNode or ParameterNode))
                            throw Error("KORM-NESTED-006", "SQLite nested decimal requires the validated decimal TEXT storage or an exact integer SUM.");
                        Visit(); break;
                    }
                    writer.Write("CAST("); Visit();
                    writer.Write(pg || sqlite ? " AS text)" : " AS CHAR CHARACTER SET utf8mb4)"); break;
                case "binary":
                    if (pg) { writer.Write("upper(encode("); Visit(); writer.Write(", 'hex'))"); }
                    else if (sqlite)
                    {
                        if (!CanRepeatCell(value)) throw Error("KORM-NESTED-004", "The binary NULL guard requires a repeatable cell.");
                        writer.Write("CASE WHEN "); Visit(); writer.Write(" IS NULL THEN NULL ELSE hex("); Visit(); writer.Write(") END");
                    }
                    else { writer.Write("HEX("); Visit(); writer.Write(")"); }
                    break;
                case "json": case "pg.jsonb":
                    if (id == "pg.jsonb" && !pg) throw Error("KORM-DIALECT-001", "The cell's JSONB identity requires PostgreSQL.");
                    if (!CanRepeatCell(value)) throw Error("KORM-NESTED-004", "A JSON presence discriminator requires a repeatable cell.");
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
