namespace Korda.Orm;

// Closed recipes for the jOOQ 3.21.10 scalar nodes. References to a, b, c and d
// in these recipes name the frozen scalar projection, never caller-written SQL.
internal static class PortableScalarWriter
{
    internal static bool TryWrite(FunctionNode field, ISqlWriter writer)
    {
        if (PortableTextWriter.TryWrite(field, writer) || ServerTranslateWriter.TryWrite(field, writer)) return true;
        var family = writer.Profile.Family;
        if (family == DatabaseFamily.Sqlite && Sqlite(field, writer)) return true;
        if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb && MySql(field, writer)) return true;
        if (family == DatabaseFamily.PostgreSql && field.Function == FunctionId.SubstringIndex)
        {
            writer.Write("(WITH scalar_args(a,b,c) AS MATERIALIZED (SELECT ");
            WriteArgs(field, writer);
            writer.Write("), parts AS (SELECT a,b,c,STRING_TO_ARRAY(a,b) AS p FROM scalar_args) SELECT CASE " +
                "WHEN a IS NULL OR b IS NULL OR c IS NULL THEN NULL WHEN b='' OR c=0 THEN '' " +
                "WHEN ABS(CAST(c AS BIGINT))>=CARDINALITY(p) THEN a WHEN c>0 THEN ARRAY_TO_STRING(p[1:c],b) " +
                "ELSE ARRAY_TO_STRING(p[CARDINALITY(p)+c+1:CARDINALITY(p)],b) END FROM parts)");
            return true;
        }
        return false;
    }

    private static bool Sqlite(FunctionNode field, ISqlWriter writer)
    {
        // Every finite binary64 with magnitude >= 2^52 is already integral.
        const string integral = "ABS(a)>=4503599627370496.0";
        var sql = field.Function switch
        {
            FunctionId.Pi => "3.141592653589793", FunctionId.E => "2.718281828459045",
            FunctionId.Tau => "6.283185307179586", FunctionId.Rand => "CAST(RANDOM() AS REAL)",
            FunctionId.Deg => "a*57.29577951308232", FunctionId.Rad => "a*0.017453292519943295",
            FunctionId.Sign => "SIGN(a)", FunctionId.Ascii => "COALESCE(UNICODE(SUBSTR(a,1,1)),0)",
            FunctionId.Ceil => $"CASE WHEN {integral} THEN a ELSE CAST(CAST(a AS INTEGER)+(a>CAST(a AS INTEGER)) AS REAL) END",
            FunctionId.Trunc when field.ResultType.Id.Value == "float64" && field.Arguments.Length == 1 =>
                $"CASE WHEN {integral} THEN a ELSE CAST(CAST(a AS INTEGER) AS REAL) END",
            FunctionId.Floor => $"CASE WHEN {integral} THEN a ELSE CAST(CAST(a AS INTEGER)-(a<CAST(a AS INTEGER)) AS REAL) END",
            FunctionId.Left => "SUBSTR(a,1,b)", FunctionId.Right => "SUBSTR(a,-b)",
            FunctionId.Repeat => "REPLACE(HEX(ZEROBLOB(b)),'00',a)",
            FunctionId.Space => "SUBSTR(REPLACE(HEX(ZEROBLOB(MAX(a,1))),'00',' '),1,MAX(a,1))",
            FunctionId.Lpad => "SUBSTR(REPLACE(HEX(ZEROBLOB(b)),'00'," + (field.Arguments.Length == 2 ? "' '" : "c") + "),1,b-LENGTH(a))||a",
            FunctionId.Rpad => "a||SUBSTR(REPLACE(HEX(ZEROBLOB(b)),'00'," + (field.Arguments.Length == 2 ? "' '" : "c") + "),1,b-LENGTH(a))",
            FunctionId.ToHex => "PRINTF('%X',a)",
            FunctionId.WidthBucket => "CASE WHEN a<b THEN 0 WHEN a>=c THEN d+1 ELSE CAST((a-b)*d/(c-b) AS INTEGER)+1 END",
            _ => null
        };
        if (sql is null) return false;
        if (field.Arguments.IsEmpty) writer.Write(sql);
        else WithArgs(field, writer, sql, "AS MATERIALIZED");
        return true;
    }

    private static bool MySql(FunctionNode field, ISqlWriter writer)
    {
        // The pinned source expresses inverse hyperbolics with logarithms and
        // hyperbolics with exponentials. Repeated operands must keep a single evaluation.
        string? formula = field.Function switch
        {
            FunctionId.Asinh => "LN(a+SQRT(a*a+1.0))", FunctionId.Acosh => "LN(a+SQRT(a*a-1.0))",
            FunctionId.Atanh => "LN((1.0+a)/(1.0-a))/2.0", FunctionId.Acoth => "LN((a+1.0)/(a-1.0))/2.0",
            FunctionId.Cosh => "(EXP(2.0*a)+1.0)/(2.0*EXP(a))", FunctionId.Sinh => "(EXP(2.0*a)-1.0)/(2.0*EXP(a))",
            FunctionId.Tanh => "(EXP(2.0*a)-1.0)/(EXP(2.0*a)+1.0)", FunctionId.Coth => "(EXP(2.0*a)+1.0)/(EXP(2.0*a)-1.0)",
            FunctionId.SplitPart => "SUBSTRING(SUBSTRING_INDEX(a,b,c),CASE c WHEN 1 THEN 1 ELSE CHAR_LENGTH(SUBSTRING_INDEX(a,b,c-1))+CHAR_LENGTH(b)+1 END)",
            FunctionId.BinaryLtrim or FunctionId.BinaryRtrim or FunctionId.BinaryTrim => BinaryTrim(field.Function, writer.Profile.Family),
            FunctionId.EpochLarge => "TIMESTAMPDIFF(SECOND,DATE '1970-01-01',a)",
            FunctionId.Epoch => "CASE WHEN TIMESTAMPDIFF(SECOND,DATE '1970-01-01',a) BETWEEN -2147483648 AND 2147483647 " +
                "THEN TIMESTAMPDIFF(SECOND,DATE '1970-01-01',a) ELSE ABS(CAST('-9223372036854775808' AS SIGNED)) END",
            FunctionId.Cbrt => "POWER(a,1e0/3e0)", FunctionId.ToHex => "HEX(CAST(a AS SIGNED))",
            FunctionId.WidthBucket => "CAST(CASE WHEN a<b THEN 0 WHEN a>=c THEN d+1 ELSE FLOOR((a-b)*d/(c-b))+1 END AS SIGNED)",
            FunctionId.BitSet => field.Arguments.Length == 2 ? Signed("(a | (1 << b))") :
                "CASE c WHEN 1 THEN " + Signed("(a | (1 << b))") + " WHEN 0 THEN " + Signed("(a & ~(1 << b))") + " END",
            FunctionId.BinToUuid when writer.Profile.Family == DatabaseFamily.MariaDb =>
                "CAST(CASE WHEN OCTET_LENGTH(a)=16 THEN CAST(a AS UUID) END AS CHAR(36))",
            _ => null
        };
        if (formula is null) return false;
        if (writer.Profile.Family == DatabaseFamily.MariaDb && field.Arguments.Any(ReferencesRelation))
        {
            // MariaDB cannot correlate a materialized derived input. Pure fields
            // can be repeated in place; other evaluation policies fail before dispatch.
            if (field.Arguments.Any(arg => !SqlSemanticBuilder.Effects(arg).CanDuplicate))
                throw ExpansionSelect.Unsupported(writer.Profile, "scalar.correlated-repeat-unsafe");
            WriteInline(field, writer, formula);
        }
        else WithArgs(field, writer, formula, "AS", preventMerge: true);
        return true;

        static string Signed(string bits) => "(CAST((" + bits + " & 4294967295) AS SIGNED) - CASE WHEN (" +
            bits + " & 2147483648)<>0 THEN 4294967296 ELSE 0 END)";
    }

    private static string BinaryTrim(FunctionId id, DatabaseFamily family)
    {
        // A byte set becomes alternatives of fixed-width hexadecimal pairs.
        // Anchoring at a byte-aligned end keeps matching independent of text encoding.
        string separator = family == DatabaseFamily.MySql ? "'$1|'" : "CHAR(92,49,124)";
        string bytes = $"REGEXP_REPLACE(CONVERT(HEX(b) USING utf8mb4),'(..)(?=..)',{separator})";
        string leading = $"'^(?:',{bytes},')+'", trailing = $"'(?:',{bytes},')+$'";
        string pattern = id == FunctionId.BinaryLtrim ? leading : id == FunctionId.BinaryRtrim ? trailing : leading + ",'|'," + trailing;
        return "CASE WHEN OCTET_LENGTH(b)=0 THEN a ELSE UNHEX(REGEXP_REPLACE(CONVERT(HEX(a) USING utf8mb4),CONCAT(" + pattern + "),'')) END";
    }

    internal static bool ReferencesRelation(SqlNode node) => node is ColumnNode or SqlFragmentNode or QueryNode ||
        QueryExpressions.Children(node).Any(ReferencesRelation);

    internal static void WithArgs(FunctionNode field, ISqlWriter writer, string formula, string materialization, bool preventMerge = false)
    {
        var names = "abcd"[..field.Arguments.Length];
        writer.Write("(WITH scalar_args(" + string.Join(",", names.AsEnumerable()) + ") " + materialization + " (SELECT ");
        WriteArgs(field, writer);
        if (preventMerge) writer.Write(" LIMIT 1");
        writer.Write(") SELECT CASE WHEN " + string.Join(" OR ", names.Select(c => c + " IS NULL")) +
            " THEN NULL ELSE " + formula + " END FROM scalar_args)");
    }

    private static void WriteInline(FunctionNode field, ISqlWriter writer, string formula)
    {
        var names = "abcd"[..field.Arguments.Length];
        string expression = "(CASE WHEN " + string.Join(" OR ", names.Select(c => c + " IS NULL")) + " THEN NULL ELSE " + formula + " END)";
        int start = 0;
        for (int i = 0; i < expression.Length; i++)
        {
            char c = expression[i];
            if (c < 'a' || c > 'd' || i>0 && char.IsAsciiLetterOrDigit(expression[i-1]) ||
                i+1<expression.Length && char.IsAsciiLetterOrDigit(expression[i+1])) continue;
            writer.Write(expression[start..i]);
            writer.Write("("); ScalarFunctionWriter.WriteArgument(field, writer, c-'a'); writer.Write(")");
            start = i + 1;
        }
        writer.Write(expression[start..]);
    }

    private static void WriteArgs(FunctionNode field, ISqlWriter writer)
    {
        for (int i = 0; i < field.Arguments.Length; i++)
        {
            if (i > 0) writer.Write(", ");
            var argument = field.Arguments[i];
            // MySQL derives a bare parameter's CTE column from the connection charset.
            // Invalid UTF-8 bytes can disappear before HEX inspects the value.
            bool binary = writer.Profile.Family == DatabaseFamily.MySql &&
                SqlSemanticBuilder.RelationalFieldType(argument)?.Id.Value == "binary";
            if (binary) writer.Write("CAST(");
            ScalarFunctionWriter.WriteArgument(field, writer, i);
            if (binary) writer.Write(" AS BINARY)");
        }
    }
}
