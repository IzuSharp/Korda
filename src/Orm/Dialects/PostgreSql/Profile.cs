using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Creates the disconnected PostgreSQL 18 SQL rendering profile.</summary>
public static class PostgreSqlProfile
{
    internal static readonly ImmutableDictionary<string, string> RequiredSettings =
        ImmutableDictionary<string, string>.Empty
            .Add("rules_version", ExpansionCatalog.RulesVersion)
            .Add("max_parameters", "65535")
            .Add("standard_conforming_strings", "on");

    /// <summary>Uses PostgreSQL 18.x grammar, standard-conforming strings and positional parameters.</summary>
    public static SqlProfile Create() => new(DatabaseFamily.PostgreSql, new(18, 0), new(19, 0),
        PlaceholderStyle.Numbered, RequiredSettings) { Rules = PostgreSqlRules.Instance };
}

// Core writing and the generated capability catalogue own the jOOQ 3.21.10
// SelectQueryImpl, InsertQueryImpl, AbstractDMLQuery and SortFieldImpl adaptations.
// Keep dialect callbacks on the same path for compile-time and runtime models.
internal sealed class PostgreSqlRules : IDialectRules
{
    internal static PostgreSqlRules Instance { get; } = new();

    public DialectCapabilitySet DescribeCapabilities(SqlProfile profile)
    {
        if (profile.Family != DatabaseFamily.PostgreSql) throw Invalid("family", "PostgreSql");
        if (profile.Placeholders != PlaceholderStyle.Numbered) throw Invalid("placeholders", "Numbered");
        var min = Normalize(profile.MinimumVersion);
        var max = Normalize(profile.MaximumExclusive);
        if (min.Major != 18 || max > new Version(19, 0, 0, 0) || min >= max)
            throw Invalid("version", "[18.0,19.0)");
        foreach (var (key, value) in PostgreSqlProfile.RequiredSettings)
            if (profile.Settings.GetValueOrDefault(key) != value) throw Invalid(key, value);

        if (!PostgreSqlIdentifierSettings.HasCompleteFacts(profile) || profile.Settings.Any(pair =>
            pair.Key is PostgreSqlIdentifierSettings.Length or PostgreSqlIdentifierSettings.Encoding &&
            !profile.AcceptsAdditionalSetting(pair.Key, pair.Value)))
            throw Invalid(PostgreSqlIdentifierSettings.Length, "a positive byte limit paired with the database encoding");

        return ExpansionCatalog.Describe(profile);

        KordaOrmException Invalid(string setting, string required) => new("KORM-DIALECT-003", setting,
            $"Profile setting '{setting}' must be '{required}'.") { Profile = profile };

        static Version Normalize(Version version) =>
            new(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));
    }

    public SqlNode Lower(SqlNode root, SqlProfile profile) => NestedLowering.Lower(root, profile);

    // PostgreSQL transmits a domain using its base representation. Restore its SQL identity at every occurrence.
    public string FormatParameter(string placeholder, SqlTypeDescriptor type, ISqlWriter writer) =>
        type.Id.Value.StartsWith("pg.domain|", StringComparison.Ordinal)
            ? "CAST(" + placeholder + " AS " + PostgreSqlTypeNames.ForCast(type, writer) + ")" : placeholder;

    public void Write(SqlNode node, ISqlWriter writer, int parentPrecedence)
    {
        switch (node)
        {
            case ParameterNode { Type.Id.Value: "timetz" }:
            case ColumnNode { Type.Id.Value: "timetz" }:
                var codec = writer.Profile.Rules!.DescribeCapabilities(writer.Profile).Require("scalar.offsetTime", "scalar.offsetTime");
                if (codec.State != SqlCapabilityState.Native || !codec.RequiredCodecIds.Contains("postgresql.timetz.exact.v1"))
                    throw new KordaOrmException("KORM-DIALECT-001", "scalar.offsetTime",
                        "The PostgreSQL offset-time parameter or field requires a verified lossless codec.") { Profile = writer.Profile };
                writer.VisitCore(node, parentPrecedence);
                break;
            case CastNode { ValuesParameterType: false } cast:
                string target = PostgreSqlTypeNames.ForCast(cast.ResultType, writer);
                writer.Write("CAST(");
                writer.Visit(cast.Value, 0);
                writer.Write(" AS " + target + ")");
                break;
            case TruthNode { Value: null }:
                writer.Write("CAST(NULL AS boolean)");
                break;
            case LiteralNode literal when PostgreSqlLiteralWriter.TryWrite(literal, writer):
                break;
            default:
                writer.VisitCore(node, parentPrecedence);
                break;
        }
    }
}
