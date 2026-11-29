using System.Globalization;
using System.Text;

namespace Korda.Orm;

// GROUP_CONCAT truncates on a session byte limit and only emits a warning.
// Compute a budget from the same non-NULL rows and separator before returning it.
internal static class CheckedGroupConcat
{
    internal static void WriteOrderKey(SqlNode expression,ISqlWriter writer)
    {
        // A bare integer literal or a rebound integer marker can be interpreted as
        // the position of a GROUP_CONCAT argument. Keep the declared scalar role.
        var key=SqlSemanticBuilder.Unalias(expression);
        bool constant=key is ParameterNode or LiteralNode;
        if (constant) writer.Write("CASE WHEN TRUE THEN ");
        writer.Visit(key,0);
        if (constant) writer.Write(" END");
    }

    internal static void Write(AggregateCallNode aggregate, ISqlWriter writer)
    {
        var value = aggregate.Arguments[0];
        bool binary = aggregate.Operation == AggregateId.BinaryListAgg;
        string? input = SqlSemanticBuilder.RelationalFieldType(value)?.Id.Value;
        if (input is not ("text" or "binary" or "int8" or "int16" or "int32" or "int64" or
            "uint8" or "uint16" or "uint32" or "uint64" or "decimal") || input == "binary" && !binary)
            throw ExpansionSelect.Unsupported(writer.Profile,"group-concat.value-encoding");
        SqlSemanticBuilder.RequireDuplicable(value, "group-concat.repeated-input", writer.Profile);
        byte[] delimiter = aggregate.Arguments switch
        {
            [_] => aggregate.Operation == AggregateId.GroupConcat ? [0x2c] : [],
            [_, LiteralNode { Value: TypedLiteral.BytesValue bytes }] when binary => bytes.Value.ToArray(),
            [_, LiteralNode { Value: TypedLiteral.TextValue text }] when !binary => new UTF8Encoding(false, true).GetBytes(text.Value),
            _ => throw ExpansionSelect.Unsupported(writer.Profile,"group-concat.nonliteral-separator")
        };
        string size = delimiter.Length.ToString(CultureInfo.InvariantCulture);
        const string limit = "LEAST(@@session.group_concat_max_len,@@session.max_allowed_packet)";

        void Value()
        {
            if (binary) writer.Write("CAST(");
            if (!binary && input != "text") writer.Write("CAST(");
            writer.Visit(value, 0);
            if (binary) writer.Write(" AS BINARY)");
            else if (input != "text") writer.Write(" AS CHAR CHARACTER SET utf8mb4)");
        }
        void Width() { writer.Write("OCTET_LENGTH("); Value(); writer.Write(")"); }
        void Count(bool distinct)
        {
            writer.Write(distinct ? "COUNT(DISTINCT " : "COUNT("); Value(); writer.Write(")");
        }
        void Separators()
        {
            writer.Write("+(GREATEST(1,"); Count(aggregate.Distinct); writer.Write(")-1)*" + size);
        }

        writer.Write("CASE WHEN ");
        if (!binary && input == "text" && delimiter.Length != 0)
        {
            // The literal separator's bytes are UTF-8. Other input encodings can
            // transcode that separator during aggregation and change its byte budget.
            writer.Write("MAX(CASE WHEN "); Value(); writer.Write(" IS NOT NULL AND CHARSET("); Value();
            writer.Write(delimiter.Any(b => b >= 128)
                ? ") NOT IN ('utf8mb4','utf8mb3') THEN 1 ELSE 0 END)=1 OR "
                : ") NOT IN ('utf8mb4','utf8mb3','ascii','latin1') THEN 1 ELSE 0 END)=1 OR ");
        }
        writer.Write("(SUM("); Width(); writer.Write(")"); Separators(); writer.Write(" > " + limit);
        if (aggregate.Distinct)
        {
            // A MySQL/MariaDB long string has at most 2^32-1 bytes. For each bit, count the DISTINCT values that set it.
            // With equal octet lengths per collation class the sum is exact. When
            // different-width spellings collate equal, their bitwise OR is an upper
            // bound for every native representative. Never expose an unproved result.
            writer.Write(" AND (");
            for (int bit = 0; bit < 32; bit++)
            {
                if (bit != 0) writer.Write("+");
                string mask = (1L << bit).ToString(CultureInfo.InvariantCulture);
                writer.Write(mask + "*COUNT(DISTINCT CASE WHEN ("); Width();
                writer.Write(" & " + mask + ")<>0 THEN "); Value(); writer.Write(" END)");
            }
            writer.Write(")"); Separators(); writer.Write(" > " + limit);
        }
        writer.Write(") THEN (SELECT 1 FROM (SELECT 1 UNION ALL SELECT 2) AS korda_concat_overflow) ELSE GROUP_CONCAT(");
        if (aggregate.Distinct) writer.Write("DISTINCT ");
        Value();
        for (int i=0; i<aggregate.WithinGroup.Length; i++)
        {
            var sort=aggregate.WithinGroup[i];
            writer.Write(i==0 ? " ORDER BY " : ", ");
            if (sort.Nulls != NullOrder.Unspecified)
            {
                SqlSemanticBuilder.RequireDuplicable(sort.Expression,"group-concat.repeated-order",writer.Profile);
                writer.Write("("); writer.Visit(sort.Expression,0);
                writer.Write(sort.Nulls==NullOrder.First ? " IS NULL) DESC, " : " IS NULL) ASC, ");
            }
            WriteOrderKey(sort.Expression,writer);
            writer.Write(sort.Direction.SqlSuffix());
        }
        writer.Write(" SEPARATOR X'" + Convert.ToHexString(delimiter) + "') END");
    }
}
