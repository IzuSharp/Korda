namespace Korda.Orm;

internal static class PortableTextWriter
{
    internal static bool TryWrite(FunctionNode field, ISqlWriter writer)
    {
        if (writer.Profile.Family != DatabaseFamily.Sqlite) return false;
        if (field.Function is FunctionId.Reverse or FunctionId.Translate)
        {
            bool translate = field.Function == FunctionId.Translate;
            writer.Write("(WITH RECURSIVE inputs(k,v) AS MATERIALIZED (");
            for (int i = 0; i < field.Arguments.Length; i++)
            {
                if (i > 0) writer.Write(" UNION ALL ");
                writer.Write("SELECT " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", CAST(");
                writer.Visit(field.Arguments[i], 0); writer.Write(" AS BLOB)");
            }
            // SQLite LENGTH/SUBSTR on text stop at embedded NUL. Native text encoding
            // boundaries give one token for each SQL character, including U+0000.
            writer.Write("), tokens(k,v,i,n) AS (SELECT k,v,1,1 FROM inputs UNION ALL SELECT k,v,i+" + Width +
                ",n+1 FROM tokens WHERE i<=LENGTH(v)), chars(k,n,ch) AS MATERIALIZED (" +
                "SELECT k,n,SUBSTR(v,i," + Width + ") FROM tokens WHERE i<=LENGTH(v)) " +
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM inputs WHERE v IS NULL) THEN NULL ELSE ");
            if (translate)
                writer.Write("(SELECT COALESCE(GROUP_CONCAT(CAST(CASE WHEN idx IS NULL THEN ch ELSE " +
                    "COALESCE((SELECT t.ch FROM chars AS t WHERE t.k=2 AND t.n=idx),X'') END AS TEXT),'' ORDER BY n),'')" +
                    " FROM (SELECT s.n,s.ch,(SELECT MIN(f.n) FROM chars AS f WHERE f.k=1 AND f.ch=s.ch) AS idx FROM chars AS s WHERE s.k=0))");
            else writer.Write("(SELECT COALESCE(GROUP_CONCAT(CAST(ch AS TEXT),'' ORDER BY n DESC),'') FROM chars WHERE k=0)");
            writer.Write(" END)");
            return true;
        }
        if (field.Function is not (FunctionId.SplitPart or FunctionId.SubstringIndex)) return false;
        writer.Write("(WITH RECURSIVE args(s,d,n) AS MATERIALIZED (SELECT CAST(");
        writer.Visit(field.Arguments[0],0); writer.Write(" AS BLOB),CAST(");
        writer.Visit(field.Arguments[1],0); writer.Write(" AS BLOB),");
        writer.Visit(field.Arguments[2],0);
        writer.Write("), positions(v,i) AS (SELECT s,1 FROM args UNION ALL SELECT v,i+" + Width +
            " FROM positions WHERE i<=LENGTH(v)), matches(pos) AS MATERIALIZED (" +
            "SELECT i FROM positions,args WHERE LENGTH(d)>0 AND i<=LENGTH(v) AND SUBSTR(v,i,LENGTH(d))=d), " +
            "pieces(k,lo,hi) AS (SELECT 1,1,COALESCE((SELECT MIN(pos) FROM matches),0) " +
            "UNION ALL SELECT k+1,hi+LENGTH(d),COALESCE((SELECT MIN(pos) FROM matches WHERE pos>=hi+LENGTH(d)),0) " +
            "FROM pieces,args WHERE hi>0) " +
            "SELECT CASE WHEN s IS NULL OR d IS NULL OR n IS NULL THEN NULL ");
        if (field.Function == FunctionId.SubstringIndex)
            writer.Write("WHEN LENGTH(d)=0 OR n=0 THEN '' ELSE CAST(CASE WHEN n>0 THEN COALESCE(" +
                "(SELECT SUBSTR(s,1,hi-1) FROM pieces WHERE k=n AND hi>0),s) ELSE COALESCE(" +
                "(SELECT SUBSTR(s,lo) FROM pieces WHERE k=(SELECT MAX(k) FROM pieces)+n+1),s) END AS TEXT)");
        else
            writer.Write("WHEN n=0 THEN '' WHEN LENGTH(d)=0 THEN CASE WHEN n IN (1,-1) THEN CAST(s AS TEXT) ELSE '' END ELSE COALESCE((SELECT CAST(SUBSTR(s,lo,CASE hi WHEN 0 THEN LENGTH(s)+1 " +
                "ELSE hi END-lo) AS TEXT) FROM pieces WHERE k=CASE WHEN n>0 THEN n ELSE (SELECT MAX(k) FROM pieces)+n+1 END),'')");
        writer.Write(" END FROM args)");
        return true;
    }

    // CAST(TEXT AS BLOB) exposes the database's native encoding. A surrogate pair is
    // one SQL character in either UTF-16 encoding, exactly as a four-byte UTF-8 scalar is.
    private const string Width = "(CASE HEX(CAST(CHAR(65) AS BLOB)) " +
        "WHEN '4100' THEN CASE WHEN HEX(SUBSTR(v,i+1,1)) BETWEEN 'D8' AND 'DB' THEN 4 ELSE 2 END " +
        "WHEN '0041' THEN CASE WHEN HEX(SUBSTR(v,i,1)) BETWEEN 'D8' AND 'DB' THEN 4 ELSE 2 END ELSE " +
        "CASE WHEN HEX(SUBSTR(v,i,1))<'80' THEN 1 WHEN HEX(SUBSTR(v,i,1))<'E0' THEN 2 " +
        "WHEN HEX(SUBSTR(v,i,1))<'F0' THEN 3 ELSE 4 END END)";
}
