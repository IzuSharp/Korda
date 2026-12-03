namespace Korda.Orm;

internal static class MySqlJsonNumberInput
{
    // A CAST of the whole document to MySQL binary JSON can reject an unrelated
    // 1e309 or round the selected number before JSON_VALUE applies its target.
    // Preserve source digits for raw numbers. JSON strings keep MySQL's own
    // coercion rules (an integer target can distinguish "1.5" from 1.5).
    internal static void Write(SqlNode document, string path, string literal, JsonNumberTarget target,
        MySqlJsonMemberChain? chain, ISqlWriter writer)
    {
        bool floating = target.Store == "DOUBLE";
        string selected = floating ? "j.t" : "CAST(k.n AS CHAR)";
        const string text = "JSON_UNQUOTE(f.v)";
        const string tagged = "JSON_TYPE(f.v)='STRING' AND LEFT(" + text + ",1)='~' AND RIGHT(" + text + ",1)<>'~'";
        writer.Write("(SELECT j.present, CASE WHEN j.tagged THEN JSON_QUOTE(" + selected + ") " +
            "WHEN JSON_TYPE(j.v)='STRING' THEN JSON_QUOTE(j.t) ELSE j.v END AS v FROM " +
            "(SELECT f.present,f.v," + tagged + " AS tagged, CASE WHEN " + tagged + " THEN SUBSTR(" + text + ",2) " +
            "WHEN RIGHT(" + text + ",1)='~' THEN LEFT(" + text + ",CHAR_LENGTH(" + text + ")-1) ELSE " + text + " END AS t ");
        if (chain is null)
        {
            MySqlJsonScalarText.StartTable(document, writer, true, MySqlJsonObjectInput.LiteralMember(path));
            writer.Write(", '$' COLUMNS(present INT EXISTS PATH " + literal + ", v JSON PATH " + literal +
                " NULL ON EMPTY NULL ON ERROR))");
        }
        else
        {
            writer.Write("FROM ");
            chain.WriteScalarInput(document, writer, keepNumberText: true);
        }
        writer.Write(" AS f) AS j");
        if (!floating) JsonNumberDigits.WriteRoundedDecimal(target, "", writer);
        writer.Write(")");
    }
}
