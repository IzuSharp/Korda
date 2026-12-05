using System.Text;

namespace Korda.Orm;

// The SQL walker uses character offsets. It consumes an entire quoted member
// before inspecting the next dot or bracket, including escape sequences.
internal static class MySqlMemberIndexTokens
{
    private const string Hex = "[0-9A-Fa-f]";
    private const string Escape = @"\\(?:[""\\/bfnrt]|u(?!0000)(?:[0-9A-Ca-cE-Fe-f]" + Hex + "{3}|[Dd][0-7]" +
        Hex + "{2}|[Dd][89ABab]" + Hex + @"{2}\\u[Dd][C-Fc-f]" + Hex + "{2}))";
    private const string Quoted = "\"" + @"(?:[^""\\\x00-\x1f]|" + Escape + ")*\"";
    private const string Name = @"(?:[A-Za-z_]|[^\x00-\x7f])(?:[A-Za-z_0-9]|[^\x00-\x7f])*";
    private const string ItemMethod = @"[ \t\n\r]*(?:[tT][yY][pP][eE]|[sS][iI][zZ][eE])[ \t\n\r]*\([ \t\n\r]*\)";
    private const string Index = "(?:0|[1-9][0-9]{0,8}|1[0-9]{9}|20[0-9]{8}|21[0-3][0-9]{7}|" +
        "214[0-6][0-9]{6}|2147[0-3][0-9]{5}|21474[0-7][0-9]{4}|214748[0-2][0-9]{3}|" +
        "2147483[0-5][0-9]{2}|21474836[0-3][0-9]|214748364[0-7])";
    private const string Space = @"[ \t\n\r]*";
    private const string Relative = "[Ll][Aa][Ss][Tt](?:" + Space + "-" + Space + Index + ")?";
    private const string Bound = "(?:" + Relative + "|[+-]?" + Space + Index + ")";
    private const string To = @"[ \t\n\r]+[Tt][Oo](?:[ \t\n\r]+|(?=[+-]))";
    private const string Term = Bound + "(?:" + To + Bound + ")?";
    private const string Selections = @"(?=[^\]]*(?:,|[Tt][Oo]))" + Term + "(?:" + Space + "," + Space + Term + ")*";
    private static readonly string Grammar = Pattern(@"\A[ \t\n\r]*(?:(?:[sS][tT][rR][iI][cC][tT]|[lL][aA][xX])[ \t\n\r]*)?" +
        @"\$(?:\.(?:" + Name + "|" + Quoted + "|" + ItemMethod + @")|\[(?:" + Index + "|" + Space + @"(?:\*|" + Relative + "|" + Selections + ")" + Space + @")\])*[ \t\n\r]*\z");
    private static readonly string QuotedLexeme = Pattern("\"" + @"(?:[^""\\]|\\.)*" + "\"");

    private static string Pattern(string regex) =>
        "CONVERT(0x" + Convert.ToHexString(Encoding.ASCII.GetBytes(regex)) + " USING utf8mb4)";

    internal static string Valid(string selector, bool mysql) => mysql ? "REGEXP_LIKE(" + selector + "," + Grammar + ",'c')" :
        "CONVERT(" + selector + " USING utf8mb4) COLLATE utf8mb4_bin REGEXP " + Grammar;

    internal static string Depth(string selector)
    {
        string outside = "REGEXP_REPLACE(" + selector + "," + QuotedLexeme + ",'')";
        return "1+LENGTH(" + outside + ")-LENGTH(REPLACE(REPLACE(" + outside + ",'.',''),'[',''))";
    }

    internal static void WriteDepth(SqlNode selector, ISqlWriter writer)
    {
        writer.Write("1+LENGTH(");
        Outside();
        writer.Write(")-LENGTH(REPLACE(REPLACE(");
        Outside();
        writer.Write(",'.',''),'[',''))");

        void Outside()
        {
            writer.Write("REGEXP_REPLACE(");
            MySqlStoredJsonPath.WritePath(selector, writer);
            writer.Write("," + QuotedLexeme + ",'')");
        }
    }

    internal static string Width(string tail) => "CASE WHEN LEFT(" + tail + ",1)='[' THEN LOCATE(']'," + tail +
        ") WHEN SUBSTRING(" + tail + ",2,1)=CHAR(34) THEN 1+CHAR_LENGTH(REGEXP_SUBSTR(SUBSTRING(" + tail + ",2)," +
        QuotedLexeme + ")) ELSE 1+CHAR_LENGTH(SUBSTRING_INDEX(REPLACE(SUBSTRING(" + tail + ",2),'[','.'),'.',1)) END";

    // Both engines implement last and last-N natively. Canonicalize the proven
    // relative token before handing it to JSON_EXTRACT, preserving ordinary indices.
    internal static string IndexToken(string argument) =>
        "CASE WHEN LOCATE('l',LOWER(" + argument + "))=0 THEN " + argument +
        " WHEN LOCATE('-'," + argument + ")=0 THEN 'last' ELSE CONCAT('last-',REGEXP_SUBSTR(" +
        argument + ",'[0-9]+')) END";

    internal static string NativeMemberPath(string arg) =>
        "CONCAT('$.',CASE WHEN LEFT(" + arg + ",1)=CHAR(34) THEN " + arg + " ELSE JSON_QUOTE(" + arg + ") END)";

    internal static string NameValue(string arg) => "CASE WHEN LEFT(" + arg + ",1)=CHAR(34) THEN JSON_UNQUOTE(" + arg + ") ELSE " + arg + " END";
}
