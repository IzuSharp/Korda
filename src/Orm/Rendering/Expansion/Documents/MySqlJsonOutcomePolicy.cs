namespace Korda.Orm;

internal static class MySqlJsonOutcomePolicy
{
    internal static void Validate(JsonConstructionNode node, ISqlWriter writer)
    {
        // MySQL still uses its individually declared path and target capabilities.
        if (writer.Profile.Family != DatabaseFamily.MariaDb) return;
        var empty = Rule(node.OnEmpty.Policy, "empty");
        var error = Rule(node.OnError.Policy, "error");
        if (empty is null && error is null) return;
        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        Require(empty);
        Require(error);

        void Require((string Operation, string Lowering)? rule)
        {
            if (rule is { } selected && !ExpansionLowering.Emulated(capabilities, selected.Operation, "default",
                    selected.Lowering, ExpansionPhase.Dialect))
                throw ExpansionSelect.Unsupported(profile, selected.Operation + ".unimplemented-or-invalid-rule");
        }
    }

    private static (string Operation, string Lowering)? Rule(DocumentOnOutcome policy, string role) => policy switch
    {
        DocumentOnOutcome.Null => ("document.null-on-" + role, "document.mysql-family.path-outcome"),
        DocumentOnOutcome.Error => ("document.error-on-" + role, "document.mysql-family.path-outcome"),
        DocumentOnOutcome.Value => ("document.default-on-" + role, "document.mysql-family.lazy-default"),
        _ => null
    };
}
