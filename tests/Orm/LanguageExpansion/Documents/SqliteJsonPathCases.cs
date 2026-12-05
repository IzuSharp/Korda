using Korda.Orm;

internal static class SqliteJsonPathCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite);
        var type = Sql.NullableJsonType;
        var doc = Sql.Value(Sql.Param("input", type));
        var empty = Sql.Value(Sql.Param("empty", type));
        var error = Sql.Value(Sql.Param("error", type));
        Field<T> Tick<T>(string name, Field<T> value) =>
            Sql.Function(new SqlFunctionSignature<T>(Sql.Name(name), value.Type, "fixture.tick",
                RoutineVolatility.Volatile, value.TypeDescriptor), value);

        var vector = Table.Define(Sql.Name("input_rows")).Column("v", type);
        var input = Tick("tick_doc", vector);
        var path = Sql.Literal("$.n", SqlTypes.Text);
        var value = Sql.JsonValue(input, path).Returning(type);
        var query = Sql.JsonQuery(input, path).Returning(type);
        var defaultEmpty = Tick("tick_empty", empty);
        var defaultError = Tick("tick_error", error);
        foreach (var (name, field) in new[] { ("value", value), ("query", query) })
        {
            Emit(name, field, doc);
            Emit(name + "-defaults", field.DefaultOnEmpty(defaultEmpty).DefaultOnError(defaultError), doc, empty, error);
            Emit(name + "-error-empty", field.ErrorOnEmpty().NullOnError(), doc);
            Emit(name + "-error-error", field.NullOnEmpty().ErrorOnError(), doc);
        }
        var text = Sql.JsonValue(input, path).Returning(SqlTypes.NullableText);
        var emptyText = Sql.Value(Sql.Param("empty_text", SqlTypes.NullableText));
        var errorText = Sql.Value(Sql.Param("error_text", SqlTypes.NullableText));
        Emit("text-defaults", text.DefaultOnEmpty(Tick("tick_empty", emptyText)).DefaultOnError(Tick("tick_error", errorText)),
            doc, emptyText, errorText);
        var emptyBoolean = Sql.Value(Sql.Param("empty_boolean", SqlTypes.NullableBoolean));
        var errorBoolean = Sql.Value(Sql.Param("error_boolean", SqlTypes.NullableBoolean));
        foreach (var (name, pathValue) in new[] { ("boolean", "$.n"), ("boolean-sequence", "$.n[*]") })
        {
            var flag = Sql.JsonValue(input, Sql.Literal(pathValue, SqlTypes.Text)).Returning(SqlTypes.NullableBoolean);
            Emit(name + "-defaults", flag.DefaultOnEmpty(Tick("tick_empty", emptyBoolean)).DefaultOnError(Tick("tick_error", errorBoolean)),
                doc, emptyBoolean, errorBoolean);
            Emit(name + "-error-empty", flag.ErrorOnEmpty().NullOnError(), doc);
            Emit(name + "-error-error", flag.NullOnEmpty().ErrorOnError(), doc);
        }
        TypedValue("uuid", SqlTypes.NullableUuid);
        TypedValue("int8", SqlTypes.NullableInt8);
        TypedValue("uint8", SqlTypes.NullableUInt8);
        TypedValue("uint16", SqlTypes.NullableUInt16);
        TypedValue("uint32", SqlTypes.NullableUInt32);
        TypedValue("int16", SqlTypes.NullableInt16);
        TypedValue("int32", SqlTypes.NullableInt32);
        TypedValue("int64", SqlTypes.NullableInt64);
        void TypedValue<T>(string name, SqlType<T> resultType)
        {
            var onEmpty = Sql.Value(Sql.Param("empty_" + name, resultType));
            var onError = Sql.Value(Sql.Param("error_" + name, resultType));
            foreach (var (label, literal) in new[] { (name, "$.n"), (name + "-sequence", "$.n[*]") })
            {
                var result = Sql.JsonValue(input, Sql.Literal(literal, SqlTypes.Text)).Returning(resultType);
                Emit(label + "-defaults", result.DefaultOnEmpty(Tick("tick_empty", onEmpty)).DefaultOnError(Tick("tick_error", onError)),
                    doc, onEmpty, onError);
                Emit(label + "-error", result.ErrorOnError(), doc);
            }
        }
        TypedQuery("uuid", SqlTypes.NullableUuid);
        TypedQuery("boolean", SqlTypes.NullableBoolean);
        TypedQuery("int8", SqlTypes.NullableInt8);
        TypedQuery("uint8", SqlTypes.NullableUInt8);
        TypedQuery("uint16", SqlTypes.NullableUInt16);
        TypedQuery("uint32", SqlTypes.NullableUInt32);
        TypedQuery("int16", SqlTypes.NullableInt16);
        TypedQuery("int32", SqlTypes.NullableInt32);
        TypedQuery("int64", SqlTypes.NullableInt64);
        void TypedQuery<T>(string name, SqlType<T> resultType)
        {
            var onEmpty = Sql.Value(Sql.Param("empty_" + name, resultType));
            var onError = Sql.Value(Sql.Param("error_" + name, resultType));
            foreach (var (label, literal) in new[] { (name, "$.n"), (name + "-sequence", "$.n[*]") })
            {
                var result = Sql.JsonQuery(input, Sql.Literal(literal, SqlTypes.Text)).Returning(resultType);
                foreach (var (wrapper, wrapped) in new[] { ("conditional", result.WithConditionalWrapper()), ("plain", result.WithoutWrapper()),
                    ("unconditional", result.WithUnconditionalWrapper()) })
                    Emit("query-" + label + "-" + wrapper, wrapped.DefaultOnEmpty(Tick("tick_empty", onEmpty)).DefaultOnError(Tick("tick_error", onError)),
                        doc, onEmpty, onError);
                Emit("query-" + label + "-containers", result.WithJsonOnEmpty(JsonPathOutcome.EmptyArray).WithJsonOnError(JsonPathOutcome.EmptyObject), doc);
            }
        }
        var emptyWord = Tick("tick_empty", emptyText);
        var errorWord = Tick("tick_error", errorText);
        Emit("word-fallbacks", text.DefaultOnEmpty(Sql.TrimNullable(emptyWord))
            .DefaultOnError(Sql.ReplaceNullable(errorWord, Sql.Literal((string?)"x", SqlTypes.NullableText))), doc, emptyText, errorText);
        var start = Sql.Literal((int?)2, SqlTypes.NullableInt32);
        var length = Sql.Literal((int?)1, SqlTypes.NullableInt32);
        Emit("slice-fallbacks", text.Default(Sql.SubstringNullable(emptyWord, start)).OnEmpty()
            .Default(Sql.SubstringNullable(errorWord, start, length)).OnError(), doc, emptyText, errorText);
        Emit("length-fallbacks", Sql.JsonValue(input, path).Returning(SqlTypes.NullableInt32)
            .DefaultOnEmpty(Sql.CharLengthNullable(emptyWord)).DefaultOnError(Sql.CharLengthNullable(errorWord)), doc, emptyText, errorText);
        var pick = Sql.Value(Sql.Param("pick", SqlTypes.Int32));
        var first = Tick("tick_first", emptyText);
        var next = Tick("tick_next", errorText);
        var choice = Sql.Case().When(pick.Gt(Sql.Literal(0)), first).Else(next);
        Emit("composed-case", text.DefaultOnEmpty(choice).DefaultOnError(Tick("tick_error", errorText)), doc, pick, emptyText, errorText, errorText);
        Emit("composed-coalesce", text.DefaultOnEmpty(Sql.Coalesce(first, next).Cast(SqlTypes.NullableText)), doc, emptyText, errorText);
        Emit("nested-volatile", Sql.JsonValue(Tick("tick_doc", Tick("tick_inner", vector)), path).Returning(SqlTypes.NullableText), doc);
        var serialized = Sql.JsonQuery(input, path).Returning(SqlTypes.NullableText);
        Emit("serialized-defaults", serialized.DefaultOnEmpty(Tick("tick_empty", emptyText)).DefaultOnError(Tick("tick_error", errorText)),
            doc, emptyText, errorText);
        Emit("serialized-error-empty", serialized.ErrorOnEmpty().NullOnError(), doc);
        Emit("serialized-error-error", serialized.NullOnEmpty().ErrorOnError(), doc);
        Emit("serialized-wrapped", serialized.WithUnconditionalWrapper(), doc);
        Emit("text-error-empty", text.ErrorOnEmpty().NullOnError(), doc);
        Emit("text-error-error", text.NullOnEmpty().ErrorOnError(), doc);
        Emit("conditional", query.WithConditionalWrapper(), doc);
        Emit("without", query.WithoutWrapper(), doc);
        Emit("wrapped", query.WithUnconditionalWrapper(), doc);
        Emit("query-containers", query.WithJsonOnEmpty(JsonPathOutcome.EmptyArray).WithJsonOnError(JsonPathOutcome.EmptyObject), doc);
        Emit("index", Sql.JsonQuery(input, Sql.Literal("$.items[0].x", SqlTypes.Text)).WithConditionalWrapper(), doc);
        Emit("quoted", Sql.JsonValue(input,
            Sql.Literal("$.\"a.b\"[0].\"x\\\"y\".\"雪\".\"O'Reilly\".\"\"", SqlTypes.Text)).Returning(SqlTypes.NullableText), doc);
        Emit("last", Sql.JsonQuery(input, Sql.Literal("$.items[last]", SqlTypes.Text)).Returning(type), doc);
        Emit("before-last", Sql.JsonValue(input,
            Sql.Literal("$.items[ last - 1 ][last-0].\"a.b\"", SqlTypes.Text)).Returning(SqlTypes.NullableText)
            .ErrorOnError().DefaultOnEmpty(Sql.Literal("missing", SqlTypes.NullableText)), doc);
        Emit("padded-index", Sql.JsonValue(input, Sql.Literal("$.items[ 0 ][\t1 ]", SqlTypes.Text)).Returning(type), doc);
        Emit("quoted-star", Sql.JsonQuery(input, Sql.Literal("$.\"*\"", SqlTypes.Text)).WithoutWrapper(), doc);
        var allItems = Sql.Literal("$.items[*]", SqlTypes.Text);
        var sequenceQuery = Sql.JsonQuery(input, allItems).Returning(SqlTypes.NullableText);
        var sequenceValue = Sql.JsonValue(input, allItems).Returning(SqlTypes.NullableText);
        foreach (var (label, result) in new[] { ("plain", sequenceQuery.WithoutWrapper()),
            ("conditional", sequenceQuery.WithConditionalWrapper()), ("unconditional", sequenceQuery.WithUnconditionalWrapper()),
            ("scalar", sequenceValue) })
            Emit("sequence-" + label, result.DefaultOnEmpty(Tick("tick_empty", emptyText)).DefaultOnError(Tick("tick_error", errorText)),
                doc, emptyText, errorText);
        Emit("sequence-json", Sql.JsonQuery(input, allItems).Returning(type).WithConditionalWrapper(), doc);
        Emit("sequence-error", sequenceQuery.WithoutWrapper().ErrorOnError(), doc);
        Emit("sequence-root", Sql.JsonValue(input, Sql.Literal("$[*]", SqlTypes.Text)).Returning(SqlTypes.NullableText), doc);
        Emit("root", Sql.JsonValue(input, Sql.Literal("$", SqlTypes.Text)).Returning(type), doc);

        // The derived columns emitted by the lowering are named d and j. Neither may
        // capture an outer column used as a document or a correlated fallback.
        var outer = Table.Define(Sql.Name("outer_rows"));
        var d = outer.Column("d", type);
        var j = outer.Column("j", type);
        Emit("bound", Sql.JsonQuery(doc, path).WithUnconditionalWrapper(), doc);
        var parent = Table.Define(Sql.Name("default_parent"));
        var child = Table.Define(Sql.Name("default_child"));
        var threshold = parent.Column("parent_key", SqlTypes.Int32);
        var key = child.Column("child_key", SqlTypes.Int32);
        var childText = child.Column("child_word", SqlTypes.NullableText);
        var selected = Sql.Select(Tick("tick_child", childText)).From(child).Where(key.Gt(threshold))
            .OrderBy(key.Asc()).LimitLiteral(1);
        var parentValue = Sql.JsonValue(parent.Column("parent_doc", type), path).Returning(SqlTypes.NullableText);
        Emit("correlated-scalar", parentValue.DefaultOnEmpty(Sql.ScalarReference(selected))
            .DefaultOnError(Sql.Literal((string?)"invalid", SqlTypes.NullableText)));
        Reject(parentValue.DefaultOnEmpty(Sql.ScalarReference(Sql.Select(Tick("tick_child", childText))
            .From(child).OrderBy(key.Asc()).LimitLiteral(1))), "default");
        var keyed = Table.Define(Sql.Name("default_child"), [new TableKeyDefinition(["child_key"], false, true)]);
        var keyedId = keyed.Column("child_key", SqlTypes.Int32);
        var keyedWord = keyed.Column("child_word", SqlTypes.NullableText);
        var childDocument = keyed.Column("child_doc", type);
        var independentDocument = Sql.Scalar(Sql.Select(childDocument).From(keyed).Where(keyedId.Eq(Sql.Literal(1))));
        var rowDocument = Sql.Scalar(Sql.Select(Tick("tick_json_child", childDocument)).From(keyed)
            .Where(keyedId.Eq(threshold)).LimitLiteral(1));
        Emit("independent-source-document", Sql.JsonValue(independentDocument, path).NullOnError());
        Emit("independent-row-document", Sql.JsonQuery(rowDocument, path).NullOnEmpty());
        Reject(Sql.JsonValue(Sql.Scalar(Sql.Select(Tick("tick_json_child", childDocument)).From(keyed)
            .Where(keyedId.Eq(Sql.Literal(1)))), path).NullOnError(), "evaluation");
        var word = Sql.ScalarReference(Sql.Select(emptyText));
        var exact = Sql.ScalarReference(Sql.Select(keyedWord).From(keyed).Where(keyedId.Eq(Sql.Literal(2))));
        var orderedRows = Sql.Select(keyedWord).From(keyed);
        var ordered = Sql.ScalarReference(orderedRows.Where(Sql.Literal(int.MaxValue).Gt(keyedId))
            .OrderBy(keyedId.Asc()).LimitLiteral(1));
        var none = Sql.ScalarReference(Sql.Select(keyedWord).From(keyed).LimitLiteral(0));
        Emit("independent-empty", parentValue.DefaultOnEmpty(word).DefaultOnError(exact), emptyText);
        Emit("independent-error", parentValue.DefaultOnEmpty(none).DefaultOnError(ordered));
        Emit("independent-query", Sql.JsonQuery(parent.Column("parent_doc", type), path).Returning(SqlTypes.NullableText)
            .DefaultOnEmpty(exact).DefaultOnError(word), emptyText);
        Reject(parentValue.DefaultOnEmpty(Sql.ScalarReference(Sql.Select(childText).From(child)
            .OrderBy(key.Asc()).LimitLiteral(1))), "default");
        Reject(parentValue.DefaultOnError(Sql.ScalarReference(orderedRows.OrderBy(keyedId.Asc()).LimitLiteral(1))), "default");
        Reject(parentValue.DefaultOnEmpty(Sql.ScalarReference(orderedRows.Where(keyedId.Ge(Sql.Literal(0)))
            .OrderBy(keyedId.Asc()).LimitLiteral(1))), "default");
        var words = Table.Define(Sql.Name("default_ties"), [new TableKeyDefinition(["word"], false, true)]);
        Reject(parentValue.DefaultOnEmpty(Sql.ScalarReference(Sql.Select(words.Column("result", SqlTypes.NullableText)).From(words)
            .OrderBy(words.Column("word", SqlTypes.Text).Asc()).LimitLiteral(1))), "default");
        Reject(parentValue.DefaultOnEmpty(Sql.ScalarReference(Sql.Select(words.Column("result", SqlTypes.NullableText)).From(words)
            .Where(words.Column("word", SqlTypes.Text).Eq(Sql.Literal("a"))))), "default");
        Reject(parentValue.DefaultOnEmpty(Sql.ScalarReference(Sql.Select(words.Column("result", SqlTypes.NullableText)).From(words)
            .Where(words.Column("word", SqlTypes.Text).Eq(parent.Column("lookup", SqlTypes.Text))))), "default");
        Reject(parentValue.DefaultOnEmpty(Sql.ScalarReference(Sql.Select(keyedWord).From(keyed)
            .Where(keyedId.Eq(threshold)))), "default");
        Reject(parentValue.DefaultOnError(Sql.ScalarReference(Sql.Select(Tick("tick_child", keyedWord)).From(keyed)
            .Where(keyedId.Eq(Sql.Literal(1))))), "default");
        Emit("correlated", Sql.JsonValue(Tick("tick_doc", d), path).DefaultOnEmpty(Tick("tick_empty", j)));
        Emit("correlated-nested", Sql.JsonValue(Tick("tick_doc", Tick("tick_inner", d)), path)
            .Returning(SqlTypes.NullableText).DefaultOnEmpty(Tick("tick_empty", outer.Column("j", SqlTypes.NullableText))));

        foreach (var (label, expression) in new[] {
            ("members", "$.n"), ("nested-member", "$.n.v"), ("wildcard-members", "$[*].n"),
            ("mixed", "$.n[*].v"), ("nested-arrays", "$.n[*][*].v"),
            ("first", "$.n[0]"), ("last", "$.n[last]"), ("prior", "$.n[last-1]") })
        {
            var source = Sql.Literal(expression, SqlTypes.Text);
            Emit("lax-" + label, Sql.JsonQuery(input, source).WithConditionalWrapper().Returning(type), doc);
            Emit("lax-scalar-" + label, Sql.JsonValue(input, source).Returning(SqlTypes.NullableInt32)
                .DefaultOnEmpty(Sql.Literal((int?)17, SqlTypes.NullableInt32))
                .DefaultOnError(Sql.Literal((int?)19, SqlTypes.NullableInt32)), doc);
        }
        foreach (var (label, expression) in new[] {
            ("first", "$[0 to 2]"), ("tail", "$[last-1 to last]"), ("clipped", "$[last-7 to 2]"),
            ("reversed", "$[1 to 0]"), ("duplicates", "$[0,0,1]"), ("list", "$[2,0 to 1,last-1]"),
            ("negative", "$[-1 to 1]"), ("overflow-edge", "$[last-2147483647]"),
            ("member", " lax $.n[0 TO last] "), ("nested", "$.n[0 to 2].v") })
        {
            var source = Sql.Literal(expression, SqlTypes.Text);
            Emit("range-" + label, Sql.JsonQuery(input, source).WithConditionalWrapper().Returning(type), doc);
            Emit("range-scalar-" + label, Sql.JsonValue(input, source).Returning(SqlTypes.NullableInt32)
                .DefaultOnEmpty(Sql.Literal((int?)-19, SqlTypes.NullableInt32))
                .DefaultOnError(Sql.Literal((int?)-17, SqlTypes.NullableInt32)), doc);
        }
        foreach (var (label, expression) in new[] {
            ("member", " StRiCt $.n "), ("mixed", "strict $[*].n"), ("element", "strict $[0]"),
            ("array", "strict $[*]"), ("range", "strict $[0 to last]"), ("invalid-range", "strict $[1 to 0]"),
            ("list", "strict $[0,2,0]"), ("nested", "strict $.n[*].v"),
            ("item-types", "$[*].TyPe()"), ("strict-item-sizes", "strict $[*].size()"),
            ("item-size", "$.size()"), ("item-size-type", "$.size().type()"),
            ("item-type-key", "$.\"type()\""),
            ("object-members", "$.*"), ("strict-object-members", "strict $.*"),
            ("names-in-arrays", "$.n[*].*"), ("strict-names-in-arrays", "strict $.n[*].*"),
            ("absolute", "$.AbS()"), ("floor", "$.floor()"), ("ceiling", "strict $.ceiling()"),
            ("numeric-members", "$.n.*.floor()"), ("numeric-failure", "$[*].ceiling().type()"),
            ("to-string-lax", "$.string()"), ("to-string", "strict $.string()"), ("to-boolean", "strict $.boolean()"),
            ("to-int", "strict $.integer()"), ("to-bigint", "strict $.bigint()"),
            ("array-int", "$.integer()"), ("mixed-methods", "$[*].floor().string()"),
            ("has-a", "$ ? (exists (@.a))"), ("missing-a", "$ ? (!(exists (@.a)))"),
            ("strict-has-a", "strict $ ? (exists (@.a))"), ("strict-missing-a", "strict $ ? (!exists (@.a))"),
            ("filtered-value", "$[*] ? (exists (@.\"a.b\")).\"a.b\""),
            ("numeric-filter", "$ ? (@.type() == \"number\")"), ("filter-chain", "$ ? (@.type() <> \"number\") ? (((exists (@.a))))"),
            ("filter-null", "$ ? (@ == null)"), ("filter-present", "$ ? (@ != null)"),
            ("filter-true", "$ ? (@ == true)"), ("filter-unequal", "$ ? (@ != true)"),
            ("filter-negated", "$ ? (!(@ == true))"), ("filter-unknown", "$ ? ((@ == true) is unknown)"),
            ("strict-filter-unknown", "strict $ ? ((@ == true) IS UNKNOWN)"),
            ("known-bool", "$ ? (!((@ == true) is unknown))"),
            ("decimal-equal", "$ ? (@ == 9007199254740993.000000004)"),
            ("decimal-order", "$ ? (@ > -0.0300)"), ("text-before", "$ ? (@ < \"é\")"),
            ("text-after", "$ ? (@ > \"😀\")"), ("unknown-number", "$ ? ((@ == 12) is unknown)"),
            ("known-word", "$ ? (!((@ < \"a\") is unknown))"),
            ("number-after-null", "$ ? (@ != null) ? (@ >= 1.2500)"),
            ("member-number", "$ ? (@.n > 1.2500)"), ("strict-member-number", "strict $ ? (@.n > 1.2500)"),
            ("member-text", "$ ? (@.n <= \"pear\")"), ("member-bool", "$ ? (@.n != true)"),
            ("member-null", "$ ? (@.n == null)"), ("member-negative", "$ ? (!(@.n > 1.2500))"),
            ("strict-member-unknown", "strict $ ? ((@.n > 1.2500) is unknown)"),
            ("member-quoted", "$ ? (@.\"q\\\"name\" == 17)"), ("member-type-name", "$ ? (@.type == \"word\")"),
            ("nested-member-filter", "$.n[*] ? (@.score >= 9007199254740993.000000004)"),
            ("member-and-item", "$ ? (@.n > 0) ? (@.type() == \"object\") ? (@ != null)"),
            ("strict-known-member", "strict $ ? (!((exists (@.a)) is unknown))"),
            ("unknown-negated", "strict $ ? ((!exists (@.a)) is unknown)"),
            ("strict-unknown-member", "strict $ ? ((exists (@.a)) is unknown)"),
            ("filter-int", "$ ? (exists (@.a)).a.integer()"),
            ("strict-array-filter", "strict $ ? (@.type() == \"array\")") })
        {
            var source = Sql.Literal(expression, SqlTypes.Text);
            Emit("strict-" + label, Sql.JsonQuery(input, source).WithUnconditionalWrapper().Returning(type)
                .WithJsonOnEmpty(JsonPathOutcome.EmptyArray).WithJsonOnError(JsonPathOutcome.EmptyObject), doc);
            Emit("strict-scalar-" + label, Sql.JsonValue(input, source).Returning(SqlTypes.NullableInt32)
                .DefaultOnEmpty(Sql.Literal((int?)-19, SqlTypes.NullableInt32))
                .DefaultOnError(Sql.Literal((int?)-17, SqlTypes.NullableInt32)), doc);
        }
        Emit("absolute-number-spelling", Sql.JsonValue(input, Sql.Literal("$.abs()", SqlTypes.Text))
            .Returning(SqlTypes.NullableText), doc);
        foreach (var invalid in new[] { "$ ? (@ == 01)", "$ ? (@ >= 1E+)", "$ ? (@ >= 1e131072)", "$ ? (@ >= true)", "$ ? (@ == TRUE)", "$ ? (!@ == true)", "$ ? (@ == true is unknown)", "$ ? ((@ == true) isunknown)", "$ ? (exists(@.1))", "$ ? (@.type() == \"a\\u0000b\")", "$ ? (exists(@.a)", "$ ? (@.type() = 0)", "$.integer(3)", "$.boolean(1)", "$.abs(3)", "$.floor(1)", "$.**", "$[*].**", "$[**]", "$.type(1)", "$.typo()", "$.n[*].", "$[0,]", "$[,0]", "$[1to2]", "$[0 TOlast]", "$..x", "$[01]", "$[4294967296]", "!", "$[x]", "$[ ]", "$[last+1]", "$[last--1]", "$[last-01]", "$[#-1]" })
            Reject(Sql.JsonQuery(input, Sql.Literal(invalid, SqlTypes.Text)).NullOnEmpty(), "path");
        var parameterPath = Sql.Value(Sql.Param("path", SqlTypes.Text));
        var boundValue = Sql.JsonValue(input, parameterPath).Returning(SqlTypes.NullableText)
            .DefaultOnEmpty(Sql.Literal((string?)"empty", SqlTypes.NullableText))
            .DefaultOnError(Sql.Literal((string?)"error", SqlTypes.NullableText));
        Emit("parameter-value", boundValue, doc, parameterPath);
        Emit("parameter-query", Sql.JsonQuery(input, parameterPath).WithConditionalWrapper().Returning(type), doc, parameterPath);
        var pathColumn = Table.Define(Sql.Name("paths")).Column("path", SqlTypes.Text);
        Reject(Sql.JsonValue(input, Tick("tick_path", Sql.Literal("$.n", SqlTypes.Text))).Returning(type), "path");
        var aggregatePath = Sql.Aggregate(new SqlFunctionSignature<string>(Sql.Name("group_path"), SqlTypes.Text,
            "fixture.tick", RoutineVolatility.Volatile, SqlTypes.Text.Descriptor), pathColumn);
        Reject(Sql.JsonValue(input, aggregatePath).Returning(type), "path");
        Reject(Sql.JsonValue(input, path).Returning(SqlTypes.NullableFloat32), "floating-domain");
        Reject(Sql.JsonQuery(input, Sql.Literal("$.n.floor()")).Returning(SqlTypes.DecimalInteger), "integer-domain");
        Reject(Sql.JsonValue(input, path).Returning(SqlTypes.NullableDate), "temporal-domain");
        Reject(Sql.JsonQuery(Sql.JsonArray(Sql.Value("not a timestamp")), Sql.Literal("$[0]"))
            .Returning(SqlTypes.NullableTimestamp), "temporal-domain");
        var stamp = Sql.Value(Sql.Param("stamp", SqlTypes.NullableTimestamp));
        var nested = Sql.JsonObject(
            Sql.JsonEntry(Sql.Literal("v.key"), Sql.JsonArray(Sql.Literal("other"), stamp)),
            Sql.JsonEntry(Sql.Literal("v"), Sql.Literal("unverified")));
        foreach (var (label, lookup) in new[] { ("index", "$.\"v.key\"[1]"), ("last", "strict $.\"v.key\"[last]") })
        {
            var selectedValue = Sql.JsonValue(nested, Sql.Literal(lookup)).Returning(SqlTypes.NullableTimestamp.Precision(3));
            var selectedQuery = Sql.JsonQuery(nested, Sql.Literal(lookup)).Returning(SqlTypes.NullableTimestamp.Precision(3))
                .WithConditionalWrapper();
            var slots = new List<ParameterNode>();
            var nestedWriter = new TestWriter(profile, slots.Add);
            File.WriteAllText(Path.Combine(directory, "sqlite-path-temporal-" + label + ".sql"), "SELECT " + nestedWriter.Render(selectedValue.Node));
            File.WriteAllText(Path.Combine(directory, "sqlite-path-temporal-query-" + label + ".sql"), "SELECT " + nestedWriter.Render(selectedQuery.Node));
            if (slots.Count != 2 || slots.Any(slot => slot != stamp.Node))
                throw new InvalidOperationException("Each temporal expression must bind the selected parameter once.");
        }
        var secondStamp = Sql.Value(Sql.Param("other_stamp", SqlTypes.NullableTimestamp));
        void DynamicTemporal<TSource, TResult>(string name, SqlType<TSource> source, SqlType<TResult> result)
        {
            var field = Sql.Value(Sql.Param(name + "_input", source));
            var calendar = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"), Sql.JsonArray(field).NullOnNull()));
            var emptyValue = Sql.Value(Sql.Param(name + "_empty", result));
            var errorValue = Sql.Value(Sql.Param(name + "_error", result));
            string[] valuePaths = ["$.v[0]", "$.\"v\"[0]", "$.missing", "strict $.missing", "$.v", "$", "$.v[1]"];
            string[] queryPaths = ["$", "$[0]", "$[0][0]", "$[1]", "strict $[1]", "$.missing", "strict $.missing"];
            var nestedArrays = Sql.JsonArray(Sql.JsonArray(field).NullOnNull()).NullOnNull();
            foreach (var form in new[] { "value", "query", "conditional", "unconditional" })
            {
                Write("bound", parameterPath);
                Write("column", Tick("observed_path", pathColumn));
                var literals = form == "value" ? valuePaths : queryPaths;
                for (int i = 0; i < literals.Length; i++) Write("literal-" + i, Sql.Literal(literals[i]));

                void Write(string label, Field<string> selector)
                {
                    var projection = form == "value" ? Sql.JsonValue(calendar, selector).Returning(result) :
                        Sql.JsonQuery(nestedArrays, selector).Returning(result);
                    if (form == "conditional") projection = projection.WithConditionalWrapper();
                    if (form == "unconditional") projection = projection.WithUnconditionalWrapper();
                    var expression = projection.DefaultOnEmpty(emptyValue).DefaultOnError(errorValue);
                    var captures = new List<ParameterNode>();
                    string rendered = new TestWriter(profile, captures.Add).Render(expression.Node);
                    if (captures.Count != (label == "bound" ? 4 : 3) || captures[0] != field.Node ||
                        captures[^2] != emptyValue.Node || captures[^1] != errorValue.Node)
                        throw new InvalidOperationException("A temporal selector changed parameter order.");
                    File.WriteAllText(Path.Combine(directory, $"sqlite-temporal-dynamic-{name}-{label}-{form}.sql"), "SELECT " + rendered +
                        (label == "column" ? " FROM paths ORDER BY id" : ""));
                }
            }
            if (result.Descriptor != SqlTypes.NullableDate.Descriptor)
                Reject(Sql.JsonValue(calendar, Sql.Literal("$.v.size()")).Returning(result), "temporal-domain");
            Reject(Sql.JsonQuery(Sql.JsonArray(field, field), parameterPath).Returning(result), "temporal-domain");
            Reject(Sql.JsonQuery(calendar, parameterPath).Returning(result), "temporal-domain");
            Reject(Sql.JsonValue(Sql.JsonArray(field, Sql.Literal("unverified")), parameterPath).Returning(result), "temporal-domain");
        }
        DynamicTemporal("date", SqlTypes.NullableDate, SqlTypes.NullableDate);
        DynamicTemporal("time", SqlTypes.NullableTime, SqlTypes.NullableTime.Precision(3));
        DynamicTemporal("timestamp", SqlTypes.NullableTimestamp, SqlTypes.NullableTimestamp.Precision(3));
        DynamicTemporal("date-as-stamp", SqlTypes.NullableDate, SqlTypes.NullableTimestamp.Precision(3));
        DynamicTemporal("stamp-as-date", SqlTypes.NullableTimestamp, SqlTypes.NullableDate);
        DynamicTemporal("utc", SqlTypes.NullableTimestampTz, SqlTypes.NullableTimestampTz.Precision(3));
        var localDate = Sql.JsonArray(Sql.Value(Sql.Param("date_only", SqlTypes.Date)));
        var utcInstant = Sql.JsonArray(Sql.Value(Sql.Param("utc_instant", SqlTypes.TimestampTz)));
        Reject(Sql.JsonQuery(localDate, Sql.Literal("$[0]")).Returning(SqlTypes.NullableTimestampTz), "temporal-domain");
        Reject(Sql.JsonValue(utcInstant, Sql.Literal("$[0]")).Returning(SqlTypes.NullableTimestamp), "temporal-domain");
        var stampPick = Table.Define(Sql.Name("stamp_choices")).Column("pick", SqlTypes.Int32);
        var choose = Tick("tick_pick", stampPick);
        var left = Sql.JsonArray(stamp);
        var right = Sql.JsonArray(secondStamp);
        var stampPath = Sql.Literal("$[0]");
        var timestamp = SqlTypes.NullableTimestamp.Precision(3);
        var searched = Sql.Case().When(choose.Eq(Sql.One()), left).Else(right);
        var simple = Sql.Case(choose).When(Sql.One(), left).Else(right);
        var firstStamp = Sql.Case().When(choose.Eq(Sql.One()), left).End().Coalesce(right);
        Field<JsonText> TimestampDocument(Field<DateTime?> field) =>
            Sql.JsonObject(Sql.JsonEntry(Sql.Literal("stamp"), Sql.JsonArray(field).NullOnNull()));
        var fieldPath = Sql.Literal("$.stamp[0]");
        var fieldSearched = TimestampDocument(Sql.Case().When(choose.Eq(Sql.One()), stamp).Else(secondStamp));
        var fieldSimple = TimestampDocument(Sql.Case(choose).When(Sql.One(), stamp).Else(secondStamp));
        var fieldCoalesced = TimestampDocument(Sql.Coalesce(Sql.Case().When(choose.Eq(Sql.One()), stamp).End(), secondStamp));
        foreach (var (label, selectedStamp, temporalPath) in new[] {
            ("searched", searched, stampPath), ("simple", simple, stampPath), ("coalesced", firstStamp, stampPath),
            ("field-searched", fieldSearched, fieldPath), ("field-simple", fieldSimple, fieldPath), ("field-coalesced", fieldCoalesced, fieldPath) })
        foreach (var (receiver, projection) in new[] { ("value", Sql.JsonValue(selectedStamp, temporalPath)), ("query", Sql.JsonQuery(selectedStamp, temporalPath)) })
        {
            var slots = new List<ParameterNode>();
            var sql = new TestWriter(profile, slots.Add).Render(projection.Returning(timestamp).NullOnError().Node);
            if (!slots.SequenceEqual(new[] { stamp.Node, secondStamp.Node }))
                throw new InvalidOperationException("A conditional temporal document changed capture order.");
            File.WriteAllText(Path.Combine(directory, $"sqlite-temporal-choice-{label}-{receiver}.sql"),
                "SELECT " + sql + " FROM stamp_choices ORDER BY i");
        }
        var unknown = Sql.Case().When(stampPick.Eq(Sql.One()), left).Else(Sql.JsonArray(Sql.Literal("unproven")));
        Reject(Sql.JsonValue(unknown, stampPath).Returning(timestamp), "temporal-domain");
        var uncorrelated = Sql.Case().When(Tick("tick_pick", Sql.One()).Eq(Sql.One()), left).Else(right);
        Reject(Sql.JsonQuery(uncorrelated, stampPath).Returning(timestamp), "evaluation");
        var unprovedField = TimestampDocument(Sql.Case().When(stampPick.Eq(Sql.One()), stamp)
            .Else(Table.Define(Sql.Name("stamp_choices")).Column("unverified", SqlTypes.NullableTimestamp)));
        Reject(Sql.JsonValue(unprovedField, fieldPath).Returning(timestamp), "temporal-domain");
        var utc = Sql.Value(Sql.Param("utc", SqlTypes.NullableTimestampTz));
        var utcPath = Sql.Literal("$[0]");
        var utcArray = Sql.JsonArray(utc);
        for (int precision = 0; precision <= 6; precision++)
        {
            var target = SqlTypes.NullableTimestampTz.Precision(precision);
            var utcFallback = Sql.Value(Sql.Param("utcFallback", target));
            var utcSource = Sql.Value(Sql.Param("utcSource", target));
            var facetDocument = Sql.JsonArray(utcSource);
            var widened = Sql.JsonQuery(facetDocument, utcPath).Returning(SqlTypes.NullableTimestampTz);
            var rounded = Sql.JsonValue(facetDocument, utcPath).Returning(SqlTypes.NullableTimestampTz.Precision(0));
            foreach (var (label, field) in new[] { ("widen", widened), ("round", rounded) })
            {
                var slots = new List<ParameterNode>();
                var sql = new TestWriter(profile, slots.Add).Render(field.Node);
                if (!slots.SequenceEqual(new[] { utcSource.Node }))
                    throw new InvalidOperationException("The temporal constructor must bind its source once.");
                File.WriteAllText(Path.Combine(directory, $"sqlite-path-utc-{label}-{precision}.sql"), "SELECT " + sql);
            }
            var valueResult = Sql.JsonValue(utcArray, Sql.Literal("$[0] ? (@ != null)")).Returning(target)
                .DefaultOnEmpty(utcFallback);
            var queryResult = Sql.JsonQuery(utcArray, utcPath).Returning(target)
                .DefaultOnError(utcFallback);
            foreach (var (label, field) in new[] { ("value", valueResult), ("query", queryResult) })
            {
                var slots = new List<ParameterNode>();
                var writer = new TestWriter(profile, slots.Add);
                var sql = "SELECT " + writer.Render(field.Node);
                if (field.TypeDescriptor != target.Descriptor || !slots.SequenceEqual(new[] { utc.Node, utcFallback.Node }))
                    throw new InvalidOperationException("The UTC result changed its precision or parameter order.");
                File.WriteAllText(Path.Combine(directory, $"sqlite-path-utc-{label}-{precision}.sql"), sql);
            }
        }
        Reject(Sql.JsonValue(input, path).Returning(SqlTypes.NullableTimestampTz), "temporal-domain");
        Reject(Sql.JsonValue(Sql.JsonArray(stamp), utcPath).Returning(SqlTypes.NullableTimestampTz), "temporal-domain");
        Reject(Sql.JsonQuery(utcArray, utcPath).Returning(SqlTypes.NullableTimestamp), "temporal-domain");
        Reject(Sql.JsonValue(nested, Sql.Literal("$.v")).Returning(SqlTypes.NullableTimestamp), "temporal-domain");
        Reject(Sql.JsonValue(Sql.JsonArray(stamp, Sql.Literal("other")), Sql.Literal("$[*]"))
            .Returning(SqlTypes.NullableTimestamp), "temporal-domain");
        Reject(Sql.JsonQuery(Sql.JsonArray(Sql.Literal((string?)null, SqlTypes.NullableText), stamp).AbsentOnNull(),
            Sql.Literal("$[1]")).Returning(SqlTypes.NullableTimestamp), "temporal-domain");
        Reject(Sql.JsonValue(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"), stamp), Sql.JsonEntry(Sql.Literal("v"), Sql.Literal("other"))),
            Sql.Literal("$.v")).Returning(SqlTypes.NullableTimestamp), "temporal-domain");
        Reject(Sql.JsonValue(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"), stamp), Sql.JsonEntry(Sql.Literal("other"), Tick("unused", stamp))),
            Sql.Literal("$.v")).Returning(SqlTypes.NullableTimestamp), "temporal-domain");
        var constructed = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.JsonArray(Sql.Literal(7))));
        var paths = new[] { ("present", "$.n[0]"), ("missing", "$.absent"), ("error", "strict $.absent") };
        foreach (var (state, literal) in paths)
        {
            var itemPath = Sql.Literal(literal);
            foreach (var (name, field) in new[] { ("value", Sql.JsonValue(constructed, itemPath)), ("query", Sql.JsonQuery(constructed, itemPath)) })
            {
                string label = "independent-constructor-" + name + "-" + state;
                Emit(label + "-null-empty", field.NullOnEmpty());
                Emit(label + "-error-empty", field.ErrorOnEmpty());
                Emit(label + "-null-error", field.NullOnError());
                Emit(label + "-error-error", field.ErrorOnError());
            }
        }
        Emit("constructor-observed", Sql.JsonValue(Sql.JsonArray(input), Sql.Literal("$[0]")).NullOnError(), doc);
        Reject(Sql.JsonValue(Sql.JsonArray(Tick("tick_doc", doc)), path).NullOnEmpty(), "evaluation");
        var getter = Sql.JsonGetAttribute(Tick("tick_empty", empty), Sql.Literal("fallback"));
        Emit("getter-value-empty", value.Default(getter).OnEmpty(), doc, empty);
        Emit("getter-value-error", value.Default(getter).OnError(), doc, empty);
        Emit("getter-query-empty", query.DefaultOnEmpty(getter), doc, empty);
        Emit("getter-query-error", query.DefaultOnError(getter), doc, empty);
        var groupTable = Table.Define(Sql.Name("policy_groups"));
        var groupValue = groupTable.Column("n", SqlTypes.Int32);
        var firstItem = Sql.Literal("$[0]");
        var fixedArray = Sql.JsonArray(Sql.Select(Sql.Literal(7)));
        Emit("independent-array-query", Sql.JsonValue(fixedArray, firstItem).ErrorOnEmpty());
        var orderedArray = Sql.JsonArray(Sql.Select(groupValue).From(groupTable).OrderBy(groupValue.Desc()));
        Emit("independent-ordered-array-query", Sql.JsonQuery(orderedArray, firstItem).NullOnError());
        var grouped = Sql.JsonArrayAgg(Tick("tick_group", groupValue));
        Emit("independent-grouped-array", Sql.JsonQuery(grouped, firstItem).NullOnEmpty());
        Reject(Sql.JsonQuery(Sql.JsonArrayAgg(Sql.Literal(7)), firstItem).NullOnEmpty(), "evaluation");
        Reject(Sql.JsonQuery(Sql.JsonArrayAgg(groupValue).Over(), firstItem).NullOnEmpty(), "evaluation");
        var nestedResult = Sql.JsonGetAttribute(doc, Sql.Literal("nested"));
        Emit("independent-getter-input", Sql.JsonValue(nestedResult, path).ErrorOnEmpty(), doc);
        var integerInput = Sql.Value(Sql.Param("float_source", SqlTypes.NullableInt64));
        var fallbackReal = Sql.Value(Sql.Param("float_default", SqlTypes.NullableFloat64));
        var numericDocument = Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.JsonArray(integerInput).NullOnNull()));
        var numericPath = Sql.Literal("$.n[0]");
        var floatingValue = Sql.JsonValue(numericDocument, numericPath).Returning(SqlTypes.NullableFloat64);
        var floatingQuery = Sql.JsonQuery(numericDocument, numericPath).Returning(SqlTypes.NullableFloat64);
        Emit("independent-float-value", floatingValue.DefaultOnError(fallbackReal), integerInput, fallbackReal);
        Emit("independent-float-query", floatingQuery.DefaultOnError(fallbackReal), integerInput, fallbackReal);
        Emit("independent-float-wrapped", floatingQuery.WithUnconditionalWrapper().DefaultOnError(fallbackReal),
            integerInput, fallbackReal);
        Emit("independent-float-absent", Sql.JsonValue(Sql.JsonArray(), Sql.Literal("$[0]"))
            .Returning(SqlTypes.NullableFloat64).Default(fallbackReal).OnEmpty(), fallbackReal);
        var half = Sql.JsonValue(Sql.JsonArray(Sql.Literal(0.5)), Sql.Literal("$[0]")).Returning(SqlTypes.NullableFloat64);
        Emit("independent-float-literal", half);
        Reject(Sql.JsonValue(input, path).Returning(SqlTypes.NullableFloat64), "floating-domain");
        var singleFallback = Sql.Value(Sql.Param("single_default", SqlTypes.NullableFloat32));
        Emit("independent-single-constructed", Sql.JsonValue(numericDocument, numericPath)
            .Returning(SqlTypes.NullableFloat32).DefaultOnError(singleFallback), integerInput, singleFallback);
        Emit("independent-single-missing", Sql.JsonValue(Sql.JsonArray(), Sql.Literal("$[0]"))
            .Returning(SqlTypes.NullableFloat32).Default(singleFallback).OnEmpty(), singleFallback);
        Emit("float-single-stored", Sql.JsonQuery(input, path).Returning(SqlTypes.NullableFloat32)
            .DefaultOnError(singleFallback), doc, singleFallback);
        Emit("independent-float-single-root", Sql.JsonQuery(doc, Sql.Literal("$")).Returning(SqlTypes.NullableFloat32)
            .DefaultOnError(singleFallback), doc, singleFallback);
        foreach (string method in new[] { "abs", "floor", "ceiling", "size", "integer", "bigint" })
        {
            var methodPath = Sql.Literal("$.v." + method + "()");
            foreach (var (name, field) in new[] { ("value", Sql.JsonValue(doc, methodPath)), ("query", Sql.JsonQuery(doc, methodPath)) })
            {
                Emit($"independent-numeric-item-{name}-{method}-float64", field.Returning(SqlTypes.NullableFloat64)
                    .DefaultOnError(fallbackReal), doc, fallbackReal);
                Emit($"independent-numeric-item-{name}-{method}-float32", field.Returning(SqlTypes.NullableFloat32)
                    .DefaultOnError(singleFallback), doc, singleFallback);
            }
        }
        foreach (var (label, expression) in new[] {
            ("item", "$.v ? (@ != null)"), ("member", "$.rows[*] ? (@.keep == true).v"),
            ("strict", "strict $.v[*] ? (@ > 0)"), ("type", "$.v.type()"),
            ("string", "$.v.string()"), ("boolean", "$.v.boolean()"), ("regex", "$.v ? (@ like_regex \"^NaN$\")") })
        {
            var projected = Sql.JsonQuery(doc, Sql.Literal(expression, SqlTypes.Text));
            var emptySingle = Sql.Value(Sql.Param("empty_single", SqlTypes.NullableFloat32));
            var emptyDouble = Sql.Value(Sql.Param("empty_double", SqlTypes.NullableFloat64));
            Emit("independent-float-path-" + label + "-float32", projected.Returning(SqlTypes.NullableFloat32)
                .DefaultOnEmpty(emptySingle).DefaultOnError(singleFallback), doc, emptySingle, singleFallback);
            Emit("independent-float-path-" + label + "-float64", projected.Returning(SqlTypes.NullableFloat64)
                .DefaultOnEmpty(emptyDouble).DefaultOnError(fallbackReal), doc, emptyDouble, fallbackReal);
        }
        Reject(Sql.JsonValue(doc, Sql.Literal("$.v.string()")).Returning(SqlTypes.NullableFloat64), "floating-domain");
        var stored = Sql.JsonQuery(input, path).Returning(SqlTypes.NullableFloat64);
        Emit("float-stored", stored.DefaultOnError(fallbackReal), doc, fallbackReal);
        Emit("float-stored-wrapped", stored.WithUnconditionalWrapper().DefaultOnError(fallbackReal), doc, fallbackReal);
        Emit("independent-float-root", Sql.JsonQuery(doc, Sql.Literal("$")).Returning(SqlTypes.NullableFloat64)
            .DefaultOnError(fallbackReal), doc, fallbackReal);
        Reject(Sql.JsonQuery(Tick("tick_doc", doc), path).Returning(SqlTypes.NullableFloat64), "evaluation");
        Reject(Sql.JsonValue(Sql.JsonArray(Sql.Literal(1.0000000000000002)), Sql.Literal("$[0]"))
            .Returning(SqlTypes.NullableFloat64), "floating-domain");
        var required = Sql.JsonValue(doc, path).Returning(SqlTypes.Int64);
        var requiredJson = Sql.JsonQuery(doc, path).Returning(Sql.JsonType);
        WriteRequired("int64", required, SqlTypes.Int64);
        WriteRequired("json", requiredJson, Sql.JsonType);
        WriteRequired("int64-default", required.DefaultOnEmpty(Sql.Literal(13L)).DefaultOnError(Sql.Literal(-7L)), SqlTypes.Int64);

        void WriteRequired<T>(string label, Field<T> field, SqlType<T> target)
        {
            if (field.TypeDescriptor != target.Descriptor || target.Descriptor.Nullability != SqlNullability.NonNull)
                throw new InvalidOperationException("The required result descriptor changed: " + label);
            var slots = new List<ParameterNode>();
            var sql = new TestWriter(profile, slots.Add).Render(field.Node);
            if (slots is not [var capture] || capture != doc.Node)
                throw new InvalidOperationException("The required result changed document capture: " + label);
            File.WriteAllText(Path.Combine(directory, "sqlite-path-required-" + label + ".sql"), "SELECT " + sql);
        }
        foreach (var invalid in new[] { "$.\"unterminated", "$.\"x\\q\"", "$.\"\\uD800\"", "$.\"a\nb\"", "$.\"one\"two" })
            Reject(Sql.JsonValue(input, Sql.Literal(invalid, SqlTypes.Text)).Returning(type), "path");

        Reject(Sql.JsonValue(Tick("tick_doc", doc), path).Returning(type), "evaluation");
        var aggregate = Sql.Aggregate(new SqlFunctionSignature<JsonText?>(Sql.Name("group_json"), type, "fixture.tick",
            RoutineVolatility.Volatile, type.Descriptor), doc);
        Reject(value.DefaultOnEmpty(Sql.JsonGetAttribute(aggregate, Sql.Literal("fallback"))), "default");
        Reject(value.DefaultOnError(aggregate), "default");
        Reject(value.DefaultOnError(Sql.Coalesce(aggregate, empty)), "default");
        Reject(text.Default(Sql.SubstringNullable(emptyWord, Sql.Max(start))).OnEmpty(), "default");
        Reject(text.Default(Sql.SubstringNullable(errorWord, Sql.RowNumber().Over().Cast(SqlTypes.NullableInt32))).OnError(), "default");
        Reject(Sql.JsonValue(Tick("tick_doc", Tick("tick_inner", doc)), path).Returning(type), "evaluation");
        Reject(value, "profile", profile with { MinimumVersion = new Version(3, 40) });
        var caps = ExpansionCatalog.Describe(profile);
        foreach (var receiver in new[] { "json-value", "json-query" })
        {
            foreach (var operation in new[] { "document.returning", "document." + receiver })
            {
                if (caps.Require(operation, "sqlite." + receiver + ".required-result") is not
                    { State: SqlCapabilityState.Emulated, LoweringRuleId: "document.sqlite.json1-required-result" })
                    throw new InvalidOperationException("Missing required SQLite result: " + receiver);
                var temporalRule = caps.Require(operation, "sqlite." + receiver + ".typed-temporal-choice");
                if (temporalRule is not { State: SqlCapabilityState.Emulated, Phase: ExpansionPhase.Dialect,
                        LoweringRuleId: "document.sqlite.json1-typed-temporal" } ||
                    !temporalRule.ValidatorIds.Contains("document.sqlite.json-path.temporal-domain"))
                    throw new InvalidOperationException("Missing the conditional temporal result rule for " + receiver);
            }
        }
        foreach (var id in new[] { "document.null-on-empty", "document.error-on-empty", "document.null-on-error", "document.error-on-error" })
        {
            var entry = caps.Require(id, "default");
            if (entry is not { State: SqlCapabilityState.Emulated, Phase: ExpansionPhase.Dialect,
                    LoweringRuleId: "document.sqlite.json1-path-outcome" } ||
                !entry.ValidatorIds.Contains("document.sqlite.json-path.evaluation"))
                throw new InvalidOperationException("Missing validated SQLite path outcome: " + id);
        }
        foreach (var id in new[] { "document.default-on-empty", "document.default-on-error" })
        {
            var entry = caps.Require(id, "default");
            if (entry is not { State: SqlCapabilityState.Emulated, Phase: ExpansionPhase.Dialect,
                    LoweringRuleId: "document.sqlite.json1-lazy-default" } ||
                !entry.ValidatorIds.Contains("document.sqlite.json-path.default"))
                throw new InvalidOperationException("Missing lazy SQLite path fallback: " + id);
        }
        foreach (var id in new[] { "document.json-value", "document.json-query", "document.returning", "document.null-on-empty",
            "document.error-on-empty", "document.default-on-empty", "document.null-on-error", "document.error-on-error", "document.default-on-error" })
        {
            if (id != "document.json-value" && caps.Require(id, "sqlite.json-query.bound-member-index.nullable-text").State != SqlCapabilityState.Emulated ||
                id != "document.json-query" && caps.Require(id, "sqlite.json-value.bound-member-index.nullable-text").State != SqlCapabilityState.Emulated)
                throw new InvalidOperationException("Missing bound SQLite JSON path capability for " + id);
            foreach (string receiver in new[] { "json-query", "json-value" })
                if ((id == "document." + receiver || id is not ("document.json-value" or "document.json-query")) &&
                    new[] { "float32", "float64" }.Any(width =>
                        caps.Require(id, $"sqlite.{receiver}.numeric-item-result.nullable-{width}").State != SqlCapabilityState.Emulated))
                    throw new InvalidOperationException("Missing SQLite floating path method capability for " + id);
            if (id != "document.json-value" && new[] { "stored-single-target", "stored-bound-member-index" }.Any(scope =>
                caps.Require(id, "sqlite.json-query." + scope + ".nullable-float64").State != SqlCapabilityState.Emulated ||
                caps.Require(id, "sqlite.json-query." + scope + ".nullable-float32").State != SqlCapabilityState.Emulated))
                throw new InvalidOperationException("Missing SQLite stored JSON floating result capability for " + id);
            foreach (string pathScope in new[] { "single-target", "terminal-array", "array-steps", "array-subscripts", "strict-steps" })
            {
                if (caps.Require(id, "sqlite.json-path." + pathScope + ".nullable-json").State != SqlCapabilityState.Emulated ||
                    id != "document.json-value" && new[] { "text", "boolean", "int16", "int32", "int64", "uuid" }.Any(typeId =>
                        caps.Require(id, "sqlite.json-query." + pathScope + ".nullable-" + typeId).State != SqlCapabilityState.Emulated) ||
                    id != "document.json-query" && (caps.Require(id, "sqlite.json-value." + pathScope + ".nullable-text").State != SqlCapabilityState.Emulated ||
                        new[] { "boolean", "int16", "int32", "int64", "uuid" }.Any(typeId =>
                            caps.Require(id, "sqlite.json-value." + pathScope + ".nullable-" + typeId).State != SqlCapabilityState.Emulated)))
                    throw new InvalidOperationException("Missing SQLite JSON1 capability for " + id);
            }
        }

        void Emit<T>(string label, Field<T> field, params IField[] parameters)
        {
            var slots = new List<ParameterNode>();
            var writer = new TestWriter(profile, slots.Add);
            bool useVector = !label.StartsWith("independent-", StringComparison.Ordinal) &&
                label is not ("correlated" or "correlated-nested" or "correlated-scalar" or "bound");
            var sql = useVector
                ? "WITH input_rows(v) AS (SELECT " + writer.Render(doc.Node) + ") SELECT " + writer.Render(field.Node) + " FROM input_rows"
                : "SELECT " + writer.Render(field.Node);
            var expectedType = typeof(T) == typeof(string) ? SqlTypes.NullableText.Descriptor :
                typeof(T) == typeof(bool?) ? SqlTypes.NullableBoolean.Descriptor :
                typeof(T) == typeof(float?) ? SqlTypes.NullableFloat32.Descriptor :
                typeof(T) == typeof(double?) ? SqlTypes.NullableFloat64.Descriptor :
                typeof(T) == typeof(sbyte?) ? SqlTypes.NullableInt8.Descriptor :
                typeof(T) == typeof(byte?) ? SqlTypes.NullableUInt8.Descriptor :
                typeof(T) == typeof(ushort?) ? SqlTypes.NullableUInt16.Descriptor :
                typeof(T) == typeof(uint?) ? SqlTypes.NullableUInt32.Descriptor :
                typeof(T) == typeof(short?) ? SqlTypes.NullableInt16.Descriptor :
                typeof(T) == typeof(int?) ? SqlTypes.NullableInt32.Descriptor :
                typeof(T) == typeof(long?) ? SqlTypes.NullableInt64.Descriptor :
                typeof(T) == typeof(Guid?) ? SqlTypes.NullableUuid.Descriptor : type.Descriptor;
            var expectedSlots = parameters.Select(f => (ParameterNode)QueryProjection.Payload(f).Node).ToArray();
            if (label.StartsWith("parameter-", StringComparison.Ordinal))
                expectedSlots[1] = expectedSlots[1] with { Constraint = ParameterValueConstraint.SqliteJsonMemberIndexPath };
            if (field.TypeDescriptor != expectedType || !slots.SequenceEqual(expectedSlots))
                throw new InvalidOperationException("SQLite JSON output descriptor or physical parameter sequence changed: " + label);
            File.WriteAllText(Path.Combine(directory, "sqlite-path-" + label + ".sql"), sql);
        }

        void Reject<T>(Field<T> field, string reason, SqlProfile? other = null)
        {
            var writer = new TestWriter(other ?? profile, _ => throw new InvalidOperationException("Visited a rejected operand"));
            try { writer.Render(field.Node); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "document.sqlite.json-path." + reason) { return; }
            throw new InvalidOperationException("Expected rejected SQLite JSON " + reason);
        }
    }
}
