using Korda.Orm;
using Korda.Orm.Execution;

namespace PublicConsumer;

internal static class Fluent
{
    internal static bool MatchesProfile(OrmSession? session, SqlProfile candidate) =>
        OrmSession.MatchesCompiledProfile(session, candidate);

    internal static void Declare(SqlProfile profile, OrmSession session, CompiledMapping<Item> mapping)
    {
        var table = Table.Define(new SqlName(["catalog", "item"])).As("i");
        Field<long> id = table.Column("id", SqlTypes.Int64);
        Param<long> key = Sql.Param("key", SqlTypes.Int64);
        ParameterValues values = ParameterValues.Empty.With(key, 5L);
        Query<Item> select = Sql.Select(Sql.Project<Item>(id)).From(table).Where(id.Eq(key));
        BoundCommand<Item> bound = SqlRenderer.Render(select, profile).Bind(values);
        _ = bound.ToList(session, mapping);
        var mutation = Sql.Update(table).Set(id, 7L).Where(id.Ne(key));
        BoundMutation write = SqlRenderer.RenderAndBind(mutation, profile, values);
        ExecutionCommand entry = write.AsCommand();
        var returning = mutation.Returning(Sql.Project<Item>(id));
        BoundCommand<Item> result = SqlRenderer.RenderAndBind(returning, profile, values);
        _ = result.AsCommand(mapping: mapping);
    }
}
