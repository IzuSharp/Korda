namespace Korda.Orm;

/// <summary>Adds an explicit native routine declaration to the profile used by a session or compiler.</summary>
public static class DeclaredRoutineProfiles
{
    internal const string Availability = "declared-routine";
    private const string Prefix = "korda.routine.v1.";

    /// <summary>Declares the exact scalar SQL routine on this database profile.</summary>
    public static SqlProfile WithScalarRoutine<T>(this SqlProfile profile, SqlFunctionSignature<T> routine) =>
        Add(profile, routine, FunctionCategory.Scalar, false);

    /// <summary>Declares the exact aggregate SQL routine, optionally including its DISTINCT form.</summary>
    public static SqlProfile WithAggregateRoutine<T>(this SqlProfile profile, SqlFunctionSignature<T> routine, bool allowDistinct = false)
    {
        profile = Add(profile, routine, FunctionCategory.Aggregate, false);
        return allowDistinct ? Add(profile, routine, FunctionCategory.Aggregate, true) : profile;
    }

    private static SqlProfile Add<T>(SqlProfile profile, SqlFunctionSignature<T> routine, FunctionCategory category, bool distinct)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(routine);
        var digest = TemplateFingerprint.Routine(routine.Name, category, distinct, routine.ParameterTypes, routine.Result.Descriptor,
            (SqlVolatility)routine.Volatility, routine.CapabilityId);
        return profile with { Settings = profile.Settings.SetItem(Prefix + digest, Kind(category, distinct)) };
    }

    internal static bool IsSetting(string key, string value) =>
        key.StartsWith(Prefix, StringComparison.Ordinal) && key.Length == Prefix.Length + 64 &&
        !key.AsSpan(Prefix.Length).ContainsAnyExcept("0123456789abcdef") &&
        value is "scalar" or "aggregate" or "aggregate-distinct";

    internal static bool Matches(SqlProfile profile, NamedFunctionNode function)
    {
        var digest = TemplateFingerprint.Routine(function.Name, function.Category, function.Distinct, function.ParameterTypes,
            function.ResultType, function.Volatility, function.CapabilityId);
        return profile.Settings.TryGetValue(Prefix + digest, out var kind) && kind == Kind(function.Category, function.Distinct);
    }

    private static string Kind(FunctionCategory category, bool distinct) =>
        category == FunctionCategory.Scalar ? "scalar" : distinct ? "aggregate-distinct" : "aggregate";
}
