using System.Globalization;

namespace Korda.Orm;

// A fixed constructor proves the scalar's physical representation even when its
// value is supplied by a parameter. Keep the original document and slot visits.
internal static class MySqlJsonScalarWire
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        var type = node.Returning ?? node.ResultType;
        int? width = JsonConstructorResult.CharacterLimit(type);
        bool binary = type == SqlTypes.NullableBinary.Descriptor;
        bool booleanResult = type == SqlTypes.NullableBoolean.Descriptor || type == SqlTypes.Boolean.Descriptor;
        if (!(booleanResult || binary || width.HasValue && type.Nullability == SqlNullability.Nullable) ||
            node.Arguments is not [JsonConstructionNode document, LiteralNode { Value: TypedLiteral.TextValue path }] ||
            SingleTargetJsonPath.Normalize(path.Value, writer.Profile.Family) is not { } sqlPath ||
            SqliteJsonSequenceWriter.Parse(path.Value, out _) is not { } steps ||
            SqliteJsonFixedInput.Select(document, steps) is not { } item ||
            SqlSemanticBuilder.RelationalFieldType(item) is not { } source)
            return false;
        bool text = source.Id.Value == "text";
        bool boolean = source.Id.Value == "boolean";
        if (!text && !boolean && source.Id.Value is not ("int8" or "uint8" or "int16" or "uint16" or "int32" or "uint32" or "int64" or "uint64"))
            return false;
        // PostgreSQL bytea accepts escape and hex notation. Only convert a text
        // literal directly when its resulting serialization requires no bytea parsing.
        bool query = node.Operation == FunctionId.JsonQuery;
        if (text && binary && (item is not LiteralNode { Value: TypedLiteral.TextValue literal } ||
            literal.Value.Any(c => c == '\\' || query && (c == '"' || c < ' ')))) return false;
        if (sqlPath.Contains('\\') && writer.Profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
            return false;
        if (!Fallback(node.OnEmpty) || !Fallback(node.OnError)) return false;

        MySqlJsonOutcomePolicy.Validate(node, writer);
        if (booleanResult)
        {
            var profile = writer.Profile;
            var rules = writer is RenderContext context ? context.Capabilities :
                profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
            if (!ExpansionLowering.Emulated(rules, "document.returning", "json-path.constructed-scalar.boolean",
                    "document.json-table-path.boolean", ExpansionPhase.Dialect))
                throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        }
        string prefix = MySqlJsonScalarScope.Prefix(node, writer, () => new KordaOrmException("KORM-DIALECT-001",
            "document.json-table-path.default-scope", "A path fallback needs a visible column or a closed SQL value."));
        string alias = prefix + "j";
        string v = alias + ".item", found = alias + ".present";
        string kind = "COALESCE(JSON_TYPE(" + v + "),'NULL')";
        writer.Write("(SELECT " + (binary ? "CONVERT(" : "CAST(") + "CASE WHEN " + found + "=0 THEN ");
        Outcome(node.OnEmpty, true);
        if (!query) writer.Write(" WHEN " + kind + "='NULL' THEN NULL");
        if (booleanResult)
        {
            // JSON_QUERY converts the serialized item. Its quoted strings, JSON null
            // and an unconditional array cannot be converted to a PostgreSQL boolean.
            if (!(query && (text || node.Wrapper == JsonWrapper.Unconditional)))
            {
                string word = "JSON_UNQUOTE(" + v + ")";
                if (text)
                {
                    const string whitespace = "CHAR(9,10,11,12,13,32 USING utf8mb4)";
                    word = "LOWER(REGEXP_REPLACE(" + word + ",CONCAT('^['," + whitespace + ",']+|['," + whitespace + ",']+$'),''))";
                }
                word = "BINARY " + word;
                writer.Write(" WHEN " + word + " IN ('1','t','tr','tru','true','y','ye','yes','on') THEN 1" +
                    " WHEN " + word + " IN ('0','f','fa','fal','fals','false','n','no','of','off') THEN 0");
            }
            writer.Write(" ELSE ");
            Outcome(node.OnError, false);
            writer.Write(" END AS SIGNED)");
        }
        else
        {
            string scalar = boolean
                ? "CASE WHEN JSON_UNQUOTE(" + v + ") IN ('true','1') THEN 't' ELSE 'f' END"
                : "JSON_UNQUOTE(" + v + ")";
            string json = text ? "JSON_QUOTE(JSON_UNQUOTE(" + v + "))" : boolean
                ? "CASE WHEN JSON_UNQUOTE(" + v + ") IN ('true','1') THEN 'true' ELSE 'false' END"
                : "JSON_UNQUOTE(" + v + ")";
            string selected = query
                ? "CASE WHEN " + kind + "='NULL' THEN 'null' ELSE " + json + " END" : scalar;
            if (query && node.Wrapper == JsonWrapper.Unconditional)
                selected = "CONCAT('['," + selected + ",']')";
            if (width is int length)
            {
                string limit = length.ToString(CultureInfo.InvariantCulture);
                writer.Write(" WHEN CHAR_LENGTH(RTRIM(" + selected + "))>" + limit + " THEN ");
                Outcome(node.OnError, false);
                selected = "LEFT(" + selected + "," + limit + ")";
            }
            writer.Write(" ELSE " + selected + " END" + (binary ? " USING binary)" : " AS CHAR CHARACTER SET utf8mb4)"));
        }
        writer.Write(" FROM JSON_TABLE(");
        writer.Visit(document, 0);
        string pathLiteral = "'" + sqlPath.Replace("'", "''", StringComparison.Ordinal) + "'";
        writer.Write(", '$' COLUMNS(present INT EXISTS PATH " + pathLiteral + ",item JSON PATH " + pathLiteral +
            " NULL ON EMPTY ERROR ON ERROR)) AS " + alias + ")");
        return true;

        void Outcome(DocumentOutcome outcome, bool empty)
        {
            if (outcome.Policy == DocumentOnOutcome.Value)
                writer.Visit(outcome.DefaultValue!, 0);
            else if (outcome.Policy == DocumentOnOutcome.Error)
                writer.Write("(SELECT v FROM JSON_TABLE(JSON_ARRAY(" + found + "), '$' COLUMNS(v LONGTEXT " +
                    (empty ? "PATH '$.missing' ERROR ON EMPTY" : "PATH '$' ERROR ON ERROR") + ")) AS " + prefix + "f)");
            else writer.Write("NULL");
        }
    }

    private static bool Fallback(DocumentOutcome outcome) => outcome.Policy is DocumentOnOutcome.Default or
        DocumentOnOutcome.Null or DocumentOnOutcome.Error || outcome.Policy == DocumentOnOutcome.Value &&
        (outcome.DefaultValue is LiteralNode or ParameterNode || MySqlJsonScalarScope.IsColumnExpression(outcome.DefaultValue));
}
