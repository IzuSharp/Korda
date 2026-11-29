using System.Globalization;

namespace Korda.Orm;

// Signed input/result widths follow the SQL descriptor. MySQL-family BIT_* accumulators
// use UInt64 and return a neutral element for an empty group. SQLite only has scalar bits.
internal static class BitAggregateSqlWriter
{
    internal static bool TryWrite(AggregateCallNode node, ISqlWriter writer, OverNode? window = null)
    {
        bool and = node.Operation is AggregateId.BitAndAgg or AggregateId.BitNandAgg;
        bool or = node.Operation is AggregateId.BitOrAgg or AggregateId.BitNorAgg;
        bool xor = node.Operation is AggregateId.BitXorAgg or AggregateId.BitXNorAgg;
        if (!and && !or && !xor) return false;
        if (writer.Profile.Family == DatabaseFamily.PostgreSql && window is null) return false;

        var value = node.Arguments[0];
        bool inverse = node.Operation is AggregateId.BitNandAgg or AggregateId.BitNorAgg or AggregateId.BitXNorAgg;
        void Tail()
        {
            AggregateSqlWriter.Filter(node, writer);
            if (window is not null) AggregateSqlWriter.Over(window.WindowName, window.InlineWindow, writer);
        }

        if (writer.Profile.Family == DatabaseFamily.PostgreSql)
        {
            if (inverse) writer.Write("(~");
            NativeBit();
            if (inverse) writer.Write(")");
            return true;
        }

        SqlSemanticBuilder.RequireDuplicable(value, "aggregate.bits.signed", writer.Profile);
        if (node.Filter is not null) SqlSemanticBuilder.RequireDuplicable(node.Filter, "aggregate.bits.signed", writer.Profile);
        AggregateSqlWriter.RequireRepeatableWindow(window, "aggregate.bits.signed", writer.Profile);
        var width = node.ResultType.Id.Value switch
        {
            "int16" => 16,
            "int32" => 32,
            "int64" => 64,
            _ => throw new KordaOrmException("KORM-DIALECT-001", "aggregate.bits.width",
                "This bit aggregate requires a declared signed integral width.") { Profile = writer.Profile }
        };
        writer.Write("(CASE WHEN count(");
        writer.Visit(value, 0); writer.Write(")"); Tail();
        writer.Write(" = 0 THEN NULL ELSE ");
        if (inverse) writer.Write("(-1 - ");
        if (writer.Profile.Family == DatabaseFamily.Sqlite)
        {
            writer.Write("(");
            for (int i = 0; i < width; i++)
            {
                if (i > 0) writer.Write(" | ");
                long mask = 1L << i;
                long signedBit = i == width - 1 && i != 63 ? -mask : mask;
                writer.Write("(CASE WHEN " + (and ? "min" : or ? "max" : "sum") + "((");
                writer.Visit(value, 0);
                writer.Write(" & " + mask.ToString(CultureInfo.InvariantCulture) + ") <> 0)");
                Tail();
                if (xor) writer.Write(" % 2");
                writer.Write(" <> 0 THEN " + signedBit.ToString(CultureInfo.InvariantCulture) + " ELSE 0 END)");
            }
            writer.Write(")");
        }
        else
        {
            writer.Write("CAST("); NativeBit(); writer.Write(" AS SIGNED)");
        }
        if (inverse) writer.Write(")");
        writer.Write(" END)");
        return true;

        void NativeBit()
        {
            writer.Write((and ? "bit_and" : or ? "bit_or" : "bit_xor") + "(");
            writer.Visit(value, 0); writer.Write(")"); Tail();
        }
    }
}
