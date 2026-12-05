using System.Globalization;

namespace Korda.Orm;

// jOOQ JSONQuery.accept uses the local MySQL/MariaDB JSON path dialect. With
// explicit outcomes, JSON_TABLE retains the empty/error distinction instead of dropping it.
internal static class MySqlDocumentPathWriter
{
    // SQL NULL reaches the ordinary result reader even for a required CLR result.
    // Keep the original node in the query tree and use the same wire spelling
    // for the required and nullable forms of these two built-in result types.
    internal static SqlTypeDescriptor WireType(SqlTypeDescriptor type) =>
        type == SqlTypes.Text.Descriptor ? SqlTypes.NullableText.Descriptor :
        type.Nullability == SqlNullability.NonNull && JsonConstructorResult.CharacterLimit(type) is int width and <= 10485760
            ? SqlTypes.NullableText.Length(width).Descriptor :
        type == Sql.JsonType.Descriptor ? Sql.NullableJsonType.Descriptor : type;

    internal static JsonConstructionNode RequiredTextWire(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Returning is not { Nullability: SqlNullability.NonNull } required) return node;
        var optional = WireType(required);
        if (optional == required) return node;
        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", "json-path.required-text-or-json",
                "document.json-table-path.required-result", ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        return node with { Returning = optional, ResultType = optional };
    }

    // SQL extraction may return NULL. The projection keeps its required logical
    // descriptor so the ordinary and compiled readers report the same failure.
    internal static JsonConstructionNode RequiredValueWire(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Returning is not { Nullability: SqlNullability.NonNull } required) return node;
        var optional = JsonNumberTarget.OptionalNumber(required);
        string domain = "number";
        if (optional is null)
        {
            optional = MySqlJsonTemporal.Optional(required);
            if (optional is null) return node;
            domain = "temporal";
        }
        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", "json-value.required-" + domain,
                "document.mysql-family.required-" + domain, ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        return node with { Returning = optional, ResultType = optional };
    }

    internal static bool CheckedOrigin(SqlNode value) => value is JsonConstructionNode node &&
        node.Operation is FunctionId.JsonQuery or FunctionId.JsonValue &&
        (node.Returning is not null || node.Wrapper != JsonWrapper.Default || node.OnEmpty.Policy != DocumentOnOutcome.Default || node.OnError.Policy != DocumentOnOutcome.Default) &&
        (WireType(node.ResultType) == Sql.NullableJsonType.Descriptor || WireType(node.ResultType) == SqlTypes.NullableText.Descriptor);

    internal static bool TextualJson(SqlNode value) => value is JsonConstructionNode
        { Operation: FunctionId.JsonQuery, Arguments: [ParameterNode or LiteralNode, var path] } query &&
        CheckedOrigin(query) && WireType(query.Returning ?? query.ResultType) == Sql.NullableJsonType.Descriptor &&
        (path is ParameterNode || path is LiteralNode { Value: TypedLiteral.TextValue literal } &&
         MySqlJsonMemberChain.Parse(literal.Value)?.Steps.Any(step => step is MySqlJsonMemberChain.ItemMethod) != true);

    internal static void Write(JsonConstructionNode node, ISqlWriter writer, int enclosingBytes = 0)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        var version = mysql ? new Version(8, 4) : new Version(11, 8);
        if (writer.Profile.MinimumVersion < version ||
            writer.Profile.MaximumExclusive > new Version(version.Major, version.Minor + 1, 0, 0))
            throw Guard("version", "Unverified JSON_TABLE path profile.");

        if (node.Arguments is [_, LiteralNode { Value: TypedLiteral.TextValue selector }] &&
            selector.Value.Contains('\\') && writer.Profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
            throw Guard("path-spelling", "Escaped JSON member names require NO_BACKSLASH_ESCAPES.");
        node = RequiredTextWire(node, writer);
        MySqlJsonOutcomePolicy.Validate(node, writer);
        bool query = node.Operation == FunctionId.JsonQuery;
        if (query && (MySqlJsonQueryNumberWriter.TryWrite(node, writer) || MySqlJsonQueryTemporalWriter.TryWrite(node, writer))) return;
        var type = node.Returning ?? node.ResultType;
        bool boolean = MySqlJsonBoolean.Accepts(type);
        if (boolean) MySqlJsonBoolean.Require(writer, "json-path.scalar.boolean");
        bool uuid = MySqlJsonUuid.Accepts(type);
        if (uuid) MySqlJsonUuid.Require(writer);
        bool binary = JsonConstructorResult.Binary(type);
        if (binary) MySqlJsonBinary.Require(writer, query);
        int? width = MySqlJsonCharacter.Width(node);
        if (width.HasValue) MySqlJsonCharacter.Require(writer, query);
        bool pathResult = width.HasValue || binary || uuid || boolean || type == SqlTypes.NullableText.Descriptor || type == Sql.NullableJsonType.Descriptor;
        bool serializedText = query && type == SqlTypes.NullableText.Descriptor;
        bool scalarJson = !query && type == Sql.NullableJsonType.Descriptor;
        var number = !mysql && !query ? JsonNumberTarget.ForReturnType(type) : null;
        var temporal = !mysql && !query ? MySqlJsonTemporal.Store(type) : null;
        if (!mysql && !query && number is null && type.Id.Value == "decimal")
            throw new KordaOrmException("KORM-DIALECT-001", "document.maria.json-value.decimal-facets",
                "Numeric JSON requires a nullable DECIMAL with explicit precision up to 28 and scale within that precision.");
        if (!mysql && !query && number is null && type.Id.Value is "int8" or "uint8" or "int16" or "uint16" or "int32" or "uint32" or "int64" or "uint64" or "float32" or "float64")
            throw new KordaOrmException("KORM-DIALECT-001", "document.maria.json-value.conversion-warning",
                "MariaDB JSON_TABLE issues conversion warnings with a substituted number instead of applying the declared ON ERROR policy.");
        if (!pathResult && (query || number is null && temporal is null))
            throw Guard("returning", "The path requires a registered SQL/JSON result type.");
        if ((number.HasValue || temporal is not null) &&
            MySqlJsonSelection.CapturedValue(node, writer, number.HasValue ? "number" : "temporal") is { } captured)
        {
            if (number is { } numericTarget)
                MariaJsonNumberWriter.Write(node, node.Arguments[0], "$", numericTarget, writer, captured);
            else
                MariaJsonTemporalWriter.Write(node, node.Arguments[0], "$", temporal!, writer, captured);
            return;
        }
        if (node.Arguments is [LiteralNode or ParameterNode, ParameterNode boundPath] &&
            boundPath.Type == SqlTypes.Text.Descriptor &&
            pathResult)
        {
            MySqlJsonPathDefaults.Write(node, node.Arguments[0], "$", true, writer, enclosingBytes, boundPath: boundPath);
            return;
        }
        if (node.Arguments is [var input, var columnPath] &&
            pathResult &&
            MySqlStoredJsonPath.Table(input, columnPath, writer) is not null)
        {
            MySqlStoredJsonPath.Write(node, input, columnPath, writer, enclosingBytes);
            return;
        }
        if (node.Arguments is not [var document, LiteralNode { Value: TypedLiteral.TextValue path }])
            throw Guard("path-parameter", "JSON_TABLE requires a fixed path at preparation.");
        if (pathResult &&
            document is LiteralNode or ParameterNode && MySqlJsonSubscriptWriter.RootSelection(path.Value) is { } ranges)
        {
            MySqlJsonPathDefaults.Write(node, document, "$", true, writer, enclosingBytes, ranges);
            return;
        }
        if (pathResult &&
            document is ParameterNode or LiteralNode && MySqlJsonMemberWriter.RootMember(path.Value) is { } member)
        {
            if (member.PathToken.Contains('\\') && writer.Profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
                throw Guard("path-spelling", "Escaped JSON member names require NO_BACKSLASH_ESCAPES.");
            MySqlJsonPathDefaults.Write(node, document, "$", true, writer, enclosingBytes, member: member);
            return;
        }
        if (pathResult &&
            document is ParameterNode or LiteralNode && MySqlJsonObjectWildcard.Root(path.Value) is bool strict)
        {
            MySqlJsonPathDefaults.Write(node, document, "$", true, writer, enclosingBytes, objectWildcardStrict: strict);
            return;
        }
        if (pathResult &&
            MySqlJsonMemberChain.ForInput(document, path.Value) is { } chain)
        {
            if (chain.HasEscapedMember && writer.Profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
                throw Guard("path-spelling", "Escaped JSON member names require NO_BACKSLASH_ESCAPES.");
            MySqlJsonPathDefaults.Write(node, document, "$", true, writer, enclosingBytes, memberChain: chain);
            return;
        }
        if ((number.HasValue || temporal is not null) && MySqlJsonMemberChain.ForInput(document, path.Value) is { } typedChain)
        {
            if (typedChain.HasEscapedMember && writer.Profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
                throw Guard("path-spelling", "Escaped JSON member names require NO_BACKSLASH_ESCAPES.");
            if (number is { } targetNumber) MariaJsonNumberWriter.Write(node, document, "$", targetNumber, writer, typedChain);
            else MariaJsonTemporalWriter.Write(node, document, "$", temporal!, writer, typedChain);
            return;
        }
        bool sequence = path.Value.EndsWith("[*]", StringComparison.Ordinal);
        if (SingleTargetJsonPath.Normalize(sequence ? path.Value[..^3] : path.Value, writer.Profile.Family) is not { } normalized)
            throw Guard("path-cardinality", "An array wildcard, range or unverified path may select a sequence.");
        if (normalized.Contains('\\') && writer.Profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
            throw Guard("path-spelling", "Escaped JSON member names require NO_BACKSLASH_ESCAPES.");
        string sqlPath = normalized.Replace("'", "''", StringComparison.Ordinal);
        // JSON_TABLE accepts only literal DEFAULT syntax. Keep SQL parameters and
        // outer fields in the selected CASE arm with the separate presence flag.
        bool sqlFallback = node.OnEmpty.DefaultValue is ParameterNode || node.OnError.DefaultValue is ParameterNode ||
            MySqlJsonScalarScope.IsColumnExpression(node.OnEmpty.DefaultValue) ||
            MySqlJsonScalarScope.IsColumnExpression(node.OnError.DefaultValue);
        if (width.HasValue || serializedText || uuid || boolean || sequence || !query && type == SqlTypes.NullableText.Descriptor || mysql && TextualJson(node) || sqlFallback && pathResult)
        {
            MySqlJsonPathDefaults.Write(node, document, sqlPath, sequence, writer, enclosingBytes);
            return;
        }
        if (temporal is not null)
        {
            MariaJsonTemporalWriter.Write(node, document, sqlPath, temporal, writer);
            return;
        }
        if (number is { } target)
        {
            MariaJsonNumberWriter.Write(node, document, sqlPath, target, writer);
            return;
        }
        bool textDefault = serializedText && node.OnEmpty.Policy == DocumentOnOutcome.Value;
        if (textDefault && node.OnEmpty.DefaultValue is not (LiteralNode or ParameterNode))
            throw Guard("default-scope", "The serialized text default must be a captured parameter or a literal.");
        string empty = textDefault ? "NULL" : scalarJson ? ScalarPolicy(node.OnEmpty) : Outcome(node.OnEmpty, query, writer.Profile);
        string error = scalarJson ? ScalarPolicy(node.OnError) : Outcome(node.OnError, query, writer.Profile);

        writer.Write("(SELECT ");
        if (serializedText) writer.Write("CAST(");
        if (scalarJson)
        {
            // The text probe distinguishes a scalar from an object/array without changing its
            // JSON spelling. Each SQL fallback remains lazy in its own CASE branch.
            writer.Write("CASE WHEN j.scalar_value IS NULL THEN CASE WHEN j.present=0 THEN ");
            WriteFallback(node.OnEmpty, mysql, writer, enclosingBytes);
            writer.Write(" WHEN JSON_TYPE(j.v) IN ('ARRAY','OBJECT') THEN ");
            WriteFallback(node.OnError, mysql, writer, enclosingBytes);
            writer.Write(" ELSE NULL END ELSE ");
            CheckedJson("j", false, mysql, writer, enclosingBytes);
            writer.Write(" END");
        }
        else if (!query)
            writer.Write("CASE WHEN OCTET_LENGTH(j.v)>@@max_allowed_packet THEN " + Overflow("j") + " ELSE j.v END");
        else
        {
            // MySQL maps a present JSON null to SQL NULL in JSON_TABLE. The independent
            // EXISTS column distinguishes it from a missing item. An SQL NULL document
            // yields no rows, so the enclosing scalar subquery also returns SQL NULL.
            writer.Write("CASE WHEN j.present=0 THEN ");
            if (textDefault) writer.Visit(node.OnEmpty.DefaultValue!, 0);
            else writer.Write("j.v");
            writer.Write(" ELSE ");
            CheckedJson("j", node.Wrapper == JsonWrapper.Unconditional, mysql, writer, enclosingBytes);
            writer.Write(" END");
        }
        if (serializedText) writer.Write(" AS CHAR CHARACTER SET utf8mb4)");
        writer.Write(" FROM JSON_TABLE(");
        if (mysql) writer.Write("CAST(");
        writer.Visit(document, 0);
        if (mysql) writer.Write(" AS JSON)");
        writer.Write(", '$' COLUMNS(");
        writer.Write("present INT EXISTS PATH '" + sqlPath + "', ");
        if (scalarJson)
            writer.Write("v JSON PATH '" + sqlPath + "' NULL ON EMPTY NULL ON ERROR, scalar_value LONGTEXT");
        else writer.Write(query ? "v JSON" : "v LONGTEXT");
        writer.Write(" PATH '" + sqlPath + "' " + empty + " ON EMPTY " + error + " ON ERROR)) AS j)");
    }

    private static string ScalarPolicy(DocumentOutcome outcome) => outcome.Policy switch
    {
        DocumentOnOutcome.Error => "ERROR",
        DocumentOnOutcome.Value when outcome.DefaultValue is not (LiteralNode or ParameterNode) =>
            throw Guard("default-scope", "A correlated or effectful fallback cannot be moved into the private JSON_TABLE projection."),
        _ => "NULL"
    };

    private static string Overflow(string alias) =>
        "(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS k_overflow WHERE " + alias + ".present>=0)";

    private static void CheckedJson(string alias, bool wrap, bool mysql, ISqlWriter writer, int enclosingBytes)
    {
        int reserve = checked(enclosingBytes + (wrap ? 2 : 0));
        string value = alias + ".v";
        string expanded = "JSON_EXTRACT(" + value + ", '$')";
        string nullResult = wrap ? "JSON_ARRAY(NULL)" : mysql ? "CAST('null' AS JSON)" : "'null'";
        string measured = !mysql && reserve == 0 ? value : expanded;
        writer.Write("CASE WHEN " + value + " IS NULL THEN " + nullResult +
            " WHEN COALESCE(OCTET_LENGTH(" + measured + "),0) NOT BETWEEN 1 AND @@max_allowed_packet-" +
            reserve.ToString(CultureInfo.InvariantCulture) + " THEN " + Overflow(alias) + " ELSE ");
        writer.Write(wrap ? "JSON_ARRAY(" + expanded + ")" : value);
        writer.Write(" END");
    }

    internal static void WriteFallback(DocumentOutcome outcome, bool mysql, ISqlWriter writer, int enclosingBytes, string alias = "f")
    {
        if (outcome.Policy != DocumentOnOutcome.Value) { writer.Write("NULL"); return; }
        // The fallback is bound and checked inside its CASE arm only. A non-null JSON null
        // and an SQL NULL (no JSON_TABLE row) retain different values.
        writer.Write("(SELECT ");
        CheckedJson(alias, false, mysql, writer, enclosingBytes);
        writer.Write(" FROM JSON_TABLE(");
        if (mysql) writer.Write("CAST(");
        writer.Visit(outcome.DefaultValue!, 0);
        if (mysql) writer.Write(" AS JSON)");
        writer.Write(", '$' COLUMNS(present INT EXISTS PATH '$', v JSON PATH '$')) AS " + alias + ")");
    }

    private static string Outcome(DocumentOutcome value, bool query, SqlProfile profile) => value.Policy switch
    {
        DocumentOnOutcome.Default or DocumentOnOutcome.Null => "NULL",
        DocumentOnOutcome.Error => "ERROR",
        DocumentOnOutcome.EmptyArray when query => "DEFAULT '[]'",
        DocumentOnOutcome.EmptyObject when query => "DEFAULT '{}'",
        DocumentOnOutcome.Value when !query && value.DefaultValue is LiteralNode { Value: TypedLiteral.TextValue text } &&
            !text.Value.Contains('\0') && (!text.Value.Contains('\\') || profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") == "on")
            => TextDefault(text.Value, profile),
        _ => throw Guard("default", "JSON_TABLE requires a literal outcome assignable to the declared column type.")
    };

    private static string TextDefault(string value, SqlProfile profile)
    {
        if (profile.Family == DatabaseFamily.MySql)
        {
            value = "\"" + System.Text.Json.JsonEncodedText.Encode(value).ToString() + "\"";
            if (value.Contains('\\') && profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
                throw Guard("default", "An escaped JSON default requires the declared SQL mode.");
        }
        return "DEFAULT '" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
    }

    private static KordaOrmException Guard(string role, string reason) =>
        new("KORM-DIALECT-001", "document.json-table-path." + role, reason);
}
