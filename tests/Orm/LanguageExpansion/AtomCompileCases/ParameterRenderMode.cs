using Korda.Orm;

internal static class UnavailableParameterRenderMode
{
    internal static void Inspect()
    {
        var parameter = Sql.Param<int>("id");
        var field = Sql.Value(parameter);
        var predicate = field.Eq(Sql.One());
        _ = Sql.Inlined(field);
        _ = Sql.Inlined(predicate);
        _ = Sql.Inlined(Sql.Select(field).Where(predicate));
        parameter.SetInline(true);
        _ = field.WithInline(true);
        _ = parameter.GetValue();
    }
}
