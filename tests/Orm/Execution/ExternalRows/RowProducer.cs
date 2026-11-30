using Korda.Orm;
using Korda.Orm.Execution;

public static class RowProducer
{
    public static CompiledMapping<Row<long, long>> Register()
    {
        RowMappings<long, long>.EnsureRegistered();
        return Mapping<Row<long, long>>.Get();
    }
}
