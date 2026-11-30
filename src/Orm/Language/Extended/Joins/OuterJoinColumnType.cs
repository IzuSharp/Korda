namespace Korda.Orm;

internal static partial class SqlSemanticBuilder
{
    private static readonly HashSet<ClrTypeIdentity> KnownValueCarriers = new[]
    {
        typeof(bool), typeof(sbyte), typeof(byte), typeof(short), typeof(ushort), typeof(int), typeof(uint),
        typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(System.Numerics.BigInteger),
        typeof(Guid), typeof(DateOnly), typeof(TimeOnly), typeof(DateTime), typeof(DateTimeOffset), typeof(TimeSpan),
        typeof(SqlOffsetTime), typeof(SqlTupleId), typeof(JsonText), typeof(JsonbText)
    }.Select(ClrTypeIdentity.FromRuntime).ToHashSet();

    private static readonly HashSet<ClrTypeIdentity> KnownReferenceCarriers = new[]
    {
        typeof(string), typeof(SqlXml), typeof(SqlGeography), typeof(SqlGeometry), typeof(SqlDecfloat)
    }.Select(ClrTypeIdentity.FromRuntime).ToHashSet();

    private static readonly string SqlArrayPrefix = ClrTypeIdentity.FromRuntime(typeof(SqlArray<int>)).CanonicalName[
        ..^(ClrTypeIdentity.FromRuntime(typeof(int)).CanonicalName.Length - "clr1;".Length)];

    // The compiler can supply a metadata-only column. Built-in reference carriers retain their identity,
    // while value carriers acquire the same closed Nullable<T> identity as their runtime counterparts.
    internal static SqlTypeDescriptor OuterJoinColumn(SqlTypeDescriptor type)
    {
        if (type.Nullability == SqlNullability.Nullable) return type;
        var identity = type.ClrIdentity;
        bool valueType = type.RuntimeClrType?.IsValueType ?? IsValueCarrier(identity);
        if (valueType && !identity.CanonicalName.StartsWith(NullablePrefix, StringComparison.Ordinal))
            identity = new ClrTypeIdentity(NullablePrefix + identity.CanonicalName["clr1;".Length..]);
        return SqlTypeDescriptor.FromMetadata(type.Id, identity, SqlNullability.Nullable, type.Facets);
    }

    private static bool IsValueCarrier(ClrTypeIdentity identity)
    {
        var name = identity.CanonicalName;
        if (KnownValueCarriers.Contains(identity) || name.StartsWith(NullablePrefix, StringComparison.Ordinal) ||
            name.StartsWith(SqlArrayPrefix, StringComparison.Ordinal)) return true;
        if (KnownReferenceCarriers.Contains(identity) || name.StartsWith("clr1;S", StringComparison.Ordinal) ||
            name.StartsWith("clr1;A", StringComparison.Ordinal)) return false;
        throw UnsupportedType("TableAlias.OuterJoin.NullableCarrier");
    }
}
