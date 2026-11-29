using Korda.Orm;

internal static class CheckedConcatCases
{
    internal static void Write(string destination)
    {
        var table = Table.Define(Sql.Name("concat_inputs"));
        var value = table.Column("v",SqlTypes.NullableText);
        var position = table.Column("i",SqlTypes.NullableInt32);
        var bytes = table.Column("b",SqlTypes.NullableBinary);
        var comma = Sql.Literal(",");
        foreach (var family in new[] { DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            var writer = new LeafWriter(family, allowBindings: true);
            using var output = File.CreateText(destination + "." + family + ".concat");
            Emit("bound-order",Sql.GroupConcat(value).OrderBy(Sql.Value((long?)-22,SqlTypes.NullableInt64).Asc()));
            Emit("literal-order",Sql.GroupConcat(value).OrderBy(Sql.Literal(2).Asc()));
            Emit("text",Sql.GroupConcat(value).OrderBy(position.Asc(NullOrder.Last)));
            Emit("unicode",Sql.ListAgg(value,Sql.Literal("🌱")).WithinGroupOrderBy(position.Asc()));
            Emit("distinct",Sql.GroupConcatDistinct(value).OrderBy(position.Asc()));
            Emit("binary",Sql.BinaryListAgg(bytes,Sql.Literal(new byte[]{0xff,0})).WithinGroupOrderBy(position.Asc()));
            Emit("filtered",Sql.StringAgg(value,comma).OrderBy(position.Asc())
                .FilterWhere(position.Ge(Sql.Literal((int?)2,SqlTypes.NullableInt32))));
            Reject(Sql.GroupConcat(value,Sql.Value("|")), "group-concat.nonliteral-separator");
            Reject(Sql.GroupConcat(value).Over(Sql.Window()), "group-concat.window");
            var signature = new SqlFunctionSignature<string?>(
                Sql.Name("concat_tick"),SqlTypes.NullableText,"test.concat_tick",RoutineVolatility.Volatile,SqlTypes.NullableText.Descriptor);
            var tick = Sql.Function(signature,value);
            Reject(Sql.GroupConcat(tick),"group-concat.repeated-input");
            var unstable = Sql.Select(tick.As("v")).From(table).AsTable("unfrozen");
            var unbound = Sql.Select(Sql.GroupConcat(unstable.Column("v",SqlTypes.NullableText))).From(unstable);
            try
            {
                StoredAggregateInputs.Validate(unbound.Node,writer.Profile);
                throw new InvalidOperationException("A potentially merged volatile projection was accepted.");
            }
            catch (KordaOrmException error) when (error.Operation=="group-concat.unmaterialized-input") { }
            void Emit(string name,IField field) =>
                output.WriteLine(name+"\t"+writer.Render(QueryProjection.Payload(field).Node));
            void Reject(IField field,string operation)
            {
                try { writer.Render(QueryProjection.Payload(field).Node); }
                catch (KordaOrmException error) when (error.Operation==operation && error.Profile==writer.Profile) { return; }
                throw new InvalidOperationException("Missing diagnosis for " + operation);
            }
        }
    }
}
