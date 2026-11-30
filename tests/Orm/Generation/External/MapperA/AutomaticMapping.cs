using Korda.Orm;
using Korda.Orm.Execution;
using ModelLibrary;

public static class AutomaticMapping
{
    public static Projection<ExternalRow> Project(IField field) => Sql.Project<ExternalRow>(field);
    public static CompiledMapping<ExternalRow> Get() => Mapping<ExternalRow>.Get();
}
