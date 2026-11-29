using System.Numerics;
// Capture semantics reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177),
// org.jooq.impl.{Val,AbstractParam} (Apache-2.0). Korda independently freezes closed values at capture
// and does not expose upstream's mutable parameter API. Types.Tests exercises both scalar and list ownership.
namespace Korda.Orm;

/// <summary>Snapshot policies for mutable typed SQL values.</summary>
public static class ValueSnapshots
{
    /// <summary>Creates an array copier that applies the declared element policy in input order.</summary>
    public static Func<TElement[], TElement[]> Array<TElement>(SqlType<TElement> elementType)
    {
        ArgumentNullException.ThrowIfNull(elementType);
        return source =>
        {
            ArgumentNullException.ThrowIfNull(source);
            var copy = new TElement[source.Length];
            for (int i = 0; i < source.Length; i++)
                copy[i] = ParameterCapture.Capture(elementType, source[i]).Value;
            return copy;
        };
    }

    internal static Func<T, T>? Default<T>()
    {
        var type = typeof(T);
        if (type == typeof(byte[]))
            return (Func<T, T>)(object)(Func<byte[], byte[]>)(static bytes => (byte[])bytes.Clone());

        if (type == typeof(string) ||
            type == typeof(sbyte) || type == typeof(sbyte?) ||
            type == typeof(byte) || type == typeof(byte?) ||
            type == typeof(ushort) || type == typeof(ushort?) ||
            type == typeof(uint) || type == typeof(uint?) ||
            type == typeof(SqlTupleId) || type == typeof(SqlTupleId?) ||
            type == typeof(BigInteger) || type == typeof(BigInteger?) ||
            type == typeof(short) || type == typeof(short?) ||
            type == typeof(int) || type == typeof(int?) ||
            type == typeof(long) || type == typeof(long?) ||
            type == typeof(ulong) || type == typeof(ulong?) ||
            type == typeof(bool) || type == typeof(bool?) ||
            type == typeof(float) || type == typeof(float?) ||
            type == typeof(double) || type == typeof(double?) ||
            type == typeof(decimal) || type == typeof(decimal?) ||
            type == typeof(Guid) || type == typeof(Guid?) ||
            type == typeof(DateOnly) || type == typeof(DateOnly?) ||
            type == typeof(TimeOnly) || type == typeof(TimeOnly?) ||
            type == typeof(DateTime) || type == typeof(DateTime?) ||
            type == typeof(DateTimeOffset) || type == typeof(DateTimeOffset?))
            return static value => value;
        return null;
    }
}
