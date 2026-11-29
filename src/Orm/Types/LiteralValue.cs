using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace Korda.Orm;

internal static class LiteralValue
{
    // Contracts' closed literal union stores immutable data; no codec, driver or SQL text is involved.
    internal static TypedLiteral Create<T>(T value, SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        ParameterCapture.ValidateValue(type.Descriptor, value);
        // A custom/object carrier cannot acquire a literal grammar from the runtime value it holds.
        var carrier = System.Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        return value switch
        {
            null => new TypedLiteral.NullValue(),
            bool v when carrier == typeof(bool) => new TypedLiteral.BooleanValue(v),
            sbyte v when carrier == typeof(sbyte) && type.Descriptor.Id.Value == "int8" => new TypedLiteral.IntegerValue(v),
            byte v when carrier == typeof(byte) && type.Descriptor.Id.Value == "uint8" => new TypedLiteral.UnsignedValue(v),
            ushort v when carrier == typeof(ushort) && type.Descriptor.Id.Value == "uint16" => new TypedLiteral.UnsignedValue(v),
            uint v when carrier == typeof(uint) && type.Descriptor.Id.Value == "uint32" => new TypedLiteral.UnsignedValue(v),
            BigInteger v when carrier == typeof(BigInteger) && type.Descriptor.Id.Value == "decimal-integer" => new TypedLiteral.BigIntegerValue(v),
            short v when carrier == typeof(short) => new TypedLiteral.IntegerValue(v),
            int v when carrier == typeof(int) => new TypedLiteral.IntegerValue(v),
            long v when carrier == typeof(long) => new TypedLiteral.IntegerValue(v),
            ulong v when carrier == typeof(ulong) => new TypedLiteral.UnsignedValue(v),
            float v when carrier == typeof(float) => new TypedLiteral.FloatValue(v),
            double v when carrier == typeof(double) => new TypedLiteral.DoubleValue(v),
            decimal v when carrier == typeof(decimal) => new TypedLiteral.DecimalValue(v),
            string v when carrier == typeof(string) => new TypedLiteral.TextValue(v),
            DateOnly v when carrier == typeof(DateOnly) => new TypedLiteral.DateValue(v),
            TimeOnly v when carrier == typeof(TimeOnly) => new TypedLiteral.TimeValue(v),
            SqlTupleId v when carrier == typeof(SqlTupleId) && type.Descriptor.Id.Value == "postgresql.tid" =>
                new TypedLiteral.TupleIdValue(v),
            SqlOffsetTime v when carrier == typeof(SqlOffsetTime) && type.Descriptor.Id.Value == "timetz" =>
                new TypedLiteral.OffsetTimeValue(v),
            DateTime v when carrier == typeof(DateTime) => new TypedLiteral.TimestampValue(v),
            DateTimeOffset v when carrier == typeof(DateTimeOffset) => new TypedLiteral.InstantValue(v),
            TimeSpan v when carrier == typeof(TimeSpan) => new TypedLiteral.IntervalValue(v),
            Guid v when carrier == typeof(Guid) => new TypedLiteral.GuidValue(v),
            byte[] v when carrier == typeof(byte[]) => new TypedLiteral.BytesValue(ImmutableCollectionsMarshal.AsImmutableArray(v)),
            _ => throw new KordaOrmException("KORM-TYPE-005", "Literal", "The declared carrier has no structural literal encoding.")
        };
    }

    // BinaryWriter emits fixed-width arithmetic primitives in little-endian order.
    // Tags are independent of CLR type names; the containing node also encodes its SQL descriptor.
    internal static byte[] CanonicalBytes(TypedLiteral literal)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        switch (literal)
        {
            case TypedLiteral.NullValue:
                writer.Write((byte)0); break;
            case TypedLiteral.BooleanValue v:
                writer.Write((byte)1); writer.Write(v.Value); break;
            case TypedLiteral.IntegerValue v:
                writer.Write((byte)2); writer.Write(v.Value); break;
            case TypedLiteral.UnsignedValue v:
                writer.Write((byte)3); writer.Write(v.Value); break;
            case TypedLiteral.FloatValue v:
                writer.Write((byte)4); writer.Write(BitConverter.SingleToInt32Bits(v.Value)); break;
            case TypedLiteral.DoubleValue v:
                writer.Write((byte)5); writer.Write(BitConverter.DoubleToInt64Bits(v.Value)); break;
            case TypedLiteral.DecimalValue v:
                writer.Write((byte)6);
                Span<int> bits = stackalloc int[4];
                decimal.GetBits(v.Value, bits);
                foreach (int part in bits) writer.Write(part);
                break;
            case TypedLiteral.TextValue v:
                writer.Write((byte)7);
                var bytes = new UTF8Encoding(false, true).GetBytes(v.Value);
                writer.Write((uint)bytes.Length);
                writer.Write(bytes);
                break;
            case TypedLiteral.DateValue v:
                writer.Write((byte)8); writer.Write(v.Value.DayNumber); break;
            case TypedLiteral.TimeValue v:
                writer.Write((byte)9); writer.Write(v.Value.Ticks); break;
            case TypedLiteral.TimestampValue v:
                writer.Write((byte)10); writer.Write(v.Value.Ticks); writer.Write((byte)v.Value.Kind); break;
            case TypedLiteral.InstantValue v:
                writer.Write((byte)11); writer.Write(v.Value.UtcTicks); break;
            case TypedLiteral.IntervalValue v:
                writer.Write((byte)12); writer.Write(v.Value.Ticks); break;
            case TypedLiteral.GuidValue v:
                writer.Write((byte)13); writer.Write(v.Value.ToByteArray()); break;
            case TypedLiteral.BytesValue v:
                writer.Write((byte)14); writer.Write((uint)v.Value.Length); writer.Write(v.Value.AsSpan()); break;
            case TypedLiteral.OffsetTimeValue v:
                writer.Write((byte)15); writer.Write(v.Value.NanosecondsOfDay); writer.Write(v.Value.OffsetSeconds); break;
            case TypedLiteral.BigIntegerValue v:
                var integer = v.Value.ToByteArray(isUnsigned: false, isBigEndian: false);
                writer.Write((byte)16); writer.Write((uint)integer.Length); writer.Write(integer); break;
            case TypedLiteral.TupleIdValue v:
                writer.Write((byte)17); writer.Write(v.Value.BlockNumber); writer.Write(v.Value.OffsetNumber); break;
            default:
                throw new KordaOrmException("KORM-MODEL-001", "Literal", "Unknown structural literal.");
        }
        return stream.ToArray();
    }
}
