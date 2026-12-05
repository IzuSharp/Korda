using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

/// <summary>Constructs reusable templates from explicitly declared or compiler-emitted SQL and layout.</summary>
public static class SqlTemplates
{
    /// <summary>Declares a row-returning command with scalar parameters.</summary>
    public static RenderedTemplate<T> Declare<T>(string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ResultShape result) =>
        Declare<T>(sql, profile, parameters, [], result);

    /// <summary>Declares a row-returning command, including logical lists that emit no placeholders.</summary>
    public static RenderedTemplate<T> Declare<T>(string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        ResultShape result)
    {
        ArgumentNullException.ThrowIfNull(result);
        ValidateCommand(sql, profile, parameters);
        var layout = new TemplateLayout(parameters, listParameters, profile, []);
        var id = TemplateFingerprint.Declared(sql, profile, layout, result);
        return new(id, sql, profile, layout.Parameters, layout.ListParameters, result);
    }

    /// <summary>Declares a nonquery command with scalar parameters.</summary>
    public static RenderedMutationTemplate DeclareMutation(string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters) => DeclareMutation(sql, profile, parameters, []);

    /// <summary>Declares a nonquery command with an explicit physical and logical parameter layout.</summary>
    public static RenderedMutationTemplate DeclareMutation(string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters)
    {
        ValidateCommand(sql, profile, parameters);
        var layout = new TemplateLayout(parameters, listParameters, profile, []);
        var id = TemplateFingerprint.Declared(sql, profile, layout, result: null);
        return new(id, sql, profile, layout.Parameters, layout.ListParameters);
    }

    /// <summary>Restores a statically compiled result plan with its original semantic fingerprint.</summary>
    public static RenderedTemplate<T> FromCompiled<T>(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        ResultShape result, string semanticVersion) =>
        FromCompiled<T>(id, sql, profile, parameters, listParameters, result, semanticVersion, []);

    /// <summary>Restores a compiled result plan and its ordered lowering diagnostics.</summary>
    public static RenderedTemplate<T> FromCompiled<T>(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        ResultShape result, string semanticVersion, ImmutableArray<string> appliedRuleIds)
    {
        ValidateCompiled(id, semanticVersion);
        ArgumentNullException.ThrowIfNull(result);
        ValidateCommand(sql, profile, parameters);
        TemplateFingerprint.ValidateResult(result);
        return new(id, sql, profile, parameters, listParameters, result, appliedRuleIds);
    }

    /// <summary>Restores a statically compiled nonquery plan.</summary>
    public static RenderedMutationTemplate FromCompiledCommand(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        string semanticVersion) =>
        FromCompiledCommand(id, sql, profile, parameters, listParameters, semanticVersion, StatementSessionRequirement.None);

    /// <summary>Restores a typed statement with its explicit session admission requirement.</summary>
    public static RenderedMutationTemplate FromCompiledCommand(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        string semanticVersion, StatementSessionRequirement sessionRequirement) =>
        FromCompiledCommand(id, sql, profile, parameters, listParameters, semanticVersion, sessionRequirement, []);

    /// <summary>Restores a compiled statement with its admission policy and ordered lowering diagnostics.</summary>
    public static RenderedMutationTemplate FromCompiledCommand(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        string semanticVersion, StatementSessionRequirement sessionRequirement, ImmutableArray<string> appliedRuleIds) =>
        FromCompiledCommand(id, sql, profile, parameters, listParameters, semanticVersion, sessionRequirement,
            appliedRuleIds, requiresZeroRowsets: false);

    /// <summary>Restores a compiled command with its declared result protocol and session admission requirement.</summary>
    public static RenderedMutationTemplate FromCompiledCommand(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        string semanticVersion, StatementSessionRequirement sessionRequirement, ImmutableArray<string> appliedRuleIds,
        bool requiresZeroRowsets)
    {
        ValidateCompiled(id, semanticVersion);
        ValidateCommand(sql, profile, parameters);
        return new(id, sql, profile, parameters, listParameters, sessionRequirement, appliedRuleIds, requiresZeroRowsets);
    }

    private static void ValidateCompiled(TemplateId id, string semanticVersion)
    {
        if (semanticVersion != "0.4.0" || id.Value is not { Length: 64 } hash ||
            hash.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')))
            throw new KordaOrmException("KORM-MODEL-001", "FromCompiled", "Invalid compiled template identity or semantic version.");
    }

    internal static KordaOrmException ParameterLimit(SqlProfile profile, long count, int maximum) =>
        new("KORM-DIALECT-002", "render.parameter-limit",
            FormattableString.Invariant($"Parameter count {count} exceeds profile limit {maximum}."))
        {
            Profile = profile,
            ExpressionPath = FormattableString.Invariant($"Parameters[{maximum}]")
        };

    internal static void ValidateCommand(string sql, SqlProfile profile, ImmutableArray<ParameterOccurrence> parameters)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        ArgumentNullException.ThrowIfNull(profile);
        if (parameters.IsDefault) throw Diagnostics.Conflict();
        if (!Enum.IsDefined(profile.Family)) throw InvalidProfile(profile, "Profile.Family");
        if (profile.MinimumVersion is null) throw InvalidProfile(profile, "Profile.MinimumVersion");
        if (profile.MaximumExclusive is null || Components(profile.MinimumVersion).CompareTo(Components(profile.MaximumExclusive)) >= 0)
            throw InvalidProfile(profile, "Profile.MaximumExclusive");
        if (profile.Placeholders != (profile.Family == DatabaseFamily.PostgreSql ? PlaceholderStyle.Numbered : PlaceholderStyle.Named))
            throw InvalidProfile(profile, "Profile.Placeholders");
        if (profile.Settings.Any(setting => string.IsNullOrEmpty(setting.Key) || setting.Value is null))
            throw InvalidProfile(profile, "Profile.Settings");
        if (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb &&
            profile.Settings.GetValueOrDefault("command_transport") != "mysqlconnector.text")
            throw InvalidProfile(profile, "Profile.Settings.command_transport");
        if (profile.Settings.TryGetValue("max_parameters", out var limit))
        {
            if (!int.TryParse(limit, NumberStyles.None, CultureInfo.InvariantCulture, out int maximum))
                throw InvalidProfile(profile, "Profile.Settings.max_parameters");
            if (parameters.Length > maximum) throw ParameterLimit(profile, parameters.Length, maximum);
        }

        static (int, int, int, int) Components(Version value) =>
            (value.Major, value.Minor, Math.Max(0, value.Build), Math.Max(0, value.Revision));
    }

    private static KordaOrmException InvalidProfile(SqlProfile profile, string path) =>
        new("KORM-DIALECT-001", "Template", $"Feature '{path}' is not supported by profile '{profile.Family}'.")
            { Profile = profile, ExpressionPath = path };
}
