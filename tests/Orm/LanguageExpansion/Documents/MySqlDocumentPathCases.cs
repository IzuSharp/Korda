using Korda.Orm;

internal static class MySqlDocumentPathCases
{
    internal static void Run(string directory, params DatabaseFamily[] families)
    {
        foreach (var family in families)
        {
            var declared = ExpansionFixtureProfiles.For(family);
            var profile = declared with {
                MinimumVersion = new Version(declared.MinimumVersion.Major, declared.MinimumVersion.Minor, 0),
                MaximumExclusive = new Version(declared.MaximumExclusive.Major, declared.MaximumExclusive.Minor, 0, 0)
            };
            var caps = ExpansionCatalog.Describe(profile);
            if (caps.Require("document.json-query", "json-query.singular-path.json").State != SqlCapabilityState.Emulated ||
                caps.Require("document.default-on-empty", "json-value.singular-path.bound-json-default").State != SqlCapabilityState.Emulated ||
                caps.Require("document.json-value", "json-value.singular-path.correlated-default").ReasonId != "document.json-table-path.default-scope")
                throw new Exception("Missing JSON path representation or effect-specific capability.");
            MySqlOutcomeRuleCases.Run(profile);
            JsonQueryNumberCases.Write(directory, profile);
            MySqlConstructedWireCases.Write(directory, family, profile);
            MySqlJsonCharacterCases.Write(directory, family, profile);
            MySqlJsonQueryCharacterCases.Write(directory, family, profile);
            MySqlJsonBinaryCases.Write(directory, profile with { Rules = new ColumnRules(), Placeholders = PlaceholderStyle.Named });
            MySqlJsonUuidCases.Write(directory, family, profile with { Rules = new ColumnRules(), Placeholders = PlaceholderStyle.Named });
            var document = Sql.Param("payload", Sql.NullableJsonType);
            var input = Sql.Value(document);
            var path = Sql.Literal("$.n", SqlTypes.Text);
            var query = Sql.JsonQuery(input, path).Returning(Sql.NullableJsonType);
            var source = Table.Define(Sql.Name("member_source")).As("j");
            var payload = source.Column("payload", Sql.NullableJsonType);
            var nestedPath = Sql.Literal("$.n.k");
            ColumnCase("text", Sql.JsonValue(payload, nestedPath).Returning(SqlTypes.NullableText)
                .DefaultOnEmpty(Sql.Literal("missing", SqlTypes.NullableText)).DefaultOnError(Sql.Literal("invalid", SqlTypes.NullableText)));
            ColumnCase("query", Sql.JsonQuery(payload, nestedPath).Returning(Sql.NullableJsonType).WithoutWrapper());
            ColumnCase("wrapped", Sql.JsonQuery(payload, nestedPath).Returning(Sql.NullableJsonType).WithConditionalWrapper());
            ColumnCase("signed", Sql.JsonValue(payload, nestedPath).Returning(SqlTypes.NullableInt32)
                .DefaultOnEmpty(Sql.Literal((int?)-91)).DefaultOnError(Sql.Literal((int?)-97)));

            var storedPath = source.Column("selector", SqlTypes.Text);
            ColumnCase("row-path-value", Sql.JsonValue(payload, storedPath).Returning(SqlTypes.NullableText)
                .DefaultOnEmpty(Sql.Literal("missing", SqlTypes.NullableText)).DefaultOnError(Sql.Literal("invalid", SqlTypes.NullableText)));
            ColumnCase("row-path-wrapped", Sql.JsonQuery(payload, storedPath).Returning(Sql.NullableJsonType)
                .WithUnconditionalWrapper().NullOnEmpty().NullOnError());

            var rowQueryText = Sql.JsonQuery(payload, storedPath).Returning(SqlTypes.NullableText);
            ColumnCase("query-serialized", rowQueryText.WithoutWrapper()
                .DefaultOnEmpty(source.Column("fallback", SqlTypes.NullableText)).NullOnError(), true);
            ColumnCase("query-serialized-wrapped", rowQueryText.WithUnconditionalWrapper().NullOnEmpty().NullOnError(), true);
            ColumnCase("query-serialized-fixed", Sql.JsonQuery(payload, Sql.Literal("$.s")).Returning(SqlTypes.NullableText)
                .WithoutWrapper().DefaultOnEmpty(source.Column("fallback", SqlTypes.NullableText)).NullOnError(), true);
            ColumnCase("query-serialized-invalid", rowQueryText.NullOnEmpty().NullOnError(), false);
            ColumnCase("query-serialized-fixed-invalid", Sql.JsonQuery(payload, Sql.Literal("$.s")).Returning(SqlTypes.Text)
                .WithoutWrapper().NullOnEmpty().NullOnError(), false);

            var selectorParameter = Sql.Param("stored_selector", SqlTypes.Text);
            foreach (bool capturePath in new[] { false, true })
            {
                var json = capturePath ? payload : input;
                var selector = capturePath ? Sql.Value(selectorParameter) : storedPath;
                var field = Sql.JsonValue(json, selector).Returning(SqlTypes.NullableText)
                    .DefaultOnEmpty(Sql.Literal("missing", SqlTypes.NullableText)).DefaultOnError(Sql.Literal("invalid", SqlTypes.NullableText));
                Write("-row-with-", field, false);
                Write("-query-row-with-", Sql.JsonQuery(json, selector).Returning(SqlTypes.NullableText)
                    .WithoutWrapper().DefaultOnEmpty(source.Column("fallback", SqlTypes.NullableText)).NullOnError(), true);

                void Write(string suffix, Field<string?> expression, bool validOnly)
                {
                    var id = source.Column("id", SqlTypes.Int32);
                    var select = Sql.Select(expression).From(source);
                    if (validOnly) select = select.Where(id.Lt(Sql.Literal(10)));
                    select = select.OrderBy(id.Asc());
                    var rendered = SqlRenderer.Render(select, profile with { Rules = new ColumnRules(), Placeholders = PlaceholderStyle.Named });
                    var occurrences = rendered.Parameters;
                    var expected = capturePath ? ParameterValueConstraint.MySqlJsonMemberIndexPath : ParameterValueConstraint.None;
                    if (occurrences.IsEmpty || occurrences.Any(p => p.Slot != (capturePath ? selectorParameter.Id : document.Id) ||
                        p.Constraint != expected || p.Type != (capturePath ? SqlTypes.Text.Descriptor : Sql.NullableJsonType.Descriptor)))
                        throw new InvalidOperationException("The hybrid path changed the input handle, descriptor or constraint.");
                    string sql = rendered.Sql;
                    foreach (var occurrence in occurrences.Reverse())
                        sql = sql.Replace("@" + occurrence.Name, "?", StringComparison.Ordinal);
                    string name = Path.Combine(directory, family + suffix + (capturePath ? "path" : "document"));
                    File.WriteAllText(name + ".sql", sql);
                    File.WriteAllText(name + ".parameters", occurrences.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }

            var mixedColumnPath = Sql.Literal("$.items[0].v");
            ColumnCase("indexed-text", Sql.JsonValue(payload, mixedColumnPath).Returning(SqlTypes.NullableText)
                .DefaultOnEmpty(Sql.Literal("missing", SqlTypes.NullableText)).DefaultOnError(Sql.Literal("invalid", SqlTypes.NullableText)));
            ColumnCase("indexed-query", Sql.JsonQuery(payload, mixedColumnPath).Returning(Sql.NullableJsonType).WithoutWrapper());

            var wildcard = Sql.Literal("strict $.items[*].v");
            ColumnCase("strict-wildcard", Sql.JsonValue(payload, wildcard).Returning(SqlTypes.NullableText)
                .DefaultOnEmpty(Sql.Literal("missing", SqlTypes.NullableText)).DefaultOnError(Sql.Literal("invalid", SqlTypes.NullableText)));

            foreach (var (label, selector) in new[] {
                ("mixed-index", "$.items[0].v"), ("wildcard-member", "$.items[*].v"),
                ("last-index", "$.items[*].v[0]"), ("last-type", "$.items[*].v.type()"),
                ("last-size", "$.items[*].v.size()"), ("two-wildcards", "$.items[*][*].v"),
                ("strict-member", "strict $.items[*].v") })
                ColumnCase("wrapped-" + label, Sql.JsonQuery(payload, Sql.Literal(selector))
                    .Returning(Sql.NullableJsonType).WithUnconditionalWrapper().NullOnError());

            foreach (var (label, selector) in new[] {
                ("lax", "$.items[*] ? (@.ok == true).v"),
                ("strict", "strict $.items[*] ? (@.ok == true).v"),
                ("negated", "$.items[*] ? (@.ok != true).v"),
                ("null", "$.items[*] ? (@.ok == null).v") })
            {
                var filter = Sql.Literal(selector);
                ColumnCase("filter-" + label, Sql.JsonQuery(payload, filter)
                    .Returning(Sql.NullableJsonType).WithUnconditionalWrapper()
                    .NullOnEmpty().NullOnError());
            }

            var storedSelect = Sql.Select(payload.As("payload"), storedPath.As("selector")).From(source).AsTable("info");
            var storedRows = Sql.Unnest(SqlTypes.Text, "$.items[0]").As("info", "selector");
            RejectStoredRelation(storedSelect, storedSelect.Column("payload", Sql.NullableJsonType), storedSelect.Column("selector", SqlTypes.Text));
            RejectStoredRelation(storedRows, input, storedRows.Column("selector", SqlTypes.Text));

            void RejectStoredRelation(TableLike relation, Field<JsonText?> columnDocument, Field<string> columnSelector)
            {
                try
                {
                    var q = Sql.Select(Sql.JsonValue(columnDocument, columnSelector).NullOnError()).From(relation);
                    SqlRenderer.Render(q, profile with { Rules = new ColumnRules() });
                    throw new InvalidDataException("A computed relation was mistaken for a named selector table.");
                }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                    error.Operation == "document.json-table-path.path-parameter") { }
            }

            if (family == DatabaseFamily.MariaDb)
            {
                var derivedSource = Sql.Select(payload.As("payload")).From(source).AsTable("member_view");
                CheckUnavailable(derivedSource, derivedSource.Column("payload", Sql.NullableJsonType));
                var tableFunction = Sql.JsonTable(Sql.JsonArray(Sql.JsonObject()), "$[*]")
                    .As("member_function", Sql.DocumentColumn("payload", Sql.NullableJsonType).Path("$"));
                CheckUnavailable(tableFunction, tableFunction.Column("payload", Sql.NullableJsonType));

                void CheckUnavailable(TableLike relation, Field<JsonText?> field)
                {
                    var result = Sql.JsonQuery(field, nestedPath).Returning(Sql.NullableJsonType).WithConditionalWrapper();
                    try
                    {
                        SqlRenderer.Render(Sql.Select(result).From(relation), profile with { Rules = new ColumnRules() });
                        throw new Exception("The wrapped member sequence accepted an unproved relation.");
                    }
                    catch (KordaOrmException miss) when (miss is { Code: "KORM-DIALECT-001",
                        Operation: "document.json-table-path.member-column-wrapper" }) { }
                }
            }

            void ColumnCase<T>(string label, Field<T> expression, bool? validRows = null)
            {
                var id = source.Column("id", SqlTypes.Int32);
                var selected = Sql.Select(expression).From(source);
                if (validRows.HasValue) selected = selected.Where(validRows.Value ? id.Lt(Sql.Literal(10)) : id.Eq(Sql.Literal(10)));
                selected = selected.OrderBy(id.Asc());
                var render = profile with { Rules = new ColumnRules() };
                var rendered = SqlRenderer.Render(selected, render);
                if (!rendered.Parameters.IsEmpty || !rendered.Sql.Contains("`j`.`payload`"))
                    throw new Exception("A JSON column input was rebound or captured as an argument.");
                File.WriteAllText(Path.Combine(directory, family + "-column-chain-" + label + ".sql"), rendered.Sql);
            }

            Targets("int8", SqlTypes.NullableInt8);
            Targets("uint8", SqlTypes.NullableUInt8);
            Targets("uint16", SqlTypes.NullableUInt16);
            Targets("uint32", SqlTypes.NullableUInt32);
            Targets("uint64", SqlTypes.NullableUInt64);
            Targets("float32", SqlTypes.NullableFloat32);
            Targets("float64", SqlTypes.NullableFloat64);
            Targets("decimal", SqlTypes.Define<decimal?>(SqlTypes.NullableDecimal.Descriptor with { Facets = new(Precision: 9, Scale: 2) }));
            Targets("date", SqlTypes.NullableDate);
            for (int precision = 0; precision <= 6; precision++)
            {
                Targets("time-" + precision, SqlTypes.Define<TimeOnly?>(SqlTypes.NullableTime.Descriptor with { Facets = new(Precision: precision) }));
                Targets("timestamp-" + precision, SqlTypes.Define<DateTime?>(SqlTypes.NullableTimestamp.Descriptor with { Facets = new(Precision: precision) }));
            }
            void Targets<T>(string name, SqlType<T?> target) where T : struct
            {
                foreach (string mode in new[] { "lax", "strict" })
                {
                    var value = Sql.JsonValue(input, Sql.Literal(mode + " $.n.k")).Returning(target);
                    Emit("member-target-" + name + "-" + mode, value.NullOnEmpty().ErrorOnError());
                }
            }

            foreach (var outside in new[] {
                profile with { MinimumVersion = new Version(profile.MinimumVersion.Major, profile.MinimumVersion.Minor - 1, 0) },
                profile with { MaximumExclusive = new Version(profile.MaximumExclusive.Major, profile.MaximumExclusive.Minor, 0, 1) }
            })
            {
                void Outside<T>(Field<T> expression, string reason)
                {
                    try { new TestWriter(outside, _ => throw new Exception("Out-of-range profile visited a bind.")).Render(expression.Node); }
                    catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == reason) { return; }
                    throw new Exception("An unverified version entered path lowering.");
                }
                Outside(query.NullOnEmpty(), "document.json-table-path.version");
                if (family == DatabaseFamily.MySql)
                    Outside(Sql.JsonValue(input,path).Returning(SqlTypes.NullableInt64), "document.mysql.json-value.version");
                else
                    Outside(Sql.JsonValue(input, path).Returning(SqlTypes.NullableInt32), "document.json-table-path.version");
            }
            Emit("query", query.WithoutWrapper().NullOnEmpty().ErrorOnError());
            var serialized = query.Returning(SqlTypes.NullableText);
            Emit("serialized", serialized.WithoutWrapper().NullOnEmpty().ErrorOnError());
            Emit("serialized-wrapped", serialized.WithUnconditionalWrapper().WithJsonOnEmpty(JsonPathOutcome.EmptyObject).NullOnError());
            Emit("serialized-error-empty", serialized.ErrorOnEmpty().NullOnError());
            var textEmpty = Sql.Param("missingText", SqlTypes.NullableText);
            var boundEmpty = serialized.DefaultOnEmpty(Sql.Value(textEmpty)).ErrorOnError();
            var textSlots = new List<SlotId>();
            var textSql = new TestWriter(profile, parameter => textSlots.Add(parameter.Slot)).Render(boundEmpty.Node);
            if (!textSlots.SequenceEqual(new[] { document.Id, textEmpty.Id }))
                throw new Exception("The text fallback and document must have one ordered physical bind each.");
            File.WriteAllText(Path.Combine(directory, family + "-path-serialized-default.sql"), "SELECT " + textSql);
            foreach (string option in new[] { "json-query", "returning", "error-on-empty", "error-on-error", "null-on-empty", "null-on-error", "default-on-empty" })
                if (caps.Require("document." + option, "json-query.singular-path.serialized-text").State != SqlCapabilityState.Emulated)
                    throw new InvalidOperationException("Missing nullable SQL text result for " + option);
            Emit("quoted-member", Sql.JsonQuery(input, Sql.Literal("$.\"o'clock.🍑\"", SqlTypes.Text)).NullOnEmpty());
            var escaped = Sql.Literal("$.\"a\\\"b\".\"slash\\\\key\"[1]", SqlTypes.Text);
            Emit("escaped-members", Sql.JsonQuery(input, escaped).NullOnEmpty());
            var sqlEscapes = profile with { Settings = profile.Settings.Remove("NO_BACKSLASH_ESCAPES") };
            try
            {
                new TestWriter(sqlEscapes, _ => throw new Exception("A rejected escaped path consumed its document.")).Render(
                    Sql.JsonQuery(input, escaped).NullOnEmpty().Node);
                throw new Exception("An escaped JSON member entered a profile with unverified SQL string spelling.");
            }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "document.json-table-path.path-spelling") { }
            var encoded = Sql.Literal("$.\"\\ud83d\\ude42\\u002fkey\"", SqlTypes.Text);
            Emit("unicode-member", Sql.JsonValue(input, encoded).Returning(SqlTypes.NullableText).NullOnEmpty());
            var control = Sql.Literal("$.\"cut\\u0000\\tkey\"", SqlTypes.Text);
            Emit("control-member", Sql.JsonQuery(input, control).NullOnEmpty());
            var last = Sql.Literal("$.n[last]", SqlTypes.Text);
            Emit("last", Sql.JsonQuery(input, last).NullOnEmpty());
            var nested = Sql.Literal("$.\"a\\\".b\"[ last - 1 ][\tlast-0 ].\"x.y\"", SqlTypes.Text);
            Emit("before-last", Sql.JsonValue(input, nested).Returning(SqlTypes.NullableText)
                .DefaultOnEmpty(Sql.Literal("missing", SqlTypes.NullableText)).ErrorOnError());
            Emit("padded-index", Sql.JsonQuery(input, Sql.Literal("$.n[ 0 ][\t1 ]", SqlTypes.Text)).NullOnEmpty());
            Emit("large-index", Sql.JsonQuery(input, Sql.Literal("$.n[last-2147483647]", SqlTypes.Text)).NullOnEmpty());
            foreach (var invalidIndex in new[] { "$[last+1]", "$[last--1]", "$[last-01]", "$[last-2147483648]", "$[0 to]", "$[#-1]", "$[-1]", "$[0,,1]", "$[0,1].a" })
                Reject(Sql.JsonQuery(input, Sql.Literal(invalidIndex, SqlTypes.Text)).NullOnEmpty(), "document.json-table-path.path-cardinality");
            foreach (var invalidPath in new[] { "$.\"bad\\q\"", "$.\"\\ud800\"", "$.\"a\\\"b\"[*].unexpected()" })
                Reject(Sql.JsonQuery(input, Sql.Literal(invalidPath, SqlTypes.Text)).NullOnEmpty(), "document.json-table-path.path-cardinality");
            foreach (string route in new[] { "json-query.root-subscripts.bound-or-literal.nullable-text", "json-value.root-subscripts.bound-or-literal.nullable-text",
                "json-path.root-subscripts.bound-or-literal.nullable-json" })
            {
                var roles = route.StartsWith("json-path.", StringComparison.Ordinal)
                    ? new[] { "json-value", "json-query", "returning", "null-on-empty", "null-on-error", "error-on-empty", "error-on-error" }
                    : new[] { route.StartsWith("json-value.", StringComparison.Ordinal) ? "json-value" : "json-query", "returning", "default-on-empty", "default-on-error" };
                foreach (string role in roles)
                    foreach (string shape in new[] { "root-subscripts", "strict-root-subscripts", "root-ascii-member", "strict-root-ascii-member" })
                    {
                        string variant = route.Replace(".root-subscripts.", "." + shape + ".", StringComparison.Ordinal);
                        if (caps.Require("document." + role, variant).State != SqlCapabilityState.Emulated)
                            throw new InvalidOperationException("Missing SQL/JSON path capability " + variant);
                    }
            }
            foreach (var (label, target) in new[] {
                ("first", "$[0 to 2]"), ("tail", "$[1 to last]"), ("last-two", "$[last-1 to last]"),
                ("clipped", "$[last-7 to 2]"), ("before", "$[0 to last-7]"), ("descending", "$[1 to 0]"),
                ("last-first", "$[last to 0]"), ("repeat", "$[0,0,1]"), ("mixed", "$[2,0 to 1,last-1]"),
                ("empty-middle", "$[0,2 to 1,0]"), ("negative", "$[-1 to 1]"), ("negative-first", "$[-2,0,1]"),
                ("strict-first", "strict $[0]"), ("strict-last", "strict $[last]"), ("strict-full", " StRiCt $[0 to last]"),
                ("strict-descending", "strict $[1 to 0]"), ("strict-beyond", "strict $[1 to 4]"), ("strict-negative", "strict $[-1 to 0]"),
                ("strict-repeat", "strict $[0,0]"), ("strict-mixed", "strict $[0,2,0]"), ("strict-wildcard", "strict $[*]") })
            {
                var rangePath = Sql.Literal(target);
                var missing = Sql.Literal("missing", SqlTypes.NullableText);
                var invalid = Sql.Literal("invalid", SqlTypes.NullableText);
                var rangeValue = Sql.JsonValue(input, rangePath).Returning(SqlTypes.NullableText);
                var rangeQuery = Sql.JsonQuery(input, rangePath).Returning(SqlTypes.NullableText);
                Emit("range-value-" + label, rangeValue.DefaultOnEmpty(missing).DefaultOnError(invalid));
                Emit("range-query-" + label, rangeQuery.WithConditionalWrapper().DefaultOnEmpty(missing).DefaultOnError(invalid));
                var jsonValue = Sql.JsonValue(input, rangePath).Returning(Sql.NullableJsonType);
                var jsonQuery = Sql.JsonQuery(input, rangePath).Returning(Sql.NullableJsonType);
                Emit("range-json-value-" + label, jsonValue.NullOnEmpty().NullOnError());
                Emit("range-json-query-" + label, jsonQuery.WithConditionalWrapper().NullOnEmpty().NullOnError());
                Emit("range-json-value-error-" + label, jsonValue.ErrorOnEmpty().ErrorOnError());
                Emit("range-json-query-error-" + label, jsonQuery.WithoutWrapper().ErrorOnEmpty().ErrorOnError());
            }
            foreach (var (label, pathText) in new[] { ("auto", "$.n"), ("lax", "lax $.n"),
                ("strict", "strict $.n"), ("upper", "$.N"), ("strict-upper", "strict $.N"), ("missing", "$.z") })
            {
                var field = Sql.Literal(pathText);
                var missing = Sql.Literal("missing", SqlTypes.NullableText);
                var invalid = Sql.Literal("invalid", SqlTypes.NullableText);
                Emit("member-value-" + label, Sql.JsonValue(input, field).Returning(SqlTypes.NullableText)
                    .DefaultOnEmpty(missing).DefaultOnError(invalid));
                Emit("member-query-" + label, Sql.JsonQuery(input, field).Returning(SqlTypes.NullableText).WithConditionalWrapper()
                    .DefaultOnEmpty(missing).DefaultOnError(invalid));
                var jsonValue = Sql.JsonValue(input, field).Returning(Sql.NullableJsonType);
                var jsonQuery = Sql.JsonQuery(input, field).Returning(Sql.NullableJsonType);
                Emit("member-json-value-" + label, jsonValue.NullOnEmpty().NullOnError());
                Emit("member-json-query-" + label, jsonQuery.WithConditionalWrapper().NullOnEmpty().NullOnError());
                Emit("member-json-value-error-" + label, jsonValue.ErrorOnEmpty().ErrorOnError());
                Emit("member-json-query-error-" + label, jsonQuery.WithoutWrapper().ErrorOnEmpty().ErrorOnError());
            }
            foreach (var (name, pathText) in new[] { ("nested", "$.n.k"), ("strict", "strict $.n.k"),
                ("three", "$.n.k.z"), ("subscript", "$.items[0].v"), ("strict-subscript", "strict $.items[0].v"),
                ("last-member", "lax $.items[last - 1].v"), ("last-index", "strict $.items[last]"),
                ("type", "$.type()"), ("upper-type", "$.TYPE()"), ("mixed-size-method", "$.SiZe()"), ("size", "$.size()"), ("size-strict", "strict $.size()"),
                ("wildcard", "$.items[*].v"), ("wildcard-strict", "strict $.items[*].v"),
                ("double-wildcard", "$[*][*]"), ("wildcard-type", "$.items[*].type()"),
                ("member-filter", "$.items[*] ? (@.ok == true).v"),
                ("member-filter-strict", "strict $.items[*] ? (@.ok == true).v"),
                ("current-boolean", "$ ? (@ == true)"), ("current-not-boolean", "$ ? (@ != true)"),
                ("strict-boolean", "strict $ ? (@ == true)"), ("not-null", "$ ? (@ != null)"),
                ("null-member", "$ ? (@.n == null)"), ("different-member", "$ ? (@.n != false)"),
                ("mixed-type", "$.items[0].v.type()"), ("mixed-size", "strict $.items[0].v.size()"), ("quoted", "lax $.\"a.b\".\"é\"") })
            {
                var field = Sql.Literal(pathText);
                var missing = Sql.Literal("missing", SqlTypes.NullableText);
                var invalid = Sql.Literal("invalid", SqlTypes.NullableText);
                Emit("chain-value-" + name, Sql.JsonValue(input, field).Returning(SqlTypes.NullableText)
                    .DefaultOnEmpty(missing).DefaultOnError(invalid));
                Emit("chain-query-" + name, Sql.JsonQuery(input, field).Returning(SqlTypes.NullableText)
                    .WithConditionalWrapper().DefaultOnEmpty(missing).DefaultOnError(invalid));
                var value = Sql.JsonValue(input, field).Returning(Sql.NullableJsonType);
                var integer = Sql.JsonValue(input, field).Returning(SqlTypes.NullableInt32);
                Emit("chain-int32-" + name, integer.DefaultOnEmpty(Sql.Literal((int?)-91)).DefaultOnError(Sql.Literal((int?)-97)));
                Emit("chain-int32-error-" + name, integer.ErrorOnEmpty().ErrorOnError());
                var selected = Sql.JsonQuery(input, field).Returning(Sql.NullableJsonType).WithConditionalWrapper();
                Emit("chain-value-null-" + name, value.NullOnEmpty().NullOnError());
                Emit("chain-value-error-" + name, value.ErrorOnEmpty().ErrorOnError());
                Emit("chain-query-null-" + name, selected.NullOnEmpty().NullOnError());
                Emit("chain-query-error-" + name, selected.ErrorOnEmpty().ErrorOnError());
            }
            foreach (string shape in new[] { "member-chain", "strict-member-chain" })
                foreach (string target in new[] { "int16", "int32", "int64" })
                    foreach (string role in new[] { "json-value", "returning", "default-on-empty", "default-on-error",
                        "null-on-empty", "null-on-error", "error-on-empty", "error-on-error" })
                    {
                        var capability = caps.Require("document." + role, $"json-value.{shape}.bound-or-literal.nullable-{target}");
                        if (capability.State != SqlCapabilityState.Emulated ||
                            !capability.RequiredCodecIds.SequenceEqual(target == "int64" ? [] : new[] { "cast." + target + ".checked" }))
                            throw new Exception("Unexpected signed member chain capability for " + role + " " + target);
                    }
            foreach (string shape in new[] { "root-quoted-member", "strict-root-quoted-member", "root-object-wildcard", "strict-root-object-wildcard", "member-chain", "strict-member-chain" })
                foreach (string operation in new[] { "json-query", "json-value" })
                    foreach (string role in new[] { operation, "returning", "default-on-empty", "default-on-error" })
                        if (caps.Require("document." + role, operation + "." + shape + ".bound-or-literal.nullable-text").State != SqlCapabilityState.Emulated)
                            throw new InvalidOperationException("Missing object member capability for " + shape + " " + operation + "/" + role);
            foreach (var (name, token) in new[] {
                ("empty", "\"\""),
                ("dot", "\"a.b\""),
                ("quote", "\"quoted\\\"name\""),
                ("backslash", "\"reverse\\\\slash\""),
                ("apostrophe", "\"it's\""),
                ("accent", "\"é\""),
                ("unicode", "\"🙂/key\""),
                ("punct", "\"punct[0]\""),
                ("escaped-n", "\"n\"") })
            {
                foreach (string mode in new[] { "lax", "strict" })
                {
                    var field = Sql.Literal(mode + " $." + token);
                    var onEmpty = Sql.Literal("missing", SqlTypes.NullableText);
                    var onError = Sql.Literal("invalid", SqlTypes.NullableText);
                    Emit("quoted-value-" + mode + "-" + name, Sql.JsonValue(input, field).Returning(SqlTypes.NullableText)
                        .DefaultOnEmpty(onEmpty).DefaultOnError(onError));
                    Emit("quoted-query-" + mode + "-" + name, Sql.JsonQuery(input, field).Returning(SqlTypes.NullableText)
                        .WithConditionalWrapper().DefaultOnEmpty(onEmpty).DefaultOnError(onError));
                }
            }
            foreach (string mode in new[] { "lax", "strict" })
            {
                var pathField = Sql.Literal(mode + " $.*");
                var onEmpty = Sql.Literal("missing", SqlTypes.NullableText);
                var onError = Sql.Literal("invalid", SqlTypes.NullableText);
                Emit("object-values-" + mode, Sql.JsonValue(input, pathField).Returning(SqlTypes.NullableText)
                    .DefaultOnEmpty(onEmpty).DefaultOnError(onError));
                Emit("object-members-" + mode, Sql.JsonQuery(input, pathField).Returning(SqlTypes.NullableText)
                    .WithConditionalWrapper().DefaultOnEmpty(onEmpty).DefaultOnError(onError));
            }
            Emit("composed", Sql.JsonArray(query.WithUnconditionalWrapper().NullOnEmpty()));
            Emit("nested", Sql.JsonArray(Sql.JsonArray(query.WithUnconditionalWrapper().NullOnEmpty())));
            var sub = Sql.Select(query.WithoutWrapper().As("payload"));
            var derived = sub.AsTable("results");
            RequireRejection(Sql.Select(Sql.JsonArray(derived.Column("payload", Sql.NullableJsonType))).From(derived).Node);
            var definition = Sql.Cte("paths", sub);
            var cte = definition.As("p");
            RequireRejection(Sql.Select(Sql.JsonArray(cte.Column("payload", Sql.NullableJsonType))).From(cte).With(definition).Node);
            RequireRejection(Sql.Select(Sql.JsonArray(query, Sql.Literal(5,SqlTypes.Int32))).Node);
            void RequireRejection(QueryNode select)
            {
                try { StoredAggregateInputs.Validate(select,profile); }
                catch (KordaOrmException e) when (e.Code=="KORM-DIALECT-001" && e.Operation=="document.json-table-path.enclosing-packet") { return; }
                throw new Exception("The outer JSON representation has no validated packet budget.");
            }
            Emit("conditional", query.WithConditionalWrapper().NullOnEmpty());
            Emit("wrapped", query.WithUnconditionalWrapper().WithJsonOnEmpty(JsonPathOutcome.EmptyObject));
            Emit("query-error", query.ErrorOnEmpty().NullOnError());
            var pathParameter = Sql.Param("selector", SqlTypes.Text);
            var dynamicPath = Sql.Value(pathParameter);
            foreach (bool errorDefault in new[] { true, false })
            {
                var onMissing = Sql.Literal((bool?)!errorDefault);
                var invalid = Sql.Literal((bool?)errorDefault);
                var scalarBoolean = Sql.JsonValue(input, dynamicPath).Returning(SqlTypes.NullableBoolean);
                var queryBoolean = Sql.JsonQuery(input, dynamicPath).Returning(SqlTypes.NullableBoolean);
                foreach (var (shape, expression) in new[] { ("value", scalarBoolean), ("query", queryBoolean.WithoutWrapper()),
                    ("conditional", queryBoolean.WithConditionalWrapper()), ("array", queryBoolean.WithUnconditionalWrapper()) })
                    EmitBoundPath($"boolean-{shape}-{(errorDefault ? 1 : 0)}", expression.DefaultOnEmpty(onMissing).DefaultOnError(invalid));
                ColumnCase($"row-boolean-value-{(errorDefault ? 1 : 0)}",
                    Sql.JsonValue(payload, storedPath).Returning(SqlTypes.NullableBoolean).DefaultOnEmpty(onMissing).DefaultOnError(invalid));
                ColumnCase($"row-boolean-query-{(errorDefault ? 1 : 0)}",
                    Sql.JsonQuery(payload, storedPath).Returning(SqlTypes.NullableBoolean).DefaultOnEmpty(onMissing).DefaultOnError(invalid));
                Emit($"boolean-literal-{(errorDefault ? 1 : 0)}", Sql.JsonValue(input, path).Returning(SqlTypes.NullableBoolean)
                    .DefaultOnEmpty(onMissing).DefaultOnError(invalid));
            }
            foreach (var (name, option) in new[] { ("array", JsonPathOutcome.EmptyArray), ("object", JsonPathOutcome.EmptyObject) })
            {
                var returning = Sql.JsonQuery(input, path).Returning(SqlTypes.NullableBoolean);
                Emit("boolean-fallback-empty-" + name, returning.WithJsonOnEmpty(option).NullOnError());
                Emit("boolean-fallback-error-" + name, returning.NullOnEmpty().WithJsonOnError(option));
            }
            EmitBoundPath("value", Sql.JsonValue(input, dynamicPath).Returning(SqlTypes.NullableText)
                .DefaultOnEmpty(Sql.Literal("missing", SqlTypes.NullableText)).DefaultOnError(Sql.Literal("invalid", SqlTypes.NullableText)));
            EmitBoundPath("wrapped", Sql.JsonQuery(input, dynamicPath).Returning(Sql.NullableJsonType)
                .WithUnconditionalWrapper().NullOnEmpty().NullOnError());
            Reject(Sql.JsonQuery(input, source.Column("selector", SqlTypes.Text)).NullOnEmpty(), "document.json-table-path.path-parameter");
            void EmitBoundPath<T>(string name, Field<T> field)
            {
                var slots = new List<ParameterNode>();
                var writer = new TestWriter(profile, slots.Add);
                string sql = writer.Render(field.Node);
                if (!slots.SequenceEqual(new[] { new ParameterNode(document.Id, Sql.NullableJsonType.Descriptor),
                    new ParameterNode(pathParameter.Id, SqlTypes.Text.Descriptor) { Constraint = ParameterValueConstraint.MySqlJsonMemberIndexPath } }))
                    throw new InvalidOperationException("The document and constrained path must each occur once.");
                File.WriteAllText(Path.Combine(directory, family + "-path-bound-" + name + ".sql"), "SELECT " + sql);
            }
            foreach (string route in new[] { "json-path.terminal-array.nullable-json", "json-query.terminal-array.nullable-text", "json-value.terminal-array.nullable-text" })
            {
                var supported = new List<string> { "returning", "default-on-empty", "default-on-error", "error-on-empty", "error-on-error", "null-on-empty", "null-on-error" };
                if (!route.StartsWith("json-query.", StringComparison.Ordinal)) supported.Add("json-value");
                if (!route.StartsWith("json-value.", StringComparison.Ordinal)) supported.Add("json-query");
                if (supported.Any(op => caps.Require("document." + op, route).State != SqlCapabilityState.Emulated))
                    throw new InvalidOperationException("Missing SQL/JSON terminal array path capability " + route);
            }
            foreach (var (operation, type) in new[] { ("json-value", "nullable-text"), ("json-value", "nullable-json"), ("json-query", "nullable-json") })
            {
                foreach (string pathShape in new[] { "singular-path", "terminal-array" })
                {
                    string route = operation + "." + pathShape + ".outer-column." + type;
                    foreach (string role in new[] { operation, "returning", "default-on-empty", "default-on-error" })
                        if (caps.Require("document." + role, route).State != SqlCapabilityState.Emulated)
                            throw new Exception("Missing correlated document capability " + route);
                }
            }
            foreach (string pathShape in new[] { "singular-path", "terminal-array" })
            {
                string route = $"json-value.{pathShape}.outer-text-expression.nullable-text";
                foreach (string role in new[] { "json-value", "returning", "default-on-empty", "default-on-error" })
                    if (caps.Require("document." + role, route).State != SqlCapabilityState.Emulated)
                        throw new InvalidOperationException("Missing computed outer text fallback " + route);
            }
            var arrayPath = Sql.Literal("$.items[*]", SqlTypes.Text);
            var arrayQuery = Sql.JsonQuery(input, arrayPath).Returning(SqlTypes.NullableText);
            var arrayScalar = Sql.JsonValue(input, arrayPath).Returning(SqlTypes.NullableText);
            var unscoped = Table.Define(Sql.Name("j")).Column("fallback", SqlTypes.NullableText);
            Reject(arrayScalar.DefaultOnError(unscoped), "document.json-table-path.default-scope");
            Reject(arrayQuery.DefaultOnEmpty(Sql.UpperNullable(unscoped)), "document.json-table-path.default-scope");
            foreach (var (label, field) in new[] { ("plain", arrayQuery.WithoutWrapper()),
                ("conditional", arrayQuery.WithConditionalWrapper()), ("wrapped", arrayQuery.WithUnconditionalWrapper()), ("scalar", arrayScalar) })
                Emit("sequence-" + label, field.DefaultOnEmpty(Sql.Literal("empty", SqlTypes.NullableText))
                    .DefaultOnError(Sql.Literal("error", SqlTypes.NullableText)));
            var carried = Sql.JsonQuery(input, arrayPath).Returning(Sql.NullableJsonType).WithConditionalWrapper();
            Emit("sequence-nested", Sql.JsonArray(carried));
            Emit("sequence-error", arrayQuery.WithoutWrapper().ErrorOnError());
            Reject(Sql.JsonQuery(input, Sql.Literal("$[*].unknown()", SqlTypes.Text)).WithConditionalWrapper(), "document.json-table-path.path-cardinality");
            Emit("numeric-query-int32", query.Returning(SqlTypes.NullableInt32));
            Reject(Sql.JsonQuery(input, source.Column("unproved_selector", SqlTypes.Text)).Returning(SqlTypes.NullableInt32),
                "document.json-table-path.path-parameter");
            Reject(Sql.JsonQuery(input, Sql.Literal("$.n.unknown()")).Returning(SqlTypes.NullableInt32),
                "document.json-table-path.path-cardinality");
            Reject(query.Returning(SqlTypes.NullableDecimal), "document.json-table-path.returning");
            var scalar = Sql.JsonValue(input, path);
            Emit("scalar", scalar.NullOnEmpty().NullOnError());
            Emit("scalar-error", scalar.ErrorOnError());
            Reject(scalar.DefaultOnError(Table.Define(Sql.Name("j")).Column("outer_json", Sql.NullableJsonType)), "document.json-table-path.default-scope");
            var empty = Sql.Param("on_empty", Sql.NullableJsonType);
            var error = Sql.Param("on_error", Sql.NullableJsonType);
            var withDefaults = scalar.DefaultOnEmpty(Sql.Value(empty)).DefaultOnError(Sql.Value(error));
            var slots = new List<SlotId>();
            var defaultsSql = new TestWriter(profile, p => slots.Add(p.Slot)).Render(withDefaults.Node);
            if (!slots.SequenceEqual(new[] { empty.Id, error.Id, document.Id }))
                throw new Exception("Fallback/document SQL parameter order or identity changed.");
            File.WriteAllText(Path.Combine(directory, family + "-path-scalar-default.sql"), "SELECT " + defaultsSql);
            {
                var text = Sql.JsonValue(input, path).Returning(SqlTypes.NullableText);
                Emit("text", text.NullOnEmpty().NullOnError());
                Emit("text-default", text.DefaultOnEmpty(Sql.Literal("missing's", SqlTypes.NullableText)).DefaultOnError(Sql.Literal("bad", SqlTypes.NullableText)));
                Emit("type-error", text.ErrorOnError());
                Emit("missing-error", text.ErrorOnEmpty());
                var fallback = Sql.Param("fallback_text", SqlTypes.NullableText);
                slots.Clear();
                var captured = new TestWriter(profile, p => slots.Add(p.Slot)).Render(text.DefaultOnEmpty(Sql.Value(fallback)).Node);
                if (!slots.SequenceEqual(new[] { fallback.Id, document.Id }))
                    throw new Exception("The text fallback and document must each be bound once in SQL order.");
                File.WriteAllText(Path.Combine(directory, family + "-path-text-captured-missing.sql"), "SELECT " + captured);
                var nestedText = Sql.JsonValue(input, Sql.Literal("$.nested.n")).Returning(SqlTypes.NullableText);
                slots.Clear();
                var nestedDefault = new TestWriter(profile, p => slots.Add(p.Slot)).Render(nestedText.DefaultOnEmpty(Sql.Value(fallback)).Node);
                if (!slots.SequenceEqual(new[] { fallback.Id, document.Id }))
                    throw new Exception("Nested member fallback must bind the fallback and document once in SQL order.");
                File.WriteAllText(Path.Combine(directory, family + "-path-chain-captured-empty.sql"), "SELECT " + nestedDefault);
                var indexed = Sql.JsonValue(input, Sql.Literal("$.nested[0].n")).Returning(SqlTypes.NullableText);
                slots.Clear();
                var indexedDefault = new TestWriter(profile, p => slots.Add(p.Slot)).Render(indexed.DefaultOnEmpty(Sql.Value(fallback)).Node);
                if (!slots.SequenceEqual(new[] { fallback.Id, document.Id }))
                    throw new Exception("Mixed member/index fallback must bind the fallback and document once in SQL order.");
                File.WriteAllText(Path.Combine(directory, family + "-path-indexed-captured-empty.sql"), "SELECT " + indexedDefault);
                var unproved = Sql.JsonValue(input, Sql.Literal("$.nested[*].unknown()")).Returning(SqlTypes.NullableText);
                Reject(unproved.DefaultOnEmpty(Sql.Value(fallback)), "document.json-table-path.path-cardinality");
            }
            if (family == DatabaseFamily.MariaDb)
            {
                var single = Sql.JsonValue(input, path).Returning(SqlTypes.NullableFloat32);
                Emit("single", single.DefaultOnEmpty(Sql.Literal((float?)-1.5f, SqlTypes.NullableFloat32))
                    .DefaultOnError(Sql.Literal((float?)-7.25f, SqlTypes.NullableFloat32)));
                Emit("single-null", single);
                Emit("single-error", single.ErrorOnError().ErrorOnEmpty());
                foreach (string operation in new[] { "document.json-value", "document.returning", "document.null-on-empty",
                    "document.error-on-empty", "document.default-on-empty", "document.null-on-error", "document.error-on-error", "document.default-on-error" })
                {
                    var row = caps.Require(operation, "maria.json-value.singular-path.float32");
                    if (row.State != SqlCapabilityState.Emulated || !row.RequiredCodecIds.SequenceEqual(["values.float32.exact"]))
                        throw new Exception("Missing checked MariaDB FLOAT result " + operation);
                }
                var wideFloat = Sql.JsonValue(input, path).Returning(SqlTypes.NullableFloat64);
                Emit("double", wideFloat.DefaultOnEmpty(Sql.Literal((double?)-1.5, SqlTypes.NullableFloat64))
                    .DefaultOnError(Sql.Literal((double?)-7.25, SqlTypes.NullableFloat64)));
                Emit("double-error", wideFloat.ErrorOnError());
                Emit("double-null", wideFloat);
                foreach (string operation in new[] { "document.json-value", "document.returning", "document.null-on-empty",
                    "document.error-on-empty", "document.default-on-empty", "document.null-on-error", "document.error-on-error", "document.default-on-error" })
                {
                    var row = caps.Require(operation, "maria.json-value.singular-path.float64");
                    if (row.State != SqlCapabilityState.Emulated || !row.RequiredCodecIds.IsEmpty)
                        throw new Exception("Missing exact MariaDB DOUBLE result " + operation);
                }
                var money = SqlTypes.Define<decimal?>(SqlTypes.NullableDecimal.Descriptor with { Facets = new(Precision: 28, Scale: 4) });
                var fractional = SqlTypes.Define<decimal?>(SqlTypes.NullableDecimal.Descriptor with { Facets = new(Precision: 2, Scale: 2) });
                var whole = SqlTypes.Define<decimal?>(SqlTypes.NullableDecimal.Descriptor with { Facets = new(Precision: 3, Scale: 0) });
                var exact = Sql.JsonValue(input, path).Returning(money);
                Emit("decimal-28-4", exact.DefaultOnEmpty(Sql.Literal((decimal?)7.1250m, money)).DefaultOnError(Sql.Literal((decimal?)11.875m, money)));
                Emit("decimal-28-4-error", exact.ErrorOnError());
                Emit("decimal-2-2", Sql.JsonValue(input, path).Returning(fractional));
                Emit("decimal-3-0", Sql.JsonValue(input, path).Returning(whole));
                Reject(Sql.JsonValue(input, path).Returning(SqlTypes.NullableDecimal), "document.maria.json-value.decimal-facets");
                var wide = SqlTypes.Define<decimal?>(SqlTypes.NullableDecimal.Descriptor with { Facets = new(Precision: 29, Scale: 4) });
                Reject(Sql.JsonValue(input, path).Returning(wide), "document.maria.json-value.decimal-facets");
                Reject(exact.DefaultOnError(Table.Define(Sql.Name("s")).Column("other", money)), "document.maria.json-value.decimal-default");
                if (caps.Require("document.json-value", "maria.json-value.singular-path.decimal-facets").State != SqlCapabilityState.Emulated ||
                    caps.Require("document.default-on-error", "maria.json-value.singular-path.decimal-facets.bound-default").State != SqlCapabilityState.Emulated ||
                    caps.Require("document.returning", "maria.json-value.decimal-unknown-or-wide").ReasonId != "document.maria.json-value.decimal-facets")
                    throw new Exception("Missing MariaDB faceted decimal JSON result or bound default.");

                CheckedScalar(SqlTypes.NullableInt8, (sbyte)7, (sbyte)11);
                CheckedScalar(SqlTypes.NullableUInt8, (byte)7, (byte)11);
                CheckedScalar(SqlTypes.NullableInt16, (short)7, (short)11);
                CheckedScalar(SqlTypes.NullableUInt16, (ushort)7, (ushort)11);
                CheckedScalar(SqlTypes.NullableInt32, 7, 11);
                CheckedScalar(SqlTypes.NullableUInt32, 7u, 11u);
                CheckedScalar(SqlTypes.NullableInt64, 7L, 11L);
                CheckedScalar(SqlTypes.NullableUInt64, 7UL, 11UL);
                CheckedScalar(SqlTypes.NullableDate, new DateOnly(2001, 2, 3), new DateOnly(2004, 5, 6), "temporal", "date");
                CheckedScalar(SqlTypes.NullableTime, new TimeOnly(1, 2, 3, 444, 555), new TimeOnly(20, 15, 30, 111, 222), "temporal", "time6");
                CheckedScalar(SqlTypes.NullableTimestamp, new DateTime(2001, 2, 3, 1, 2, 3, 444, 555),
                    new DateTime(2004, 5, 6, 20, 15, 30, 111, 222), "temporal", "datetime6");
                foreach (string operation in new[] { "document.json-value", "document.default-on-empty", "document.default-on-error" })
                    foreach (string target in new[] { "int8", "uint8", "int16", "uint16", "int32", "uint32", "int64", "uint64", "decimal-facets", "float32", "float64", "date", "time6", "datetime6" })
                        if (caps.Require(operation, "maria.json-value.singular-path." + target + ".outer-column-default").State != SqlCapabilityState.Emulated)
                            throw new Exception("Missing MariaDB outer-column default " + operation + "/" + target);
                var date = Sql.JsonValue(input, path).Returning(SqlTypes.NullableDate);
                Reject(date.DefaultOnEmpty(Sql.Value((DateOnly?)new DateOnly(2001, 1, 1), SqlTypes.NullableDate))
                    .DefaultOnError(Sql.Literal<DateOnly?>(new DateOnly(999, 12, 31), SqlTypes.NullableDate)),
                    "document.maria.json-value.temporal-default");
                var number = Sql.JsonValue(input, path).Returning(SqlTypes.NullableInt32);
                var outsideColumn = Table.Define(Sql.Name("j")).Column("other", SqlTypes.NullableInt32);
                Reject(number.DefaultOnEmpty(Sql.Value((int?)7, SqlTypes.NullableInt32)).DefaultOnError(outsideColumn),
                    "document.maria.json-value.integer-default");
                Reject(number.DefaultOnEmpty(Sql.Value((int?)7, SqlTypes.NullableInt32)).DefaultOnError(Sql.Coalesce(outsideColumn, outsideColumn)),
                    "document.maria.json-value.integer-default");
                Reject(Sql.JsonValue(input, source.Column("unproved_selector", SqlTypes.Text)).Returning(SqlTypes.NullableInt32),
                    "document.json-table-path.path-parameter");
                Reject(Sql.JsonValue(input, Sql.Literal("$[*]", SqlTypes.Text)).Returning(SqlTypes.NullableInt32),
                    "document.json-table-path.path-cardinality");
                var domain = SqlTypes.Define<int>(SqlTypes.Int32.Descriptor with { Facets = new(Domain: "rating") });
                Reject(Sql.JsonValue(input, path).Returning(domain), "document.maria.json-value.conversion-warning");
                Reject(Sql.JsonValue(input, path).Returning(SqlTypes.Decimal.Precision(29, 2)), "document.maria.json-value.decimal-facets");

                void CheckedScalar<T>(SqlType<T?> type, T missing, T invalid, string group = "integer", string? label = null) where T : struct
                {
                    var field = Sql.JsonValue(input, path).Returning(type);
                    var target = label ?? type.Descriptor.Id.Value;
                    foreach (string operation in new[] { "document.json-value", "document.returning", "document.null-on-empty",
                        "document.error-on-empty", "document.default-on-empty", "document.null-on-error",
                        "document.error-on-error", "document.default-on-error" })
                    {
                        if (caps.Require(operation, "maria.json-value.singular-path." + target).State != SqlCapabilityState.Emulated)
                            throw new Exception("Missing MariaDB typed JSON_VALUE capability " + operation + "/" + target);
                    }
                    Emit(group + "-default-" + target, field.DefaultOnEmpty(Sql.Literal<T?>(missing, type)).DefaultOnError(Sql.Literal<T?>(invalid, type)));
                    var emptyValue = Sql.Param("on_empty_" + group, type);
                    var errorValue = Sql.Param("on_error_" + group, type);
                    var dynamicDefaults = field.DefaultOnEmpty(Sql.Value(emptyValue)).DefaultOnError(Sql.Value(errorValue));
                    var visits = new List<(SlotId, SqlTypeDescriptor)>();
                    var boundSql = new TestWriter(profile, item => visits.Add((item.Slot, item.Type))).Render(dynamicDefaults.Node);
                    if (!visits.SequenceEqual(new[] { (emptyValue.Id, type.Descriptor), (errorValue.Id, type.Descriptor),
                            (document.Id, Sql.NullableJsonType.Descriptor) }))
                        throw new Exception("MariaDB JSON fallback changed the parameter order or width " + target);
                    File.WriteAllText(Path.Combine(directory, family + "-path-" + group + "-bound-" + target + ".sql"), "SELECT " + boundSql);
                    foreach (string operation in new[] { "document.json-value", "document.default-on-empty", "document.default-on-error" })
                        if (caps.Require(operation, "maria.json-value.singular-path." + target + ".bound-default").State != SqlCapabilityState.Emulated)
                            throw new Exception("Missing bound MariaDB scalar fallback " + target);
                    Emit(group + "-null-" + target, field.DefaultOnEmpty(Sql.Literal<T?>(null, type)).NullOnError());
                    Emit(group + "-error-" + target, field.ErrorOnEmpty().ErrorOnError());
                }
            }
            if (family == DatabaseFamily.MySql)
            {
                Reject(Sql.JsonValue(input, path).Returning(SqlTypes.NullableDecimal), "document.mysql.json-value.decimal-facets");
                Reject(Sql.JsonValue(input, path).Returning(SqlTypes.NullableTimestampTz), "document.mysql.json-value.temporal-domain");
                var amount = SqlTypes.Define<decimal?>(SqlTypes.NullableDecimal.Descriptor with { Facets = new(Precision: 28, Scale: 4) });
                var numeric = Sql.JsonValue(input, path).Returning(amount);
                Emit("decimal", numeric.DefaultOnEmpty(Sql.Literal((decimal?)1.1250m, amount)).NullOnError());
                try
                {
                    _ = Sql.Literal((decimal?)0.12345m, amount);
                    throw new Exception("A JSON decimal fallback lost its declared scale.");
                }
                catch (KordaOrmException e) when (e.Code == "KORM-BIND-005") { }
                var unsigned = Sql.JsonValue(input, path).Returning(SqlTypes.NullableUInt64);
                var floating = Sql.JsonValue(input, path).Returning(SqlTypes.NullableFloat64);
                Emit("unsigned", unsigned.DefaultOnEmpty(Sql.Literal((ulong?)ulong.MaxValue, SqlTypes.NullableUInt64)).NullOnError());
                Emit("double", floating.DefaultOnError(Sql.Literal((double?)-1.25, SqlTypes.NullableFloat64)).NullOnEmpty());
            }

            void Emit<T>(string name, Field<T> field)
            {
                StoredAggregateInputs.Validate(Sql.Select(field).Node, profile);
                int count = 0;
                var writer = new TestWriter(profile, parameter =>
                {
                    if (parameter.Slot != document.Id || parameter.Type != Sql.NullableJsonType.Descriptor)
                        throw new Exception("Path lowering changed the document parameter identity or carrier.");
                    count++;
                });
                var sql = writer.Render(field.Node);
                if (count != 1) throw new Exception("Document expression was not visited exactly once.");
                File.WriteAllText(Path.Combine(directory, family + "-path-" + name + ".sql"), "SELECT " + sql);
            }

            void Reject<T>(Field<T> field, string expected)
            {
                var writer = new TestWriter(profile, _ => throw new Exception("Rejected shape visited a parameter."));
                try { writer.Render(field.Node); }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == expected) { return; }
                throw new Exception("Missing exact JSON path rejection: " + expected);
            }
        }
    }
    internal sealed class ColumnRules : IDialectRules
    {
        public DialectCapabilitySet DescribeCapabilities(SqlProfile profile) => ExpansionCatalog.Describe(profile);
        public SqlNode Lower(SqlNode root, SqlProfile profile) => root;
        public void Write(SqlNode node, ISqlWriter writer, int precedence) => writer.VisitCore(node, precedence);
    }
}
