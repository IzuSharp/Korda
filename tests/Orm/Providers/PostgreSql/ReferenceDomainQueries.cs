using Korda.Orm;
using Korda.Orm.Execution;

namespace LedgerDomain;

public sealed record ReferenceTag(string Text);

internal static class ReferenceDomainQueries
{
    internal static ReferenceTag Required(Func<ReferenceTag> read, Func<ReferenceTag,ReferenceTag> snapshot, OrmSession session) =>
        Sql.Select(Sql.PostgresType<ReferenceTag>(PostgresTypeFamily.Domain, Sql.Name("pg_temp", "reference_tag"),
            "domain.base", snapshot).Value(read())).Single(session);

    internal static ReferenceTag? Optional(ReferenceTag? value, OrmSession session) =>
        Sql.Select(Sql.PostgresType<ReferenceTag?>(PostgresTypeFamily.Domain, Sql.Name("pg_temp", "reference_tag"),
            "domain.base", tag => tag, SqlNullability.Nullable).Value(value)).Single(session);
}
