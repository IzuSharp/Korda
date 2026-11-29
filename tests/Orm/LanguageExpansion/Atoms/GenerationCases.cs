using Korda.Orm;

internal static class GenerationCases
{
    internal static void Verify(string directory)
    {
        var table = Table.Define(Sql.Name("client_model"));
        var field = table.Column("stored_value", SqlTypes.Int32);
        var plain = Sql.Column(Sql.Name("stored_value"), SqlTypes.Int32);
        var virtualColumn = Sql.Column(Sql.Name("not_physical"), SqlTypes.Int32).WithGeneratedAlwaysAs(Sql.One())
            .Virtual().WithGenerationLocation(SqlGenerationLocation.Client);
        int calls = 0;
        var generator = new SqlColumnGenerator<int>(ctx =>
        {
            calls++;
            Check(ctx.Statement == SqlGeneratorStatement.Insert && ctx.Field == field && ctx.Table == table);
            return Sql.Literal(9);
        }, SqlGeneratorStatement.Insert);
        var context = new SqlGeneratorContext<int>(DateTimeOffset.UnixEpoch, SqlGeneratorStatement.Insert, table, field);
        var client = plain.WithGeneratedAlwaysAs(generator, context).Hidden(true).Redacted(true).Stored().WithGenerationLocation(SqlGenerationLocation.Client);
        Check(calls == 1 && !plain.ReadOnly() && !plain.Hidden() && !plain.Redacted() && plain.GetGenerationLocation() is null);
        Check(client.GetGenerationLocation() == SqlGenerationLocation.Client && client.Hidden() && client.ReadOnly() && client.Redacted()
            && !client.ReadOnlyInternal() && !client.ComputedOnServer() && client.ComputedOnClient() && client.ComputedOnClientStored()
            && client.ComputedOnClientStoredOn(SqlGeneratorStatement.Insert) && !client.ComputedOnClientStoredOn(SqlGeneratorStatement.Update));
        Check(client.GetGeneratedAlwaysAsGenerator(SqlTypes.Int32) == generator && generator.Supports(SqlGeneratorStatement.Insert)
            && !generator.Supports(SqlGeneratorStatement.All) && client.GetGeneratedAlwaysAs()!.Node is LiteralNode);
        Check(virtualColumn.ComputedOnClientVirtual() && !virtualColumn.ComputedOnClientStored() && virtualColumn.ReadOnlyInternal());
        Check(!client.ReadOnly(false).ReadOnly() && !client.Hidden(false).Hidden() && !client.Redacted(false).Redacted()
            && client.WithGenerationLocation(null).GetGenerationLocation() is null
            && client.WithGenerationLocation(SqlGenerationLocation.Server).ComputedOnServer());
        Check(plain.GetGeneratedAlwaysAsGenerator(SqlTypes.Int32) is null &&
            virtualColumn.GetGeneratedAlwaysAsGenerator(SqlTypes.Int32)!.Generate(context).Node == virtualColumn.GetGeneratedAlwaysAs()!.Node);
        Fails("KORM-QUERY-002", () => generator.Generate(new(context.RenderTime, SqlGeneratorStatement.Update, table, field)));
        Fails("KORM-TYPE-003", () => client.GetGeneratedAlwaysAsGenerator(SqlTypes.Int64));
        var vari = Sql.Value(33);
        var captured = plain.WithGeneratedAlwaysAs(new SqlColumnGenerator<int>(_ => vari), context);
        Check(captured.GetGeneratedAlwaysAs()!.AsField(SqlTypes.Int32).Captured.GetCaptured(vari.GetBoundParameter()).Value == 33);

        var nullable = Sql.Literal<int?>(null, SqlTypes.NullableInt32);
        Check(nullable.GetBinding().Read(null) == null && nullable.GetConverter().NullPolicy == NullConversionPolicy.Propagate);
        var typed = table.Column("label", SqlTypes.Text, "yes-no");
        var converter = StaticConversion<int,string>.Create("yes-no", SqlTypes.Int32, SqlTypes.Text, s => s == "yes" ? 1 : 0, n => n == 1 ? "yes" : "no");
        var binding = typed.GetBinding(converter);
        var one = binding.Bind("yes");
        Check(one.GetBoundParameter().Type == SqlTypes.Int32 && one.Captured.GetCaptured(one.GetBoundParameter()).Value == 1
            && binding.Read(0) == "no" && binding.Conversion == typed.GetConverter(converter));
        Fails("KORM-TYPE-003", () => field.GetConverter(StaticConversion<int,int>.Create("wrong", SqlTypes.Int32, SqlTypes.Int32, v => v, v => v)));
        Fails("KORM-TYPE-003", () => typed.GetBinding());
        var projection = Sql.Select(Sql.Literal(5).As("n"), Sql.Literal("a").As("s")).Projection;
        var embedded = projection.AsEmbeddable();
        var selected = embedded.Select();
        Check(embedded.IsEmbeddable() && !SqlTypes.Int32.IsEmbeddable() && selected.Projection.Shape.Columns.Length == 2
            && embedded.Projection == projection && selected.Node is SelectNode { Projection.Length: 2 });

        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var writer = new FixtureWriter(family);
            var profile = writer.Profile;
            var disabled = profile with { Settings = profile.Settings.SetItem("computedOnClientStored", "false").SetItem("computedOnClientVirtual", "false") };
            var emulated = profile with { Settings = profile.Settings.SetItem("emulateComputedColumns", "true") };
            Check(client.ComputedOnClient(profile) && !client.ComputedOnServer(profile) && client.ComputedOnClientStored(profile)
                && client.ComputedOnClientStoredOn(SqlGeneratorStatement.Insert,profile) && !client.ComputedOnClientStoredOn(SqlGeneratorStatement.Select, profile)
                && !client.ReadOnlyInternal(profile) && !client.ComputedOnClientStored(disabled) && client.ReadOnlyInternal(disabled)
                && virtualColumn.ComputedOnClientVirtual(profile) && !virtualColumn.ComputedOnClientVirtual(disabled)
                && !virtualColumn.ComputedOnClientVirtual(emulated) && virtualColumn.ComputedOnClientStored(emulated));
            var command = Sql.CreateTable("client_model").Column(client).Column(virtualColumn).ToCommand();
            var ddl = writer.Render(command.Node);
            Check(!ddl.Contains("not_physical", StringComparison.Ordinal) && !ddl.Contains("GENERATED", StringComparison.Ordinal));
            var invalid = Sql.CreateTable("client_bad").Column(client).Column(virtualColumn).Constraint(Sql.Unique(Sql.Name("not_physical"))).ToCommand();
            Fails("KORM-DIALECT-004", () => writer.Render(invalid.Node));
            File.WriteAllLines(Path.Combine(directory, family + ".generation.sql"), [ddl, writer.Render(client.GetGeneratedAlwaysAs()!.Node), writer.Render(selected.Node)]);
        }
        Check(calls == 1);
    }

    private static void Fails(string code, Action action)
    {
        try { action(); } catch (KordaOrmException e) when (e.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }

    private static void Check(bool value, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? fact = null)
    {
        if (!value) throw new InvalidOperationException(fact);
    }
}
