namespace Korda.Orm.Execution;

/// <summary>Provider parameter styles and name equivalence for one command type.</summary>
public sealed record ParameterNameRules(bool Named, bool Positional, StringComparer Comparer);
