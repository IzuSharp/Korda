using System.Numerics;
using System.Text;

namespace Korda.Orm;

internal static class MySqlJsonNumericRadixLimit
{
    // The first integer PostgreSQL NUMERIC cannot store is 10^131072.
    // Compare floor(input / 2^131072) with 5^131072. At equality the
    // discarded low bits can only increase the input.
    internal static readonly string BelowLimit = BuildComparison();

    private static string BuildComparison()
    {
        // Repeated squaring starting with this 595-byte coefficient avoids
        // sending a 50 KiB constant in every prepared statement.
        byte[] seed = BigInteger.Pow(5, 2048).ToByteArray(isUnsigned: true, isBigEndian: true);
        int limbs = (seed.Length + 11) / 12 + 2;
        byte[] padded = new byte[12 * limbs];
        seed.CopyTo(padded, padded.Length - seed.Length);
        string start = $"(({limbs}-k)*24+1)";
        string Half(string offset) => $"CAST(CONV(SUBSTR(s,{offset},12),16,10) AS DECIMAL(65))";
        var sql = new StringBuilder("(WITH p0 AS (SELECT k-1 i,CAST('79228162514264337593543950336' AS DECIMAL(65)) b,");
        sql.Append(Half(start)).Append("*281474976710656+").Append(Half(start + "+12"));
        sql.Append(" n FROM (SELECT HEX(FROM_BASE64('").Append(Convert.ToBase64String(padded)).Append("')) s) z JOIN ");
        sql.Append($"JSON_TABLE(CONCAT('[',REPEAT('0,',{limbs-1}),'0]'),'$[*]' COLUMNS(k FOR ORDINALITY)) r ON TRUE)");

        // i is the little-endian limb index, b is 2^96 and n is an exact
        // coefficient. Each symmetric product fits DECIMAL(65) even after
        // accumulating all terms at one index. Two leading zero limbs leave
        // room for carries from the two preceding coefficients.
        for (int level = 1; level <= 6; level++)
        {
            string previous = "p" + (level - 1);
            sql.Append($",s{level} AS (SELECT a.i+d.i i,MAX(a.b) b,SUM(a.n*d.n*IF(a.i=d.i,1,2)) n ");
            sql.Append($"FROM {previous} a JOIN {previous} d ON a.i<=d.i GROUP BY 1)");
            sql.Append($",u{level} AS (SELECT i,b,MOD(n,b)+IFNULL(LAG((MOD(n,b*b)-MOD(n,b))/b) OVER o,0)");
            sql.Append($"+IFNULL(LAG(n DIV (b*b),2) OVER o,0) n FROM s{level} WINDOW o AS(ORDER BY i))");
            // For these six fixed squares, every merged digit is at most 2*b-2
            // (checked exactly by the radix fixture). At most one carry enters
            // a digit. A digit equal to b-1 propagates it. The last preceding
            // non-propagating digit records its carry in the low bit.
            sql.Append($",p{level} AS (SELECT i,b,CAST(MOD(n+MOD(IFNULL(MAX(IF(n=b-1,NULL,2*i+(n>=b))) OVER o,0),2),b) ");
            sql.Append($"AS DECIMAL(65)) n FROM u{level} WINDOW o AS(ORDER BY i ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING))");
        }

        // CONV reads a 48-bit group exactly in all three radices. In octal
        // the cutoff lies two bits into a digit, so read one extra digit.
        const string skip = "(z+i*w)";
        const string count = "(w+(radix=8))";
        const string word = "CAST(CONV(SUBSTR(digit_bytes,GREATEST(1,width-" + skip + "-" + count + "+1),LEAST(" +
            count + ",width-" + skip + ")),radix,10) AS UNSIGNED)";
        const string digit = "IF(width<=" + skip + ",0,(" + word + ">>IF(radix=8,2,0))&281474976710655)";
        sql.Append(",limbs96 AS (SELECT s.i*2+h i,IF(h=0,MOD(s.n,281474976710656),s.n DIV 281474976710656) n ");
        sql.Append("FROM p6 s CROSS JOIN (SELECT 0 h UNION ALL SELECT 1) halves) ");
        sql.Append("SELECT SIGN(CAST(" + digit + " AS DECIMAL(65))-n) cmp FROM limbs96 ORDER BY (cmp=0),i DESC LIMIT 1)<0");
        return sql.ToString();
    }
}
