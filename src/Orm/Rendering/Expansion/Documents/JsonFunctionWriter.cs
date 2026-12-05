namespace Korda.Orm;

// jOOQ 3.21.10 JSONArray, JSONObject, JSONGetAttribute/Element and JSONExists.accept
// at 3c58109e7ab69772de75e640852935ee7e284177. The SQL visitor retains child parameter
// occurrences. A member key is a string value, never an interpolated JSON path fragment.
internal static class JsonFunctionWriter
{
    internal static string ReturningType(SqlTypeDescriptor type) => type.Id.Value switch
    {
        "json" => "json", "pg.jsonb" => "jsonb", "text" => "text", "boolean" => "boolean", "int16" => "smallint",
        "int32" => "integer", "int64" => "bigint", "float64" => "double precision",
        _ => throw new KordaOrmException("KORM-DIALECT-001", "json.returning.type", "The SQL/JSON RETURNING type has no implemented profile spelling.")
    };

    // jOOQ maps DECIMAL and DECIMAL_INTEGER to PostgreSQL numeric. The
    // existing CLR codecs independently validate the precision of a read.
    internal static string? PathNumericType(SqlTypeDescriptor type)
    {
        // PostgreSQL supplies the same integer wire type used for an ordinary
        // field. Its registered reader checks the narrower CLR range at Read.
        if (type == SqlTypes.Int8.Descriptor || type == SqlTypes.NullableInt8.Descriptor ||
            type == SqlTypes.UInt8.Descriptor || type == SqlTypes.NullableUInt8.Descriptor) return "smallint";
        if (type == SqlTypes.UInt16.Descriptor || type == SqlTypes.NullableUInt16.Descriptor) return "integer";
        if (type == SqlTypes.UInt32.Descriptor || type == SqlTypes.NullableUInt32.Descriptor) return "bigint";
        if (type == SqlTypes.DecimalInteger.Descriptor || type == SqlTypes.NullableDecimalInteger.Descriptor) return "numeric";
        if (type.Id.Value != "decimal") return null;
        var plain = type with { Facets = type.Facets with { Precision = null, Scale = null } };
        if (plain != SqlTypes.Decimal.Descriptor && plain != SqlTypes.NullableDecimal.Descriptor) return null;
        if (type.Facets.Precision is not int precision) return type.Facets.Scale.HasValue ? null : "numeric";
        return type.Facets.Scale is int scale ? FormattableString.Invariant($"numeric({precision},{scale})") :
            FormattableString.Invariant($"numeric({precision})");
    }

    internal static string PathReturningType(SqlTypeDescriptor type, ISqlWriter writer)
    {
        if (PathNumericType(type) is { } numeric) return numeric;
        if (SqlTypeInspection.PostgresEnumResultName(type) is { } enumName) return writer.Quote(enumName);
        if (PostgresExtensionTypes.Name(type) is { } extension) return "public." + extension;
        if ((PostgresNetworkTypes.Name(type) ?? PostgresIntegerRangeResult.Name(type) ?? PostgresResultArrays.StoreName(type)) is { } native) return "pg_catalog." + native;
        if (type == SqlTypes.TupleId.Descriptor || type == SqlTypes.NullableTupleId.Descriptor) return "pg_catalog.tid";
        if (type == SqlXml.Type.Descriptor || type == SqlTypes.NullableReference(SqlXml.Type).Descriptor) return "xml";
        if (JsonConstructorResult.Binary(type)) return "bytea";
        if (JsonConstructorResult.CharacterLimit(type) is { } length) return FormattableString.Invariant($"varchar({length})");
        if (type == SqlTypes.Float32.Descriptor || type == SqlTypes.NullableFloat32.Descriptor) return "real";
        if (type == SqlTypes.Date.Descriptor || type == SqlTypes.NullableDate.Descriptor) return "date";
        if (type == SqlTypes.Uuid.Descriptor || type == SqlTypes.NullableUuid.Descriptor) return "uuid";
        if (type.Facets.Precision is null && type.Id.Value == "interval-day-second")
        {
            var standard = type with { Facets = type.Facets with { Precision = 6 } };
            if (standard == SqlTypes.DayToSecond.Descriptor || standard == SqlTypes.NullableDayToSecond.Descriptor)
                return "interval day to second";
        }
        if (type.Facets.Precision is int precision and >= 0 and <= 6)
        {
            var full = type with { Facets = type.Facets with { Precision = 6 } };
            string digits = precision.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (full == SqlTypes.DayToSecond.Descriptor || full == SqlTypes.NullableDayToSecond.Descriptor) return $"interval day to second({digits})";
            if (full == SqlTypes.Time.Descriptor || full == SqlTypes.NullableTime.Descriptor) return $"time({digits})";
            if (full == SqlTypes.OffsetTime.Descriptor || full == SqlTypes.NullableOffsetTime.Descriptor) return $"time({digits}) with time zone";
            if (full == SqlTypes.Timestamp.Descriptor || full == SqlTypes.NullableTimestamp.Descriptor) return $"timestamp({digits})";
            if (full == SqlTypes.TimestampTz.Descriptor || full == SqlTypes.NullableTimestampTz.Descriptor) return $"timestamp({digits}) with time zone";
        }
        return ReturningType(type);
    }

