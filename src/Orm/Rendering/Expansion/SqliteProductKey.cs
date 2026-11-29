namespace Korda.Orm;

// SQLite transports an exact decimal as text. Its ordinary TEXT/numeric comparison
// orders storage classes and its REAL conversion loses digits. A signed, fixed-scale
// lexicographic key preserves the full CLR decimal ordering and SQL NULL.
internal sealed record SqliteProductKey(SqlNode Value) : SqlNode(NodeKind.Function)
{
    // A numeric literal containing more than fifteen digits can be parsed as REAL
    // before CAST or JSON sees it. Keep the declared decimal's invariant spelling.
    internal static void WriteValue(SqlNode value, ISqlWriter writer)
    {
        if (value is LiteralNode { Value: TypedLiteral.DecimalValue number })
            writer.Write("'" + number.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + "'");
        else writer.Visit(value,0);
    }

    internal static void Write(SqlNode value, ISqlWriter writer)
    {
        const string padding = "000000000000000000000000000000000000000000000000000000000000000";
        writer.Write("(WITH k_value(s) AS MATERIALIZED (SELECT lower(CAST(");
        WriteValue(value, writer);
        writer.Write(" AS TEXT))), " +
            "k_sign(v,neg) AS (SELECT ltrim(s,'+-'),substr(s,1,1)='-' FROM k_value), " +
            "k_base(b,e,neg) AS (SELECT CASE WHEN instr(v,'e')=0 THEN v ELSE substr(v,1,instr(v,'e')-1) END," +
            "CASE WHEN instr(v,'e')=0 THEN 0 ELSE CAST(substr(v,instr(v,'e')+1) AS INTEGER) END,neg FROM k_sign)," +
            "k_digits(d,z,neg) AS (SELECT replace(b,'.',''),28+e-CASE WHEN instr(b,'.')=0 THEN 0 ELSE length(b)-instr(b,'.') END,neg FROM k_base)," +
            $"k_magnitude(m,neg) AS (SELECT substr('{padding}'||CASE WHEN z>=0 THEN d||substr('{padding}',1,z) " +
            "ELSE substr(d,1,length(d)+z) END,-63),neg FROM k_digits) " +
            $"SELECT CASE WHEN m IS NULL THEN NULL WHEN NOT neg OR m='{padding}' THEN '1'||m ELSE '0'||printf('");
        writer.Write(string.Concat(Enumerable.Repeat("%09d",7)) + "'");
        for (int offset = 1; offset <= 55; offset += 9)
            writer.Write(",999999999-CAST(substr(m," + offset.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",9) AS INTEGER)");
        writer.Write(") END FROM k_magnitude) COLLATE BINARY");
    }
}
