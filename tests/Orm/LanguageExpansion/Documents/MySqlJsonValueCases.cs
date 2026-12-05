using Korda.Orm;

internal static class MySqlJsonValueCases
{
    internal static void Run(string directory)
    {
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.MySql);
        var document = Sql.Param("document", Sql.NullableJsonType);
        var input = Sql.Value(document);
        var path = Sql.Literal("$.n", SqlTypes.Text);
        var value = Sql.JsonValue(input, path).Returning(SqlTypes.NullableInt64);
        var fallback = Sql.Literal((long?)-7, SqlTypes.NullableInt64);
        var cases = new Dictionary<string, Field<long?>>
        {
            ["ordinary"] = value,
            ["nulls"] = value.NullOnEmpty().NullOnError(),
            ["defaults"] = value.DefaultOnEmpty(Sql.Literal((long?)long.MinValue, SqlTypes.NullableInt64)).DefaultOnError(fallback),
            ["error-on-empty"] = value.ErrorOnEmpty().NullOnError(),
            ["error-on-error"] = value.NullOnEmpty().ErrorOnError(),
            ["quoted"] = Sql.JsonValue(input, Sql.Literal("$.\"o'clock\"", SqlTypes.Text)).Returning(SqlTypes.NullableInt64)
        };
        foreach (var (label, expression) in cases)
        {
            var count = 0;
            var writer = new TestWriter(profile, p =>
            {
                if (p.Slot != ((ParameterNode)input.Node).Slot || p.Type != Sql.NullableJsonType.Descriptor)
                    throw new InvalidOperationException("JSON_VALUE changed its document parameter identity.");
                ++count;
            });
            var sql = writer.Render(expression.Node);
            if (count != 1 || expression.Type != SqlTypes.NullableInt64)
                throw new InvalidOperationException("Expected a single document bind and a nullable signed BIGINT result.");
            File.WriteAllText(Path.Combine(directory, "mysql-json-value-" + label + ".sql"), "SELECT " + sql);
        }

        var single = Sql.JsonValue(input, path).Returning(SqlTypes.NullableFloat32);
        var singleDefaults = single.DefaultOnEmpty(Sql.Literal((float?)-1.5f, SqlTypes.NullableFloat32))
            .DefaultOnError(Sql.Literal((float?)-7.25f, SqlTypes.NullableFloat32));
        foreach (var (name, expression) in new[] { ("single", singleDefaults), ("single-null", single), ("error-single", single.ErrorOnError()) })
        {
            var count = 0;
            var sql = new TestWriter(profile, p =>
            {
                if (p.Slot != document.Id) throw new Exception("The FLOAT conversion changed the document parameter.");
                count++;
            }).Render(expression.Node);
            if (count != 1) throw new Exception("The FLOAT conversion must evaluate its document once.");
            File.WriteAllText(Path.Combine(directory, "mysql-json-value-" + name + ".sql"), "SELECT " + sql);
        }

