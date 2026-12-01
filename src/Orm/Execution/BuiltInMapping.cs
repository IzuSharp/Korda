namespace Korda.Orm.Execution;

internal static class BuiltInMapping<T>
{
    internal static readonly CompiledMapping<T>? Instance;
    static BuiltInMapping()
    {
        if (typeof(T) == typeof(DynamicRecord))
            Instance = (CompiledMapping<T>)(object)new DynamicRecordCompiledMapping();
        else if (typeof(T).IsEnum || Nullable.GetUnderlyingType(typeof(T))?.IsEnum == true ||
                 typeof(T) == typeof(sbyte) || typeof(T) == typeof(sbyte?) ||
                 typeof(T) == typeof(byte) || typeof(T) == typeof(byte?) ||
                 typeof(T) == typeof(ushort) || typeof(T) == typeof(ushort?) ||
                 typeof(T) == typeof(uint) || typeof(T) == typeof(uint?) ||
                 typeof(T) == typeof(System.Numerics.BigInteger) || typeof(T) == typeof(System.Numerics.BigInteger?) ||
                 typeof(T) == typeof(System.Collections.Immutable.ImmutableDictionary<string,string?>) ||
                 typeof(T) == typeof(SqlXml) ||
                 typeof(T) == typeof(JsonText) || typeof(T) == typeof(JsonText?) ||
                 typeof(T) == typeof(JsonbText) || typeof(T) == typeof(JsonbText?) ||
                 typeof(T) == typeof(SqlInet) || typeof(T) == typeof(SqlInet?) ||
                 typeof(T) == typeof(System.Net.IPNetwork) || typeof(T) == typeof(System.Net.IPNetwork?) ||
                 typeof(T) == typeof(SqlTupleId) || typeof(T) == typeof(SqlTupleId?) ||
                 typeof(T) == typeof(SqlOffsetTime) || typeof(T) == typeof(SqlOffsetTime?) ||
                 typeof(T) == typeof(bool) || typeof(T) == typeof(bool?) ||
                 typeof(T) == typeof(short) || typeof(T) == typeof(short?) ||
                 typeof(T) == typeof(int) || typeof(T) == typeof(int?) ||
                 typeof(T) == typeof(long) || typeof(T) == typeof(long?) ||
                 typeof(T) == typeof(ulong) || typeof(T) == typeof(ulong?) ||
                 typeof(T) == typeof(float) || typeof(T) == typeof(float?) ||
                 typeof(T) == typeof(double) || typeof(T) == typeof(double?) ||
                 typeof(T) == typeof(decimal) || typeof(T) == typeof(decimal?) ||
                 typeof(T) == typeof(Guid) || typeof(T) == typeof(Guid?) ||
                 typeof(T) == typeof(DateOnly) || typeof(T) == typeof(DateOnly?) ||
                 typeof(T) == typeof(TimeOnly) || typeof(T) == typeof(TimeOnly?) ||
                 typeof(T) == typeof(TimeSpan) || typeof(T) == typeof(TimeSpan?) ||
                 typeof(T) == typeof(DateTime) || typeof(T) == typeof(DateTime?) ||
                 typeof(T) == typeof(DateTimeOffset) || typeof(T) == typeof(DateTimeOffset?) ||
                 typeof(T) == typeof(string) || typeof(T) == typeof(byte[]))
            Instance = new ScalarCompiledMapping<T>();
    }
}
