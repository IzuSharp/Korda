using System.Collections.Immutable;

namespace Korda.Orm;

internal enum SqlCapabilityState { Native, Emulated, Unsupported, Unimplemented }
internal enum ExpansionPhase { None, BeforeDialect, Dialect, AfterDialect }
internal enum CommandTransportRequirement { Any, MySqlConnectorText }

internal sealed record DialectCapability(
    string OperationId, string AvailabilityId, SqlCapabilityState State,
    ImmutableArray<string> ValidatorIds, string? LoweringRuleId,
    ExpansionPhase Phase, string? ReasonId, ImmutableArray<string> RequiredCodecIds,
    CommandTransportRequirement Transport)
{
    public ImmutableArray<string> ValidatorIds { get; } = [.. ValidatorIds];
    public ImmutableArray<string> RequiredCodecIds { get; } = [.. RequiredCodecIds];
}

internal sealed record DialectCapabilitySet(string CatalogHash, string RulesVersion,
    SqlProfile ProfileMetadata, ImmutableArray<DialectCapability> Entries)
{
    public SqlProfile ProfileMetadata { get; } = ProfileMetadata with { Rules = null };
    public ImmutableArray<DialectCapability> Entries { get; } = Freeze(Entries);

    // The generated table assigns ordinals in ordinal (operation, availability) order.
    internal DialectCapability Require(string operationId, string availabilityId) =>
        Find(operationId, availabilityId) ?? throw new KordaOrmException("KORM-DIALECT-001", operationId,
            $"Capability '{availabilityId}' is absent from the selected profile.") { Profile = ProfileMetadata };

    internal DialectCapability? Find(string operationId, string availabilityId)
    {
        int low = 0, high = Entries.Length - 1;
        while (low <= high)
        {
            var index = low + ((high - low) / 2);
            var entry = Entries[index];
            var order = Compare(entry, operationId, availabilityId);
            if (order == 0) return entry;
            if (order < 0) low = index + 1;
            else high = index - 1;
        }
        return null;
    }

    private static int Compare(DialectCapability entry, string operationId, string availabilityId)
    {
        var order = string.CompareOrdinal(entry.OperationId, operationId);
        return order == 0 ? string.CompareOrdinal(entry.AvailabilityId, availabilityId) : order;
    }

    private static ImmutableArray<DialectCapability> Freeze(ImmutableArray<DialectCapability> entries)
    {
        var copy = ImmutableArray.Create(entries.AsSpan());
        for (var i = 0; i < copy.Length; i++)
        {
            var entry = copy[i];
            if (string.IsNullOrWhiteSpace(entry.OperationId) || string.IsNullOrWhiteSpace(entry.AvailabilityId) ||
                (i > 0 && Compare(copy[i - 1], entry.OperationId, entry.AvailabilityId) >= 0))
                throw new ArgumentException("Capabilities require distinct, sorted operation and availability IDs.", nameof(entries));

            bool valid = entry.State switch
            {
                SqlCapabilityState.Native => entry.LoweringRuleId is null && entry.Phase == ExpansionPhase.None,
                SqlCapabilityState.Emulated => !string.IsNullOrWhiteSpace(entry.LoweringRuleId) &&
                    entry.Phase is ExpansionPhase.BeforeDialect or ExpansionPhase.Dialect or ExpansionPhase.AfterDialect,
                SqlCapabilityState.Unsupported => entry.LoweringRuleId is null &&
                    entry.Phase == ExpansionPhase.None && !string.IsNullOrWhiteSpace(entry.ReasonId),
                SqlCapabilityState.Unimplemented => entry.LoweringRuleId is null && entry.Phase == ExpansionPhase.None,
                _ => false
            };
            if (!valid || !Enum.IsDefined(entry.Transport))
                throw new ArgumentException($"Malformed capability {entry.OperationId}/{entry.AvailabilityId}.", nameof(entries));
        }
        return copy;
    }
}
