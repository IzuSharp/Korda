namespace Korda.Orm;

// Grade-school base-ten multiplication keeps the unscaled coefficient exact. Folding
// in DOUBLE or a fixed SQL decimal scale can lose a small factor before a later factor
// restores a representable result. SQLite has no native arbitrary-precision NUMERIC.
internal static class DecimalProductFold
{
    internal static void Write(ProductFold fold, ISqlWriter w, string? groups = null, string? groupId = null, string prefix = "k_",
        MariaProductFrames.Frame? frame = null)
    {
        bool lite = w.Profile.Family == DatabaseFamily.Sqlite;
        bool maria = w.Profile.Family == DatabaseFamily.MariaDb;
        string Cat(string a, string b) => lite ? $"({a} || {b})" : $"CONCAT({a},{b})";
        string Int(string number) => $"CAST({number} AS {(lite ? "INTEGER" : "SIGNED")})";
        string Str(string number) => $"CAST({number} AS {(lite ? "TEXT" : "CHAR")})";
        string TrimLeading(string x) => lite ? $"ltrim({x},'0')" : $"TRIM(LEADING '0' FROM {x})";
        string TrimTrailing(string x) => lite ? $"rtrim({x},'0')" : $"TRIM(TRAILING '0' FROM {x})";
        string nines = lite ? "abs(-9223372036854775808)" : "(SELECT err FROM (SELECT 1 err UNION ALL SELECT 2) k_error)";
        void Sql(string text) => w.Write(text.Replace("k_", prefix, StringComparison.Ordinal));
        string Q(string value) => w.Quote(new SqlName([value]));
        if (groups is null)
        {
            Sql("(WITH RECURSIVE k_payload(h,p) AS (SELECT 1,");
            w.Visit(fold.Factors, 0);
        }
        else
        {
            Sql("k_payload(h,p) AS (SELECT ");
            w.Write(Q(groupId!) + "," + (frame is null ? w.Quote(fold.Factors.Name) : "NULL") + " FROM " + Q(groups));
        }
        Sql("), ");
        if (lite)
        {
            Sql("k_raw(h,s,bad) AS (SELECT h,CAST(j.value AS TEXT),j.type NOT IN ('integer','text','null') " +
                "FROM k_payload LEFT JOIN json_each(p) j ON true WHERE j.type IS NOT NULL), ");
        }
        else if (frame is not null)
        {
            Sql("k_raw(h,s,bad) AS (SELECT ");
            w.Write("r." + Q(groupId!) + ",f." + Q(frame.Factor) + ",0 FROM " + Q(groups!) + " r JOIN " + Q(groups!) +
                " f ON f." + Q(frame.Partition) + "=r." + Q(frame.Partition) + " AND f." + Q(frame.Position) + " BETWEEN r." +
                Q(frame.Low) + " AND r." + Q(frame.High));
            Sql("), ");
        }
        else if (maria)
        {
            Sql("k_doc(h,n,j) AS (SELECT h,CAST(SUBSTRING_INDEX(p,':',1) AS UNSIGNED),SUBSTR(p,LOCATE(':',p)+1) FROM k_payload), " +
                "k_raw(h,s,bad) AS (SELECT h,NULLIF(LEFT(t.s,LENGTH(t.s)-1),'n'),RIGHT(t.s,1)<>'#' " +
                "FROM k_doc, JSON_TABLE(IF(JSON_VALID(j),j,'[]'),'$[*]' COLUMNS(s VARCHAR(128) PATH '$' ERROR ON ERROR)) t), ");
        }
        else
        {
            Sql("k_raw(h,s,bad) AS (SELECT h,t.s,0 FROM k_payload, " +
                "JSON_TABLE(COALESCE(p,JSON_ARRAY()),'$[*]' COLUMNS(s VARCHAR(128) PATH '$' ERROR ON ERROR)) t), ");
        }

        string pos = lite ? "instr(s,'e')" : "LOCATE('e',s)";
        string point = lite ? "instr(m,'.')" : "LOCATE('.',m)";
        Sql("k_signed(h,s,neg) AS (SELECT h,lower(CASE WHEN substr(s,1,1) IN ('-','+') THEN substr(s,2) ELSE s END), " +
            "CASE WHEN substr(s,1,1)='-' THEN 1 ELSE 0 END FROM k_raw WHERE s IS NOT NULL), " +
            $"k_exp(h,m,e,neg) AS (SELECT h,CASE WHEN {pos}=0 THEN s ELSE substr(s,1,{pos}-1) END, " +
            $"CASE WHEN {pos}=0 THEN 0 ELSE {Int($"substr(s,{pos}+1)")} END,neg FROM k_signed), " +
            $"k_digits(h,t,sc,neg) AS (SELECT h,{TrimLeading("replace(m,'.','')")},CASE WHEN {point}=0 THEN 0 ELSE length(m)-{point} END-e,neg FROM k_exp), " +
            "k_norm(h,v,sc,neg) AS (SELECT ");
        if (fold.Distinct) Sql("DISTINCT ");
        Sql($"h,CASE WHEN t='' THEN '0' ELSE {TrimTrailing("t")} END,CASE WHEN t='' THEN 0 ELSE sc-length(t)+length({TrimTrailing("t")}) END," +
            "CASE WHEN t='' THEN 0 ELSE neg END FROM k_digits), " +
            "k_stats(h,n,z,sc,neg) AS (SELECT p.h,COUNT(v),MAX(CASE WHEN v='0' THEN 1 ELSE 0 END),SUM(sc),SUM(neg)%2 FROM k_payload p LEFT JOIN k_norm n ON n.h=p.h GROUP BY p.h), " +
            "k_f(h,k,v) AS (SELECT h,ROW_NUMBER() OVER (PARTITION BY h ORDER BY length(v),v),v FROM k_norm WHERE v NOT IN ('0','1')), ");

        // A legal CLR decimal has at most 29 significant digits. After stripping
        // trailing decimal zeros, intermediate coefficients can still grow and later
        // cancel powers of ten (e.g. a large power of two followed by a power of five).
        // Use a large variable-width anchor on MySQL-family recursive work tables.
        string seed = lite ? "'1'" : "CAST('1' AS CHAR(65535))";
        string empty = lite ? "''" : "CAST('' AS CHAR(65535))";
        string done = "d>=length(a)+length(v)-1";
        string term = "j<length(a) AND j<=d";
        string high = Cat($"CASE WHEN c=0 THEN '' ELSE {Str("c")} END","o");
        string digit = Cat(Str("(t+c)%10"),"o");
        string ax = Int("substr(a,length(a)-j,1)"), bx = Int("substr(v,length(v)-d+j,1)");
        string carry = lite ? "((t+c)/10)" : "((t+c) DIV 10)";
        Sql($"k_mul(h,k,a,o,d,j,t,c) AS (SELECT h,1,{seed},{empty},0,0,0,0 FROM k_stats WHERE n>0 AND z=0 UNION ALL SELECT k_mul.h," +
            $"CASE WHEN {done} THEN k_mul.k+1 ELSE k_mul.k END,CASE WHEN {done} THEN {high} ELSE a END," +
            $"CASE WHEN {done} THEN '' WHEN {term} THEN o ELSE {digit} END," +
            $"CASE WHEN {done} THEN 0 WHEN {term} THEN d ELSE d+1 END," +
            $"CASE WHEN {done} THEN 0 WHEN {term} THEN j+1 ELSE 0 END," +
            $"CASE WHEN {done} THEN 0 WHEN {term} THEN t+CASE WHEN d-j<length(v) THEN {ax}*{bx} ELSE 0 END ELSE 0 END," +
            $"CASE WHEN {done} THEN 0 WHEN {term} THEN c ELSE {carry} END " +
            "FROM k_mul JOIN k_f ON k_f.h=k_mul.h AND k_f.k=k_mul.k), " +
            "k_final(h,a,sc,neg) AS (SELECT s.h,a,sc,neg FROM k_mul JOIN k_stats s ON s.h=k_mul.h WHERE k=(SELECT COUNT(*)+1 FROM k_f WHERE h=s.h)), " +
            $"k_val(h,a,sc,neg) AS (SELECT h,{TrimTrailing("a")},sc-length(a)+length({TrimTrailing("a")}),neg FROM k_final) ");

        string zeros(string count) => lite ? $"substr(hex(zeroblob(({count}+1)/2)),1,{count})" : $"REPEAT('0',{count})";
        string rendered = Cat("CASE WHEN neg=1 THEN '-' ELSE '' END",
            $"CASE WHEN sc<=0 THEN {Cat("a",zeros("-sc"))} WHEN sc>=length(a) THEN " +
            $"{Cat(Cat("'0.'",zeros("sc-length(a)")),"a")} ELSE " +
            $"{Cat(Cat("substr(a,1,length(a)-sc)","'.'"),"substr(a,length(a)-sc+1)")} END");
        string asResult = lite ? rendered : $"CAST({rendered} AS DECIMAL(65,28))";
        if (groups is not null) Sql(", k_result(h,v) AS (");
        Sql(groups is null ? "SELECT CASE " : "SELECT s.h, CASE ");
        if (maria && frame is null)
            Sql($"WHEN (SELECT NOT JSON_VALID(j) OR n<>(SELECT COUNT(*) FROM k_raw WHERE h=s.h) FROM k_doc WHERE h=s.h) THEN {nines} ");
        string zero = lite ? "'0'" : "CAST(0 AS DECIMAL(65,28))";
        string min = lite ? "min(sc,0)" : "LEAST(sc,0)";
        Sql($"WHEN EXISTS (SELECT 1 FROM k_raw WHERE h=s.h AND bad) THEN {nines} WHEN n=0 THEN NULL WHEN z=1 THEN {zero} " +
            // MariaDB may stop a recursive CTE at max_recursive_iterations with a warning.
            $"WHEN NOT EXISTS (SELECT 1 FROM k_final WHERE h=s.h) THEN {nines} " +
            $"WHEN EXISTS (SELECT 1 FROM k_val WHERE h=s.h AND (sc>28 OR length(a)-{min}>29 OR " +
            $"(length(a)-{min}=29 AND {Cat("a",zeros($"-{min}"))}>'79228162514264337593543950335'))) THEN {nines} " +
            $"ELSE (SELECT {asResult} FROM k_val WHERE h=s.h) END FROM k_stats s)");
    }
}