        var wide = Sql.JsonValue(input, path).Returning(SqlTypes.NullableFloat64);
        var multiple = Sql.JsonValue(input, Sql.Literal("$[*]", SqlTypes.Text)).Returning(SqlTypes.NullableFloat64);
        foreach (var (name, field) in new[] {
            ("double", wide.DefaultOnEmpty(Sql.Literal((double?)-1.5, SqlTypes.NullableFloat64)).DefaultOnError(Sql.Literal((double?)-7.25, SqlTypes.NullableFloat64))),
            ("double-null", wide), ("double-error", wide.ErrorOnEmpty().ErrorOnError()),
            ("double-multiple", multiple.ErrorOnEmpty().ErrorOnError()) })
        {
            int count = 0;
            var writer = new TestWriter(profile, p => { if (p.Slot != document.Id) throw new Exception("Wrong DOUBLE document slot."); count++; });
            var sql = writer.Render(field.Node);
            if (count != 1) throw new Exception("The DOUBLE correction evaluated its document more than once.");
            File.WriteAllText(Path.Combine(directory, "mysql-json-value-" + name + ".sql"), "SELECT " + sql);
        }
        var amountType = SqlTypes.NullableDecimal.Precision(28, 4);
        foreach (string selector in new[] { "$.inner.amount", "strict $.items[0].amount", "$.items[*].amount" })
        {
            var numberPath = Sql.Literal(selector, SqlTypes.Text);
            string suffix = selector switch { "$.inner.amount" => "member", "$.items[*].amount" => "all", _ => "index" };
            var amount = Sql.JsonValue(input, numberPath).Returning(amountType)
                .DefaultOnEmpty(Sql.Literal((decimal?)-5.5m, amountType)).DefaultOnError(Sql.Literal((decimal?)-7.25m, amountType));
            var real = Sql.JsonValue(input, numberPath).Returning(SqlTypes.NullableFloat64)
                .DefaultOnEmpty(Sql.Literal((double?)-5.5, SqlTypes.NullableFloat64)).DefaultOnError(Sql.Literal((double?)-7.25, SqlTypes.NullableFloat64));
            WriteChain("decimal", amount.Node);
            WriteChain("float", real.Node);
            void WriteChain(string typeName, SqlNode candidate)
            {
                int visits = 0;
                string sql = new TestWriter(profile, slot =>
                {
                    if (slot.Slot != document.Id) throw new Exception("A numeric path replaced its document bind.");
                    visits++;
                }).Render(candidate);
                if (visits != 1) throw new Exception("A numeric path must visit the input document once.");
                File.WriteAllText(Path.Combine(directory, $"mysql-json-value-chain-{suffix}-{typeName}.sql"), "SELECT " + sql);
            }
        }
        var date = Sql.JsonValue(input, path).Returning(SqlTypes.NullableDate);
        EmitChecked("date", date, Sql.Literal<DateOnly?>(new DateOnly(1000, 1, 1), SqlTypes.NullableDate),
            Sql.Literal<DateOnly?>(DateOnly.MaxValue, SqlTypes.NullableDate), Sql.Literal<DateOnly?>(null, SqlTypes.NullableDate));
        var time = Sql.JsonValue(input, path).Returning(SqlTypes.NullableTime);
        EmitChecked("time", time, Sql.Literal<TimeOnly?>(new TimeOnly(0, 0, 0).Add(TimeSpan.FromTicks(10)), SqlTypes.NullableTime),
            Sql.Literal<TimeOnly?>(new TimeOnly(23, 59, 59, 999, 999), SqlTypes.NullableTime), Sql.Literal<TimeOnly?>(null, SqlTypes.NullableTime));
        var stamp = Sql.JsonValue(input, path).Returning(SqlTypes.NullableTimestamp);
        var lastStamp = new DateTime(9999, 12, 31, 23, 59, 59, 499, 999);
        EmitChecked("stamp", stamp, Sql.Literal<DateTime?>(new DateTime(1000, 1, 1), SqlTypes.NullableTimestamp),
            Sql.Literal<DateTime?>(lastStamp, SqlTypes.NullableTimestamp), Sql.Literal<DateTime?>(null, SqlTypes.NullableTimestamp));
        Reject(stamp.DefaultOnError(Sql.Literal<DateTime?>(lastStamp.AddMicroseconds(1), SqlTypes.NullableTimestamp)), "document.mysql.json-value.default");
        Reject(date.DefaultOnError(Sql.Literal<DateOnly?>(DateOnly.MinValue, SqlTypes.NullableDate)), "document.mysql.json-value.default");
        var dateParameter = Sql.Value<DateOnly?>(new DateOnly(2000, 1, 1), SqlTypes.NullableDate);
        Reject(date.DefaultOnEmpty(dateParameter).DefaultOnError(Sql.Coalesce(dateParameter, dateParameter)), "document.mysql.json-value.default");
        Reject(date.DefaultOnEmpty(dateParameter).DefaultOnError(Sql.Literal<DateOnly?>(new DateOnly(999, 12, 31), SqlTypes.NullableDate)),
            "document.mysql.json-value.default");
        Reject(Sql.JsonValue(input, Sql.Literal("$[*]", SqlTypes.Text)).Returning(SqlTypes.NullableDate).DefaultOnError(dateParameter),
            "document.mysql.json-value.path-cardinality");
        foreach (var (name, precision, scale, empty, invalid) in new[] {
            ("dec5", 5, 2, 1.25m, 7.50m), ("dec28", 28, 4, 1.1250m, 7.2500m), ("dec2", 2, 2, .12m, .57m) })
        {
            var type = SqlTypes.Define<decimal?>(SqlTypes.NullableDecimal.Descriptor with { Facets = new(Precision: precision, Scale: scale) });
            var amount = Sql.JsonValue(input, path).Returning(type);
            EmitChecked(name, amount, Sql.Literal<decimal?>(empty, type), Sql.Literal<decimal?>(invalid, type),
                Sql.Literal<decimal?>(null, type), "decimal-facets");
        }
        Narrow(SqlTypes.NullableInt8, (sbyte)7, (sbyte)11);
        Narrow(SqlTypes.NullableUInt8, (byte)7, (byte)11);
        Narrow(SqlTypes.NullableInt16, (short)7, (short)11);
        Narrow(SqlTypes.NullableUInt16, (ushort)7, (ushort)11);
        Narrow(SqlTypes.NullableInt32, 7, 11);
        Narrow(SqlTypes.NullableUInt32, 7u, 11u);
        EmitBound("single", "float", single);
        EmitBound("double", "double", wide);
        EmitBound("int64", "int64", value);
        EmitBound("uint64", "uint64", Sql.JsonValue(input, path).Returning(SqlTypes.NullableUInt64));
        var caps = ExpansionCatalog.Describe(profile);
        foreach (var id in new[] { "document.returning", "document.null-on-empty", "document.error-on-empty", "document.default-on-empty",
                                   "document.null-on-error", "document.error-on-error", "document.default-on-error" })
        {
            foreach (var target in new[] { "int8", "uint8", "int16", "uint16", "int32", "uint32" })
            {
                var row = caps.Require(id, "mysql.json-value.fixed-path." + target);
                string[] codecs = target is "int16" or "int32" ? ["cast." + target + ".checked"] : [];
                if (row.State != SqlCapabilityState.Emulated || !row.RequiredCodecIds.SequenceEqual(codecs))
                    throw new Exception("Missing JSON_VALUE integer width or checked reader " + target);
            }
            var decimalRow = caps.Require(id, "mysql.json-value.fixed-path.decimal-facets");
            if (decimalRow.State != SqlCapabilityState.Emulated || decimalRow.LoweringRuleId != "mysql.json-value.checked-decimal-facets")
                throw new Exception("Missing checked DECIMAL rounding boundary for " + id);
            var dateRow = caps.Require(id, "mysql.json-value.fixed-path.date");
            if (dateRow.State != SqlCapabilityState.Emulated || dateRow.LoweringRuleId != "mysql.json-value.checked-date")
                throw new Exception("Missing checked DATE outcome " + id);
            var timeRow = caps.Require(id, "mysql.json-value.fixed-path.time6");
            if (timeRow.State != SqlCapabilityState.Emulated || timeRow.LoweringRuleId != "mysql.json-value.checked-time6")
                throw new Exception("Missing checked TIME(6) outcome " + id);
            var stampRow = caps.Require(id, "mysql.json-value.fixed-path.datetime6");
            if (stampRow.State != SqlCapabilityState.Emulated || stampRow.LoweringRuleId != "mysql.json-value.checked-datetime6")
                throw new Exception("Missing checked DATETIME(6) outcome " + id);
            var doubleRow = caps.Require(id, "mysql.json-value.fixed-path.double");
            if (doubleRow.State != SqlCapabilityState.Emulated || doubleRow.LoweringRuleId != "mysql.json-value.checked-double")
                throw new Exception("Missing checked DOUBLE outcome " + id);
            var singleRow = caps.Require(id, "mysql.json-value.fixed-path.float");
            if (singleRow.State != SqlCapabilityState.Emulated || !singleRow.RequiredCodecIds.Contains("values.float32.exact"))
                throw new Exception("Missing checked FLOAT wire capability " + id);
            if (caps.Require(id, "mysql.json-value.fixed-path.signed").State != SqlCapabilityState.Native ||
                caps.Require(id, "mysql.json-value.parameter-path").ReasonId != "document.mysql.json-value.path")
                throw new Exception("Missing exact MySQL JSON_VALUE capability " + id);
        }

