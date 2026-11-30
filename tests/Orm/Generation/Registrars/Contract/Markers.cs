namespace Korda.Orm.Execution;

// Contract fixture for consumers compiled before the Execution node is integrated.
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class CompiledRowAttribute(Type rowType, Type registrarType, string mappingIdentity) : Attribute
{
    public Type RowType { get; } = rowType;
    public Type RegistrarType { get; } = registrarType;
    public string MappingIdentity { get; } = mappingIdentity;
}

[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class CompiledRawBindingsAttribute(Type registrarType, string inventoryIdentity) : Attribute
{
    public Type RegistrarType { get; } = registrarType;
    public string InventoryIdentity { get; } = inventoryIdentity;
}

public static class RegistrationEvidence
{
    public static int Row { get; set; }
    public static int Raw { get; set; }
}
