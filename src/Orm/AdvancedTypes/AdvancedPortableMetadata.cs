namespace Korda.Orm;

/// <summary>Version-one advanced type references shared by runtime declarations and metadata-only callers.</summary>
public sealed record AdvancedPortableMetadata
{
    /// <summary>The portable SQL and CLR identity. This descriptor has no runtime type.</summary>
    public SqlTypeDescriptor Type { get; }
    /// <summary>The exact portable element descriptor of a range or array.</summary>
    public SqlTypeDescriptor? Element { get; }
    /// <summary>Array rank. Scalar and range values have no array rank.</summary>
    public int? Rank { get; }
    /// <summary>The named user/store conversion, when one was declared.</summary>
    public string? ConversionId { get; }
    /// <summary>The named policy that snapshots values of the declared type.</summary>
    public string SnapshotPolicyId { get; }

    /// <summary>Copies only portable descriptor metadata, without executing a conversion or snapshot.</summary>
    public AdvancedPortableMetadata(SqlTypeDescriptor type, string snapshotPolicyId,
        string? conversionId = null, SqlTypeDescriptor? element = null, int? rank = null)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshotPolicyId);
        if (conversionId != null) ArgumentException.ThrowIfNullOrWhiteSpace(conversionId);
        if (type.Id.Value == "array" ? rank != 1 : rank != null)
            throw AdvancedTypeValidator.Outside("metadata.rank");
        if (type.Facets.ElementType != element?.Id || type.Id.Value == "array" && element == null)
            throw AdvancedTypeValidator.Invalid(type.Id.Value, "metadata.element");
        Type = Portable(type);
        Element = element == null ? null : Portable(element);
        Rank = rank;
        ConversionId = conversionId;
        SnapshotPolicyId = snapshotPolicyId;
    }

    /// <summary>Checks a range or array operand against the declared element, including carrier and facets.</summary>
    public void ValidateElement(SqlTypeDescriptor operand)
    {
        if (Element == null) throw AdvancedTypeValidator.Invalid(Type.Id.Value, "metadata.element");
        AdvancedTypeValidator.Element(Element, operand);
    }

    /// <summary>Validates and restores the explicitly closed runtime carrier for generated metadata.</summary>
    public SqlTypeDescriptor Restore<T>()
    {
        var runtime = new SqlTypeDescriptor(Type.Id, typeof(T), Type.Nullability, Type.Facets);
        if (runtime != Type) throw AdvancedTypeValidator.Invalid(Type.Id.Value, "metadata.carrier");
        return runtime;
    }

    private static SqlTypeDescriptor Portable(SqlTypeDescriptor descriptor) =>
        SqlTypeDescriptor.FromMetadata(descriptor.Id, descriptor.ClrIdentity, descriptor.Nullability, descriptor.Facets);
}
