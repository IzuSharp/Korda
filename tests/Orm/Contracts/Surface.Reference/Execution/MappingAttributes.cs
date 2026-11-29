using System.Collections.Immutable;
using System.Data;
using System.Data.Common;

namespace Korda.Orm.Execution;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct,
    AllowMultiple = false, Inherited = false)]
public sealed class DbRowAttribute : Attribute { }
[AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
public sealed class DbConstructorAttribute : Attribute { }
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field,
    AllowMultiple = false, Inherited = false)]
public sealed class DbColumnAttribute : Attribute
{
    public DbColumnAttribute(string? alias = null) => Alias = alias;
    public string? Alias { get; }
    public string? ConversionId { get; set; }
}
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field,
    AllowMultiple = false, Inherited = false)]
public sealed class DbIgnoreAttribute : Attribute { }
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class DbCompileRowAttribute : Attribute
{
    public DbCompileRowAttribute(Type rowType) => RowType = rowType;
    public Type RowType { get; }
}
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class CompiledRowAttribute : Attribute
{
    public CompiledRowAttribute(Type rowType, Type registrarType, string mappingIdentity)
        => (RowType, RegistrarType, MappingIdentity) = (rowType, registrarType, mappingIdentity);
    public Type RowType { get; }
    public Type RegistrarType { get; }
    public string MappingIdentity { get; }
}
