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
        var fake = SqlTypes.Define(new SqlTypeDescriptor(SqlTypes.Int32.Descriptor.Id, typeof(string), SqlNullability.NonNull, new()), (string s)=>s);
        var codecTable=Table.Define(Sql.Name("extension_cases"));
        var writer=new Leaf(DatabaseFamily.PostgreSql);
        var predicates=new List<string>();
        foreach(var (family,name,alias) in new[] {
            (PostgresTypeFamily.Inet,"inet","host"),(PostgresTypeFamily.Cidr,"cidr","net"),
            (PostgresTypeFamily.Hstore,"hstore","kv"),(PostgresTypeFamily.Ltree,"ltree","tree"),
            (PostgresTypeFamily.Citext,"citext","ci"),(PostgresTypeFamily.Enum,"phase","phase"),(PostgresTypeFamily.Domain,"positive","score") })
        {
            var declaration=Sql.PostgresType(family,Sql.Name(name),"fixture."+name,(string x)=>x);
            predicates.Add(writer.Render(codecTable.Column(alias+"1",declaration.Type).Eq(codecTable.Column(alias+"2",declaration.Type)).Node));
        }
        File.WriteAllText(Path.Combine(output,"extension-types.sql"),
            "BEGIN; CREATE SCHEMA nested_fixture_ext; CREATE EXTENSION hstore WITH SCHEMA nested_fixture_ext; " +
            "CREATE EXTENSION ltree WITH SCHEMA nested_fixture_ext; CREATE EXTENSION citext WITH SCHEMA nested_fixture_ext; " +
            "SET LOCAL search_path TO pg_temp,nested_fixture_ext,public; CREATE TYPE pg_temp.phase AS ENUM ('Hot','hot'); " +
            "CREATE DOMAIN pg_temp.positive AS integer CHECK(VALUE>0); CREATE TEMP TABLE extension_cases(host1 inet,host2 inet,net1 cidr,net2 cidr,"+
            "kv1 hstore,kv2 hstore,tree1 ltree,tree2 ltree,ci1 citext,ci2 citext,phase1 phase,phase2 phase,score1 positive,score2 positive); " +
            """INSERT INTO extension_cases VALUES ('192.0.2.19/24','192.0.2.0/24','192.0.2.0/24','192.0.2.0/25','"x"=>NULL','','a.b','a.b','A','a','Hot','hot',2,2); """ +
            "SELECT "+string.Join(", ",predicates)+" FROM extension_cases; ROLLBACK;");
        var cases = Table.Define(Sql.Name("range_cases"));
        var bounds = cases.Column("bounds", range.Type);
        var input = cases.Column("n", SqlTypes.Int32);
        Reject("KORM-TYPE-003", () => Sql.RangeContains(range, bounds, cases.Column("fake", fake)));
        var host = Sql.PostgresType(PostgresTypeFamily.Inet, Sql.Name("pg_catalog", "inet"), "fixture.inet", (string s)=>s);
        var subnet = Sql.PostgresType(PostgresTypeFamily.Cidr, Sql.Name("pg_catalog", "cidr"), "fixture.cidr", (string s)=>s);
        Reject("KORM-TYPE-003", () => cases.Column("host",host.Type).Eq(cases.Column("net",subnet.Type)));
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