    internal static void Write(JsonConstructionNode node, ISqlWriter writer)
    {
        var family = writer.Profile.Family;
        bool pg = family == DatabaseFamily.PostgreSql;
        bool sqlite = family == DatabaseFamily.Sqlite;
        bool mysql = family == DatabaseFamily.MySql;
        var op = node.Operation;
        bool binary = op is FunctionId.JsonbArray or FunctionId.JsonbObject or FunctionId.JsonbGetAttribute or
            FunctionId.JsonbGetAttributeAsText or FunctionId.JsonbGetElement or FunctionId.JsonbGetElementAsText or
            FunctionId.JsonbArrayLength or FunctionId.JsonbExists or FunctionId.JsonbKeyExists or FunctionId.JsonbQuery or
            FunctionId.JsonbValue or FunctionId.JsonbSet or FunctionId.JsonbReplace or FunctionId.JsonbRemove or
            FunctionId.JsonbInsert or FunctionId.JsonbKeys;
        if (binary && !pg) throw Unsupported("jsonb.type");
        bool options = node.Wrapper != JsonWrapper.Default || node.OnEmpty.Policy != DocumentOnOutcome.Default ||
            node.OnError.Policy != DocumentOnOutcome.Default || node.Returning is not null;
        if (op is FunctionId.JsonArray or FunctionId.JsonbArray or FunctionId.JsonObject or FunctionId.JsonbObject)
        {
            if (op is FunctionId.JsonArray or FunctionId.JsonbArray && node.Arguments is [QueryNode query])
                JsonArrayQueryWriter.Write(node, query, writer);
            else if (!MySqlJsonPacket.TryWriteUnary(node,writer)) WriteConstructor();
            return;
        }
        string? declared = pg && node.Returning is { } target
            ? PostgresNetworkTypes.Name(target) ?? PostgresIntegerRangeResult.Name(target) ??
                PostgresResultArrays.StoreName(target) ?? PostgresExtensionTypes.Name(target) ??
                (SqlTypeInspection.PostgresEnumResultName(target) is null ? null :
                    target.ClrIdentity == SqlTypes.Text.Descriptor.ClrIdentity ? "enum-label" : "enum-mapped")
            : null;
        if (op is FunctionId.JsonQuery or FunctionId.JsonValue or FunctionId.JsonbQuery or FunctionId.JsonbValue &&
            node.Returning is { } returning && (returning.Id.Value == "timetz" ||
                pg && returning.Id.Value is "xml" or "interval-day-second" or "postgresql.tid" || declared is not null))
        {
            var profile = writer.Profile;
            var capabilities = writer is RenderContext context ? context.Capabilities :
                profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
            var (shape, codec) = (declared ?? returning.Id.Value) switch
            {
                "enum-label" => ("enum-label", "postgresql.enum.text-labels.v1"),
                "enum-mapped" => ("enum-mapped", "enum.labels"),
                "citext" or "hstore" or "ltree" => (declared!, "postgresql.public." + declared + ".v1"),
                "int4[]" => ("array-int4", null),
                "int8[]" => ("array-int8", null),
                "text[]" => ("array-text", null),
                "int4range" or "int8range" => (declared!, "pg." + declared),
                "inet" => ("inet", PostgresNetworkTypes.Inet.CodecId),
                "cidr" => ("cidr", PostgresNetworkTypes.Cidr.CodecId),
                "interval-day-second" => ("interval-day-second", "postgresql.interval-day-second.exact.v1"),
                "postgresql.tid" => ("tid", "postgresql.tid.exact.v1"),
                "xml" => ("xml", null),
                _ => ("timetz", "postgresql.timetz.exact.v1")
            };
            var rule = capabilities.Require("document.returning", "json-path." + shape);
            if (!pg || profile.MinimumVersion.Major != 18 || rule.State != SqlCapabilityState.Native ||
                codec is not null && !rule.RequiredCodecIds.Contains(codec))
                throw ExpansionSelect.Unsupported(profile, rule.ReasonId ?? "document.returning." + shape);
            // Reject mismatched carriers and facets before generating SQL. Retain
            // the existing diagnostic for the time-with-time-zone profile.
            if (shape == "timetz")
            {
                var full = returning with { Facets = returning.Facets with { Precision = 6 } };
                if (returning.Facets.Precision is not (>= 0 and <= 6) ||
                    full != SqlTypes.OffsetTime.Descriptor && full != SqlTypes.NullableOffsetTime.Descriptor)
                    throw ExpansionSelect.Unsupported(profile, rule.ReasonId ?? "document.returning.timetz");
            }
        }
        if (options && sqlite && op is FunctionId.JsonQuery or FunctionId.JsonValue)
        {
            SqliteJsonPathWriter.Write(node, writer);
            return;
        }
        if (pg && options && PostgresJsonPathDefaults.TryWrite(node, writer)) return;
        if (options && op is FunctionId.JsonValue or FunctionId.JsonQuery && family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            if (MySqlJsonIntervalResult.TryWrite(node, writer)) return;
            node = MySqlDocumentPathWriter.RequiredTextWire(node, writer);
            if (op == FunctionId.JsonValue)
            {
                if (family == DatabaseFamily.MariaDb && MariaRowSelectorDate.TryWrite(node, writer)) return;
                if (node.Returning?.Id.Value == "date" && MySqlBoundJsonQueryTemporal.TryWrite(node, writer)) return;
                if (node.Returning?.Id.Value == "date" && node.Arguments is
                    [ColumnNode storedDocument, LiteralNode { Value: TypedLiteral.TextValue storedPath }] &&
                    MySqlJsonMemberChain.Parse(storedPath.Value, includeSimplePaths: true) is { } navigation &&
                    !navigation.Steps.Any(step => step is MySqlJsonMemberChain.ItemMethod) &&
                    (writer is not RenderContext visited || visited.FrozenProjectionRuns(node) != false &&
                        !visited.OnlyProjectsNullColumn(node, storedDocument)))
                    throw Unsupported("document.mysql-family.json-path.temporal-domain");
                if (writer is RenderContext context) MySqlBoundJsonQueryTemporal.CheckValueContext(node, context);
                node = MySqlDocumentPathWriter.RequiredValueWire(node, writer);
            }
        }
        if (options && family is DatabaseFamily.MySql or DatabaseFamily.MariaDb && op is FunctionId.JsonValue or FunctionId.JsonQuery &&
            node.Returning?.Id.Value == "timestamptz" && MySqlBoundJsonQueryTemporal.TryWrite(node, writer)) return;
        var pathResult = MySqlDocumentPathWriter.WireType(node.Returning ?? node.ResultType);
        if (options && family is DatabaseFamily.MySql or DatabaseFamily.MariaDb &&
            op is FunctionId.JsonValue or FunctionId.JsonQuery && MySqlJsonScalarWire.TryWrite(node, writer)) return;
        if (options && family is DatabaseFamily.MySql or DatabaseFamily.MariaDb &&
            (MySqlJsonConstructedResult.TryWrite(node, writer) || MySqlJsonUtcResult.TryWrite(node, writer) ||
             MySqlJsonExactNumberResult.TryWrite(node, writer))) return;
        if (options && mysql && op == FunctionId.JsonValue &&
            pathResult != Sql.NullableJsonType.Descriptor && pathResult != SqlTypes.NullableText.Descriptor &&
            !JsonConstructorResult.Binary(pathResult) && !MySqlJsonBoolean.Accepts(pathResult) && !MySqlJsonUuid.Accepts(pathResult) && MySqlJsonCharacter.Width(node) is null)
        {
            MySqlJsonValueWriter.Write(node, writer);
            return;
        }
        if (options && (family == DatabaseFamily.MariaDb && op is FunctionId.JsonValue or FunctionId.JsonQuery ||
                        mysql && op is FunctionId.JsonValue or FunctionId.JsonQuery))
        {
            MySqlDocumentPathWriter.Write(node, writer);
            return;
        }
        if (options && (!pg || op is not (FunctionId.JsonValue or FunctionId.JsonbValue or FunctionId.JsonQuery or FunctionId.JsonbQuery)))
            throw Unsupported("json.path.options");
        switch (op)
        {
            case FunctionId.JsonGetAttribute: case FunctionId.JsonbGetAttribute: Extract(false, false); return;
            case FunctionId.JsonGetAttributeAsText: case FunctionId.JsonbGetAttributeAsText: Extract(false, true); return;
            case FunctionId.JsonGetElement: case FunctionId.JsonbGetElement: Extract(true, false); return;
            case FunctionId.JsonGetElementAsText: case FunctionId.JsonbGetElementAsText: Extract(true, true); return;
            case FunctionId.JsonArrayLength: case FunctionId.JsonbArrayLength:
                Call(pg ? binary ? "jsonb_array_length" : "json_array_length" : sqlite ? "json_array_length" : "JSON_LENGTH"); return;
            case FunctionId.JsonExists: case FunctionId.JsonbExists:
                if (pg) { writer.Write("jsonb_path_exists(CAST("); Arg(0); writer.Write(" AS jsonb), CAST("); Arg(1); writer.Write(" AS jsonpath))"); }
                else if (sqlite) { writer.Write("(json_type("); Arg(0); writer.Write(", "); Arg(1); writer.Write(") IS NOT NULL)"); }
                else if (mysql) { writer.Write("JSON_CONTAINS_PATH("); Arg(0); writer.Write(", 'one', "); Arg(1); writer.Write(")"); }
                else Call("JSON_EXISTS");
                return;
            case FunctionId.JsonKeyExists: case FunctionId.JsonbKeyExists:
                if (pg) { writer.Write("(CAST("); Arg(0); writer.Write(" AS jsonb) ? "); Arg(1); writer.Write(")"); }
                else if (sqlite) { writer.Write("("); SqliteExtract(false, false); writer.Write(" IS NOT NULL)"); }
                else { writer.Write("JSON_CONTAINS_PATH("); Arg(0); writer.Write(", 'one', "); Path(false); writer.Write(")"); }
                return;
            case FunctionId.JsonQuery: case FunctionId.JsonbQuery:
            case FunctionId.JsonValue: case FunctionId.JsonbValue:
                bool query = op is FunctionId.JsonQuery or FunctionId.JsonbQuery;
                if (pg && !query && !options)
                {
                    // The pinned PostgreSQL JSON_VALUE default returns the first JSON item,
                    // including arrays or objects. Explicit outcomes use standard SQL/JSON.
                    writer.Write("CAST(jsonb_path_query_first(CAST("); Arg(0);
                    writer.Write(" AS jsonb), CAST("); Arg(1);
                    writer.Write(" AS jsonpath)) AS " + ReturningType(node.ResultType) + ")");
                }
                else if (pg)
                {
                    // PostgreSQL 18.0 can reuse the previous row's outcome on a SQL NULL input
                    // (upstream bug 19621, fixed in 18.7). Revisiting a physical column adds
                    // no parameter or SQL evaluation. Keep other document expressions single-use.
                    bool guardColumn = node.Arguments[0] is ColumnNode &&
                        (HasNonNullOutcome(node.OnEmpty) || HasNonNullOutcome(node.OnError));
                    if (guardColumn)
                    {
                        writer.Write("(CASE WHEN ");
                        Arg(0);
                        writer.Write(" IS NULL THEN NULL ELSE ");
                    }
                    writer.Write(query ? "JSON_QUERY(" : "JSON_VALUE(");
                    Arg(0); writer.Write(", "); Arg(1);
                    ReturnType(node.Returning ?? node.ResultType);
                    if (node.Wrapper != JsonWrapper.Default)
                        writer.Write(node.Wrapper switch { JsonWrapper.Without => " WITHOUT WRAPPER", JsonWrapper.Conditional => " WITH CONDITIONAL WRAPPER",
                            JsonWrapper.Unconditional => " WITH UNCONDITIONAL WRAPPER", _ => throw Unsupported("json.wrapper") });
                    Outcome(node.OnEmpty, " ON EMPTY");
                    Outcome(node.OnError, " ON ERROR");
                    writer.Write(guardColumn ? ") END)" : ")");
                }
                else if (sqlite) { writer.Write("("); Arg(0); writer.Write(" -> "); Arg(1); writer.Write(")"); }
                else Call("JSON_EXTRACT");
                return;
            case FunctionId.JsonInsert: case FunctionId.JsonbInsert: Mutation("json_insert"); return;
            case FunctionId.JsonSet: case FunctionId.JsonbSet: Mutation("json_set"); return;
            case FunctionId.JsonReplace: case FunctionId.JsonbReplace: Mutation("json_replace"); return;
            case FunctionId.JsonRemove: case FunctionId.JsonbRemove:
                if (pg) throw Unsupported("json.remove.path-lowering");
                Call("json_remove"); return;
            case FunctionId.JsonKeys: case FunctionId.JsonbKeys:
                if (pg)
                {
                    writer.Write(binary ? "(SELECT COALESCE(jsonb_agg(k), '[]'::jsonb) FROM jsonb_object_keys(" :
                        "(SELECT COALESCE(json_agg(k), '[]'::json) FROM json_object_keys(");
                    Arg(0); writer.Write(") AS keys(k))");
                }
                else if (sqlite) { writer.Write("(SELECT json_group_array(key) FROM json_each("); Arg(0); writer.Write("))"); }
                else Call("JSON_KEYS");
                return;
            default: throw Unsupported("json.operation");
        }

        void Arg(int index) => writer.Visit(node.Arguments[index], 0);
        void Call(string name)
        {
            writer.Write(name + "(");
            for (int i = 0; i < node.Arguments.Length; i++) { if (i > 0) writer.Write(", "); Arg(i); }
            writer.Write(")");
        }
        void Path(bool index)
        {
            if (sqlite)
            {
                if (index)
                {
                    writer.Write("(WITH position(i) AS MATERIALIZED (SELECT "); Arg(1);
                    writer.Write(") SELECT '$[' || CASE WHEN i < 0 THEN '#' || i ELSE i END || ']' FROM position)");
                }
                else
                {
                    // Escape quotes inside the key as JSON Unicode escapes. SQLite 3.45's
                    // path parser rejects a backslash-quoted double quote inside a quoted label.
                    writer.Write("(WITH encoded(k) AS MATERIALIZED (SELECT json_quote("); Arg(1);
                    writer.Write(""" )) SELECT CASE WHEN k = 'null' THEN NULL ELSE '$."' || replace(substr(k, 2, length(k) - 2), char(92) || '"', char(92) || 'u0022') || '"' END FROM encoded)""");
                }
            }
            else
            {
                writer.Write(index ? "CONCAT('$[', " : "CONCAT('$.', JSON_QUOTE(");
                Arg(1);
                writer.Write(index ? ", ']')" : "))");
            }
        }
        void Extract(bool index, bool asText)
        {
            if (sqlite) { SqliteExtract(index, asText); return; }
            if (pg)
            {
                writer.Write("("); Arg(0); writer.Write(asText ? " ->> " : " -> ");
                Arg(1);
                writer.Write(")");
            }
            else
            {
                if (asText) writer.Write(mysql ? "JSON_UNQUOTE(NULLIF(" : "JSON_UNQUOTE(NULLIF(CAST(");
                // MariaDB derives JSON_EXTRACT's wire charset from its input. A document
                // made entirely of NULL values otherwise arrives as binary data.
                bool encodeDocument = family == DatabaseFamily.MariaDb && !asText;
                writer.Write(encodeDocument ? "JSON_EXTRACT(CONVERT(" : "JSON_EXTRACT(");
                Arg(0);
                writer.Write(encodeDocument ? " USING utf8mb4), " : ", ");
                Path(index);
                writer.Write(")");
                if (asText) writer.Write(mysql ? ", CAST('null' AS JSON)))" : " AS CHAR), 'null'))");
            }
        }
        void SqliteExtract(bool index, bool asText)
        {
            // The JSON-valued arrow preserves the numeric lexeme even beyond SQLite's integer
            // and double precision ranges. Unquote only JSON strings when text is requested.
            if (asText) writer.Write("(WITH matched(v) AS MATERIALIZED (SELECT ");
            writer.Write("("); Arg(0); writer.Write(" -> "); Path(index); writer.Write(")");
            if (asText)
                writer.Write(") SELECT CASE json_type(v) WHEN 'null' THEN NULL WHEN 'text' THEN json_extract(v, '$') ELSE v END FROM matched)");
        }
        void Mutation(string name)
        {
            if (pg) throw Unsupported("json.mutation.path-lowering");
            writer.Write(name + "("); Arg(0); writer.Write(", "); Arg(1); writer.Write(", ");
            JsonArgument(node.Arguments[2]); writer.Write(")");
        }
        void JsonArgument(SqlNode value)
        {
            var type = SqlSemanticBuilder.RelationalFieldType(value);
            // MariaDB derives the JSON wire charset from its operands. A nullable text
            // parameter can arrive with binary metadata when its current value is SQL NULL.
            if (family == DatabaseFamily.MariaDb && type is { Id.Value: "text", Nullability: SqlNullability.Nullable })
            {
                writer.Write("CONVERT(");
                writer.Visit(value, 0);
                writer.Write(" USING utf8mb4)");
                return;
            }
            bool json = type?.Id.Value is "json" or "pg.jsonb";
            if (json && !pg) writer.Write(sqlite ? "json(" : mysql ? "CAST(" : "JSON_EXTRACT(");
            writer.Visit(value, 0);
            if (json && !pg) writer.Write(sqlite ? ")" : mysql ? " AS JSON)" : ", '$')");
        }
        void WriteConstructor()
        {
            bool obj = op is FunctionId.JsonObject or FunctionId.JsonbObject;
            bool standard = pg && (node.NullPolicy == DocumentNullPolicy.Absent || node.Returning is not null);
            if (!pg && (node.NullPolicy == DocumentNullPolicy.Absent || node.Returning is not null))
                throw Unsupported("json.constructor.options-lowering");
            string name = standard || !pg ? obj ? "JSON_OBJECT(" : "JSON_ARRAY(" :
                obj ? binary ? "jsonb_build_object(" : "json_build_object(" : binary ? "jsonb_build_array(" : "json_build_array(";
            writer.Write(name);
            for (int i = 0; i < node.Members.Length; i++)
            {
                if (i > 0) writer.Write(", ");
                var member = node.Members[i];
                writer.Visit(member.Key!, 0); writer.Write(standard ? " VALUE " : ", "); JsonArgument(member.Value);
            }
            for (int i = 0; i < node.Arguments.Length; i++) { if (i > 0) writer.Write(", "); JsonArgument(node.Arguments[i]); }
            if (standard)
            {
                if (node.NullPolicy == DocumentNullPolicy.Absent) writer.Write(" ABSENT ON NULL");
                else writer.Write(" NULL ON NULL");
                writer.Write(" RETURNING " + JsonConstructorResult.PostgresType(node.Returning ?? node.ResultType, writer.Profile));
            }
            writer.Write(")");
        }
        void Outcome(DocumentOutcome value, string role)
        {
            if (value.Policy == DocumentOnOutcome.Default) return;
            if (value.Policy == DocumentOnOutcome.Value)
            {
                writer.Write(" DEFAULT ");
                var fallback = value.DefaultValue!;
                if (fallback is LiteralNode) writer.Visit(fallback, 0);
                else
                {
                    // PostgreSQL 18 accepts constants, operators and ordinary functions here.
                    // A bare parameter or column is rejected. Keep a single visit and its SQL NULL.
                    var (open, close) = pathResult.Id.Value switch
                    {
                        _ when PathNumericType(pathResult) is not null => ("(+(", "))"),
                        "int16" or "int32" or "int64" or "float32" or "float64" => ("(+(", "))"),
                        "postgresql.tid" => ("pg_catalog.tidin(pg_catalog.tidout(", "))"),
                        // A SQL NULL array on the right preserves dimensions, lower bounds and SQL NULL.
                        _ when declared is "int4[]" or "int8[]" or "text[]" => ("pg_catalog.array_cat(", ",NULL::pg_catalog." + declared + ")"),
                        _ when declared is "int4range" or "int8range" => ("((", ") OPERATOR(pg_catalog.+) 'empty'::pg_catalog." + declared + ")"),
                        _ when declared is "enum-label" or "enum-mapped" => ("pg_catalog.textin(pg_catalog.enum_out(", "))"),
                        _ when declared == "citext" => ("public.citextin(public.citextout(", "))"),
                        _ when declared == "ltree" => ("public.ltree_in(public.ltree_out(", "))"),
                        _ when declared == "hstore" => ("public.hstore_in(public.hstore_out(", "))"),
                        _ when declared == "inet" => ("pg_catalog.inet_in(pg_catalog.inet_out(", "))"),
                        _ when declared == "cidr" => ("pg_catalog.cidr_in(pg_catalog.cidr_out(", "))"),
                        "xml" => ("pg_catalog.xml_in(pg_catalog.xml_out(", "))"),
                        "interval-day-second" => ("((", ") OPERATOR(pg_catalog.+) INTERVAL '0')"),
                        "uuid" => ("pg_catalog.uuid_in(pg_catalog.uuid_out(", "))"),
                        "date" => ("pg_catalog.date_in(pg_catalog.date_out(", "))"),
                        // Adding a zero interval would fold the valid timetz endpoint 24:00 to 00:00.
                        "time" => ("pg_catalog.time_in(pg_catalog.time_out(", "), 0::pg_catalog.oid, 6)"),
                        "timetz" => ("pg_catalog.timetz_in(pg_catalog.timetz_out(", "), 0::pg_catalog.oid, 6)"),
                        "timestamp" or "timestamptz" => ("((", ") OPERATOR(pg_catalog.+) INTERVAL '0')"),
                        "boolean" => ("((", ") = TRUE)"),
                        "text" => ("((", ") || ''::text)"),
                        "binary" => ("((", ") || ''::bytea)"),
                        "json" => ("pg_catalog.json_in(pg_catalog.json_out(", "))"),
                        "pg.jsonb" => ("pg_catalog.jsonb_in(pg_catalog.jsonb_out(", "))"),
                        _ => throw Unsupported("json.returning.type")
                    };
                    writer.Write(open);
                    writer.Visit(fallback, 0);
                    writer.Write(close);
                }
            }
            else writer.Write(value.Policy switch { DocumentOnOutcome.Null => " NULL", DocumentOnOutcome.Error => " ERROR",
                DocumentOnOutcome.EmptyArray => " EMPTY ARRAY", DocumentOnOutcome.EmptyObject => " EMPTY OBJECT", _ => throw Unsupported("json.outcome") });
            writer.Write(role);
        }
        void ReturnType(SqlTypeDescriptor type)
        {
            writer.Write(" RETURNING " + PathReturningType(type, writer));
        }
        KordaOrmException Unsupported(string reason) => new("KORM-DIALECT-001", reason,
            "This profile has no implemented SQL/JSON form for the requested operation and options.") { Profile = writer.Profile };
    }

    private static bool HasNonNullOutcome(DocumentOutcome outcome) =>
        outcome.Policy is DocumentOnOutcome.Value or DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject;
}
