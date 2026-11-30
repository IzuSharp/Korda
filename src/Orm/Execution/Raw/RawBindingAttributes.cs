namespace Korda.Orm.Execution;

/// <summary>Identifies the static Raw parameter registrar exported by an assembly.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class CompiledRawBindingsAttribute(Type registrarType, string inventoryIdentity) : Attribute
{
    /// <summary>The type containing the public registration entry point.</summary>
    public Type RegistrarType { get; } = registrarType;
    /// <summary>The versioned digest of the exported binder inventory.</summary>
    public string InventoryIdentity { get; } = inventoryIdentity;
}
