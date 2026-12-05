using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class DocumentFieldCases
{
    private sealed record Ordinary(string Id, string Sql, SqlTypeDescriptor[] Parameters);

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<(string Source, Func<SqlProfile, Ordinary> Render)>();
        void Add<T>(string source, Field<T> field)
        {
            cases.Add((source, profile =>
            {
                var template = SqlRenderer.Render(Sql.Select(field), profile);
                return new(template.Id.ToString(), template.Sql, [.. template.Parameters.Select(p => p.Type)]);
            }));
        }

        var text = Sql.Value("key", SqlTypes.Text);
        JsonText json = Sql.Json("[1,2]");
        JsonbText jsonb = Sql.Jsonb("[1,2]");
        var j = Sql.Value(json);
        var b = Sql.Value(jsonb);
        var n = Sql.Value((JsonText?)null);
        var nb = Sql.Value((JsonbText?)null);
        Add("Sql.Value(j)", j);
        Add("Sql.Value(n)", n);
        Add("Sql.Value(b)", b);
        Add("Sql.Value(nb)", nb);
        Add("Sql.JsonArrayLength(j)", Sql.JsonArrayLength(json));
        Add("Sql.JsonArrayLength(Sql.Value(j))", Sql.JsonArrayLength(j));
        Add("Sql.JsonArrayLength(Sql.Value(n))", Sql.JsonArrayLength(n));
        Add("Sql.JsonbArrayLength(b)", Sql.JsonbArrayLength(jsonb));
        Add("Sql.JsonbArrayLength(Sql.Value(b))", Sql.JsonbArrayLength(b));
        Add("Sql.JsonbArrayLength(Sql.Value(nb))", Sql.JsonbArrayLength(nb));

        Add("Sql.JsonValue(Sql.Value(j), key)", Sql.JsonValue(j, "key"));
        Add("Sql.JsonValue(Sql.Value(j), Sql.Value(key, SqlTypes.Text))", Sql.JsonValue(j, text));
        Add("Sql.JsonValue(Sql.Value(n), key)", Sql.JsonValue(n, "key"));
        Add("Sql.JsonValue(Sql.Value(n), Sql.Value(key, SqlTypes.Text))", Sql.JsonValue(n, text));
        Add("Sql.JsonbValue(Sql.Value(b), key)", Sql.JsonbValue(b, "key"));
        Add("Sql.JsonbValue(Sql.Value(b), Sql.Value(key, SqlTypes.Text))", Sql.JsonbValue(b, text));
        Add("Sql.JsonbValue(Sql.Value(nb), key)", Sql.JsonbValue(nb, "key"));
        Add("Sql.JsonbValue(Sql.Value(nb), Sql.Value(key, SqlTypes.Text))", Sql.JsonbValue(nb, text));

        void TextOperands(string function, string document, string role, Condition captured, Condition child)
        {
            // Reversing named arguments changes their C# evaluation order only.
            Add($"Sql.Field(Sql.{function}({role}: key, document: {document}))", Sql.Field(captured));
            Add($"Sql.Field(Sql.{function}({document}, Sql.Value(key, SqlTypes.Text)))", Sql.Field(child));
        }

        TextOperands("JsonExists", "Sql.Value(j)", "path", Sql.JsonExists(j, "key"), Sql.JsonExists(j, text));
        TextOperands("JsonExists", "Sql.Value(n)", "path", Sql.JsonExists(n, "key"), Sql.JsonExists(n, text));
        TextOperands("JsonbExists", "Sql.Value(b)", "path", Sql.JsonbExists(b, "key"), Sql.JsonbExists(b, text));
        TextOperands("JsonbExists", "Sql.Value(nb)", "path", Sql.JsonbExists(nb, "key"), Sql.JsonbExists(nb, text));
        TextOperands("JsonKeyExists", "j", "key", Sql.JsonKeyExists(json, "key"), Sql.JsonKeyExists(json, text));
        TextOperands("JsonKeyExists", "Sql.Value(j)", "key", Sql.JsonKeyExists(j, "key"), Sql.JsonKeyExists(j, text));
        TextOperands("JsonKeyExists", "Sql.Value(n)", "key", Sql.JsonKeyExists(n, "key"), Sql.JsonKeyExists(n, text));
        TextOperands("JsonbKeyExists", "b", "key", Sql.JsonbKeyExists(jsonb, "key"), Sql.JsonbKeyExists(jsonb, text));
        TextOperands("JsonbKeyExists", "Sql.Value(b)", "key", Sql.JsonbKeyExists(b, "key"), Sql.JsonbKeyExists(b, text));
        TextOperands("JsonbKeyExists", "Sql.Value(nb)", "key", Sql.JsonbKeyExists(nb, "key"), Sql.JsonbKeyExists(nb, text));

        const string path = "Sql.JsonValue(Sql.Value(j), Sql.Value(key, SqlTypes.Text))";
        var value = Sql.JsonValue(j, text);
        var number = value.Returning(SqlTypes.NullableInt32);
        const string asNumber = path + ".Returning(SqlTypes.NullableInt32)";
        Add(asNumber, number);
        Add(path + ".Returning(SqlTypes.NullableText)", value.Returning(SqlTypes.NullableText));
        Add(asNumber + ".NullOnEmpty()", number.NullOnEmpty());
        Add(asNumber + ".NullOnError()", number.NullOnError());
        Add(asNumber + ".ErrorOnEmpty()", number.ErrorOnEmpty());
        Add(asNumber + ".ErrorOnError()", number.ErrorOnError());
        Add(asNumber + ".DefaultOnEmpty(Sql.Value((int?)7))", number.DefaultOnEmpty(Sql.Value((int?)7)));
        Add(asNumber + ".DefaultOnError(Sql.Value((int?)8))", number.DefaultOnError(Sql.Value((int?)8)));
        Add(asNumber + ".DefaultOnError(Sql.Value((int?)8)).NullOnError()", number.DefaultOnError(Sql.Value((int?)8)).NullOnError());
        Add(asNumber + ".Default(Sql.Value((int?)7)).OnEmpty()", number.Default(Sql.Value((int?)7)).OnEmpty());
        Add("Sql.Default(fallback: Sql.Value((int?)8), source: " + asNumber + ").OnError()", Sql.Default(number, Sql.Value((int?)8)).OnError());

        Add(asNumber + ".WithJsonOnEmptyDefault(Sql.Value((int?)13))", number.WithJsonOnEmptyDefault(Sql.Value((int?)13)));
        Add(asNumber + ".WithJsonOnErrorDefault(null)", number.WithJsonOnErrorDefault(null));
        Add(asNumber + ".WithJsonOnEmptyDefault(Sql.Value((int?)13)).GetJsonOnEmptyDefault()!.AsField(SqlTypes.NullableInt32)",
            number.WithJsonOnEmptyDefault(Sql.Value((int?)13)).GetJsonOnEmptyDefault()!.AsField(SqlTypes.NullableInt32));
        Add(asNumber + ".Default(Sql.Value((int?)14)).OnError().GetJsonOnErrorDefault()!.AsField(SqlTypes.NullableInt32)",
            number.Default(Sql.Value((int?)14)).OnError().GetJsonOnErrorDefault()!.AsField(SqlTypes.NullableInt32));

        const string length = "Sql.JsonArrayLength(Sql.Value(j))";
        const string keyCheck = "Sql.JsonKeyExists(Sql.Value(j), Sql.Value(key, SqlTypes.Text))";
        var hasKey = Sql.JsonKeyExists(j, text);
        Add(length + ".GetJsonArrayLengthField().AsField(Sql.GetDataType<JsonText>())",
            Sql.JsonArrayLength(j).GetJsonArrayLengthField().AsField(Sql.GetDataType<JsonText>()));
        Add(length + ".WithJsonArrayLengthField(Sql.Value(j))", Sql.JsonArrayLength(j).WithJsonArrayLengthField(j));
        Add(keyCheck + ".GetJsonKeyExistsJson().AsField(Sql.GetDataType<JsonText>())",
            hasKey.GetJsonKeyExistsJson().AsField(Sql.GetDataType<JsonText>()));
        Add(keyCheck + ".GetJsonKeyExistsKey().AsField(SqlTypes.Text)", hasKey.GetJsonKeyExistsKey().AsField(SqlTypes.Text));
        Add("Sql.Field(" + keyCheck + ".WithJsonKeyExistsJson(Sql.Value(j)))", Sql.Field(hasKey.WithJsonKeyExistsJson(j)));
        Add("Sql.Field(" + keyCheck + ".WithJsonKeyExistsKey(Sql.Value(key, SqlTypes.Text)))", Sql.Field(hasKey.WithJsonKeyExistsKey(text)));
        Add(path + ".GetJsonValueJson().AsField(Sql.GetDataType<JsonText>())", value.GetJsonValueJson().AsField(Sql.GetDataType<JsonText>()));
        Add(path + ".GetJsonValuePath().AsField(SqlTypes.Text)", value.GetJsonValuePath().AsField(SqlTypes.Text));
        Add(path + ".WithJsonValueJson(Sql.Value(j))", value.WithJsonValueJson(j));
        Add(path + ".WithJsonValuePath(Sql.Value(key, SqlTypes.Text))", value.WithJsonValuePath(text));

        const string binaryLength = "Sql.JsonbArrayLength(Sql.Value(b)).WithJsonArrayLengthField(Sql.Value(b)).GetJsonArrayLengthField().AsField(Sql.GetDataType<JsonbText>())";
        Add(binaryLength, Sql.JsonbArrayLength(b).WithJsonArrayLengthField(b).GetJsonArrayLengthField().AsField(Sql.GetDataType<JsonbText>()));

        AddNumber("SqlTypes.Int8", "(sbyte)number()", (sbyte)3, SqlTypes.Int8);
        AddNumber("SqlTypes.UInt8", "(byte)number()", (byte)3, SqlTypes.UInt8);
        AddNumber("SqlTypes.UInt16", "(ushort)number()", (ushort)3, SqlTypes.UInt16);
        AddNumber("SqlTypes.UInt32", "(uint)number()", 3u, SqlTypes.UInt32);
        AddNumber("SqlTypes.UInt64", "(ulong)number()", 3uL, SqlTypes.UInt64);
        AddNumber("SqlTypes.Decimal.Precision(7,2)", "(decimal)number()", 3m, SqlTypes.Decimal.Precision(7, 2));
        AddNumber("SqlTypes.NullableDecimal.Precision(7,2)", "(decimal?)number()", (decimal?)3m, SqlTypes.NullableDecimal.Precision(7, 2));

        void AddNumber<T>(string descriptor, string expression, T fallback, SqlType<T> type) =>
            Add($"Sql.JsonValue(Sql.Value(n), Sql.Literal(\"$.v\")).Returning({descriptor}).DefaultOnError(Sql.Value({expression},{descriptor}))",
                Sql.JsonValue(n, Sql.Literal("$.v")).Returning(type).DefaultOnError(Sql.Value(fallback, type)));

        var methods = cases.Select((c, i) =>
        {
            string terminal = $"Sql.Select({c.Source}).Single(s)";
            if (c.Source == path) terminal = $"({terminal})!.Value.JsonData()";
            return $"object S{i}(OrmSession s, JsonText j, JsonText? n, JsonbText b, JsonbText? nb, string key, System.Func<int> number) => {terminal};";
        });
        const string rejected = """
            object DynamicallyTyped(OrmSession s, JsonText j, SqlType<int?> result) =>
                Sql.Select(Sql.JsonValue(Sql.Value(j), "$.x").Returning(result)).Single(s);
            object WrongOutcome(OrmSession s) => Sql.Select(Sql.Value((int?)5).ErrorOnEmpty()).Single(s);
            object WrongNode(OrmSession s) => Sql.Select(Sql.True().GetJsonKeyExistsKey().AsField(SqlTypes.Text)).Single(s);
            object WrongOperand(OrmSession s, JsonText j) =>
                Sql.Select(Sql.JsonArrayLength(Sql.Value(j)).WithJsonArrayLengthField(Sql.Value("[]",SqlTypes.Text))).Single(s);
            object UnprovedWitness(OrmSession s, JsonText j, SqlType<JsonText> type) =>
                Sql.Select(Sql.JsonArrayLength(Sql.Value(j)).GetJsonArrayLengthField().AsField(type)).Single(s);
            object DetachedStep(OrmSession s, JsonValueDefaultStep<int?> step) => Sql.Select(step.OnError()).Single(s);
            object InvalidDefault(OrmSession s) => Sql.Select(Sql.Value((int?)4).Default(Sql.Value((int?)1)).OnEmpty()).Single(s);
            object MissingFallback(OrmSession s, JsonText j) =>
                Sql.Select(Sql.JsonValue(Sql.Value(j), "$.k").GetJsonOnErrorDefault()!.AsField(SqlTypes.NullableInt32)).Single(s);
            object ClearedActiveDefault(OrmSession s, JsonText j) => Sql.Select(Sql.JsonValue(Sql.Value(j), "$.k").Returning(SqlTypes.NullableInt32)
                .Default(Sql.Value((int?)3)).OnEmpty().WithJsonOnEmptyDefault(null)).Single(s);
            object WrongReturning(OrmSession s) => Sql.Select(Sql.Value(3).Returning(SqlTypes.NullableInt32)).Single(s);
            object UnknownNumericFacets(OrmSession s, JsonText j, decimal value, int digits) => Sql.Select(
                Sql.JsonValue(Sql.Value(j), Sql.Literal("$.v")).Returning(SqlTypes.Decimal.Precision(7,2))
                    .DefaultOnError(Sql.Value(value, SqlTypes.Decimal.Precision(digits,2)))).Single(s);
            """;
        var textSource = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class Doc {" + string.Join("\n", methods) + rejected + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(textSource, path: Path.GetFullPath("DocumentFields.cs"));
        var options = basis.Options.WithSpecificDiagnosticOptions(basis.Options.SpecificDiagnosticOptions.SetItem("CS8602", ReportDiagnostic.Error));
        var compilation = basis.WithOptions(options).AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.Select(d => d.ToString())));
        var catalog = MethodBindingCatalog.Core;
        var selected = profiles.Select(p => p with { Opportunistic = true }).ToImmutableArray();
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(textSource.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, selected, catalog.Bindings, catalog.Matches, default);
        var rejectedCodes = sites.Skip(cases.Count).Select(s => s.Diagnostic?.Code).ToArray();
        if (!rejectedCodes.SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC012", "ORMPC003", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC012"]))
            throw new InvalidOperationException("Unexpected SQL/JSON option diagnostics: " + string.Join(", ", rejectedCodes));
        var edits = new List<SiteReplacement>();
        foreach (var (site, example) in sites.Zip(cases))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(example.Source + ": " + site.Diagnostic?.Message);
            if (example.Source == binaryLength &&
                plan.ScalarExpression?.SelectedMetadataOperations().ToHashSet().SetEquals(
                    ["model.e13.jsonbarraylength.read-field", "model.e13.jsonbarraylength.replace-field"]) != true)
                throw new InvalidOperationException("The JSONB length model selected an incorrect contextual source operation.");
            var frozen = plan.Variants.Single().Templates;
            foreach (var profile in selected)
            {
                Ordinary ordinary;
                try { ordinary = example.Render(profile.Profile); }
                catch (KordaOrmException error) when (error.Code is "KORM-DIALECT-001" or "KORM-DIALECT-002" or "KORM-DIALECT-004")
                {
                    if (frozen.ContainsKey(profile.Name) || !site.RejectedProfiles.Any(p => p.Candidate.Name == profile.Name))
                        throw new InvalidOperationException($"{profile.Name} accepted an unavailable document operation: {example.Source}");
                    continue;
                }
                if (!frozen.TryGetValue(profile.Name, out var actual) || actual.TemplateId.ToString() != ordinary.Id ||
                    actual.Sql != ordinary.Sql || !actual.Parameters.Select(p => p.Type).SequenceEqual(ordinary.Parameters))
                    throw new InvalidOperationException($"{profile.Name} changed the document SQL, identity or parameter order: {example.Source}");
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason))
                throw new InvalidOperationException($"Could not emit {example.Source}: {reason}");
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
