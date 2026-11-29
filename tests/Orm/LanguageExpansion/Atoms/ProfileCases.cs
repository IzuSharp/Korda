using Korda.Orm;

internal static class ProfileCases
{
    internal static void Write(string directory)
    {
        var source = Table.Define(Sql.Name("patterns"));
        var id = source.Column("id", SqlTypes.Int32);
        var text = source.Column("pattern", SqlTypes.Text);
        var bytes = source.Column("bytes", SqlTypes.Binary);
        var one = Sql.Literal(1);
        var two = Sql.Literal(2);
        var zero = Sql.Literal(0);
        var n = Sql.Literal<int?>(null, SqlTypes.NullableInt32);
        var input = Sql.Literal("alice");
        var special = Sql.Literal("X!%_Y");
        Query<string> Patterns(Condition condition) => Sql.Select(text.As("pattern")).From(source).Where(condition);
        var yes = id.Eq(one);
        var no = id.Eq(two);
        var unknown = id.Eq(Sql.Literal(3));
        var empty = id.Eq(zero);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var writer = new FixtureWriter(family);
            var items = new List<SqlNode>
            {
                Sql.Literal(314L).Cast(SqlTypes.Int16).Node, one.Cast(SqlTypes.Int64).Node,
                Sql.Coerce(one, SqlTypes.NullableInt32).Node, Sql.CastNull(SqlTypes.NullableInt32).Node,
                Sql.Coalesce(n, two.Nullable()).Node, one.NullIf(one).Node, Sql.Iif(Sql.Unknown(), one, two).Node,
                Sql.False().AndExists(Patterns(yes)).Node, Sql.True().AndNotExists(Patterns(empty)).Node,
                Sql.Unknown().OrExists(Patterns(yes)).Node, Sql.False().XorExists(Patterns(yes)).Node,
                Sql.True().XorNotExists(Patterns(empty)).Node,
                special.Contains(Sql.Literal("!%_")).Node, special.EndsWithIgnoreCase(Sql.Literal("_y")).Node,
                input.NotEqualIgnoreCase(Sql.Literal("ALICE")).Node, input.NotContainsIgnoreCase(Sql.Literal("ZZ")).Node,
                input.LikeIgnoreCase(Sql.Literal("AL%")).Node, input.NotLikeIgnoreCase(Sql.Literal("AL%")).Node,
                input.Like(Sql.Any(Patterns(yes.Or(unknown)))).Node,
                input.Like(Sql.Any(Patterns(no.Or(unknown)))).Node,
                input.Like(Sql.All(Patterns(no.Or(unknown)))).Node,
                input.Like(Sql.All(Patterns(yes.Or(unknown)))).Node,
                input.Like(Sql.Any(Patterns(empty))).Node, input.Like(Sql.All(Patterns(empty))).Node,
                input.NotLike(Sql.All(Patterns(no))).Node,
                Sql.Literal("a%").Like(Sql.Any(Patterns(id.Eq(Sql.Literal(4))))).Escape('!').Node,
                Sql.Escape(special, '!').Node, Sql.Literal(Sql.Escape("X!%_Y", '!')).Node,
                Sql.Nvl(n, one.Nullable()).Node, Sql.IfNull(n, two.Nullable()).Node,
                Sql.IsNull(n, one.Nullable()).Node, Sql.Nvl2(n, two, zero).Node
            };
            if (family == DatabaseFamily.PostgreSql)
            {
                items.Add(input.SimilarTo(Sql.Any(Patterns(yes.Or(unknown)))).Node);
                items.Add(input.NotSimilarTo(Sql.All(Patterns(no))).Node);
            }
            if (family != DatabaseFamily.Sqlite)
            {
                var binary = Sql.Literal(new byte[] { 0xff, 0, 0x41 }, SqlTypes.Binary);
                var pat = Sql.Literal(new byte[] { 0xff, 0x25 }, SqlTypes.Binary);
                items.Add(binary.BinaryLike(pat).Node);
                items.Add(binary.NotBinaryLike(pat).Node);
                items.Add(binary.BinaryLike(Sql.Any(Sql.Select(bytes.As("bytes")).From(source).Where(yes.Or(unknown)))).Node);
                items.Add(binary.NotBinaryLike(Sql.All(Sql.Select(bytes.As("bytes")).From(source).Where(no))).Node);
            }
            var opaque = Sql.Fragment(writer.Profile, "unregistered_function()").AsField(SqlTypes.Text);
            try
            {
                writer.Render(opaque.Like(Sql.Any(Patterns(yes))).Escape('!').Node);
                throw new InvalidOperationException("A quantified rewrite duplicated an opaque expression.");
            }
            catch (KordaOrmException ex) when (ex.Code == "KORM-DIALECT-001" && ex.Operation == "pattern.quantified.left-repeat") { }
            File.WriteAllLines(Path.Combine(directory, family + ".profile.sql"), items.Select(writer.Render));

            var flags = Table.Define(Sql.Name("flags"));
            var left = Sql.Condition(flags.Column("a", SqlTypes.NullableBoolean));
            var right = Sql.Condition(flags.Column("b", SqlTypes.NullableBoolean));
            var truthTable = Sql.Select(Sql.Field(left.And(right)).As("conjunction"),
                    Sql.Field(left.Or(right)).As("disjunction"), Sql.Field(left.Xor(right)).As("exclusive"),
                    Sql.Field(left.Not()).As("negative")).From(flags);
            File.WriteAllText(Path.Combine(directory, family + ".truth.sql"), writer.Render(truthTable.Node));
        }
    }
}
