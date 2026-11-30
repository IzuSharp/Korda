using Korda.Orm;

internal static class MetadataCases
{
    internal static void Run(SqlProfile profile)
    {
        var number = SqlTypes.Int64.Descriptor;
        var value = Sql.Param("value", SqlTypes.Int64);
        var runtime = SqlRenderer.Render(Sql.Select(Sql.Value(value).As("n")), profile);
        var portable = new AdvancedPortableMetadata(number, "int64").Type;
        var query = (SelectNode)Sql.Select(Sql.Value(value).As("n")).Node;
        var expression = new ParameterNode(value.Id, portable);
        var select = query with { Projection = [new(expression, "n", portable)] };
        var result = ResultShape.Flat([new(0, "n", portable)]);
        var metadata = new Query<long>(new(result, []), select, ParameterValues.Empty);
        var actual = SqlRenderer.Render(metadata, profile);
        if (actual.Sql != runtime.Sql || actual.Id != runtime.Id ||
            !runtime.Parameters.SequenceEqual(actual.Parameters) || !runtime.Result.Columns.SequenceEqual(actual.Result.Columns) ||
            actual.Parameters[0].Type.RuntimeClrType is not null || actual.Result.Columns[0].Type.RuntimeClrType is not null)
            throw new InvalidOperationException("Metadata-only rendering changed the SQL, result, layout or template identity.");
    }
}
