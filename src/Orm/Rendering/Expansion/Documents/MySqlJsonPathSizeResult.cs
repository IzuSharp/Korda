namespace Korda.Orm;

internal static class MySqlJsonPathSizeResult
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Operation is not (FunctionId.JsonValue or FunctionId.JsonQuery) ||
            node.Arguments is not [ParameterNode or LiteralNode, LiteralNode { Value: TypedLiteral.TextValue path }])
            return false;
        var target = node.Returning;
        bool integer = target == SqlTypes.DecimalInteger.Descriptor || target == SqlTypes.NullableDecimalInteger.Descriptor;
        if (!integer && target != SqlTypes.Decimal.Descriptor && target != SqlTypes.NullableDecimal.Descriptor)
            return false;
        var chain = MySqlJsonMemberChain.Parse(path.Value, includeSimplePaths: true);
        if (chain?.Steps is not [.., MySqlJsonMemberChain.ItemMethod { Size: true }] ||
            chain.Steps.SkipLast(1).Any(step => step is not (MySqlJsonMemberChain.Member or MySqlJsonMemberChain.Subscript or MySqlJsonMemberChain.ArrayElements)))
            return false;

        var profile = writer.Profile;
        if (chain.HasEscapedMember && profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
            return false;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        string availability = integer ? "json-path.size-integer" : "json-path.size-decimal";
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", availability, "document.mysql-family.path-size", ExpansionPhase.Dialect) ||
            integer && !capabilities.Require("document.returning", availability).RequiredCodecIds.Contains(
                profile.Family == DatabaseFamily.MySql ? "mysql.decimal-integer.exact.v1" : "mariadb.decimal-integer.exact.v1"))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        string store = integer ? "DECIMAL(65,0)" : "DECIMAL(65,28)";
        string alias = MySqlJsonScalarScope.Prefix(node, writer, Unsupported) + "j";
        string present = alias + ".present";
        writer.Write("(SELECT CAST(CASE WHEN " + present + "=0 THEN ");
        Outcome(node.OnEmpty);
        bool wrapped = node.Operation == FunctionId.JsonQuery && node.Wrapper == JsonWrapper.Unconditional;
        writer.Write(wrapped ? " ELSE " : " WHEN " + present + "<>1 THEN ");
        Outcome(node.OnError);
        if (!wrapped) writer.Write(" ELSE " + alias + ".v");
        writer.Write(" END AS " + store + ") FROM ");
        // size() returns a nonnegative item count. Preserve arbitrary JSON numeric
        // lexemes on input so an unrelated 1e309 cannot fail MySQL binary conversion.
        chain.Write(node.Arguments[0], false, writer, keepNumberText: profile.Family == DatabaseFamily.MySql);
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

    private static KordaOrmException Unsupported() => new("KORM-DIALECT-001", "document.json-table-path.default-scope",
        "A numeric path size fallback requires a typed literal, parameter or visible column.");
}
