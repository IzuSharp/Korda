using Korda.Orm;

internal static class DialectTypeCases
{
    internal static void Verify(string directory)
    {
        var integer = SqlTypes.Int16;
        var precise = SqlTypes.Decimal.Precision(7, 2);
        Check(precise.GetTypeName() == "DECIMAL" && precise.GetDdlTypeName() == "DECIMAL(7,2)" && precise.GetCastTypeName() == "DECIMAL(7,2)");
        Check(precise.GetSqlDataType() == precise && precise.GetDialect() == null && SqlTypes.TupleId.GetSqlDataType() == null
            && SqlTypes.TupleId.GetDialect() == DatabaseFamily.PostgreSql);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var writer = new FixtureWriter(family);
            var profile = writer.Profile;
            var resolved = Sql.Literal((short)5).GetDataType(profile);
            bool my = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            var expectedCast = my ? "SIGNED" : family == DatabaseFamily.Sqlite ? "INTEGER" : "SMALLINT";
            var expectedDeclaration = family == DatabaseFamily.Sqlite ? "INTEGER" : "SMALLINT";
            Check(resolved.GetDialect() == family && resolved.GetSqlDataType() == integer
                && integer.GetDataType(profile).GetTypeName() == expectedDeclaration
                && integer.GetTypeName(profile) == expectedDeclaration && integer.GetDdlTypeName(profile) == expectedDeclaration
                && resolved.GetCastTypeName() == integer.GetCastTypeName(profile) && resolved.GetCastTypeName() == expectedCast);
            Check(precise.GetTypeName(profile) == "DECIMAL" && precise.GetDdlTypeName(profile) == "DECIMAL(7,2)");
            var emitting = writer.Render(Sql.Cast(Sql.Literal(4), integer).Node);
            Check(emitting.EndsWith(" AS " + expectedCast + ")", StringComparison.Ordinal));
            var declaration = Sql.CreateTable("type_spelling").Column(Sql.Column(Sql.Name("n"), integer)).ToCommand();
            var ddl = writer.Render(declaration.Node);
            Check(ddl.Contains(expectedDeclaration + " NOT NULL", StringComparison.Ordinal));
            var castNull = writer.Render(Sql.CastNull(SqlTypes.NullableInt32).Node);
            File.WriteAllLines(Path.Combine(directory, family + ".type-names.sql"),
                [ddl, emitting, castNull, writer.Render(Sql.Zero().Node), writer.Render(Sql.One().Node), writer.Render(Sql.Two().Node)]);
            var unknown = SqlTypes.Define<string>(new(new SqlTypeId("schema.other"),typeof(string),SqlNullability.NonNull,new()));
            Fail("KORM-DIALECT-001", () => unknown.GetDataType(profile).GetCastTypeName());
            if (family != DatabaseFamily.PostgreSql) Fail("KORM-DIALECT-004", () => SqlTypes.TupleId.GetDataType(profile));
        }
    }

    private static void Check(bool value, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? fact = null)
    {
        if (!value) throw new InvalidOperationException(fact);
    }

    private static void Fail(string code, Action action)
    {
        try { action(); } catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
}
