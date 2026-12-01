using Korda.Orm;
using Korda.Orm.Execution;

internal static partial class Program
{
    private static void JsonOutcomeDefaults(OrmSession session)
    {
        var document = Sql.Value(Sql.Json("{\"bad\":\"text\"}"));
        var missing = Sql.JsonValue(document, "$.absent");
        var number = missing.Returning(SqlTypes.NullableInt32);
        Check(Sql.Select(number.DefaultOnEmpty(Sql.Value((int?)int.MinValue))).Single(session) == int.MinValue);
        Check(Sql.Select(number.DefaultOnEmpty(Sql.Value((int?)null))).Single(session) is null);
        var bad = Sql.JsonValue(document, "$.bad").Returning(SqlTypes.NullableInt32);
        Check(Sql.Select(bad.DefaultOnError(Sql.Value((int?)int.MaxValue))).Single(session) == int.MaxValue);
        var boolean = missing.Returning(SqlTypes.NullableBoolean);
        Check(Sql.Select(boolean.DefaultOnEmpty(Sql.Value((bool?)false))).Single(session) == false);
        Check(Sql.Select(boolean.DefaultOnEmpty(Sql.Value((bool?)null))).Single(session) is null);
        var text = missing.Returning(SqlTypes.NullableText);
        Check(Sql.Select(text.DefaultOnEmpty(Sql.Value("a'b", SqlTypes.NullableText))).Single(session) == "a'b");
        var json = Sql.Json("{\"answer\": 42}");
        Check(Sql.Select(missing.DefaultOnEmpty(Sql.Value((JsonText?)json))).Single(session)?.JsonData() == json.JsonData());
        var binary = Sql.JsonbValue(Sql.Value(Sql.Jsonb("{}")), "$.absent");
        Check(Sql.Select(binary.DefaultOnEmpty(Sql.Value((JsonbText?)Sql.Jsonb("[42]")))).Single(session)?.JsonData() == "[42]");
    }
}
