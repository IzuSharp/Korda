namespace Korda.Orm.Execution;

/// <summary>Generates a static mapping for a row type.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class DbRowAttribute : Attribute { }

/// <summary>Selects the constructor used to materialize a row.</summary>
[AttributeUsage(AttributeTargets.Constructor, Inherited = false)]
public sealed class DbConstructorAttribute : Attribute { }

/// <summary>Selects a column alias and an optional explicit read conversion.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false)]
public sealed class DbColumnAttribute(string? alias = null) : Attribute
{
    /// <summary>The exact projected alias, or null to use the member name.</summary>
    public string? Alias { get; } = alias;
    /// <summary>The registered conversion for this member.</summary>
    public string? ConversionId { get; set; }
}

/// <summary>Excludes a member from generated mapping.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false)]
public sealed class DbIgnoreAttribute : Attribute { }

/// <summary>Requests a static mapping for a known closed row type.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class DbCompileRowAttribute(Type rowType) : Attribute
{
    /// <summary>The row type to register.</summary>
    public Type RowType { get; } = rowType;
}

/// <summary>Identifies a compiled mapping exported by an assembly.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class CompiledRowAttribute(Type rowType, Type registrarType, string mappingIdentity) : Attribute
{
    /// <summary>The closed type produced by the mapping.</summary>
    public Type RowType { get; } = rowType;
    /// <summary>The statically callable registrar.</summary>
    public Type RegistrarType { get; } = registrarType;
    /// <summary>The canonical fingerprint of the mapping.</summary>
    public string MappingIdentity { get; } = mappingIdentity;
}

/// <summary>Describes the representation of a nested row or collection.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter, Inherited = false)]
public sealed class DbNestedAttribute(ResultMemberKind kind) : Attribute
{
    /// <summary>The expected logical result member kind.</summary>
    public ResultMemberKind Kind { get; } = kind;
}
