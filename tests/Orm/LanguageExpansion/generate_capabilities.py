"""Generate the immutable dialect tables and manifest from the maintained family/profile files."""
import argparse
from hashlib import sha256
import json
from pathlib import Path

from source_catalog import ROOT, RULE_SETS, SOURCE_FILES, canonical, read


def quote(value):
    return "null" if value is None else json.dumps(value)


def strings(values):
    return "[" + ", ".join(quote(x) for x in values) + "]"


def emit(root=ROOT):
    manifest, _ = read(root / "catalog.json")
    files = {name: read(root / name) for name in SOURCE_FILES}
    manifest["Files"] = [dict(Path=name, Sha256=sha) for name, (_, sha) in files.items()]
    payload = canonical(manifest)
    lines = [
        "// Generated from the maintained SQL source catalogue by generate_capabilities.py.",
        "// Regenerate after changing any family or profile input.", "using System.Collections.Immutable;", "",
        "namespace Korda.Orm;", "", "internal static class ExpansionCatalog", "{",
        f'    internal const string Hash = "{sha256(payload).hexdigest()}";',
        f'    internal const string RulesVersion = "{manifest["RulesVersion"]}";', "",
        "    internal static DialectCapabilitySet Describe(SqlProfile profile) =>",
        "        new(Hash, RulesVersion, profile, ForProfile(profile));", "",
        "    internal static ImmutableArray<DialectCapability> ForProfile(SqlProfile profile) => profile.Family switch", "    {",
    ]
    profiles = [files[f"profiles/{name}.json"][0] for name in RULE_SETS]
    for p in profiles:
        d = p["ProfileDomain"]
        lines.append(f'            DatabaseFamily.{d["Family"]} when Is{d["Family"]}(profile) => {d["Family"]},')
    lines.extend(['            _ => throw new KordaOrmException("KORM-DIALECT-001", "profile.settings",',
                  '                "The profile interval, placeholders or structural settings do not match a registered rule set.") { Profile = profile }',
                  "    };", "",
                  "    private static Version VersionOf(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));"])
    for p in profiles:
        d = p["ProfileDomain"]
        name = d["Family"]
        lines.extend(["",f"    private static bool Is{name}(SqlProfile profile) =>",
                      f'        profile.Placeholders == PlaceholderStyle.{d["Placeholders"]} &&',
                      f'        VersionOf(profile.MinimumVersion) >= new Version({d["MinimumVersion"].replace(".", ", ")}, 0) &&',
                      f'        VersionOf(profile.MaximumExclusive) <= new Version({d["MaximumExclusive"].replace(".", ", ")}, 0) &&',
                      "        VersionOf(profile.MinimumVersion) < VersionOf(profile.MaximumExclusive) &&"])
        for setting, value in d["RequiredSettings"].items():
            if name == "Sqlite" and setting == "max_parameters":
                lines.append('        int.TryParse(profile.Settings.GetValueOrDefault("max_parameters"), '
                             'System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, '
                             f'out int maximum) && maximum is > 0 and <= {int(value)} &&')
                continue
            vs = " or ".join(quote(x) for x in value) if isinstance(value, list) else quote(value)
            lines.append(f'        profile.Settings.GetValueOrDefault({quote(setting)}) is {vs} &&')
        lines[-1] = lines[-1][:-3] + ";"
        lines += ["", f"    private static readonly ImmutableArray<DialectCapability> {name} =", "    ["]
        for row in p["Entries"]:
            fields = [quote(row["OperationId"]), quote(row["AvailabilityId"]), "SqlCapabilityState."+row["State"],
                      strings(row["ValidatorIds"]), quote(row["LoweringRuleId"]), "ExpansionPhase."+row["Phase"],
                      quote(row["ReasonId"]), strings(row["RequiredCodecIds"]), "CommandTransportRequirement."+row["Transport"]]
            lines += ["        new("+", ".join(fields[:3])+",", "            "+", ".join(fields[3:])+"),"]
        lines += ["    ];"]
    lines += ["}",""]
    return {root / "catalog.json": payload, root.parent / "Extended" / "ExpansionCatalog.cs": "\n".join(lines).encode()}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    for file, payload in emit().items():
        if args.write:
            file.write_bytes(payload)
        elif file.read_bytes() != payload:
            raise SystemExit(f"{file.name} needs regeneration")
