using Korda.Orm;

internal static class Rejected
{
    internal static void Test()
    {
        DdlCommand incomplete = Sql.CreateIndex("index");
        _ = Sql.DropSchema("s").RestartIdentity();
        var table = Table.Define(new SqlName(["Book"]));
        _ = Sql.ForeignKey(table.Column("id", SqlTypes.Int64)).References(table, table.Column("name", SqlTypes.Text));
    }
}
