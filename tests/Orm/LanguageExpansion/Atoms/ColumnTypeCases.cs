using Korda.Orm;

internal static class ColumnTypeCases
{
    internal static void Verify(string directory)
    {
        var number = Sql.Column(Sql.Name("x"), SqlTypes.Int32);
        var a = Sql.Value(1);
        var b = Sql.Value(2);
        var first = number.WithDefaultValue(a);
        var second = first.WithGeneratedAlwaysAs(b).Virtual();
        Check(!number.Computed() && !number.Defaulted() && first.Defaulted() && !second.Defaulted()
            && first.GetDefaultValue()!.AsField(SqlTypes.Int32).Node == a.Node && second.ComputedOnServer()
            && second.GetGeneratedAlwaysAs()!.AsField(SqlTypes.Int32).Node == b.Node
            && second.GetGenerationOption() == SqlGenerationOption.Virtual && second.Stored().GetGenerationOption() == SqlGenerationOption.Stored);
        Check(second.Captured.GetCaptured(b.GetBoundParameter()).Value == 2 && second.Captured != first.Captured);
        Check(second.WithDefaultValue(3, SqlTypes.Int32).GetGeneratedAlwaysAs() == null
            && number.WithGeneratedAlwaysAs(4,SqlTypes.Int32).GetGeneratedAlwaysAs()!.Node is ParameterNode);
        Check(!first.WithDefaultValue<int>((Field<int>?)null).Defaulted()
            && first.WithGeneratedAlwaysAs<int>((Field<int>?)null).Defaulted() && !second.WithGeneratedAlwaysAs<int>((Field<int>?)null).Computed());
        var identity = number.AutoIncrement();
        Check(identity.Identity() && identity.GetIdentityMode() == SqlIdentityMode.ByDefault && !identity.Identity(false).Identity()
            && identity.WithIdentityMode(SqlIdentityMode.Always).GetIdentityMode() == SqlIdentityMode.Always
            && number.GeneratedAlwaysAsIdentity().GetIdentityMode() == SqlIdentityMode.Always
            && number.GeneratedByDefaultAsIdentity().GetIdentityMode() == SqlIdentityMode.ByDefault);
        Error("KORM-TYPE-003", () => second.Identity(true));
        Error("KORM-TYPE-003", () => identity.WithDefaultValue(a));
        Error("KORM-TYPE-003", () => number.WithDefaultValue(Sql.Literal("wrong")));
        Error("KORM-TYPE-004", () => number.WithCollation(Sql.Collation("any")));

        var gen = Sql.Column(Sql.Name("g"), SqlTypes.Int32).Stored().WithGeneratedAlwaysAs(Sql.Literal(7));
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var writer = new FixtureWriter(family);
            var baseTable = Sql.CreateTable("typed_metadata").Column(number.WithDefaultValue(Sql.Literal(3)));
            var table = baseTable.Column(gen);
            if (family == DatabaseFamily.MariaDb)
            {
                Error("KORM-DIALECT-004", () => writer.Render(table.ToCommand().Node));
                var nullable = Sql.Column(Sql.Name("g"), SqlTypes.NullableInt32).Stored()
                    .WithGeneratedAlwaysAs(Sql.Literal<int?>(7, SqlTypes.NullableInt32));
                table = baseTable.Column(nullable);
            }
            var collation = Sql.Collation(family switch
            {
                DatabaseFamily.PostgreSql => "C", DatabaseFamily.Sqlite => "BINARY", _ => "utf8mb4_bin"
            });
            var text = Sql.Column(Sql.Name("title"), SqlTypes.Text).WithCollation(collation);
            var charset = text.WithCharacterSet(Sql.CharacterSet("utf8mb4"));
            Check(charset.GetCharacterSet()!.Name == Sql.Name("utf8mb4") && text.GetCharacterSet() == null
                && charset.GetCollation()!.Name == collation.Name && text.WithCollation(null).GetCollation() == null);
            var my = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            if (!my) Error("KORM-DIALECT-004", () => writer.Render(table.Column(charset).ToCommand().Node));
            var ddl = writer.Render(table.Column(my ? charset : text).ToCommand().Node);
            var identityTable = Sql.CreateTable("typed_identity").Column(number.WithIdentityMode(SqlIdentityMode.Always)).ToCommand().Node;
            if (family == DatabaseFamily.PostgreSql) File.WriteAllText(Path.Combine(directory, "identity-metadata.sql"), writer.Render(identityTable));
            else Error("KORM-DIALECT-004", () => writer.Render(identityTable));
            File.WriteAllText(Path.Combine(directory, family + ".column-metadata.sql"), ddl);
        }
    }

    private static void Error(string code, Action action)
    {
        try { action(); } catch (KordaOrmException e) when (e.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }

    private static void Check(bool value, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? reason = null)
    {
        if (!value) throw new InvalidOperationException(reason);
    }
}
