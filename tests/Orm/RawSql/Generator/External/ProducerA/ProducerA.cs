using Korda.Orm.Execution;

namespace ExternalFixtures;

public static class ProducerA
{
    public static int Execute(OrmSession session, Arguments args) => session.Execute("SELECT @Id", args);

    public static int Read(OrmSession session, OnlyFromA args) => session.QuerySingle<int>("SELECT @Id", args);
}
