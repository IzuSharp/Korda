namespace Korda.Orm;

internal static partial class SqlSemanticBuilder
{
    private static readonly HashSet<ClrTypeIdentity> KnownValueCarriers = new[]
    {
        typeof(bool), typeof(sbyte), typeof(byte), typeof(short), typeof(ushort), typeof(int), typeof(uint),
        typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(System.Numerics.BigInteger),
        typeof(Guid), typeof(DateOnly), typeof(TimeOnly), typeof(DateTime), typeof(DateTimeOffset), typeof(TimeSpan),
        typeof(SqlOffsetTime)
    }.Select(ClrTypeIdentity.FromRuntime).ToHashSet();

    // The compiler can supply a metadata-only column. Built-in reference carriers retain their identity,
    // while value carriers acquire the same closed Nullable<T> identity as their runtime counterparts.
    internal static SqlTypeDescriptor OuterJoinColumn(SqlTypeDescriptor type)
    {
        if (type.Nullability == SqlNullability.Nullable) return type;
        var identity = type.ClrIdentity;
        bool valueType = type.RuntimeClrType?.IsValueType ?? (KnownValueCarriers.Contains(identity) ? true :
            identity == SqlTypes.Text.Descriptor.ClrIdentity || identity.CanonicalName.StartsWith("clr1;S", StringComparison.Ordinal)
                ? false : throw UnsupportedType("TableAlias.OuterJoin.NullableCarrier"));
        if (valueType && !identity.CanonicalName.StartsWith(NullablePrefix, StringComparison.Ordinal))
            identity = new ClrTypeIdentity(NullablePrefix + identity.CanonicalName["clr1;".Length..]);
        return SqlTypeDescriptor.FromMetadata(type.Id, identity, SqlNullability.Nullable, type.Facets);
    }
}
