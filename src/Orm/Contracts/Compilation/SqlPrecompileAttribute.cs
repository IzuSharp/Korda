namespace Korda.Orm;

/// <summary>Controls compilation of statically proved SQL sites.</summary>
public enum SqlPrecompilePolicy
{
    /// <summary>Compile approved sites and preserve the runtime path on an optimization miss.</summary>
    Auto,
    /// <summary>Require proof for sites in scope.</summary>
    Require,
    /// <summary>Keep original source for sites in scope.</summary>
    Off
}

/// <summary>Declares a precompilation policy on an assembly, type, or method.</summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct |
    AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class SqlPrecompileAttribute : Attribute
{
    /// <summary>Declares the policy to use for this scope.</summary>
    public SqlPrecompileAttribute(SqlPrecompilePolicy policy) => Policy = policy;

    /// <summary>The explicitly selected policy.</summary>
    public SqlPrecompilePolicy Policy { get; }
    /// <summary>The source author's reason for the selected policy.</summary>
    public string? Reason { get; init; }
    /// <summary>The requested profiles in declaration order.</summary>
    public string[]? ProfileNames
    {
        get => field?.ToArray();
        init => field = value?.ToArray();
    }
}
