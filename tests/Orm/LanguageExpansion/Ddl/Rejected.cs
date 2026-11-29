using Korda.Orm;

internal static class Rejected
{
    internal static void Test()
    {
        DdlCommand incomplete = Sql.CreateIndex("index");
        _ = Sql.DropSchema("s").RestartIdentity();
    }
}
