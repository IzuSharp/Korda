using Korda.Orm;

internal static class SqliteJsonDecimalCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
        var writer = new TestWriter(profile);
        var rows = Table.Define(Sql.Name("decimal_inputs"));
        var document = rows.Column("d", Sql.NullableJsonType);
        var path = Sql.Literal("$.n");
        var query = Sql.JsonQuery(document, path);
        foreach (var (precision, scale) in new[] { (1, 0), (6, 2), (12, 6), (28, 14), (28, 28), (28, 0) })
        {
            var type = SqlTypes.NullableDecimal.Precision(precision, scale);
            var empty = rows.Column("e", type);
            var error = rows.Column("r", type);
            var value = query.Returning(type);
            var stored = Sql.JsonValue(document, path).Returning(type).DefaultOnEmpty(empty).DefaultOnError(error);
            File.WriteAllText(Path.Combine(directory, $"sqlite-json-decimal-{precision}-{scale}-scalar.sql"),
                "SELECT " + writer.Render(stored.Node) + " FROM decimal_inputs");
            foreach (var method in new[] { "size", "abs", "floor", "ceiling", "integer", "bigint" })
            {
                var numeric = Sql.JsonValue(document, Sql.Literal("$.n." + method + "()")).Returning(type)
                    .DefaultOnEmpty(empty).DefaultOnError(error);
                File.WriteAllText(Path.Combine(directory, $"sqlite-json-decimal-{precision}-{scale}-{method}.sql"),
                    "SELECT " + writer.Render(numeric.Node) + " FROM decimal_inputs");
            }
            foreach (var (label, projection) in new[] {
                ("value", value.DefaultOnEmpty(empty).DefaultOnError(error)),
                ("wrapped", value.WithUnconditionalWrapper().DefaultOnEmpty(empty).DefaultOnError(error)),
                ("strict", value.ErrorOnError())
            })
            {
                if (projection.TypeDescriptor != type.Descriptor)
                    throw new InvalidOperationException("The decimal projection lost its precision or scale.");
                File.WriteAllText(Path.Combine(directory, $"sqlite-json-decimal-{precision}-{scale}-{label}.sql"),
                    "SELECT " + writer.Render(projection.Node) + " FROM decimal_inputs");
            }
        }
        var bigPath = Sql.Literal("$.n.bigint()");
        var bounded = SqlTypes.NullableDecimal.Precision(6, 2);
        foreach (var (label, source) in new[] { ("value", Sql.JsonValue(document, path)), ("query", query) })
        {
            var sentinels = source.Returning(bounded).DefaultOnEmpty(Probe("decimal_empty", rows.Column("e", bounded)))
                .DefaultOnError(Probe("decimal_error", rows.Column("r", bounded)));
            File.WriteAllText(Path.Combine(directory, "sqlite-json-decimal-default-" + label + ".sql"),
                "SELECT " + writer.Render(sentinels.Node) + " FROM decimal_inputs");
        }
        static Field<decimal?> Probe(string name, Field<decimal?> value) => Sql.Function(
            new SqlFunctionSignature<decimal?>(Sql.Name(name), value.Type, "fixture.tick", RoutineVolatility.Volatile, value.TypeDescriptor), value);
        var wideValue = Sql.JsonValue(document, bigPath).Returning(SqlTypes.NullableDecimalInteger);
        var wideQuery = Sql.JsonQuery(document, bigPath).Returning(SqlTypes.NullableDecimalInteger);
        File.WriteAllText(Path.Combine(directory, "sqlite-json-bounded-bigint-value.sql"),
            "SELECT " + writer.Render(wideValue.Node) + " FROM decimal_inputs");
        File.WriteAllText(Path.Combine(directory, "sqlite-json-bounded-bigint-query.sql"),
            "SELECT " + writer.Render(wideQuery.Node) + " FROM decimal_inputs");
        foreach (var (kind, selected) in new[] {
            ("positive", "$.n.bigint() ? (@ > 0)"), ("sized", "$.n.size() ? (exists (@))"),
            ("nonnegative", "$.n.integer() ? (@.type() == \"number\") ? (@ >= 0)") })
        {
            var selectedPath = Sql.Literal(selected);
            foreach (var (receiver, field) in new[] { ("value", Sql.JsonValue(document, selectedPath)), ("query", Sql.JsonQuery(document, selectedPath)) })
            {
                var result = field.Returning(SqlTypes.NullableDecimalInteger);
                File.WriteAllText(Path.Combine(directory, $"sqlite-json-bounded-bigint-{kind}-{receiver}.sql"),
                    "SELECT " + writer.Render(result.Node) + " FROM decimal_inputs");
            }
        }
        var boundary = Sql.JsonArray(Sql.Literal(long.MinValue));
        var inside = Sql.JsonArray(Sql.Literal(9007199254740993L));
        var pick = rows.Column("e", SqlTypes.Int32).Eq(Sql.Literal(1));
        var chosen = Sql.Case().When(pick, boundary).Else(inside);
        var nested = Sql.Coalesce(chosen, inside);
        var element = Sql.Literal("$[0]");
        foreach (var (kind, field) in new[] { ("value", Sql.JsonValue(nested, element)), ("query", Sql.JsonQuery(nested, element)) })
        {
            var result = field.Returning(SqlTypes.NullableDecimalInteger);
            File.WriteAllText(Path.Combine(directory, $"sqlite-json-bounded-bigint-choice-{kind}.sql"),
                "SELECT " + writer.Render(result.Node) + " FROM decimal_inputs");
        }
        var unsafeChoice = Sql.Case().When(pick, boundary).Else(Sql.JsonArray(Sql.Literal("9223372036854775808")));
        Reject(Sql.JsonValue(unsafeChoice, element).Returning(SqlTypes.DecimalInteger), "integer-domain");
        var scalarChoice = Sql.Case().When(pick, Sql.Literal((long?)long.MinValue)).Else(Sql.Literal((long?)9007199254740993L));
        var chosenScalar = Sql.Coalesce(Sql.Literal((long?)null), scalarChoice);
        var items = Sql.JsonArray(chosenScalar, Sql.Literal(long.MaxValue), Sql.Literal((long?)null)).NullOnNull();
        var integers = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("ids"), items));
        var rowPath = rows.Column("d", SqlTypes.Text);
        var boundPath = Sql.Value(Sql.Param("selector", SqlTypes.Text));
        foreach (var (source, selector) in new (string, Field<string>)[] {
            ("fixed", Sql.Literal("$.ids[0]")), ("row", rowPath), ("bound", boundPath) })
        {
            foreach (var (receiver, selected) in new[] {
                ("value", Sql.JsonValue(integers, selector)), ("query", Sql.JsonQuery(integers, selector)) })
            {
                var target = SqlTypes.NullableDecimalInteger;
                var projection = selected.Returning(target)
                    .DefaultOnEmpty(rows.Column("empty_result", target))
                    .DefaultOnError(rows.Column("error_result", target));
                var occurrence = 0;
                var scoped = new TestWriter(profile, p =>
                {
                    if (p.Constraint != ParameterValueConstraint.SqliteJsonMemberIndexPath)
                        throw new InvalidOperationException("The bound integer selector lost its path constraint.");
                    occurrence++;
                });
                File.WriteAllText(Path.Combine(directory, $"sqlite-json-integer-selection-{source}-{receiver}.sql"),
                    "SELECT " + scoped.Render(projection.Node) + " AS n FROM " +
                    "(SELECT d,e,71 AS empty_result,-73 AS error_result FROM decimal_inputs) AS decimal_inputs");
                if (occurrence != (source == "bound" ? 1 : 0))
                    throw new InvalidOperationException("The selector was bound more than once or outside the parameter path.");
            }
        }
        var bag = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("a"), Sql.Literal(7)),
            Sql.JsonEntry(Sql.Literal("b"), Sql.Literal(9)));
        var sequence = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("ids"),
            Sql.JsonArray(Sql.Literal(long.MinValue), Sql.Literal(9007199254740993L),
                Sql.Literal(9007199254740992L), Sql.Literal((long?)null)).NullOnNull()),
            Sql.JsonEntry(Sql.Literal("bag"), bag));
        foreach (var (name, selector) in new[] {
            ("wide", "$.ids[*] ? (@ == 9007199254740993)"), ("low", "$.ids[0 to 1] ? (@ < 0)"),
            ("multiple", "$.ids[0 to 1]"), ("member", "$.bag.* ? (@ == 7)"), ("empty", "$.bag.* ? (@ == 8)"),
            ("null", "$.ids[last to last]"), ("strict", "strict $.absent[*]") })
        {
            var target = SqlTypes.NullableDecimalInteger;
            var valueResult = Sql.JsonValue(sequence, Sql.Literal(selector)).Returning(target);
            var queryResult = Sql.JsonQuery(sequence, Sql.Literal(selector)).Returning(target);
            foreach (var (kind, field) in new[] { ("value", valueResult), ("query", queryResult),
                ("conditional", queryResult.WithConditionalWrapper()), ("array", queryResult.WithUnconditionalWrapper()) })
            {
                var result = field.DefaultOnEmpty(rows.Column("e", target)).DefaultOnError(rows.Column("r", target));
                File.WriteAllText(Path.Combine(directory, $"sqlite-json-integer-sequence-{name}-{kind}.sql"),
                    "SELECT " + writer.Render(result.Node) + " AS n FROM decimal_inputs");
            }
        }
        Reject(Sql.JsonValue(sequence, Sql.Literal("$.ids[*].string()")).Returning(SqlTypes.DecimalInteger), "integer-domain");
        // The SQLite affinity of a stored column does not guarantee its storage class.
        var parameter = Sql.Param("converted", SqlTypes.Int64);
        var converted = new Field<long>(parameter.Type, new ParameterNode(parameter.Id, parameter.Type.Descriptor)
            { ConversionId = "fixture.custom-storage" }, ParameterValues.Empty);
        Reject(Sql.JsonValue(Sql.JsonArray(converted), rowPath).Returning(SqlTypes.DecimalInteger), "integer-domain");
        Reject(Sql.JsonValue(Sql.JsonArray(rows.Column("e", SqlTypes.Int64)), rowPath)
            .Returning(SqlTypes.DecimalInteger), "integer-domain");
        Reject(Sql.JsonQuery(Sql.JsonArray(Sql.Literal(1L), Sql.Literal(ulong.MaxValue)), rowPath)
            .Returning(SqlTypes.NullableDecimalInteger), "integer-domain");
        Reject(Sql.JsonQuery(document, Sql.Literal("$.n.bigint() ? (exists (@)).abs()")).Returning(SqlTypes.DecimalInteger), "integer-domain");
        var unbounded = query.Returning(SqlTypes.NullableDecimal);
        File.WriteAllText(Path.Combine(directory, "sqlite-json-decimal-unbounded.sql"),
            "SELECT " + writer.Render(unbounded.DefaultOnEmpty(rows.Column("e", SqlTypes.NullableDecimal))
                .DefaultOnError(rows.Column("r", SqlTypes.NullableDecimal)).Node) + " FROM decimal_inputs");
        var storedDecimal = Sql.JsonValue(document, path).Returning(SqlTypes.NullableDecimal);
        File.WriteAllText(Path.Combine(directory, "sqlite-json-decimal-stored-string.sql"),
            "SELECT " + writer.Render(storedDecimal.DefaultOnEmpty(rows.Column("e", SqlTypes.NullableDecimal))
                .DefaultOnError(rows.Column("r", SqlTypes.NullableDecimal)).Node) + " FROM decimal_inputs");
        var precisionOnly = Sql.JsonValue(document, Sql.Literal("$.n.abs()")).Returning(SqlTypes.NullableDecimal.Precision(3));
        File.WriteAllText(Path.Combine(directory, "sqlite-json-decimal-default-scale.sql"),
            "SELECT " + writer.Render(precisionOnly.Node) + " FROM decimal_inputs");
        foreach (var (label, selected) in new[] { ("strict", "strict $.n ? (@.type() == \"number\")"),
            ("lax", "$.n ? (!(@.type() != \"number\")) ? (exists (@))") })
        {
            var filtered = Sql.JsonValue(document, Sql.Literal(selected));
            EmitFiltered("decimal", SqlTypes.NullableDecimal);
            EmitFiltered("float32", SqlTypes.NullableFloat32);
            EmitFiltered("float64", SqlTypes.NullableFloat64);
            void EmitFiltered<T>(string type, SqlType<T> descriptor)
            {
                var result = filtered.Returning(descriptor).DefaultOnEmpty(rows.Column("e", descriptor))
                    .DefaultOnError(rows.Column("r", descriptor));
                File.WriteAllText(Path.Combine(directory, $"sqlite-json-number-filter-{label}-{type}.sql"),
                    "SELECT " + writer.Render(result.Node) + " FROM decimal_inputs");
            }
        }
        foreach (var resets in new[] { "$.n ? (@.type() != \"number\")", "$.n ? (@.type() == \"number\").type()",
            "$.n ? (@.type() == \"number\").value", "$.n ? ((@.value > 0) is unknown)" })
        {
            var opaque = Sql.JsonValue(document, Sql.Literal(resets));
            Reject(opaque.Returning(SqlTypes.NullableFloat64), "floating-domain");
        }
        Reject(query.Returning(SqlTypes.NullableDecimal.Precision(29, 2)), "returning");

        void Reject<T>(Field<T> field, string reason)
        {
            try { writer.Render(field.Node); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "document.sqlite.json-path." + reason) { return; }
            throw new InvalidOperationException("An unproved decimal result reached SQLite: " + reason);
        }
    }
}
