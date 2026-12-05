using System.Globalization;
using System.Text;

namespace Korda.Orm;

// PostgreSQL clips identifier bytes in the database encoding, before name lookup.
// Preserve the caller's spelling in the AST and in the emitted SQL.
internal sealed class PostgreSqlDmlNames : IEqualityComparer<string>
{
    private readonly SqlProfile profile;
    private readonly string path;
    private readonly int? limit;
    private readonly string? encoding;

    internal static IEqualityComparer<string> For(SqlProfile profile, string path) =>
        profile.Family == DatabaseFamily.PostgreSql && profile.MinimumVersion.Major == 18
            ? new PostgreSqlDmlNames(profile, path) : StringComparer.Ordinal;

    private PostgreSqlDmlNames(SqlProfile profile, string path)
    {
        this.profile = profile;
        this.path = path;
        if (profile.Settings.TryGetValue(PostgreSqlIdentifierSettings.Length, out var length) &&
            PostgreSqlIdentifierSettings.ValidLength(length) &&
            profile.Settings.TryGetValue(PostgreSqlIdentifierSettings.Encoding, out var charset) &&
            PostgreSqlIdentifierSettings.ValidEncoding(charset))
        {
            limit = int.Parse(length, CultureInfo.InvariantCulture);
            encoding = charset;
        }
        else if (!profile.Settings.ContainsKey(PostgreSqlIdentifierSettings.Length) &&
                 !profile.Settings.ContainsKey(PostgreSqlIdentifierSettings.Encoding) &&
                 profile.Settings.GetValueOrDefault("standard_conforming_strings") == "on" &&
                 profile.Settings.GetValueOrDefault("max_parameters") == "65535")
        {
            limit = 63;
            encoding = "UTF8";
        }
    }

    public bool Equals(string? left, string? right)
    {
        if (StringComparer.Ordinal.Equals(left, right)) return true;
        if (left is null || right is null) return false;
        if (encoding is "UTF8" or "LATIN1") return Prefix(left).SequenceEqual(Prefix(right));

        // A known ASCII difference before the cutoff proves two names distinct
        // on every supported PostgreSQL server encoding.
        int guaranteed = limit ?? 1;
        int common = Math.Min(guaranteed, Math.Min(left.Length, right.Length));
        for (int i = 0; i < common; i++)
        {
            if (!char.IsAscii(left[i]) || !char.IsAscii(right[i])) throw Unknown();
            if (left[i] != right[i]) return false;
        }
        if (limit is not null)
        {
            if (common == guaranteed) return true;
            // The next character might straddle the remaining byte budget.
            string longer = left.Length > right.Length ? left : right;
            if (char.IsAscii(longer[common])) return false;
        }
        throw Unknown();
    }

    internal bool HasCertainDuplicate(IEnumerable<string> names)
    {
        if (encoding is "UTF8" or "LATIN1") return false;

        // Even an unknown byte mapping cannot distinguish identical names or a
        // shared ASCII prefix that occupies the entire measured identifier width.
        var certain = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            var key = limit is { } width && name.Length > width && Ascii.IsValid(name.AsSpan(0, width))
                ? name[..width] : name;
            if (!certain.Add(key)) return true;
        }
        return false;
    }

    public int GetHashCode(string name) => encoding is "UTF8" or "LATIN1"
        ? string.GetHashCode(Prefix(name), StringComparison.Ordinal) : 0;

    private ReadOnlySpan<char> Prefix(string name)
    {
        int maximum = limit!.Value;
        if (encoding == "LATIN1")
        {
            // A scalar outside Latin-1 has no physical identifier. Keep its name
            // distinct so the server's original conversion error can propagate.
            if (name.AsSpan().ContainsAnyExceptInRange((char)0, (char)255)) return name;
            return name.AsSpan(0, Math.Min(name.Length, maximum));
        }
        if (name.Length <= maximum / 3) return name;
        int bytes = 0, chars = 0;
        foreach (var rune in name.EnumerateRunes())
        {
            if (maximum - bytes < rune.Utf8SequenceLength) break;
            bytes += rune.Utf8SequenceLength;
            chars += rune.Utf16SequenceLength;
        }
        return name.AsSpan(0, chars);
    }

    private KordaOrmException Unknown()
    {
        var (setting, required) = limit is null
            ? (PostgreSqlIdentifierSettings.Length, "a positive byte limit paired with the database encoding")
            : (PostgreSqlIdentifierSettings.Encoding, "UTF8 or LATIN1");
        return new KordaOrmException("KORM-DIALECT-003", "IdentifierLength",
            $"Profile setting '{setting}' must be '{required}'.") { Profile = profile, ExpressionPath = path };
    }
}
