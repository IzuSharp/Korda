using Korda.Orm.Execution;

namespace RawFixture;

public static class Queries
{
#if ERASED
    public static int Erased(OrmSession session, object value) => session.Execute("SELECT @value", value);
#elif NESTED
    public static int Nested(OrmSession session) => session.Execute("SELECT @nested", new { nested = new { value = 4 } });
#endif
    public static int Repeat(OrmSession session, int age)
        => session.QuerySingle<int>("SELECT @age + @age", new { age });
}
