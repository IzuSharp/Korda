using Korda.Orm;

internal static class MySqlOutcomeRuleCases
{
    internal static void Run(SqlProfile profile)
    {
        var document = Sql.Value(Sql.Param("doc", Sql.NullableJsonType));
        var path = Sql.Literal("$.v");
        var scalar = Sql.JsonValue(document, path).Returning(SqlTypes.NullableText);
        var query = Sql.JsonQuery(document, path).Returning(Sql.NullableJsonType);
        var integer = Sql.JsonValue(document, path).Returning(SqlTypes.NullableInt32);
        var bounded = Sql.JsonValue(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("v"), Sql.Literal("word"))), path)
            .Returning(SqlTypes.NullableText.Length(2));
        var textDefault = Sql.Value(Sql.Param("text_default", SqlTypes.NullableText));
        var intDefault = Sql.Value(Sql.Param("int_default", SqlTypes.NullableInt32));
        var jsonDefault = Sql.Value(Sql.Param("json_default", Sql.NullableJsonType));
        var requiredText = Sql.JsonValue(document, path).Returning(SqlTypes.Text).NullOnError();
        var requiredJson = Sql.JsonQuery(document, path).Returning(Sql.JsonType).NullOnError();
        var requiredRule = ExpansionCatalog.Describe(profile).Require("document.returning", "json-path.required-text-or-json");
        foreach (var pair in new (SqlNode Required, SqlNode Optional)[] {
            (requiredText.Node, scalar.NullOnError().Node),
            (requiredJson.Node, query.NullOnError().Node),
            (Sql.JsonValue(document, path).Returning(SqlTypes.Text.Length(3)).Node,
                Sql.JsonValue(document, path).Returning(SqlTypes.NullableText.Length(3)).Node),
            (Sql.JsonQuery(document, path).Returning(SqlTypes.Text.Length(3)).Node,
                Sql.JsonQuery(document, path).Returning(SqlTypes.NullableText.Length(3)).Node),
            (Sql.JsonArray(requiredJson).Node, Sql.JsonArray(query.NullOnError()).Node) })
        {
            var renderer = new TestWriter(profile, _ => { });
            if (renderer.Render(pair.Required) != renderer.Render(pair.Optional))
                throw new Exception($"A required SQL/JSON result changed the SQL wire representation on {profile.Family}.");
            var invalid = profile with { Rules = new WrongRule(requiredRule with { Phase = ExpansionPhase.AfterDialect }) };
            try { _ = new TestWriter(invalid, _ => throw new Exception("Rejected result visited an operand")).Render(pair.Required); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                error.Operation == "document.returning.unimplemented-or-invalid-rule") { continue; }
            throw new Exception($"An invalid required-result rule executed on {profile.Family}.");
        }
        CheckQueryNumberRule(SqlTypes.Int32, "json-query.fixed-path.exact-number");
        CheckQueryNumberRule(SqlTypes.Float64, "json-query.fixed-path.binary-float");
        CheckQueryNumberRule(SqlTypes.Int32, "json-query.checked-path.exact-number", true);
        CheckQueryNumberRule(SqlTypes.Float64, "json-query.checked-path.binary-float", true);
        void CheckQueryNumberRule<T>(SqlType<T> type, string availability, bool bound = false)
        {
            var rule = ExpansionCatalog.Describe(profile).Require("document.returning", availability);
            foreach (var wrong in new[] { rule with { Phase = ExpansionPhase.AfterDialect },
                rule with { LoweringRuleId = "document.mysql-family.unproved" } })
            {
                var changed = profile with { Rules = new WrongRule(wrong) };
                var selector = bound ? Sql.Value(Sql.Param("input_selector", SqlTypes.Text)) : path;
                try { _ = new TestWriter(changed, _ => throw new Exception("Rejected numeric query visited an argument."))
                        .Render(Sql.JsonQuery(document, selector).Returning(type).Node); }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "document.returning.unimplemented-or-invalid-rule")
                { continue; }
                throw new Exception("Invalid numeric query rule produced SQL.");
            }
        }
        var valueRule = ExpansionCatalog.Describe(profile).Require("document.returning", "json-value.checked-path.number");
        var invalidValueRule = profile with { Rules = new WrongRule(valueRule with { Phase = ExpansionPhase.AfterDialect }) };
        var dynamicValue = Sql.JsonValue(document, Sql.Value("$.n", SqlTypes.Text)).Returning(SqlTypes.NullableInt32);
        bool refused = false;
        try { _ = new TestWriter(invalidValueRule, _ => throw new Exception("Rejected numeric selector read an operand.")).Render(dynamicValue.Node); }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "document.returning.unimplemented-or-invalid-rule")
        { refused = true; }
        if (!refused) throw new Exception("A numeric JSON_VALUE accepted a changed selection rule.");
        var capturedTemporalRule = ExpansionCatalog.Describe(profile).Require("document.returning", "json-value.checked-path.temporal");
        var dynamicDate = Sql.JsonValue(document, Sql.Value("$.n", SqlTypes.Text)).Returning(SqlTypes.NullableDate);
        foreach (var (capability, operation) in new[] {
            (valueRule, "document.returning"),
            (capturedTemporalRule with { LoweringRuleId = valueRule.LoweringRuleId }, "document.returning.unimplemented-or-invalid-rule") })
        {
            var changed = profile with { Rules = new WrongRule(capability) };
            try { _ = new TestWriter(changed, _ => throw new Exception("Rejected temporal selector read an operand.")).Render(dynamicDate.Node); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == operation) { continue; }
            throw new Exception("A numeric selection rule authorized a temporal JSON_VALUE.");
        }
        var dates = Sql.JsonArray(Sql.Value(new DateOnly(2024, 2, 29)));
        var dateQuery = Sql.JsonQuery(dates, Sql.Literal("$[0]")).Returning(SqlTypes.Date);
        var dateRule = ExpansionCatalog.Describe(profile).Require("document.returning", "json-query.constructed-temporal");
        foreach (var invalid in new[] { dateRule with { Phase = ExpansionPhase.AfterDialect },
            dateRule with { LoweringRuleId = "document.mysql-family.required-temporal" } })
        {
            var changed = profile with { Rules = new WrongRule(invalid) };
            try { _ = new TestWriter(changed, _ => throw new Exception("Rejected temporal rule visited an operand.")).Render(dateQuery.Node); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                error.Operation == "document.returning.unimplemented-or-invalid-rule") { continue; }
            throw new Exception("An invalid temporal JSON_QUERY rule produced SQL.");
        }
        var numberRule = ExpansionCatalog.Describe(profile).Require("document.returning", "json-value.required-number");
        CheckRequiredValue(numberRule, SqlTypes.Int8, SqlTypes.NullableInt8, (sbyte)-1);
        CheckRequiredValue(numberRule, SqlTypes.UInt8, SqlTypes.NullableUInt8, (byte)1);
        CheckRequiredValue(numberRule, SqlTypes.Int16, SqlTypes.NullableInt16, (short)-1);
        CheckRequiredValue(numberRule, SqlTypes.UInt16, SqlTypes.NullableUInt16, (ushort)1);
        CheckRequiredValue(numberRule, SqlTypes.Int32, SqlTypes.NullableInt32, -1);
        CheckRequiredValue(numberRule, SqlTypes.UInt32, SqlTypes.NullableUInt32, 1u);
        CheckRequiredValue(numberRule, SqlTypes.Int64, SqlTypes.NullableInt64, -1L);
        CheckRequiredValue(numberRule, SqlTypes.UInt64, SqlTypes.NullableUInt64, 1uL);
        CheckRequiredValue(numberRule, SqlTypes.Float32, SqlTypes.NullableFloat32, 1.25f);
        CheckRequiredValue(numberRule, SqlTypes.Float64, SqlTypes.NullableFloat64, 1.25);
        CheckRequiredValue(numberRule, SqlTypes.Decimal.Precision(7, 2), SqlTypes.NullableDecimal.Precision(7, 2), 1.25m);

        var temporalRule = ExpansionCatalog.Describe(profile).Require("document.returning", "json-value.required-temporal");
        CheckRequiredValue(temporalRule, SqlTypes.Date, SqlTypes.NullableDate, new DateOnly(2000, 2, 29));
        for (int precision = 0; precision <= 6; precision++)
        {
            CheckRequiredValue(temporalRule, SqlTypes.Time.Precision(precision), SqlTypes.NullableTime.Precision(precision), new TimeOnly(12, 34));
            CheckRequiredValue(temporalRule, SqlTypes.Timestamp.Precision(precision), SqlTypes.NullableTimestamp.Precision(precision), new DateTime(2000, 2, 29, 12, 34, 0));
        }

        void CheckRequiredValue<T>(DialectCapability rule, SqlType<T> required, SqlType<T?> optional, T fallback) where T : struct
        {
            var a = Sql.JsonValue(document, path).Returning(required).DefaultOnError(Sql.Value(fallback, required));
            var b = Sql.JsonValue(document, path).Returning(optional).DefaultOnError(Sql.Value((T?)fallback, optional));
            var renderer = new TestWriter(profile, _ => { });
            if (a.Type != required || b.Type != optional || renderer.Render(a.Node) != renderer.Render(b.Node))
                throw new Exception($"Required {required.Descriptor} changed its conversion SQL on {profile.Family}.");
            foreach (var bad in new[] { rule with { Phase = ExpansionPhase.AfterDialect },
                rule with { LoweringRuleId = "document.json-table-path.boolean" } })
            {
                var invalid = profile with { Rules = new WrongRule(bad) };
                try { _ = new TestWriter(invalid, _ => throw new Exception("Invalid required-result rule visited an operand.")).Render(a.Node); }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" &&
                    e.Operation == "document.returning.unimplemented-or-invalid-rule") { continue; }
                throw new Exception($"Invalid RETURNING rule accepted for {required.Descriptor}.");
            }
        }
        var uuidRule = ExpansionCatalog.Describe(profile).Require("document.returning", "json-path.scalar.uuid");
        var missingUuidCodec = new DialectCapability(uuidRule.OperationId, uuidRule.AvailabilityId, uuidRule.State,
            uuidRule.ValidatorIds, uuidRule.LoweringRuleId, uuidRule.Phase, uuidRule.ReasonId, [], uuidRule.Transport);
        foreach (var node in new[] { Sql.JsonValue(document, path).Returning(SqlTypes.Uuid).Node,
                                    Sql.JsonQuery(document, path).Returning(SqlTypes.NullableUuid).Node })
        {
            foreach (var wrong in new[] { uuidRule with { Phase = ExpansionPhase.AfterDialect },
                uuidRule with { LoweringRuleId = "document.json-table-path.boolean" }, missingUuidCodec })
            {
                var changed = profile with { Rules = new WrongRule(wrong) };
                try { _ = new TestWriter(changed, _ => throw new Exception("Rejected UUID rule visited an operand.")).Render(node); }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                    error.Operation == "document.returning.unimplemented-or-invalid-rule") { continue; }
                throw new Exception("Typed UUID RETURNING accepted an invalid rule.");
            }
        }
        foreach (var (representation, binary) in new[] {
            ("json-value.scalar.binary", Sql.JsonValue(document, path).Returning(SqlTypes.NullableBinary).Node),
            ("json-query.serialized.binary", Sql.JsonQuery(document, path).Returning(SqlTypes.NullableBinary).Node) })
        {
            var binaryRule = ExpansionCatalog.Describe(profile).Require("document.returning", representation);
            foreach (var invalidRule in new[] { binaryRule with { Phase = ExpansionPhase.AfterDialect },
                    binaryRule with { LoweringRuleId = "document.json-table-path.uuid" } })
            {
                var changed = profile with { Rules = new WrongRule(invalidRule) };
                try { _ = new TestWriter(changed, _ => throw new Exception("Rejected binary result visited an operand.")).Render(binary); }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                    error.Operation == "document.returning.unimplemented-or-invalid-rule") { continue; }
                throw new Exception($"{representation} accepted an invalid rule.");
            }
        }
        var widthCell = ExpansionCatalog.Describe(profile).Require("document.returning", "json-value.bound-or-literal.varchar");
        var capturedText = Sql.JsonValue(document, path).Returning(SqlTypes.NullableText.Length(2));
        foreach (var wrong in new[] { widthCell with { Phase = ExpansionPhase.AfterDialect },
            widthCell with { LoweringRuleId = "document.json-table-path.boolean" } })
        {
            var changed = profile with { Rules = new WrongRule(wrong) };
            try { _ = new TestWriter(changed, _ => throw new Exception("Rejected width visited an argument.")).Render(capturedText.Node); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                error.Operation == "document.returning.unimplemented-or-invalid-rule") { continue; }
            throw new Exception("Typed varchar RETURNING accepted an invalid rule.");
        }
        var boolCell = ExpansionCatalog.Describe(profile).Require("document.returning", "json-path.constructed-scalar.boolean");
        var constructed = Sql.JsonArray(Sql.Literal("yes"));
        foreach (var node in new[] { Sql.JsonValue(constructed, Sql.Literal("$[0]")).Returning(SqlTypes.NullableBoolean).Node,
                                     Sql.JsonQuery(constructed, Sql.Literal("$[0]")).Returning(SqlTypes.NullableBoolean).Node })
        {
            var wrong = profile with { Rules = new WrongRule(boolCell with { Phase = ExpansionPhase.AfterDialect }) };
            try { _ = new TestWriter(wrong, _ => throw new Exception("Rejected RETURNING visited an argument")).Render(node); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                error.Operation == "document.returning.unimplemented-or-invalid-rule") { continue; }
            throw new Exception("Typed boolean RETURNING accepted an incorrect phase.");
        }
        foreach (var selection in new (string Operation, SqlNode[] Nodes)[] {
            ("document.null-on-empty", [scalar.NullOnEmpty().Node, query.NullOnEmpty().Node,
                integer.NullOnEmpty().Node, bounded.NullOnEmpty().Node, Sql.JsonArray(query.NullOnEmpty()).Node]),
            ("document.error-on-empty", [scalar.ErrorOnEmpty().Node, query.ErrorOnEmpty().Node,
                integer.ErrorOnEmpty().Node, bounded.ErrorOnEmpty().Node, Sql.JsonArray(query.ErrorOnEmpty()).Node]),
            ("document.null-on-error", [scalar.NullOnError().Node, query.NullOnError().Node,
                integer.NullOnError().Node, bounded.NullOnError().Node, Sql.JsonArray(query.NullOnError()).Node]),
            ("document.error-on-error", [scalar.ErrorOnError().Node, query.ErrorOnError().Node,
                integer.ErrorOnError().Node, bounded.ErrorOnError().Node, Sql.JsonArray(query.ErrorOnError()).Node]),
            ("document.default-on-empty", [scalar.Default(textDefault).OnEmpty().Node, integer.Default(intDefault).OnEmpty().Node,
                query.DefaultOnEmpty(jsonDefault).Node, Sql.JsonArray(query.DefaultOnEmpty(jsonDefault)).Node]),
            ("document.default-on-error", [scalar.Default(textDefault).OnError().Node, integer.Default(intDefault).OnError().Node,
                query.DefaultOnError(jsonDefault).Node, Sql.JsonArray(query.DefaultOnError(jsonDefault)).Node])
        })
        {
            var source = ExpansionCatalog.Describe(profile).Require(selection.Operation, "default");
            string rule = selection.Operation is "document.default-on-empty" or "document.default-on-error"
                ? "document.mysql-family.lazy-default" : "document.mysql-family.path-outcome";
            if (source is not { State: SqlCapabilityState.Emulated, Phase: ExpansionPhase.Dialect } || source.LoweringRuleId != rule)
                throw new Exception(selection.Operation);
            foreach (var node in selection.Nodes)
            {
                _ = new TestWriter(profile, _ => { }).Render(node);
                foreach (var wrong in new[] { source with { Phase = ExpansionPhase.AfterDialect },
                    source with { LoweringRuleId = "document.json-table-path.root-subscripts" } })
                {
                    var changed = profile with { Rules = new WrongRule(wrong) };
                    try { _ = new TestWriter(changed, _ => throw new Exception("Rejected policy visited an argument")).Render(node); }
                    catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
                        error.Operation == selection.Operation + ".unimplemented-or-invalid-rule") { continue; }
                    throw new Exception($"Invalid {selection.Operation} executed on {profile.Family}.");
                }
            }
        }
    }

    private sealed class WrongRule(DialectCapability replacement) : IDialectRules
    {
        public DialectCapabilitySet DescribeCapabilities(SqlProfile profile) =>
            new("test", ExpansionCatalog.RulesVersion, profile, [replacement]);
        public SqlNode Lower(SqlNode root, SqlProfile profile) => root;
        public void Write(SqlNode node, ISqlWriter writer, int precedence) => writer.VisitCore(node, precedence);
    }
}
