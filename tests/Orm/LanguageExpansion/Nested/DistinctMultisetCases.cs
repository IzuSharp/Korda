using Korda.Orm;

internal static class DistinctMultisetCases
{
    internal static void Write(string directory, DatabaseFamily family)
    {
        var books = Table.Define(Sql.Name("books"));
        var id = books.Column("id", SqlTypes.Int32);
        var parent = books.Column("author_id", SqlTypes.Int32);
        var sort = books.Column("seq", SqlTypes.Int32);
        var distinct = Sql.Select(Sql.MultisetAggDistinct(id)).From(books);
        var profile = ExpansionFixtureProfiles.For(family);
        var caps = ExpansionCatalog.Describe(profile);
        string Render(QueryNode query)
        {
            var lowered = ExpansionLowering.BeforeDialect(query, profile, caps);
            QueryValidator.Validate((QueryNode)lowered);
            return new Leaf(family, profile).Render(lowered);
        }
        var pair = Sql.MultisetAggDistinct(id, sort);
        var grouped = Sql.Select(parent, pair.As("items")).From(books).GroupBy(parent).OrderBy(parent.As("grp").Asc());
        var none = Sql.Select(pair.FilterWhere(Sql.False())).From(books);
        var flags = Table.Define(Sql.Name("distinct_cells"));
        var number = flags.Column("n", SqlTypes.NullableInt64);
        var label = flags.Column("label", SqlTypes.NullableText);
        var strings = Sql.Select(Sql.MultisetAggDistinct(number, label)).From(flags);
        var plain = Sql.Select(Sql.MultisetAggDistinct(id, id)).From(books);
        File.WriteAllLines(Path.Combine(directory, "typed-distinct-" + family + ".sql"),
            [Render(distinct.Node) + ";", Render(grouped.Node) + ";", Render(none.Node) + ";",
             Render(strings.Node) + ";", Render(plain.Node) + ";"]);
        if (family == DatabaseFamily.MariaDb)
        {
            var sorted = Sql.Select(Sql.MultisetAggDistinct(id).OrderBy(id.As("ordered_id").Desc())).From(books);
            File.WriteAllText(Path.Combine(directory, "typed-distinct-order.sql"), Render(sorted.Node) + ";");
        }
        if (family == DatabaseFamily.MariaDb)
        {
            var unprojectedOrder = Sql.Select(Sql.MultisetAggDistinct(id).OrderBy(sort.Asc())).From(books);
            RejectUnproved(unprojectedOrder.Node);
        }
        var scalar = Sql.Select(Sql.MultisetAggDistinct(Sql.Literal(3), Sql.Literal(7)));
        var ordinary = Sql.Select(Sql.MultisetAgg(Sql.Literal(3), Sql.Literal(7)));
        if (Render(scalar.Node) != Render(ordinary.Node))
            throw new InvalidOperationException("A relation-free collection changed its sole input row.");
        RejectUnproved(scalar.Where(Sql.False()).Node);
        RejectUnproved(scalar.From(books).Node);
        // A second different aggregate must still observe every original input row.
        var mixed = Sql.Select(pair, Sql.Count()).From(books);
        RejectUnproved(mixed.Node);

        void RejectUnproved(QueryNode query)
        {
            try { _ = Render(query); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "nested.distinct-input-relation")
            {
                return;
            }
            throw new InvalidOperationException("An unsupported DISTINCT input reached SQL rendering.");
        }
    }
}
