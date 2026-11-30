using Korda.Orm;

internal static class DocumentProfileCases
{
    internal static void Run(string directory, SqlProfile postgres)
    {
        static Field<string> S(string text) => Sql.Literal(text, SqlTypes.Text);
        var one = Sql.Literal(1, SqlTypes.Int32);
        var two = Sql.Literal(2, SqlTypes.Int32);
        var nil = Sql.Literal<string?>(null, SqlTypes.NullableText);
        var doc = Sql.JsonObject(Sql.JsonEntry(S("a"), Sql.JsonArray(one, two)));
        var binary = Sql.JsonbObject(Sql.JsonEntry(S("a"), Sql.JsonbArray(one, two)));
        var xmlType = SqlXml.Type;
        var xml = Sql.XmlParseDocument(S("<r>text</r>"), xmlType);
        var sources = new[] { (DatabaseFamily.PostgreSql, "postgres"), (DatabaseFamily.Sqlite, "sqlite"),
            (DatabaseFamily.MySql, "mysql"), (DatabaseFamily.MariaDb, "mariadb") };

        foreach (var (family, label) in sources)
        {
            var profile = postgres with { Family = family };
            var w = new TestWriter(profile);
            var compound = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            if (compound) OrderedJsonArrayCases.Run(directory,profile);
            var scalarName = compound ? Sql.Name("korda_e15_fixture", "add_one") : Sql.Name("abs");
            var declaredScalar = new SqlFunctionSignature<int>(scalarName, SqlTypes.Int32, "fixture.scalar",
                RoutineVolatility.Immutable, SqlTypes.Int32.Descriptor);
            var declaredAggregate = new SqlFunctionSignature<long?>(Sql.Name("sum"), SqlTypes.NullableInt64, "fixture.aggregate",
                RoutineVolatility.Immutable, SqlTypes.Int32.Descriptor);
            var named = new DialectCapabilitySet("fixtures", "1", profile,
                [new("function.aggregate", "fixture.aggregate", SqlCapabilityState.Native, [], null, ExpansionPhase.None, null, [], CommandTransportRequirement.Any),
                 new("function.aggregate-distinct", "fixture.aggregate", SqlCapabilityState.Native, [], null, ExpansionPhase.None, null, [], CommandTransportRequirement.Any),
                 new("function.scalar", "fixture.scalar", SqlCapabilityState.Native, [], null, ExpansionPhase.None, null, [], CommandTransportRequirement.Any)]);
            var routines = new List<string>();
            NamedFunctionWriter.Write((NamedFunctionNode)Sql.Function(scalarName, declaredScalar, two).Node, named, w);
            routines.Add(w.Take());
            if (!compound)
            {
                foreach (var field in new[] { Sql.Aggregate("sum", declaredAggregate, one), Sql.AggregateDistinct("sum", declaredAggregate, one) })
                {
                    NamedFunctionWriter.Write((NamedFunctionNode)field.Node, named, w);
                    routines.Add(w.Take());
                }
            }
            File.WriteAllText(Path.Combine(directory, label + "-routines.sql"), "SELECT " + string.Join(", ", routines) + " FROM matrix_rows;");
            var scalar = new List<SqlNode> { Sql.JsonArray().Node, Sql.JsonObject().Node, Sql.JsonKeys(doc).Node,
                Sql.JsonKeys(Sql.JsonObject()).Node, Sql.JsonExists(doc, S("$.a[1]")).Node, Sql.JsonExists(doc, S("$.missing")).Node,
                Sql.JsonGetElementAsText(Sql.JsonGetAttribute(doc, S("a")), one).Node,
                Sql.JsonQuery(doc, S("$.a")).Node, Sql.JsonValue(doc, S("$.a[0]")).Node, Sql.JsonValue(doc, S("$.a")).Node };
            if (family == DatabaseFamily.PostgreSql)
            {
                scalar.AddRange([Sql.JsonbKeys(binary).Node, Sql.JsonbKeys(Sql.JsonbObject()).Node,
                    Sql.JsonbArrayLength(Sql.JsonbGetAttribute(binary, S("a"))).Node, Sql.JsonbKeyExists(binary, S("a")).Node,
                    Sql.JsonbExists(binary, S("$.missing")).Node, Sql.JsonbGetElement(Sql.JsonbGetAttribute(binary, S("a")), one).Node,
                    Sql.JsonbGetAttributeAsText(Sql.JsonbObject(Sql.JsonEntry(S("k"), S("kept"))), S("k")).Node,
                    Sql.JsonbGetElementAsText(Sql.JsonbArray(S("k")), Sql.Literal(0, SqlTypes.Int32)).Node,
                    Sql.JsonbQuery(binary, S("$.a")).Node, Sql.JsonbValue(binary, S("$.a[0]")).Node,
                    Sql.JsonObject(Sql.JsonEntry(S("k"), nil)).AbsentOnNull().Node,
                    Sql.JsonArray(nil).NullOnNull().Returning(SqlTypes.Text).Node,
                    Sql.XmlConcat(xmlType, new List<Field<SqlXml>> { xml, xml }).Node,
                    Sql.XmlSerializeContent(Sql.XmlParseContent(S("free<r/>"), xmlType), SqlTypes.Text).Node,
                    Sql.XmlForest(xmlType, two.As("t")).Node, xml.IsNotDocument().Node,
                    Sql.XmlExists(S("/r")).PassingByValue(xml).Node,
                    Sql.XmlQuery(S("/r/text()")).Passing(xml, SqlTypes.NullableReference(xmlType)).Node]);
                Reject("KORM-DIALECT-001", () => w.Render(Sql.JsonRemove(doc, S("$.a")).Node));
                Reject("KORM-DIALECT-001", () => w.Render(Sql.JsonbInsert(binary, S("$.b"), one).Node));
            }
            else
            {
                scalar.AddRange([Sql.JsonInsert(doc, S("$.a"), two).Node, Sql.JsonInsert(doc, S("$.b"), two).Node,
                    Sql.JsonReplace(doc, S("$.a"), two).Node, Sql.JsonReplace(doc, S("$.b"), two).Node,
                    Sql.JsonSet(doc, S("$.a"), Sql.JsonArray(one)).Node, Sql.JsonRemove(doc, S("$.a")).Node]);
                Reject("KORM-DIALECT-001", () => w.Render(binary.Node));
                Reject("KORM-DIALECT-001", () => w.Render(xml.Node));
                Reject("KORM-DIALECT-001", () => w.Render(Sql.JsonQuery(doc, S("$.a[*]")).WithConditionalWrapper().Node));
            }
            File.WriteAllText(Path.Combine(directory, label + "-document-profiles.sql"),
                "SELECT " + string.Join(", ", scalar.Select(w.Render)) + ";");

            var aggregate = new List<SqlNode> { Sql.JsonArrayAgg(one).Node, Sql.JsonObjectAgg(S("k"), two).Node };
            if (family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite)
                aggregate.Add(Sql.JsonArrayAggDistinct(one).OrderBy(one.Desc()).Node);
            if (family == DatabaseFamily.PostgreSql)
                aggregate.AddRange([Sql.JsonbArrayAgg(one).Node, Sql.JsonbArrayAggDistinct(one).Node, Sql.JsonbObjectAgg(S("k"), two).Node,
                    Sql.JsonbArrayAgg(nil).AbsentOnNull().Node, Sql.XmlAgg(xml, SqlTypes.NullableReference(xmlType)).OrderBy(two.Desc()).Node]);
            if (family == DatabaseFamily.MariaDb)
            {
                Reject("KORM-DIALECT-001", () => w.Render(Sql.JsonArrayAggDistinct(S("x")).Node));
                var table = Table.Define(Sql.Name("matrix_text"));
                var key = table.Column("k", SqlTypes.Text);
                var value = table.Column("v", SqlTypes.Text);
                MariaJsonCases.Run(directory, profile);
                Reject("KORM-DIALECT-001", () => w.Render(Sql.JsonArrayAgg(Sql.Function(scalarName, declaredScalar, two)).Node));
                var query = Sql.Select(value.As("v")).From(table).OrderBy(key.Asc()).LimitLiteral(1);
                File.WriteAllText(Path.Combine(directory, "mariadb-safe-json.sql"), "SELECT " +
                    string.Join(", ", new SqlNode[] { Sql.JsonArray(query).Node, Sql.JsonArray(query.LimitLiteral(0)).Node,
                        Sql.JsonArray(Sql.Select(nil)).NullOnNull().Node, Sql.JsonArray(Sql.Select(nil)).AbsentOnNull().Node }
                        .Select(w.Render)) + ";");
            }
            File.WriteAllText(Path.Combine(directory, label + "-aggregate-profiles.sql"),
                "SELECT " + string.Join(", ", aggregate.Select(w.Render)) + " FROM matrix_rows;");
        }

        var array = Sql.ArrayType(SqlTypes.Int32);
        var input = Sql.Array(array, two, one, two);
        var empty = Sql.Array(array);
        var predicate = Sql.Lambda("value", SqlTypes.Int32, x => x.Gt(one));
        var arrays = new List<SqlNode> { Sql.ArrayAppend(array, input, two).Node, Sql.ArrayPrepend(array, one, input).Node,
            Sql.ArrayConcat(array, input, empty).Node, Sql.ArrayRemove(array, input, two).Node, Sql.ArrayReplace(array, input, two, one).Node,
            Sql.ArrayReverse(array, Sql.Array(array, one, two)).Node, Sql.ArrayLength(array, empty).Node, Sql.Cardinality(array, empty).Node,
            Sql.ArrayOverlap(array, input, empty).Node, Sql.ArrayContains(array, input, two).Node,
            Sql.ArrayToString(array, input, S("|")).Node };
        foreach (var node in new[] { Sql.ArrayMap(array, input, array, Sql.Lambda("value", SqlTypes.Int32, x => x)).Node,
            Sql.ArrayFilter(array, input, predicate).Node, Sql.ArrayAnyMatch(array, empty, predicate).Node,
            Sql.ArrayAllMatch(array, empty, predicate).Node, Sql.ArrayNoneMatch(array, input, predicate).Node })
            arrays.Add(ArrayLambdaLowering.Lower((FunctionNode)node, new ExpansionNames(node), postgres));
        var pg = new TestWriter(postgres);
        File.WriteAllText(Path.Combine(directory, "postgres-array-profiles.sql"), "SELECT json_build_array(" +
            string.Join(", ", arrays.Select(pg.Render)) + ");");
    }

    private static void Reject(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException e) when (e.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
}
