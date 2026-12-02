using Korda.Orm;

internal static class MySqlTemporalPrecisionCases
{
    internal static void Run(string directory, DatabaseFamily family)
    {
        var profile = ExpansionFixtureProfiles.For(family);
        var caps = ExpansionCatalog.Describe(profile);
        var document = Sql.Param("doc", Sql.NullableJsonType);
        var input = Sql.Value(document);
        var path = Sql.Literal("$.n", SqlTypes.Text);
        for (int precision = 0; precision < 6; precision++)
        {
            var clock = SqlTypes.Define<TimeOnly?>(SqlTypes.NullableTime.Descriptor with { Facets = new(Precision: precision) });
            var stamp = SqlTypes.Define<DateTime?>(SqlTypes.NullableTimestamp.Descriptor with { Facets = new(Precision: precision) });
            Check(clock, "time", precision, new TimeOnly(1, 2, 3), new TimeOnly(20, 15, 30));
            Check(stamp, "datetime", precision, new DateTime(2001, 2, 3, 1, 2, 3), new DateTime(2004, 5, 6, 20, 15, 30));
        }
        var narrow = SqlTypes.Define<TimeOnly?>(SqlTypes.NullableTime.Descriptor with { Facets = new(Precision: 3) });
        var unknown = Sql.JsonValue(input, Sql.Literal("$[*]", SqlTypes.Text)).Returning(narrow);
        int visits = 0;
        try { new TestWriter(profile, _ => visits++).Render(unknown.Node); }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && visits == 0) { return; }
        throw new Exception("A multi-target temporal path reached the single-value renderer or consumed the document parameter.");

        void Check<T>(SqlType<T?> type, string kind, int precision, T empty, T error) where T : struct
        {
            var field = Sql.JsonValue(input, path).Returning(type);
            string availability = (family == DatabaseFamily.MySql ? "mysql" : "maria") + ".json-value.singular-path." + kind + "-facets";
            foreach (string operation in new[] { "document.json-value", "document.returning", "document.null-on-empty",
                "document.error-on-empty", "document.default-on-empty", "document.null-on-error", "document.error-on-error", "document.default-on-error" })
                if (caps.Require(operation, availability).State != SqlCapabilityState.Emulated) throw new Exception(availability + "/" + operation);
            foreach (string operation in new[] { "document.json-value", "document.default-on-empty", "document.default-on-error" })
                foreach (string suffix in new[] { ".bound-default", ".outer-column-default" })
                    if (caps.Require(operation, availability + suffix).State != SqlCapabilityState.Emulated) throw new Exception(availability + suffix);

            var emptyParameter = Sql.Param("empty", type);
            var errorParameter = Sql.Param("error", type);
            Emit("fixed", field.DefaultOnEmpty(Sql.Literal<T?>(empty, type)).DefaultOnError(Sql.Literal<T?>(error, type)), document.Id);
            Emit("bound", field.DefaultOnEmpty(Sql.Value(emptyParameter)).DefaultOnError(Sql.Value(errorParameter)),
                emptyParameter.Id, errorParameter.Id, document.Id);
            Emit("strict", field.ErrorOnEmpty().ErrorOnError(), document.Id);
            Emit("null", field.NullOnEmpty().NullOnError(), document.Id);

            void Emit(string name, Field<T?> source, params SlotId[] expected)
            {
                List<SlotId> slots = [];
                string sql = new TestWriter(profile, item =>
                {
                    if (item.Type != (item.Slot == document.Id ? Sql.NullableJsonType.Descriptor : type.Descriptor))
                        throw new Exception("A temporal JSON fallback lost its declared precision.");
                    slots.Add(item.Slot);
                }).Render(source.Node);
                if (!slots.SequenceEqual(expected)) throw new Exception("Temporal JSON extraction changed its parameter occurrences.");
                File.WriteAllText(Path.Combine(directory, $"{family}-precision-{kind}{precision}-{name}.sql"), "SELECT " + sql);
            }
        }
    }
}
