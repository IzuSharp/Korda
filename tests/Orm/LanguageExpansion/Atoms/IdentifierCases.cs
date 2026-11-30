using Korda.Orm;

internal static class IdentifierCases
{
    internal static void Verify(string directory)
    {
        var bits = new[] { "test", "token" };
        var system = Sql.SystemName((IEnumerable<string>)bits);
        bits[1] = "mutated";
        var bare = Sql.UnquotedName("sourceAlias");
        var quoted = Sql.QuotedName("col.\"\u0060界");
        var mixed = Sql.Name(bare, quoted);
        Check(system.Quoted() == SqlNameQuoting.System && system.Last() == "token");
        Check(Sql.Name("x").Quoted() == SqlNameQuoting.Default && Sql.QuotedName("x").Quoted() == SqlNameQuoting.Quoted);
        Check(mixed.Quoted() == SqlNameQuoting.Mixed && mixed.Qualifier()!.Quoted() == SqlNameQuoting.Unquoted);
        Check(mixed.Parts()[1].Quoted() == SqlNameQuoting.Quoted && mixed.UnqualifiedName() == quoted);
        Check(mixed.QuotedName().Quoted() == SqlNameQuoting.Quoted && Sql.SystemName("a", "b").Parts().All(p => p.Quoted() == SqlNameQuoting.System));
        Check(Sql.UnquotedName((IEnumerable<string>)["a", "b"]).GetName().SequenceEqual(["a","b"]));
        Check(Sql.UnquotedName("a", "b").UnquotedName().Quoted() == SqlNameQuoting.Unquoted);
        foreach (var text in new[] { "a.b", "two words", "q\"uote", "a--b", "1col", ":p", "x;y", "a\0b" })
            Reject("KORM-SCOPE-002", () => Sql.UnquotedName(text));
        Reject("KORM-SCOPE-002", () => _ = bare with { Segments = ["a.b"] });
        Reject("KORM-SCOPE-002", () => _ = system with { Segments = ["a"] });
        Reject("KORM-SCOPE-002", () => mixed.UnquotedName());
        foreach (var text in new[] { "", "order by ", "foo bar", "x;select", "--binding", "1=1", "x\0y" })
            Reject("KORM-MODEL-001", () => Sql.Keyword(text));
        var keyword = Sql.Keyword("oRder bY");
        Check(keyword.Text == "oRder bY" && Sql.Keyword("DeSc").Text == "DeSc");

        var a = Table.Define(Sql.Name("a"));
        var b = Table.Define(Sql.Name("b"));
        var ac = a.Column("code", SqlTypes.Int32);
        var bc = b.Column("code", SqlTypes.Int32);
        IField[] fields = [ac, bc];
        Check(ReferenceEquals(Sql.Field(Sql.Name("a", "code"), fields), ac));
        Check(ReferenceEquals(Sql.Field<int>(Sql.Name("b", "code"), fields), bc));
        Check(ReferenceEquals(Sql.Field(Sql.Name("b", "code"), SqlTypes.Int32, fields), bc));
        var commented = Sql.Field(Sql.Name("b", "code"), SqlTypes.Int32, Sql.Comment("chosen"), fields);
        Check(commented.GetComment() == "chosen" && bc.GetComment() == "");
        Reject("KORM-SCOPE-002", () => Sql.Field(Sql.Name("code"), fields));
        Reject("KORM-SCOPE-002", () => Sql.Field(Sql.Name("other", "code"), fields));
        Reject("KORM-TYPE-003", () => Sql.Field<long>(Sql.Name("a", "code"), fields));
        Reject("KORM-TYPE-003", () => Sql.Field(Sql.Name("a", "code"), SqlTypes.Int64, fields));
        QueryValidator.Validate(Sql.Select(commented).From(b).Node);
        Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(commented).From(a).Node));

        Reject("KORM-SCOPE-002", () => ac.As(Sql.UnquotedName("MixedCase")));
        Reject("KORM-SCOPE-002", () => a.AsTable(Sql.UnquotedName("MixedCase")));
        Reject("KORM-SCOPE-002", () => Sql.UnquotedName("MixedCase").As());
        var captured = Sql.Value(17);
        var missing = Sql.NoField(captured);
        Check(missing.TypeDescriptor == SqlTypes.NullableInt32.Descriptor && !QueryExpressions.CapturedSlots(missing.Node).Any());
        Check(ReferenceEquals(missing.Captured, ParameterValues.Empty));
        Check(Sql.NoField<int>().TypeDescriptor == missing.TypeDescriptor && Sql.NoField(SqlTypes.NullableInt32).TypeDescriptor == missing.TypeDescriptor);
        Check(Sql.NoFieldReference<string>().TypeDescriptor == Sql.NoField().TypeDescriptor);
        var query = Sql.Select(missing.As("missing"));
        Check(query.GroupBy(missing).GetGroupBy().IsEmpty && query.GroupBy().GetGroupBy().Length == 1);
        Check(query.OrderBy(missing).GetOrderBy().IsEmpty && query.WithLimit(missing).GetLimit() is null);
        Check(query.Offset(3).WithOffset(missing).GetOffset() is null);
        Check(query.GroupBy(ac, missing).GetGroupBy().Length == 1);
        Check(query.OrderBy(missing, ac).GetOrderBy().Length == 1);
        Check(Sql.Window().PartitionBy(missing).Node.Partition.IsEmpty);
        Check(Sql.Window().PartitionBy(ac, missing).Node.Partition.Length == 1);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var profile = ExpansionFixtureProfiles.For(family);
            string Render(SqlNode node)
            {
                var writer = new ComparisonWriter(profile, ParameterValues.Empty.GetRenderShape());
                writer.Visit(node, 0);
                return writer.ToString();
            }
            string Alias(SqlName n) => Render(SqlTemplatePart.From(n).Node);
            var sql = $"WITH b(code) AS (SELECT 29) SELECT {Alias(mixed)}, {Render(missing.Node)} IS NULL, ({Render(Sql.Select(commented).From(b).Node)}) FROM (SELECT 17 AS {Alias(quoted)}) AS {Alias(bare)} {Render(SqlTemplatePart.From(keyword).Node)} {Alias(mixed)}";
            File.WriteAllText(Path.Combine(directory, family + ".identifiers.sql"), sql);
        }
    }

    private static void Check(bool condition)
    {
        if (!condition) throw new Exception("Unexpected identifier or optional field semantics.");
    }

    private static void Reject(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException e) when (e.Code == code) { return; }
        catch (ArgumentException e) when (Equals(e.Data["KordaCode"], code)) { return; }
        throw new Exception("Expected " + code);
    }
}
