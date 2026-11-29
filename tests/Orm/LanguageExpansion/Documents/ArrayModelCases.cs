using Korda.Orm;

internal static class ArrayModelCases
{
    internal static void Run(string directory, SqlProfile pg)
    {
        var ints = Sql.ArrayType(SqlTypes.Int32);
        var strings = Sql.ArrayType(SqlTypes.NullableText);
        var one = Sql.Literal(1, SqlTypes.Int32);
        var two = Sql.Literal(2, SqlTypes.Int32);
        var source = Sql.Array(ints, one, two);
        var empty = Sql.Array(ints);
        var replacement = Sql.ArrayReplace(ints, source, 1, 3).WithArrayReplaceSearch(two);
        Check(replacement.GetArrayReplaceReplace().Type == SqlTypes.Int32.Descriptor &&
            replacement.GetArrayReplaceSearch().AsField(SqlTypes.Int32).Node == two.Node &&
            replacement.GetArrayReplaceArray().AsField(ints.Type).Node == source.Node, "ordered operands");
        var mapped = Sql.ArrayMap(ints, source, ints, Sql.Lambda("x", SqlTypes.Int32, x => x));
        var original = mapped.GetArrayMapMapper(SqlTypes.Int32, SqlTypes.Int32);
        var updated = mapped.WithArrayMapMapper(Sql.Lambda("x", SqlTypes.Int32, x => one)).WithArrayMapArray(empty);
        Check(original.Argument.Node == original.Result.Node && original.Node.Parameters[0].Id !=
            updated.GetArrayMapMapper(SqlTypes.Int32, SqlTypes.Int32).Node.Parameters[0].Id, "lambda binding identity");
        var any = Sql.ArrayAnyMatch(ints, source, Sql.Lambda("x", SqlTypes.Int32, x => x.Gt(2)));
        var newAny = any.WithArrayAnyMatchPredicate(Sql.Lambda("x", SqlTypes.Int32, x => x.Gt(one))).WithArrayAnyMatchArray(empty);
        Check(!ReferenceEquals(any.GetArrayAnyMatchPredicate(SqlTypes.Int32).Result.Captured, ParameterValues.Empty) &&
            ReferenceEquals(newAny.Captured, ParameterValues.Empty), "predicate capture pruning");
        QueryValidator.Validate(Sql.Select(updated).Where(newAny).Node);
        Reject(() => any.WithArrayAnyMatchPredicate(Sql.Lambda("s", SqlTypes.Text, x => x.Eq("1"))));
        Reject(() => replacement.WithArrayReplaceSearch(Sql.Literal("two", SqlTypes.Text)));
        var query = Sql.Select(two.As("value")).Limit(1);
        var arrayQuery = Sql.Array(ints, query);
        var recovered = arrayQuery.GetArrayQuery(SqlTypes.Int32);
        Check(recovered.Node == query.Node && recovered.Projection.Shape.Columns[0].Alias == "value" &&
            source.GetArrayElements().Length == 2 && empty.GetArrayElements().IsEmpty, "array constructor and query");
        Reject(() => arrayQuery.GetArrayQuery(SqlTypes.Text));
        Reject(() => arrayQuery.GetArrayElements());
        var split = Sql.StringToArray(strings, Sql.Literal("x,_,y", SqlTypes.Text), ",", "_");
        var cleared = split.WithStringToArrayNullString<SqlArray<string?>,string>(null);
        var separator = Sql.Literal(",", SqlTypes.Text);
        var text = Sql.Literal("x,_,y", SqlTypes.Text);
        var nil = Sql.Literal("_", SqlTypes.Text);
        var splitSql = Sql.StringToArray(strings, text, separator).WithStringToArrayNullString(nil);
        Check(split.GetStringToArrayNullString() != null && cleared.GetStringToArrayNullString() == null, "optional null marker");
        var dimensions = Sql.Array(ints, two);
        var lower = Sql.Array(ints, Sql.Literal(-1, SqlTypes.Int32));
        var fill = Sql.ArrayFill(ints, one, dimensions, lower);
        var raw = new[] { 2 };
        var frozen = Sql.ArrayFill(ints, 1, raw);
        raw[0] = 99;
        Check(QueryExpressions.CapturedSlots(frozen.Node).Count() == 2, "frozen fill dimensions");
        var vector = ints.Value(SqlArray<int>.Create(SqlTypes.Int32, [2]));
        Check(Sql.ArrayFill(ints, one, vector).Node is FunctionNode, "known captured dimension vector");
        Reject(() => Sql.ArrayFill(ints, one, source));
        Reject(() => Sql.ArrayFill(ints, 1, [2, 3]));
        Reject(() => Sql.ArrayFill(ints, one, ints.Value(Sql.Param("dynamic", ints.Type))));
        var writer = new TestWriter(pg);
        var filled = writer.Render(fill.Node);
        var values = new[] { "array_dims(" + filled + ")", writer.Render(Sql.ArrayGet(ints, fill, Sql.Literal(-1, SqlTypes.Int32), SqlTypes.NullableInt32).Node),
            writer.Render(splitSql.Node), writer.Render(Sql.ArrayPrepend(ints, one, source).WithArrayPrependPrepend(two).Node),
            writer.Render(Sql.ArrayOverlap(ints, source, source).WithArrayOverlapArray2(empty).Node) };
        File.WriteAllText(Path.Combine(directory, "postgres-array-model.sql"), "SELECT json_build_array(" + string.Join(", ", values) + ");");
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (KordaOrmException) { return; }
        throw new InvalidOperationException("Expected a typed array model rejection.");
    }
}
