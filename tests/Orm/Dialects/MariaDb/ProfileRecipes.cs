using Korda.Orm;

internal static class ProfileRecipes
{
    internal static void Check(SqlProfile profile, Action<string,string> save)
    {
        var users = Table.Define(Sql.Name("users")).As("u");
        var id = users.Column("id", SqlTypes.Int64);
        var score = users.Column("score", SqlTypes.NullableInt32);
        var p = Sql.Param("id", SqlTypes.Int64);
        var query = Sql.Select(id.As("Id")).From(users);
        save("oracle-param", SqlRenderer.Render(query.Where(id.Eq(p).Or(id.Eq(p))).OrderBy(id.Asc()), profile).Sql);
        save("oracle-null", SqlRenderer.Render(query.Where(users.Column("age", SqlTypes.NullableInt32).IsNull()).OrderBy(id.Asc()), profile).Sql);

        var rank = Sql.RowNumber().Over(Sql.Window().OrderBy(id.Asc()));
        var ranked = SqlRenderer.Render(query.Qualify(rank.Le(Sql.Literal(2L))).DistinctOn(id).OrderBy(id.Asc()), profile);
        if (ranked.Result.Columns is not [{ Alias: "Id" }]) throw new Exception("A hidden ranking column leaked.");
        save("rank", ranked.Sql);
        var sum = SqlRenderer.Render(Sql.Select(Sql.Sum(id).FilterWhere(score.IsNotNull()).As("total")).From(users), profile);
        save("filter", sum.Sql);
        var inner = Sql.Select(score).From(users);
        var misses = Sql.Literal((int?)77, SqlTypes.NullableInt32);
        save("quantified", SqlRenderer.Render(Sql.Select(Sql.Field(misses.Compare(ComparisonKind.Eq, Sql.Any(inner))).As("matched")), profile).Sql);
        var window = Sql.Window().OrderBy(id.Desc()).As("by_id");
        save("window", SqlRenderer.Render(Sql.Select(Sql.RowNumber().Over("by_id").As("pos")).From(users)
            .Window(window).OrderBy(id.Asc()), profile).Sql);
        save("lock", SqlRenderer.Render(query.ForShare(), profile).Sql);
        var lockQuery = query.Where(id.Eq(Sql.Literal(11L))).ForUpdate();
        save("take-lock", SqlRenderer.Render(lockQuery, profile).Sql);
        save("nowait", SqlRenderer.Render(lockQuery.NoWait(), profile).Sql);
        save("wait-zero", SqlRenderer.Render(lockQuery.WaitFor(0), profile).Sql);
        save("skip", SqlRenderer.Render(query.OrderBy(id.Asc()).ForUpdate().SkipLocked(), profile).Sql);
        var documents = Table.Define(Sql.Name("matrix_json"));
        var key = documents.Column("k", SqlTypes.Text);
        var value = documents.Column("v", SqlTypes.NullableText);
        save("json-array", SqlRenderer.Render(Sql.Select(Sql.JsonArrayAgg(value).OrderBy(key.Asc()).As("j")).From(documents), profile).Sql);
        save("json-object", SqlRenderer.Render(Sql.Select(Sql.JsonObjectAgg(key, value).As("j")).From(documents), profile).Sql);
        var tableName = Sql.Name("dialect_probe");
        save("create", SqlRenderer.Render(Sql.CreateTable(tableName).Column(Sql.Name("k"), SqlTypes.Int64).ToCommand(), profile).Sql);
        save("drop", SqlRenderer.Render(Sql.DropTable(tableName).ToCommand(), profile).Sql);

        var logical = Sql.Select(Sql.Value(p).As("v"));
        var select = (SelectNode)logical.Node;
        var item = select.Projection.Single();
        var runtime = item.Type;
        var metadata = SqlTypeDescriptor.FromMetadata(runtime.Id, runtime.ClrIdentity, runtime.Nullability, runtime.Facets);
        var portable = new Query<long>(logical.Projection, select with
        {
            Projection = [item with { Type = metadata, Expression = new ParameterNode(p.Id, metadata) }]
        }, logical.Captured);
        var expected = SqlRenderer.Render(logical, profile);
        var actual = SqlRenderer.Render(portable, profile);
        if (actual.Id != expected.Id || actual.Sql != expected.Sql || actual.Parameters is not [{ Type.RuntimeClrType: null }])
            throw new Exception("Metadata-only parameter lost its SQL, layout or fingerprint.");
    }
}
