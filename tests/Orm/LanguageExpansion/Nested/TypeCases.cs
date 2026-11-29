using Korda.Orm;

internal static class TypeCases
{
    internal static void Run(string output)
    {
        PostgresTypeFamily[] order = [PostgresTypeFamily.Enum, PostgresTypeFamily.Inet];
        if (Sql.EnumType(order, 1) != PostgresTypeFamily.Enum || Sql.EnumType(order, 0) != null || Sql.EnumType(order, 3) != null)
            throw new Exception("One-based declared enum index");
        var range = Sql.PostgresType<string?>(PostgresTypeFamily.Range, Sql.Name("pg_catalog", "int4range"), "fixture.pg.int4range",
            static x => x, SqlNullability.Nullable, new(ElementType: SqlTypes.Int32.Descriptor.Id));
        var labels = new List<SqlTypeId>();
        foreach (var family in Enum.GetValues<PostgresTypeFamily>().Where(f => f != PostgresTypeFamily.Range))
        {
            var first = Sql.PostgresType(family, Sql.Name("tenant.a", "value"), "fixture.codec", (string x) => x);
            var second = Sql.PostgresType(family, Sql.Name("tenant", "a.value"), "fixture.codec", (string x) => x);
            if (first.Type.Descriptor.Id == second.Type.Descriptor.Id || first.Type.Descriptor == SqlTypes.Text.Descriptor ||
                first.CodecId != "fixture.codec" || labels.Contains(first.Type.Descriptor.Id)) throw new Exception("Qualified type identity");
            labels.Add(first.Type.Descriptor.Id);
        }
        var cases = Table.Define(Sql.Name("range_cases"));
        var bounds = cases.Column("bounds", range.Type);
        var input = cases.Column("n", SqlTypes.Int32);
        var has = Sql.RangeContains(range, bounds, input);
        Reject("KORM-TYPE-003", () => Sql.RangeContains(range, bounds, Sql.Literal("3", SqlTypes.Text)));
        Reject("KORM-TYPE-003", () => range.Value(Sql.Param("a", SqlTypes.NullableText)));
        Reject("KORM-DIALECT-001", () => new Leaf(DatabaseFamily.Sqlite).Render(has.Node));
        var render = new Leaf(DatabaseFamily.PostgreSql);
        File.WriteAllText(Path.Combine(output, "range.sql"),
            "CREATE TEMP TABLE range_cases(id integer, bounds int4range, n integer); " +
            "INSERT INTO range_cases VALUES(1,'(1,4]',1),(2,'(1,4]',4),(3,'empty',3),(4,NULL,3),(5,'(,4]',-1000); " +
            "SELECT " + render.Render(has.Node) + " FROM range_cases ORDER BY id;");
    }

    private static void Reject(string code, Action act)
    {
        try { act(); }
        catch (KordaOrmException ex) when (ex.Code == code) { return; }
        throw new Exception("Expected " + code);
    }
}
