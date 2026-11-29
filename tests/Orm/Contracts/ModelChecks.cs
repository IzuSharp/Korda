using System.Collections.Immutable;
using Korda.Orm;

namespace Korda.Orm.Contracts.Tests;

internal static class ModelChecks
{
    internal static void Run()
    {
        string[] names = ["inventory"];
        var policy = new SqlPrecompileAttribute(SqlPrecompilePolicy.Require) { ProfileNames = names };
        names[0] = "changed";
        policy.ProfileNames![0] = "modified";
        if (policy.ProfileNames![0] != "inventory" || policy.Policy != SqlPrecompilePolicy.Require)
            throw new InvalidOperationException("FND-20 policy metadata changed after construction.");

        var chunk = new CompiledSchemaAttribute("korda-schema-v1:Inventory", new string('a', 64), 0, 1, "{}\n");
        if (chunk.ChunkCount != 1 || chunk.ChunkIndex != 0 || chunk.CanonicalJsonChunk != "{}\n" ||
            chunk.CanonicalHash != new string('a', 64) || chunk.SchemaId != "korda-schema-v1:Inventory")
            throw new InvalidOperationException("FND-20 schema identity or content did not round-trip.");

        var settings = ImmutableDictionary<string, string>.Empty.Add("rules_version", "0.3.0").Add("feature", "on");
        var profile = new SqlProfile(DatabaseFamily.Sqlite, new Version(3, 45), new Version(4, 0),
            PlaceholderStyle.Named, settings);
        var equivalent = profile with { Settings = ImmutableDictionary<string, string>.Empty
            .Add("feature", "on").Add("rules_version", "0.3.0") };
        if (!profile.Equals(equivalent) || profile.GetHashCode() != equivalent.GetHashCode() ||
            profile.Equals(equivalent with { Settings = settings.SetItem("feature", "off") }))
            throw new InvalidOperationException("Capability snapshots lost structural profile identity.");

        var native = new DialectCapability("window", "literal", SqlCapabilityState.Native, [], null,
            ExpansionPhase.None, null, [], CommandTransportRequirement.Any);
        var denied = new DialectCapability("window", "parameter", SqlCapabilityState.Unsupported, [], null,
            ExpansionPhase.None, "offset-must-be-literal", [], CommandTransportRequirement.Any);
        var caps = new DialectCapabilitySet("source-hash", "0.3.0", profile, [native, denied]);
        if (caps.Require("window", "literal") != native || caps.Require("window", "parameter") != denied)
            throw new InvalidOperationException("Capability lookup lost the availability variant.");
        try
        {
            caps.Require("other", "literal");
            throw new InvalidOperationException("Missing operation matched an unrelated capability.");
        }
        catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001") { }
        try
        {
            _ = new DialectCapabilitySet("source-hash", "0.3.0", profile, [native, native]);
            throw new InvalidOperationException("Duplicate capability pair was accepted.");
        }
        catch (ArgumentException) { }
    }
}
