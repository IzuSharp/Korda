namespace Korda.Orm;

internal static class MySqlJsonOutcomePolicy
{
    internal static void Validate(JsonConstructionNode node, ISqlWriter writer)
    {
        // MySQL still uses its individually declared path and target capabilities.
        if (writer.Profile.Family != DatabaseFamily.MariaDb) return;
        string? empty = Operation(node.OnEmpty.Policy, "empty");
        string? error = Operation(node.OnError.Policy, "error");
        if (empty is null && error is null) return;
        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        Require(empty);
        Require(error);

        void Require(string? operation)
        {
            if (operation is not null && !ExpansionLowering.Emulated(capabilities, operation, "default",
                    "document.mysql-family.path-outcome", ExpansionPhase.Dialect))
                throw ExpansionSelect.Unsupported(profile, operation + ".unimplemented-or-invalid-rule");
        }
    }

    private static string? Operation(DocumentOnOutcome policy, string role) => policy switch
    {
        DocumentOnOutcome.Null => "document.null-on-" + role,
        DocumentOnOutcome.Error => "document.error-on-" + role,
        _ => null
    };
}
