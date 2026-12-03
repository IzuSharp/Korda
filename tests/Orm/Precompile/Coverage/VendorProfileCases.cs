using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;

internal static class VendorProfileCases
{
    internal static ImmutableArray<ProfileCandidate> Profiles() => [.. MathProfileCases.Profiles(false).Select(candidate =>
    {
        var profile = candidate.Profile;
        if (profile.Family is not (DatabaseFamily.MySql or DatabaseFamily.MariaDb)) return candidate;
        var settings = profile.Settings.Add("have_compress", "YES").Add("block_encryption_mode", "aes-128-ecb");
        if (profile.Family == DatabaseFamily.MariaDb)
            settings = settings.Add("old_passwords", "0").Add("group_concat_max_len", "1048576");
        return candidate with { Profile = profile with { Settings = settings } };
    })];
}
