namespace Korda.Orm;

internal static class MySqlJsonQueryNumberWriter
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Returning is not { } result) return false;
        var optional = result.Nullability == SqlNullability.NonNull ? JsonNumberTarget.OptionalNumber(result) : result;
        if (optional is null || JsonNumberTarget.ForReturnType(optional) is not { } target)
            return false;
        if (node.Arguments is not [ParameterNode or LiteralNode, var selector]) return false;
        var pathParameter = selector is ParameterNode parameter && parameter.Type == SqlTypes.Text.Descriptor ? parameter : null;
        MySqlJsonMemberChain? chain = null;
        if (pathParameter is null)
        {
            if (selector is not LiteralNode { Value: TypedLiteral.TextValue path })
                throw new KordaOrmException("KORM-DIALECT-001", "document.json-table-path.path-parameter",
                    "Numeric JSON_QUERY requires a fixed selector or a checked text parameter.");
            chain = MySqlJsonMemberChain.Parse(path.Value, includeSimplePaths: true);
            if (chain is null || !chain.Steps.All(s => s is MySqlJsonMemberChain.Member or
                    MySqlJsonMemberChain.Subscript or MySqlJsonMemberChain.ArrayElements))
                throw new KordaOrmException("KORM-DIALECT-001", "document.json-table-path.path-cardinality",
                    "This path has no checked numeric JSON_QUERY lowering.");
        }

        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        bool floating = target.Store == "DOUBLE";
        string row = pathParameter is null ? "json-query.fixed-path." : "json-query.checked-path.";
        string availability = row + (floating ? "binary-float" : "exact-number");
        string lowering = floating ? "document.mysql-family.binary-float" : "document.mysql-family.serialized-number";
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", availability, lowering, ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");

        bool mysql = profile.Family == DatabaseFamily.MySql;
        string prefix = MySqlJsonScalarScope.Prefix(node, writer, Unsupported);
        string source = prefix + "j", number = floating ? source + ".n" : prefix + "k.n";
        string presence = source + ".present", rawText = source + ".t", digits = prefix + "s";
        string invalid = presence + "<>1 OR COALESCE(" + source + ".number_item,0)=0 OR " + number +
            " IS NULL OR " + number + " NOT BETWEEN " + target.Minimum + " AND " + target.Maximum;
        if (target.Store is "SIGNED" or "UNSIGNED")
        {
            // JSON_QUERY casts serialized JSON. PostgreSQL prints 7.0 as 7.0 and
            // 7e0 as 7; only the latter spelling is accepted by the integer reader.
            string mantissa = "SUBSTRING_INDEX(LOWER(" + rawText + "),'e',1)";
            string scale = "IF(LOCATE('.'," + mantissa + ")=0,0,CHAR_LENGTH(" + mantissa + ")-LOCATE('.'," + mantissa + "))";
            invalid += " OR " + scale + ">" + digits + ".exp10";
        }
        if (node.Wrapper == JsonWrapper.Unconditional) invalid = "TRUE";

        writer.Write("(SELECT CAST(CASE WHEN " + presence + "=0 THEN ");
        Outcome(node.OnEmpty, true);
        writer.Write(" WHEN " + invalid + " THEN ");
        Outcome(node.OnError, false);
        writer.Write(" ELSE " + number + " END AS " + target.Store + ") FROM ");
        if (floating)
        {
            MySqlJsonQueryFloating.Write(WriteInput, optional == SqlTypes.NullableFloat32.Descriptor, writer);
            writer.Write(" AS " + source);
        }
        else
        {
            WriteInput();
            writer.Write(" AS " + source);
            JsonNumberDigits.WriteRoundedDecimal(target, prefix, writer);
        }
        writer.Write(")");
        return true;

        void WriteInput() => WriteSelectedNumber(node.Arguments[0], pathParameter, chain, writer);

        void Outcome(DocumentOutcome outcome, bool empty)
        {
            if (outcome.Policy is DocumentOnOutcome.Null or DocumentOnOutcome.Default)
                writer.Write("NULL");
            else if (outcome.Policy == DocumentOnOutcome.Value)
                MySqlJsonOutcome.WriteOutcome(writer, MySqlJsonOutcome.Fallback(outcome, target.Store, Unsupported), outcome, target.Store);
            else if (outcome.Policy == DocumentOnOutcome.Error && empty && mysql)
                writer.Write("JSON_VALUE(JSON_OBJECT('present'," + presence + "), '$.missing' RETURNING SIGNED ERROR ON EMPTY)");
            else if (outcome.Policy is DocumentOnOutcome.Error or DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject)
                // An empty object or array also fails conversion to a numeric result.
                writer.Write("CAST(18446744073709551615 AS UNSIGNED)+IF(" + presence + " IS NULL,0,1)");
            else
                throw Unsupported();
        }
    }

    internal static void WriteSelectedNumber(SqlNode document, ParameterNode? pathParameter, MySqlJsonMemberChain? chain,
        ISqlWriter writer, Action? writeInput = null)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        string kind = "JSON_TYPE(f.v)";
        string text = "JSON_UNQUOTE(f.v)";
        string rawNumber = kind + " IN ('INTEGER','UNSIGNED INTEGER','DECIMAL','DOUBLE')";
        string marked = kind + "='STRING' AND LEFT(" + text + ",1)='~' AND RIGHT(" + text + ",1)<>'~'";
        writer.Write("(SELECT f.present,f.v," + (mysql ? "(" + rawNumber + " OR (" + marked + "))" : rawNumber) +
            " AS number_item," + (mysql ? "IF(" + marked + ",SUBSTR(" + text + ",2)," + text + ")" : text) + " AS t FROM ");
        if (pathParameter is not null)
            MySqlBoundJsonPath.Write(document, pathParameter, false, writer, keepNumberText: mysql, writeInput: writeInput);
        else
            chain!.Write(document, false, writer, keepNumberText: mysql, writeInput: writeInput);
        writer.Write(" AS f)");
    }

    private static KordaOrmException Unsupported() => new("KORM-DIALECT-001", "document.json-table-path.default-scope",
        "The numeric JSON_QUERY fallback requires a typed literal, parameter or visible column.");
}
