namespace Korda.Orm;

// Closed recipes for the jOOQ 3.21.10 scalar nodes. References to a, b, c and d
// in these recipes name the frozen scalar projection, never caller-written SQL.
internal static class PortableScalarWriter
{
    internal static bool TryWrite(FunctionNode field, ISqlWriter writer)
    {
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
            FunctionId.Sign => "SIGN(a)",
            FunctionId.Ceil => $"CASE WHEN {integral} THEN a ELSE CAST(CAST(a AS INTEGER)+(a>CAST(a AS INTEGER)) AS REAL) END",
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
            FunctionId.Cbrt => "POWER(a,1e0/3e0)", FunctionId.ToHex => "HEX(CAST(a AS SIGNED))",
            FunctionId.WidthBucket => "CASE WHEN a<b THEN 0 WHEN a>=c THEN d+1 ELSE FLOOR((a-b)*d/(c-b))+1 END",
            FunctionId.BitSet => field.Arguments.Length == 2 ? Signed("(a | (1 << b))") :
                "CASE c WHEN 1 THEN " + Signed("(a | (1 << b))") + " WHEN 0 THEN " + Signed("(a & ~(1 << b))") + " END",
            FunctionId.BinToUuid when writer.Profile.Family == DatabaseFamily.MariaDb =>
                "CASE WHEN OCTET_LENGTH(a)=16 THEN CAST(a AS UUID) END",
            _ => null
        };
        if (formula is null) return false;
        if (writer.Profile.Family == DatabaseFamily.MariaDb && field.Arguments.Any(HasRelation))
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

    private static bool HasRelation(SqlNode node) => node is ColumnNode or SqlFragmentNode or QueryNode ||
        QueryExpressions.Children(node).Any(HasRelation);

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
            if (c < 'a' || c > 'd') continue;
            writer.Write(expression[start..i]);
            writer.Write("("); writer.Visit(field.Arguments[c-'a'], 0); writer.Write(")");
            start = i + 1;
        }
        writer.Write(expression[start..]);
    }

    private static void WriteArgs(FunctionNode field, ISqlWriter writer)
    {
        for (int i = 0; i < field.Arguments.Length; i++)
        {
            if (i > 0) writer.Write(", ");
            writer.Visit(field.Arguments[i], 0);
        }
    }
}
