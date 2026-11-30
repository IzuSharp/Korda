using Korda.Orm.Execution;

namespace ExternalFixtures;

public static class ProducerA
{
    public static int Execute(OrmSession session, Arguments args) => session.Execute("SELECT @Id", args);
}