        foreach (var id in new[] { "document.default-on-empty", "document.default-on-error" })
            if (caps.Require(id, "mysql.json-value.parameter-default").ReasonId != "document.mysql.json-value.default")
                throw new Exception("The general MySQL JSON_VALUE parameter-default cell must retain its unsupported classification.");

        Reject(Sql.JsonValue(input, Sql.Upper(Sql.Value("$.n", SqlTypes.Text))).Returning(SqlTypes.NullableInt64), "document.mysql.json-value.path");
        var longParameter = Sql.Value((long?)-7, SqlTypes.NullableInt64);
        Reject(value.DefaultOnError(Sql.Coalesce(longParameter, longParameter)), "document.mysql.json-value.default");
        Reject(Sql.JsonValue(input, Sql.Literal("$[*]", SqlTypes.Text)).Returning(SqlTypes.NullableInt64).DefaultOnError(longParameter),
            "document.mysql.json-value.path-cardinality");
        var domain = SqlTypes.Define<int>(SqlTypes.Int32.Descriptor with { Facets = new(Domain: "rating") });
        Reject(Sql.JsonValue(input, path).Returning(domain), "document.mysql.json-value.returning");
        Reject(Sql.JsonValue(input, path).Returning(SqlTypes.Decimal.Precision(29, 2)), "document.mysql.json-value.decimal-facets");

