namespace Korda.Orm;

// Rounds a serialized decimal directly to the selected IEEE-754 grid. A cast through
// a server DOUBLE rounds twice for binary32 and can erase sticky digits at a binary64 tie.
internal static class MySqlJsonQueryFloating
{
    internal static void Write(Action writeInput, bool single, ISqlWriter writer)
    {
        int bits = single ? 24 : 53;
        int minQuantum = single ? -149 : -1074;
        int maxQuantum = single ? 104 : 971;
        int minOrder = single ? -46 : -324;
        int maxOrder = single ? 38 : 308;
        long significandLimit = 1L << bits;

        writer.Write("(WITH RECURSIVE raw_input AS (SELECT 1 AS id,j.present,j.number_item,s.sig,s.more," +
            "s.dot_pos+s.exp10 AS k,s.neg FROM ");
        writeInput();
        writer.Write(" AS j");
        // The longest binary64 midpoint has fewer than 800 significant decimal digits.
        // One additional bit records nonzero digits beyond that window.
        JsonNumberDigits.Write("", 800, writer, "j.present=1 AND j.number_item=1", trackTrailingDigits: true);
        // MySQL can otherwise merge the two consumers of this JSON_TABLE and lose
        // the recursive join row. The path reader supplies at most one result row.
        writer.Write(" LIMIT 1),");
        // LOG2 only chooses an initial grid. Bias it down at an exact power of two;
        // an extra bit is removed below, before the exact midpoint comparison.
        string estimate = "FLOOR(LOG2(CAST(CONCAT(LEFT(sig,1),'.',SUBSTR(sig,2,15),'0') AS DOUBLE))+k*LOG2(10e0)-1e-9)";
        writer.Write(FormattableString.Invariant($"seed AS (SELECT id,1 AS m,CAST(GREATEST({minQuantum},LEAST({maxQuantum},{estimate}-{bits - 1})) AS SIGNED) AS q FROM raw_input WHERE sig<>'' AND k BETWEEN {minOrder} AND {maxOrder}),"));
        Coefficient(writer, "unit", "seed");
        writer.Write(",ratios AS (SELECT raw_input.*,unit.q,unit.todo AS u,CHAR_LENGTH(unit.todo)-1+LEAST(0,unit.q) AS uk " +
            "FROM raw_input JOIN unit USING(id) WHERE unit.rest=0)," +
            "nears AS (SELECT ratios.*,CAST(RPAD(sig,40+k-uk,'0') AS DECIMAL(65,0)) DIV " +
            "CAST(RPAD(u,40,'0') AS DECIMAL(65,0)) AS near FROM ratios),");
        // Forty significant decimal digits determine the nearest integer neighborhood
        // for either mantissa. Only the exact comparison below decides rounding.
        writer.Write(FormattableString.Invariant($"grids AS (SELECT nears.*,IF(q<{maxQuantum} AND near>={significandLimit},2,1) AS step FROM nears),"));
        writer.Write("bases AS (SELECT grids.*,near-MOD(near,step) AS base FROM grids)," +
            "midseed AS (SELECT id,2*base+step AS m,q-1 AS q FROM bases),");
        Coefficient(writer, "boundary", "midseed");
        writer.Write(",halves AS (SELECT bases.*,boundary.todo AS h,CHAR_LENGTH(boundary.todo)-1+LEAST(0,boundary.q) AS hk " +
            "FROM bases JOIN boundary USING(id) WHERE boundary.rest=0)," +
            "relation AS (SELECT halves.*,CASE WHEN k<>hk THEN SIGN(k-hk) " +
            "WHEN BINARY RPAD(sig,CHAR_LENGTH(h),'0')<>BINARY h THEN IF(BINARY RPAD(sig,CHAR_LENGTH(h),'0')>BINARY h,1,-1) " +
            "WHEN more=1 OR TRIM(TRAILING '0' FROM SUBSTR(sig,CHAR_LENGTH(h)+1))<>'' THEN 1 ELSE 0 END AS cmp FROM halves)," +
            "rounded AS (SELECT id,q,base+IF(cmp>0 OR (cmp=0 AND MOD(base DIV step,2)=1),step,0) AS n FROM relation) ");
        writer.Write(FormattableString.Invariant($"SELECT present,number_item,CASE WHEN sig='' THEN 0e0 WHEN sig<>'' AND k BETWEEN {minOrder} AND {maxOrder} AND n IS NULL THEN "));
        // MariaDB can truncate a recursive CTE at its configured limit with only a warning.
        // Fail the command on exhaustion, instead of returning the query's ON ERROR value.
        writer.Write("(SELECT v FROM (SELECT 1 AS v UNION ALL SELECT 2) AS exhausted WHERE raw_input.id=1) ");
        writer.Write(FormattableString.Invariant($"WHEN n IS NULL OR n=0 OR (q={maxQuantum} AND n>={significandLimit}) THEN NULL ELSE IF(neg,-1e0,1e0)*n*POW(2e0,q) END AS n FROM raw_input LEFT JOIN rounded USING(id))"));
    }

    // For m * 2^q compute its exact decimal coefficient. A negative q contributes
    // m * 5^(-q) with scale -q. Each pass multiplies 35-digit limbs by an integer
    // smaller than 2^49. Products and carries therefore fit DECIMAL(65,0).
    private static void Coefficient(ISqlWriter writer, string name, string source)
    {
        const string radix = "CAST(100000000000000000000000000000000000 AS DECIMAL(65,0))";
        const string stride = "LEAST(rest,IF(q<0,20,48))";
        const string factor = "CAST(POW(IF(q<0,5,2)," + stride + ") AS DECIMAL(20,0))";
        const string product = "(CAST(RIGHT(todo,35) AS DECIMAL(45,0))*" + factor + "+carry)";
        const string next = "MOD(" + product + "," + radix + ")";
        const string carry = "CAST((" + product + "-" + next + ")/" + radix + " AS DECIMAL(20,0))";
        writer.Write(name + "(id,q,rest,todo,packed,carry) AS (SELECT id,q,ABS(q),CAST(m AS CHAR(830))," +
            "CAST('' AS CHAR(830)),CAST(0 AS DECIMAL(20,0)) FROM " + source + " UNION ALL SELECT id,q," +
            "IF(todo='',rest-" + stride + ",rest)," +
            "IF(todo='',COALESCE(NULLIF(TRIM(LEADING '0' FROM CONCAT(carry,packed)),''),'0'),LEFT(todo,GREATEST(0,CHAR_LENGTH(todo)-35)))," +
            "IF(todo='','',CONCAT(LPAD(" + next + ",35,'0'),packed)),IF(todo='',0," + carry + ") FROM " + name + " WHERE rest>0)");
    }
}
