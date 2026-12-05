namespace Korda.Orm;

internal static class MySqlJsonExactNumberResult
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Operation is not (FunctionId.JsonValue or FunctionId.JsonQuery) ||
            node.Arguments is not [ParameterNode or LiteralNode, var selector])
            return false;
        var target = node.Returning;
        bool integer = target == SqlTypes.DecimalInteger.Descriptor || target == SqlTypes.NullableDecimalInteger.Descriptor;
        if (!integer && target != SqlTypes.Decimal.Descriptor && target != SqlTypes.NullableDecimal.Descriptor)
            return false;
        bool wrapped = node.Operation == FunctionId.JsonQuery && node.Wrapper == JsonWrapper.Unconditional;
        var chain = selector is LiteralNode { Value: TypedLiteral.TextValue path } ?
            MySqlJsonMemberChain.Parse(path.Value, includeSimplePaths: true) : null;
        bool size = chain?.Steps is [.., MySqlJsonMemberChain.ItemMethod { Size: true }] &&
            chain.Steps.SkipLast(1).All(IsSelectionStep);
        var bound = selector is ParameterNode parameter && parameter.Type == SqlTypes.Text.Descriptor ? parameter : null;
        // An unconditional wrapper serializes every nonempty result as an array.
        // No serialized JSON array is a SQL numeric, even a singleton number.
        bool selection = bound is not null || chain is not null && chain.Steps.All(IsSelectionStep);
        bool literalNumber = !size && !wrapped && selection && node.Arguments[0] is LiteralNode &&
            MySqlJsonExactLiteral.Proves(node.Arguments[0], selector, integer, node.Operation == FunctionId.JsonQuery);
        if (!size && !(selection && wrapped) && !literalNumber)
            return false;

        var profile = writer.Profile;
        if (chain?.HasEscapedMember == true && profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
            return false;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        string availability = (literalNumber ? "json-path.literal-" : size ? "json-path.size-" : "json-query.wrapped-") +
            (integer ? "integer" : "decimal");
        string lowering = literalNumber ? "document.mysql-family.literal-number" : size ? "document.mysql-family.path-size" : "document.mysql-family.wrapped-number";
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", availability, lowering, ExpansionPhase.Dialect) ||
            integer && !capabilities.Require("document.returning", availability).RequiredCodecIds.Contains(
                profile.Family == DatabaseFamily.MySql ? "mysql.decimal-integer.exact.v1" : "mariadb.decimal-integer.exact.v1"))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        string store = integer ? "DECIMAL(65,0)" : "DECIMAL(65,28)";
        string prefix = MySqlJsonScalarScope.Prefix(node, writer, Unsupported);
        string alias = prefix + "j";
        string present = alias + ".present";
        writer.Write("(SELECT CAST(CASE WHEN " + present + "=0 THEN ");
        Outcome(node.OnEmpty);
        if (literalNumber && node.Operation == FunctionId.JsonValue)
            writer.Write(" WHEN " + present + "=1 AND (" + alias + ".v IS NULL OR JSON_TYPE(" + alias + ".v)='NULL') THEN NULL");
        writer.Write(wrapped ? " ELSE " : " WHEN " + present + "<>1" +
            (literalNumber ? " OR COALESCE(" + alias + ".number_item,0)=0" : "") + " THEN ");
        Outcome(node.OnError);
        if (literalNumber) writer.Write(" ELSE " + MySqlJsonExactLiteral.DecimalText(prefix));
        else if (!wrapped) writer.Write(" ELSE " + alias + ".v");
        writer.Write(" END AS " + store + ") FROM ");
        bool preserveNumbers = profile.Family == DatabaseFamily.MySql;
        if (literalNumber)
        {
            MySqlJsonQueryNumberWriter.WriteSelectedNumber(node.Arguments[0], bound, chain, writer);
            writer.Write(" AS " + alias);
            JsonNumberDigits.Write(prefix, 65, writer, trackTrailingDigits: true);
            writer.Write(")");
            return true;
        }
        if (bound is not null)
            MySqlBoundJsonPath.Write(node.Arguments[0], bound, false, writer, keepNumberText: preserveNumbers);
        else
            chain!.Write(node.Arguments[0], false, writer, keepNumberText: preserveNumbers);
        writer.Write(" AS " + alias + ")");
        return true;

        void Outcome(DocumentOutcome outcome)
        {
            if (outcome.Policy is DocumentOnOutcome.Error or DocumentOnOutcome.EmptyArray or DocumentOnOutcome.EmptyObject)
                writer.Write("(SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS e WHERE " + present + " IS NOT NULL)");
            else if (outcome.DefaultValue is LiteralNode { Value: TypedLiteral.BigIntegerValue })
                writer.Visit(outcome.DefaultValue, 0);
            else
                MySqlJsonOutcome.WriteOutcome(writer, MySqlJsonOutcome.Fallback(outcome, store, Unsupported), outcome, store);
        }
    }

    private static bool IsSelectionStep(MySqlJsonMemberChain.Step step) =>
        step is MySqlJsonMemberChain.Member or MySqlJsonMemberChain.Subscript or MySqlJsonMemberChain.ArrayElements;

    private static KordaOrmException Unsupported() => new("KORM-DIALECT-001", "document.json-table-path.default-scope",
        "A numeric SQL/JSON fallback requires a typed literal, parameter or visible column.");
}