        void EmitBound<T>(string name, string category, Field<T> value)
        {
            string availability = "mysql.json-value.singular-path." + category;
            var capabilities = ExpansionCatalog.Describe(profile);
            foreach (string operation in new[] { "document.json-value", "document.default-on-empty", "document.default-on-error" })
                foreach (string kind in new[] { ".bound-default", ".outer-column-default" })
                    if (capabilities.Require(operation, availability + kind).State != SqlCapabilityState.Emulated)
                        throw new Exception("Missing typed JSON outcome " + operation + "/" + availability + kind);

            var emptyParameter = Sql.Param("empty", value.Type);
            var errorParameter = Sql.Param("invalid", value.Type);
            var emptyField = Sql.Value(emptyParameter);
            var errorField = Sql.Value(errorParameter);
            Bound("-bound", value.DefaultOnEmpty(emptyField).DefaultOnError(errorField), emptyParameter.Id, errorParameter.Id, document.Id);
            Bound("-missing-error", value.ErrorOnEmpty().DefaultOnError(errorField), errorParameter.Id, document.Id);
            Bound("-conversion-error", value.DefaultOnEmpty(emptyField).ErrorOnError(), emptyParameter.Id, document.Id);

            void Bound(string suffix, Field<T> field, params SlotId[] expected)
            {
                List<SlotId> visits = [];
                string sql = new TestWriter(profile, item =>
                {
                    if (item.Type != (item.Slot == document.Id ? Sql.NullableJsonType.Descriptor : value.Type.Descriptor))
                        throw new Exception("Unexpected JSON parameter type.");
                    visits.Add(item.Slot);
                }).Render(field.Node);
                if (!visits.SequenceEqual(expected)) throw new Exception("Unexpected JSON parameter order.");
                File.WriteAllText(Path.Combine(directory, "mysql-json-value-" + name + suffix + ".sql"), "SELECT " + sql);
            }
        }

        void EmitChecked<T>(string name, Field<T> value, Field<T> missing, Field<T> invalid, Field<T> nullValue, string? category = null)
        {
            EmitBound(name, category ?? (name switch { "time" => "time6", "stamp" => "datetime6", _ => name }), value);
            foreach (var (suffix, field) in new[] { ("", value.DefaultOnEmpty(missing).DefaultOnError(invalid)),
                ("-null", value), ("-default-null", value.DefaultOnEmpty(nullValue).DefaultOnError(nullValue)),
                ("-error", value.ErrorOnEmpty().ErrorOnError()) })
            {
                int visits = 0;
                var sql = new TestWriter(profile, parameter =>
                {
                    if (parameter.Slot != document.Id) throw new Exception("Unexpected checked JSON document bind.");
                    visits++;
                }).Render(field.Node);
                if (visits != 1) throw new Exception("The checked outcome must evaluate its document once.");
                File.WriteAllText(Path.Combine(directory, "mysql-json-value-" + name + suffix + ".sql"), "SELECT " + sql);
            }
        }

        void Narrow<T>(SqlType<T?> type, T missing, T invalid) where T : struct
        {
            var field = Sql.JsonValue(input, path).Returning(type);
            var choices = new[] { ("defaults", field.DefaultOnEmpty(Sql.Literal<T?>(missing, type)).DefaultOnError(Sql.Literal<T?>(invalid, type))),
                                  ("null", field.NullOnError()), ("error", field.ErrorOnError()) };
            EmitBound(type.Descriptor.Id.Value, type.Descriptor.Id.Value, field);
            foreach (var (policy, expression) in choices)
            {
                int count = 0;
                string sql = new TestWriter(profile, p =>
                {
                    if (p.Slot != document.Id) throw new Exception("Unexpected JSON_VALUE input.");
                    ++count;
                }).Render(expression.Node);
                if (count != 1) throw new Exception("Narrow JSON_VALUE must evaluate its document exactly once.");
                File.WriteAllText(Path.Combine(directory, $"mysql-json-value-{policy}-{type.Descriptor.Id.Value}.sql"), "SELECT " + sql);
            }
        }

        void Reject<T>(Field<T> field, string reason)
        {
            int visits = 0;
            try { new TestWriter(profile, _ => ++visits).Render(field.Node); }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == reason && visits == 0) { return; }
            throw new InvalidOperationException("Expected JSON_VALUE rejection before the document was visited: " + reason);
        }
    }
}
