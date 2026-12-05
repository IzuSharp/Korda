using System.Collections.Immutable;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    private static void VerifyMySqlJsonResult(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, string file, int count, DatabaseFamily? family = null)
    {
        var path = Path.Combine(AppContext.BaseDirectory, file);
        var text = SourceText.From("#nullable enable\nusing System; using System.IO;\n" + File.ReadAllText(path),
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: path);
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.Select(d => d.ToString())));
        var catalog = MethodBindingCatalog.Core;
        var engines = profiles.Where(p => family is { } selected ? p.Profile.Family == selected :
            p.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb).ToImmutableArray();
        var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, engines, catalog.Bindings, catalog.Matches, default);
        if (engines.Length != (family.HasValue ? 1 : 2) || sites.Length != count || sites.Any(s => s.Plan is not { } plan ||
            engines.Any(e => !plan.Variants.Single().Templates.ContainsKey(e.Name)) ||
            !Korda.Orm.Compiler.Emission.CompiledSiteEmitter.TryEmit(compilation, plan, out _, out _)))
            throw new InvalidDataException($"Expected {count} compiled SQL/JSON sites in {file}: " +
                string.Join(", ", sites.Select(s => s.Diagnostic?.Message + " " + s.Diagnostic?.OperationId)));
    }

    private static void VerifySqliteIntegralChoices(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var methods = from pair in new[] { ("sbyte", "Int8"), ("byte", "UInt8"), ("short", "Int16"), ("ushort", "UInt16"),
                                          ("int", "Int32"), ("uint", "UInt32"), ("long", "Int64") }
                      from simple in new[] { true, false }
                      let choice = simple ? "Sql.Case(Sql.Value(pick)).When(Sql.One()," : "Sql.Case().When(Sql.Value(pick).Eq(Sql.One()),"
                      select $"object? {pair.Item2}{(simple ? "Simple" : "Searched")}(OrmSession s,int pick,{pair.Item1}? a,{pair.Item1}? b,string path) => " +
                          $"Sql.Select(Sql.JsonValue(Sql.JsonArray(Sql.Coalesce({choice}Sql.Value(a,SqlTypes.Nullable{pair.Item2})).End()," +
                          $"Sql.Value(b,SqlTypes.Nullable{pair.Item2}))).NullOnNull(),Sql.Value(path,SqlTypes.Text)).Returning(SqlTypes.NullableFloat64)).Single(s);";
        var text = SourceText.From("#nullable enable\nusing Korda.Orm; using Korda.Orm.Execution; class IntegralChoices {" +
            string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("IntegralChoices.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var sqlite = profiles.Where(p => p.Profile.Family == DatabaseFamily.Sqlite).ToImmutableArray();
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, sqlite, catalog.Bindings, catalog.Matches, default);
        if (sqlite.IsEmpty || sites.Length != 14 || sites.Any(s => s.Plan is not { } plan ||
            !sqlite.All(p => plan.Variants.Single().Templates.ContainsKey(p.Name)) ||
            !Korda.Orm.Compiler.Emission.CompiledSiteEmitter.TryEmit(compilation, plan, out _, out _)))
            throw new InvalidDataException("Missing integral CASE and COALESCE result plan: " + string.Join(", ", sites.Select(s => s.Diagnostic)));
    }

    private static void VerifySqliteLiteralDocuments(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var text = SourceText.From("""
            #nullable enable
            using Korda.Orm;
            using Korda.Orm.Execution;
            class LiteralDomains {
                static double? Number(OrmSession s, string p) => Sql.Select(Sql.JsonValue(Sql.Literal(JsonText.Parse("[1.25]")),
                    Sql.Value(p,SqlTypes.Text)).Returning(SqlTypes.NullableFloat64)).Single(s);
                static System.DateOnly? Date(OrmSession s, string p) => Sql.Select(Sql.JsonValue(Sql.Literal(Sql.Json("[\"2024-02-29\"]"),Sql.GetDataType<JsonText>()),
                    Sql.Value(p,SqlTypes.Text)).Returning(SqlTypes.NullableDate)).Single(s);
                static System.DateTimeOffset? LiftedChoice(OrmSession s, int pick, string p) => Sql.Select(
                    Sql.JsonQuery(Sql.Coalesce(Sql.Case().When(Sql.Value(pick).Eq(Sql.One()),
                        Sql.Literal(Sql.Json("[\"2000-01-01 00:00:00-0230\"]")).Nullable()).End(),
                        Sql.Literal(Sql.Json("[\"2000-01-01 00:00:00+8:59:59\"]")).Nullable()), Sql.Value(p,SqlTypes.Text))
                        .Returning(SqlTypes.NullableTimestampTz).WithUnconditionalWrapper()).Single(s);
                static double? Dynamic(OrmSession s, string raw, string p) => Sql.Select(Sql.JsonValue(Sql.Literal(Sql.Json(raw)),
                    Sql.Value(p,SqlTypes.Text)).Returning(SqlTypes.NullableFloat64)).Single(s);
                static double? Malformed(OrmSession s, string p) => Sql.Select(Sql.JsonValue(Sql.Literal(Sql.Json("[")),
                    Sql.Value(p,SqlTypes.Text)).Returning(SqlTypes.NullableFloat64)).Single(s);
            }
            """, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("LiteralDomains.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var sqlite = profiles.Where(p => p.Profile.Family == DatabaseFamily.Sqlite).ToImmutableArray();
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, sqlite, catalog.Bindings, catalog.Matches, default);
        if (sqlite.IsEmpty || sites.Length != 5 || sites.Take(3).Any(s => s.Plan is not { } plan ||
            sqlite.Any(profile => !plan.Variants.Single().Templates.ContainsKey(profile.Name)) ||
            !Korda.Orm.Compiler.Emission.CompiledSiteEmitter.TryEmit(compilation, plan, out _, out _)) ||
            sites[3].Diagnostic?.Code != "ORMPC004" || sites[4].Diagnostic?.Code != "ORMPC008")
            throw new InvalidDataException("Unexpected literal document sources: " + string.Join(", ", sites.Select(s => s.Diagnostic)));
    }

    internal static void VerifyDocumentOutcomeModels(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyMySqlJsonResult(basis, profiles, "JsonChoiceResultTests.cs.txt", 3);
        VerifyMySqlJsonResult(basis, profiles, "JsonPathExactNumberTests.cs.txt", 16);
        VerifyMySqlJsonResult(basis, profiles, "StoredExactNumberQueries.cs.txt", 2, DatabaseFamily.MySql);
        VerifyMySqlJsonResult(basis, profiles, "FrozenTableDateQuery.cs.txt", 1);
        VerifyMySqlJsonResult(basis, profiles, "StoredPathDateQuery.cs.txt", 1, DatabaseFamily.MySql);
        VerifyMySqlJsonResult(basis, profiles, "StoredJsonIntegerQuery.cs.txt", 2, DatabaseFamily.MariaDb);
        foreach (var candidate in profiles.Where(p => p.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb))
        {
            // Unselected JSONB-invalid data still prevents a literal from entering the
            // checked exact-number path. The installed consumer exercises convertible
            // mixed documents as well as NUMERIC values outside physical DECIMAL.
            foreach (var raw in new[] { "[1,1e131072]", "[1,0e-16384]", """[1,"\u0000"]""", """{"n":1,"n":2}""" })
            foreach (bool serialized in new[] { false, true })
            {
                var document = Sql.Literal(JsonText.Parse(raw));
                var selector = Sql.Value("$[0]", SqlTypes.Text);
                Action render = serialized
                    ? () => SqlRenderer.Render(Sql.Select(Sql.JsonQuery(document, selector).Returning(SqlTypes.NullableDecimal)), candidate.Profile)
                    : () => SqlRenderer.Render(Sql.Select(Sql.JsonValue(document, selector).Returning(SqlTypes.NullableDecimalInteger)), candidate.Profile);
                try { render(); }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001") { continue; }
                throw new InvalidDataException("An unproven JSON number reached an exact MySQL-family result.");
            }
        }
        VerifySqliteIntegralChoices(basis, profiles);
        VerifySqliteLiteralDocuments(basis, profiles);
        var cases = new Dictionary<ArrayCase, string[]>();
        void Returning<T>(string kind, string source, Field<T> field, string descriptor, SqlType<T> type)
        {
            string returned = source + ".Returning(SqlTypes.NullableText)";
            cases.Add(Case(() => Sql.Select(Sql.Literal(field.Returning(SqlTypes.NullableText).GetJsonReturning()!.Id.Value)),
                "() => Sql.Select(Sql.Literal(" + returned + ".GetJsonReturning()!.Id.Value))"), [$"model.e13.{kind}.replace-returning", $"model.e13.{kind}.read-returning"]);
            cases.Add(Case(() => Sql.Select(field.Returning(SqlTypes.NullableText).WithoutJsonReturning(type)),
                "() => Sql.Select(" + returned + ".WithoutJsonReturning(" + descriptor + "))"), [$"model.e13.{kind}.replace-returning"]);
        }
        const string json = "Sql.JsonArray(Sql.One())";
        const string path = "Sql.Literal(\"$\")";
        var array = Sql.JsonArray(Sql.One());
        var query = Sql.JsonQuery(array, Sql.Literal("$"));
        var value = Sql.JsonValue(array, Sql.Literal("$"));
        Returning("jsonarray", json, array, "Sql.GetDataType<JsonText>()", Sql.GetDataType<JsonText>());
        Returning("jsonarrayquery", "Sql.JsonArray(Sql.Select(Sql.One()))", Sql.JsonArray(Sql.Select(Sql.One())), "Sql.GetDataType<JsonText>()", Sql.GetDataType<JsonText>());
        Returning("jsonobject", "Sql.JsonObject(Sql.Literal(\"k\"), Sql.One())", Sql.JsonObject(Sql.Literal("k"), Sql.One()), "Sql.GetDataType<JsonText>()", Sql.GetDataType<JsonText>());
        Returning("jsonarrayagg", "Sql.JsonArrayAgg(Sql.One())", Sql.JsonArrayAgg(Sql.One()), "Sql.GetDataType<JsonText?>()", Sql.GetDataType<JsonText?>());
        Returning("jsonobjectagg", "Sql.JsonObjectAgg(Sql.Literal(\"k\"), Sql.One())", Sql.JsonObjectAgg(Sql.Literal("k"), Sql.One()), "Sql.GetDataType<JsonText?>()", Sql.GetDataType<JsonText?>());
        Returning("jsonquery", $"Sql.JsonQuery({json}, {path})", query, "Sql.GetDataType<JsonText?>()", Sql.GetDataType<JsonText?>());
        Returning("jsonvalue", $"Sql.JsonValue({json}, {path})", value, "Sql.GetDataType<JsonText?>()", Sql.GetDataType<JsonText?>());
        void Policy<T>(string kind, string source, Field<T> field)
        {
            cases.Add(Case(() => Sql.Select(Sql.Literal((int)field.WithJsonOnEmpty(JsonPathOutcome.Null).GetJsonOnEmpty())),
                $"() => Sql.Select(Sql.Literal((int){source}.WithJsonOnEmpty(JsonPathOutcome.Null).GetJsonOnEmpty()))"), [$"model.e13.{kind}.replace-onempty", $"model.e13.{kind}.read-onempty"]);
            cases.Add(Case(() => Sql.Select(Sql.Literal((int)field.WithJsonOnError(JsonPathOutcome.Error).GetJsonOnError())),
                $"() => Sql.Select(Sql.Literal((int){source}.WithJsonOnError(JsonPathOutcome.Error).GetJsonOnError()))"), [$"model.e13.{kind}.replace-onerror", $"model.e13.{kind}.read-onerror"]);
        }
        Policy("jsonquery", $"Sql.JsonQuery({json}, {path})", query);
        Policy("jsonvalue", $"Sql.JsonValue({json}, {path})", value);
        cases.Add(Case(() => Sql.Select(Sql.Literal((int)Sql.JsonbQuery(Sql.JsonbArray(Sql.One()), Sql.Literal("$"))
            .WithJsonOnEmpty(JsonPathOutcome.EmptyArray).GetJsonOnEmpty()))), ["model.e13.jsonquery.replace-onempty", "model.e13.jsonquery.read-onempty"]);
        cases.Add(Case(() => Sql.Select(Sql.Literal((int)Sql.JsonValue(Sql.JsonArray(Sql.One()), Sql.Literal("$"))
            .Returning(SqlTypes.NullableInt32).Default(Sql.Literal((int?)3)).OnError().GetJsonOnError()))), ["model.e13.jsonvalue.replace-returning", "model.e13.jsonvalue.read-onerror"]);
        VerifyCases(basis, profiles, cases.Keys, ["document.closed-outcome"], "JsonOutcomeModels", receiverRoutes: cases);
        var ordered = new Dictionary<ArrayCase, string[]>
        {
            [Case(() => Sql.Select(Sql.JsonArrayAgg(Sql.Literal((int?)4)).OrderBy((IEnumerable<SortField>)[
                Sql.One().Asc(), Sql.Two().Desc(NullOrder.Last)])))] = ["document.aggregate-order"],
            [Case(() => Sql.Select(Sql.JsonArrayAggDistinct(Sql.Literal((int?)4)).OrderBy(Sql.Literal((int?)4).Desc(NullOrder.Last))))] = ["document.aggregate-order"],
            [Case(() => Sql.Select(Sql.JsonbArrayAgg(Sql.Literal((int?)4)).OrderBy((IEnumerable<SortField>)[
                Sql.One().Desc(), Sql.Two().Asc(NullOrder.First)])))] = ["document.aggregate-order"]
        };
        VerifyCases(basis, profiles, ordered.Keys, [], "JsonAggregateOrder", receiverRoutes: ordered);
        const string columns = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            using System.Collections.Generic;
            class ColumnMembers {
                List<int?> Read(OrmSession s) {
                    var row = Table.Define(Sql.Name("members")).As("j");
                    return Sql.Select(Sql.JsonValue(row.Column("payload",Sql.GetDataType<JsonText?>()),Sql.Literal("$.n.k"))
                        .Returning(SqlTypes.NullableInt32).DefaultOnError(Sql.Literal((int?)-97))).From(row)
                        .OrderBy(row.Column("id",SqlTypes.Int32).Asc()).ToList(s);
                }
                List<JsonText?> Document(OrmSession s) {
                    var row = Table.Define(Sql.Name("members")).As("j");
                    return Sql.Select(Sql.JsonQuery(row.Column("payload",Sql.GetDataType<JsonText?>()),Sql.Literal("$.n.k"))
                        .Returning(Sql.GetDataType<JsonText?>()).WithoutWrapper()).From(row).ToList(s);
                }
                List<JsonText?> Changed(OrmSession s, string userAlias) {
                    var row = Table.Define(Sql.Name("members")).As(userAlias);
                    return Sql.Select(Sql.JsonQuery(row.Column("payload",Sql.GetDataType<JsonText?>()),Sql.Literal("$.n.k"))
                        .Returning(Sql.GetDataType<JsonText?>()).WithoutWrapper()).From(row).ToList(s);
                }
            }
            """;
        var columnSource = SourceText.From(columns, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var columnTree = CSharpSyntaxTree.ParseText(columnSource, path: Path.GetFullPath("ColumnMembers.cs"));
        var compiledColumns = basis.AddSyntaxTrees(columnTree);
        var columnSites = FluentFrontend.Analyze(compiledColumns, columnTree, columnTree.FilePath,
            Convert.ToHexStringLower(columnSource.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, profiles,
            MethodBindingCatalog.Core.Bindings, MethodBindingCatalog.Core.Matches, default).ToArray();
        if (columnSites.Length != 3 || columnSites[2].Plan is not null || columnSites[2].Diagnostic?.Code != "ORMPC004")
            throw new InvalidDataException("Unexpected table alias classification: " + string.Join(", ", columnSites.Select(x => x.Diagnostic)));
        foreach (var site in columnSites.Take(2))
        {
            if (site.Plan is null || !Korda.Orm.Compiler.Emission.CompiledSiteEmitter.TryEmit(compiledColumns, site.Plan, out var edit, out _))
                throw new InvalidDataException("The retained document column did not produce a plan: " + site.Diagnostic);
            Korda.Orm.Compiler.Rewrite.RewriteVerifier.Apply(compiledColumns, [edit]);
        }
        string[] integerTargets = ["Int8", "UInt8", "UInt16", "UInt32", "UInt64"];
        var methods = integerTargets.Select(target =>
            $"object? {target}(OrmSession s, JsonText? input) => Sql.Select(Sql.JsonValue(Sql.Value(input), Sql.Literal(\"$.n.k\")).Returning(SqlTypes.Nullable{target}).NullOnEmpty().ErrorOnError()).Single(s);");
        var integerSource = SourceText.From("#nullable enable\nusing Korda.Orm; using Korda.Orm.Execution; class IntegerResults {" +
            string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var integerTree = CSharpSyntaxTree.ParseText(integerSource, path: Path.GetFullPath("IntegerResults.cs"));
        var integerCompilation = basis.AddSyntaxTrees(integerTree);
        var mysqlProfiles = profiles.Where(p => p.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb).ToImmutableArray();
        var integerSites = FluentFrontend.Analyze(integerCompilation, integerTree, integerTree.FilePath,
            Convert.ToHexStringLower(integerSource.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, mysqlProfiles,
            MethodBindingCatalog.Core.Bindings, MethodBindingCatalog.Core.Matches, default);
        if (integerSites.Length != integerTargets.Length || integerSites.Any(site => site.Plan is not { } plan ||
            plan.Variants.Single().Templates.Count != mysqlProfiles.Length ||
            !Korda.Orm.Compiler.Emission.CompiledSiteEmitter.TryEmit(integerCompilation, plan, out _, out _)))
            throw new InvalidDataException("Unsigned and Int8 JSON results must retain their typed field through the outcome chain.");

        var constructors = from target in new[] { ("Decimal", "decimal"), ("DecimalInteger", "System.Numerics.BigInteger"), ("TimestampTz", "System.DateTimeOffset") }
                           from receiver in new[] { "Value", "Query" }
                           from nullable in new[] { "", "Nullable" }
                           from operand in new[] { (Suffix: "", Prefix: ""), (Suffix: "?", Prefix: "Nullable") }
                           select $"object? {receiver}{nullable}{target.Item1}From{operand.Prefix}Value(OrmSession s, {target.Item2}{operand.Suffix} v) => " +
                               $"Sql.Select(Sql.Json{receiver}(Sql.JsonArray(Sql.Value(v, SqlTypes.{operand.Prefix}{target.Item1})), Sql.Literal(\"$[0]\")).Returning(SqlTypes.{nullable}{target.Item1})).Single(s);";
        var columnsInJson = from target in new[] { "Decimal", "DecimalInteger", "TimestampTz" }
                            from receiver in new[] { "Value", "Query" }
                            select $"object {receiver}{target}FromColumn(OrmSession s) {{ " +
                                "var row = Table.Define(Sql.Name(\"members\")).As(\"j\"); " +
                                $"return Sql.Select(Sql.Json{receiver}(Sql.JsonArray(row.Column(\"n\", SqlTypes.Nullable{target})), " +
                                $"Sql.Literal(\"$[0]\")).Returning(SqlTypes.Nullable{target})).From(row).ToList(s); }}";
        var constructedSource = SourceText.From("#nullable enable\nusing Korda.Orm; using Korda.Orm.Execution; class ConstructorResults {" +
            string.Join("\n", constructors.Concat(columnsInJson)) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var constructedTree = CSharpSyntaxTree.ParseText(constructedSource, path: Path.GetFullPath("ConstructorResults.cs"));
        var constructedCompilation = basis.AddSyntaxTrees(constructedTree);
        var constructedSites = FluentFrontend.Analyze(constructedCompilation, constructedTree, constructedTree.FilePath,
            Convert.ToHexStringLower(constructedSource.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, mysqlProfiles,
            MethodBindingCatalog.Core.Bindings, MethodBindingCatalog.Core.Matches, default);
        if (mysqlProfiles.IsEmpty || constructedSites.Length != 30 || constructedSites.Any(site => site.Plan is not { } plan ||
            plan.Variants.Single().Templates.Count != mysqlProfiles.Length ||
            !Korda.Orm.Compiler.Emission.CompiledSiteEmitter.TryEmit(constructedCompilation, plan, out _, out _)))
            throw new InvalidDataException("Missing typed constructor result plan: " + string.Join(", ", constructedSites.Select(x => x.Diagnostic)));

        var postgres = profiles.Where(p => p.Profile.Family == DatabaseFamily.PostgreSql).ToImmutableArray();
        string[] resultTypes = ["DecimalInteger", "OffsetTime", "TimestampTz"];
        var carrierMethods = from target in resultTypes
                             from nullable in new[] { "", "Nullable" }
                             from receiver in new[] { "Value", "Query" }
                             select $"object? {receiver}{nullable}{target}(OrmSession s, JsonText? d, string path) => " +
                                 $"Sql.Select(Sql.Json{receiver}(Sql.Value(d), Sql.Value(path, SqlTypes.Text)).Returning(SqlTypes.{nullable}{target})" +
                                 ".NullOnEmpty().NullOnError()).Single(s);";
        var carrierSource = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class TypedResults {" +
            string.Join("\n", carrierMethods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var carrierTree = CSharpSyntaxTree.ParseText(carrierSource, path: Path.GetFullPath("TypedResults.cs"));
        var carrierCompilation = basis.AddSyntaxTrees(carrierTree);
        var carrierSites = FluentFrontend.Analyze(carrierCompilation, carrierTree, carrierTree.FilePath,
            Convert.ToHexStringLower(carrierSource.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, postgres,
            MethodBindingCatalog.Core.Bindings, MethodBindingCatalog.Core.Matches, default);
        if (postgres.IsEmpty || carrierSites.Length != 12 || carrierSites.Any(site => site.Plan is not { } plan ||
            plan.Variants.Single().Templates.Count != postgres.Length ||
            !Korda.Orm.Compiler.Emission.CompiledSiteEmitter.TryEmit(carrierCompilation, plan, out _, out _)))
            throw new InvalidDataException("Missing PostgreSQL SQL/JSON result carrier: " + string.Join(", ", carrierSites.Select(s => s.Diagnostic)));

        var temporalSource = SourceText.From("""
            using System; using Korda.Orm; using Korda.Orm.Execution;
            class TemporalDefaults {
                TimeOnly Read(OrmSession s, JsonText? doc, TimeOnly fallback) =>
                    Sql.Select(Sql.JsonValue(Sql.Value(doc), Sql.Literal("$.v")).Returning(SqlTypes.Time.Precision(3))
                        .DefaultOnError(Sql.Value(fallback, SqlTypes.Time.Precision(3)))).Single(s);
                DateTime? Optional(OrmSession s, JsonText? doc, DateTime? fallback) =>
                    Sql.Select(Sql.JsonValue(Sql.Value(doc), Sql.Literal("$.v")).Returning(SqlTypes.NullableTimestamp.Precision(0))
                        .DefaultOnEmpty(Sql.Value(fallback, SqlTypes.NullableTimestamp.Precision(0)))).Single(s);
                DateOnly? Captured(OrmSession s, JsonText? doc, string selector, DateOnly? fallback) =>
                    Sql.Select(Sql.JsonValue(Sql.Value(doc), Sql.Value(selector, SqlTypes.Text))
                        .Returning(SqlTypes.NullableDate).DefaultOnError(Sql.Value(fallback))).Single(s);
                DateOnly Query(OrmSession s, DateOnly? input, DateOnly fallback) =>
                    Sql.Select(Sql.JsonQuery(Sql.JsonArray(Sql.Value(input)), Sql.Literal("$[0]"))
                        .Returning(SqlTypes.Date).DefaultOnError(Sql.Value(fallback))).Single(s);
                decimal FixedNumeric(OrmSession s, JsonText? doc, string path, decimal fallback) =>
                    Sql.Select(Sql.JsonQuery(Sql.Value(doc), Sql.Value(path, SqlTypes.Text)).Returning(SqlTypes.Decimal.Precision(3))
                        .DefaultOnError(Sql.Value(fallback, SqlTypes.Decimal.Precision(3)))).Single(s);
                DateTimeOffset ClosedInstant(OrmSession s) =>
                    Sql.Select(Sql.JsonValue(Sql.Literal(Sql.Json("\"2000-01-01T00:00:00.123456+05:45\"")), Sql.Literal("$"))
                        .Returning(SqlTypes.TimestampTz.Precision(3)).ErrorOnEmpty().ErrorOnError()).Single(s);
                decimal ChangingNumeric(OrmSession s, JsonText? doc, decimal fallback, int digits) =>
                    Sql.Select(Sql.JsonValue(Sql.Value(doc), Sql.Literal("$.v")).Returning(SqlTypes.Decimal.Precision(3))
                        .DefaultOnEmpty(Sql.Value(fallback, SqlTypes.Decimal.Precision(digits)))).Single(s);
                TimeOnly Changing(OrmSession s, JsonText? doc, TimeOnly fallback, int digits) =>
                    Sql.Select(Sql.JsonValue(Sql.Value(doc), Sql.Literal("$.v")).Returning(SqlTypes.Time.Precision(3))
                        .DefaultOnError(Sql.Value(fallback, SqlTypes.Time.Precision(digits)))).Single(s);
            }
            """, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var temporalTree = CSharpSyntaxTree.ParseText(temporalSource, path: Path.GetFullPath("TemporalDefaults.cs"));
        var temporalCompilation = basis.AddSyntaxTrees(temporalTree);
        var temporalSites = FluentFrontend.Analyze(temporalCompilation, temporalTree, temporalTree.FilePath,
            Convert.ToHexStringLower(temporalSource.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, mysqlProfiles,
            MethodBindingCatalog.Core.Bindings, MethodBindingCatalog.Core.Matches, default).ToArray();
        if (temporalSites.Length != 8 || temporalSites.Skip(6).Any(site => site.Plan is not null || site.Diagnostic?.Code != "ORMPC012"))
            throw new InvalidDataException("Unexpected temporal capture classification: " + string.Join(", ", temporalSites.Select(s => s.Diagnostic)));
        foreach (var site in temporalSites.Take(6))
        {
            if (site.Plan is not { } plan || plan.Variants.Single().Templates.Count != mysqlProfiles.Length ||
                !Korda.Orm.Compiler.Emission.CompiledSiteEmitter.TryEmit(temporalCompilation, plan, out var edit, out _))
                throw new InvalidDataException("A fixed temporal capture lost its precision: " + site.Diagnostic);
            Korda.Orm.Compiler.Rewrite.RewriteVerifier.Apply(temporalCompilation, [edit]);
        }

        const string sqliteCases = """
            using Korda.Orm; using Korda.Orm.Execution;
            class SqliteDocumentOutcomes {
                System.Guid? Read(OrmSession session, JsonText? document, System.Guid? alternate) =>
                    Sql.Select(Sql.JsonQuery(Sql.Value(document), Sql.Literal("$.n", SqlTypes.Text)).Returning(SqlTypes.NullableUuid)
                        .WithConditionalWrapper().DefaultOnError(Sql.Value(alternate))).Single(session);
                JsonText? ConstructedValue(OrmSession s, string path) =>
                    Sql.Select(Sql.JsonValue(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.JsonArray(Sql.Literal(7)))),
                        Sql.Value(path,SqlTypes.Text)).ErrorOnEmpty()).Single(s);
                JsonText? Getter(OrmSession s, JsonText? doc) =>
                    Sql.Select(Sql.JsonValue(Sql.Value(doc),Sql.Literal("$.n"))
                        .Default(Sql.JsonGetAttribute(Sql.Value(doc),Sql.Literal("answer"))).OnEmpty()).Single(s);
                System.Collections.Generic.List<JsonText?> Concat(OrmSession s) {
                    var t = Table.Define(Sql.Name("path_rows"));
                    return Sql.Select(Sql.JsonValue(t.Column("doc",Sql.GetDataType<JsonText?>()),
                        Sql.Concat(t.Column("p",SqlTypes.Text), Sql.Literal("",SqlTypes.Text))).NullOnError()).From(t).ToList(s);
                }
                decimal? RetainedDefault(OrmSession s, JsonText? document) {
                    var t = Table.Define(Sql.Name("defaults"));
                    var fallback = t.Column("n", SqlTypes.NullableDecimal.Precision(6, 2));
                    return Sql.Select(Sql.JsonValue(Sql.Value(document),Sql.Literal("$.n")).Returning(SqlTypes.NullableDecimal.Precision(6, 2))
                        .DefaultOnEmpty(fallback).DefaultOnError(fallback)).From(t).Single(s);
                }
                System.Collections.Generic.List<JsonText?> Coalesce(OrmSession s) {
                    var t = Table.Define(Sql.Name("path_rows"));
                    return Sql.Select(Sql.JsonQuery(t.Column("doc",Sql.GetDataType<JsonText?>()),
                        Sql.Coalesce(t.Column("p",SqlTypes.Text), Sql.Literal("$",SqlTypes.Text)))
                        .DefaultOnEmpty(t.Column("replacement",Sql.GetDataType<JsonText?>()))).From(t).ToList(s);
                }
            }
            """;
        var sqliteSource = SourceText.From(sqliteCases, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var sqliteTree = CSharpSyntaxTree.ParseText(sqliteSource, path: Path.GetFullPath("SqliteDocumentOutcomes.cs"));
        var sqlite = profiles.Single(candidate => candidate.Profile.Family == DatabaseFamily.Sqlite);
        var sqliteCompilation = basis.AddSyntaxTrees(sqliteTree);
        var sqliteSites = FluentFrontend.Analyze(sqliteCompilation, sqliteTree, sqliteTree.FilePath,
            Convert.ToHexStringLower(sqliteSource.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, [sqlite],
            MethodBindingCatalog.Core.Bindings, MethodBindingCatalog.Core.Matches, default);
        if (sqliteSites.Length != 6) throw new InvalidDataException("Expected the UUID, constructed input, JSON getter, retained fallback and computed-path sites.");
        foreach (var site in sqliteSites)
        {
            if (site.Plan is null || site.Plan.Variants.Single().Templates.Count != 1 ||
                !Korda.Orm.Compiler.Emission.CompiledSiteEmitter.TryEmit(sqliteCompilation, site.Plan, out var edit, out _))
                throw new InvalidDataException("The SQLite document outcome did not produce a typed template: " + site.Diagnostic);
            Korda.Orm.Compiler.Rewrite.RewriteVerifier.Apply(sqliteCompilation, [edit]);
        }
        const string composed = """
            #nullable enable
            using Korda.Orm; using Korda.Orm.Execution;
            class TextOutcome {
                string? Read(OrmSession session, JsonText? document, string? first, string? second) =>
                    Sql.Select(Sql.JsonValue(Sql.Value(document), Sql.Literal("$.n", SqlTypes.Text)).Returning(SqlTypes.NullableText)
                        .DefaultOnEmpty(Sql.Coalesce(Sql.Value(first, SqlTypes.NullableText), Sql.Value(second, SqlTypes.NullableText))
                            .Cast(SqlTypes.NullableText))).Single(session);
                string? Retained(OrmSession session, JsonText? document) {
                    var table = Table.Define(Sql.Name("defaults"));
                    var fallback = table.Column("v", SqlTypes.NullableText.Length(2));
                    return Sql.Select(Sql.JsonQuery(Sql.Value(document), Sql.Literal("$.n")).Returning(SqlTypes.NullableText.Length(2))
                        .DefaultOnEmpty(fallback).DefaultOnError(fallback)).From(table).Single(session);
                }
            }
            """;
        var textSource = SourceText.From(composed, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var textTree = CSharpSyntaxTree.ParseText(textSource, path: Path.GetFullPath("TextOutcome.cs"));
        var textCompilation = basis.WithOptions(basis.Options.WithSpecificDiagnosticOptions(
            basis.Options.SpecificDiagnosticOptions.SetItem("CS8620", ReportDiagnostic.Error)
                .SetItem("CS8619", ReportDiagnostic.Error))).AddSyntaxTrees(textTree);
        var typed = FluentFrontend.Analyze(textCompilation, textTree, textTree.FilePath,
            Convert.ToHexStringLower(textSource.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, [sqlite],
            MethodBindingCatalog.Core.Bindings, MethodBindingCatalog.Core.Matches, default);
        if (typed.Length != 2) throw new InvalidDataException("Expected two nullable text fallback plans.");
        foreach (var site in typed)
        {
            if (site.Plan is null || !Korda.Orm.Compiler.Emission.CompiledSiteEmitter.TryEmit(textCompilation, site.Plan, out var typedEdit, out _))
                throw new InvalidDataException("A nullable text fallback lost its type: " + site.Diagnostic);
            Korda.Orm.Compiler.Rewrite.RewriteVerifier.Apply(textCompilation, [typedEdit]);
        }
        const string rejected = """
            using Korda.Orm; using Korda.Orm.Execution;
            class BadOutcome {
                object Dynamic(OrmSession s, JsonPathOutcome policy) =>
                    Sql.Select(Sql.JsonValue(Sql.JsonArray(Sql.One()), Sql.Literal("$")).WithJsonOnEmpty(policy)).Single(s);
                object Constructor(OrmSession s) => Sql.Select(Sql.JsonArray(Sql.One()).WithJsonOnError(JsonPathOutcome.Null)).Single(s);
                object Missing(OrmSession s) => Sql.Select(Sql.JsonValue(Sql.JsonArray(Sql.One()), Sql.Literal("$")).WithJsonOnEmpty(JsonPathOutcome.Value)).Single(s);
                object WrongBase(OrmSession s) => Sql.Select(Sql.JsonArray(Sql.One()).Returning(SqlTypes.NullableText)
                    .WithoutJsonReturning(SqlTypes.Int32)).Single(s);
                object? ObjectOrder(OrmSession s) => Sql.Select(Sql.JsonObjectAgg(Sql.Literal("k"), Sql.One())
                    .OrderBy(Sql.Two().Asc())).Single(s);
                object Reassigned(OrmSession s, JsonText? document, bool swap) {
                    var t = Table.Define(Sql.Name("defaults"));
                    var fallback = t.Column("first", SqlTypes.NullableDecimal.Precision(6, 2));
                    if (swap) fallback = t.Column("second", SqlTypes.NullableDecimal.Precision(6, 2));
                    return Sql.Select(Sql.JsonValue(Sql.Value(document), Sql.Literal("$.n")).Returning(SqlTypes.NullableDecimal.Precision(6, 2))
                        .DefaultOnEmpty(fallback)).From(t).Single(s);
                }
                decimal? DocumentType(OrmSession s, JsonText? document, System.Func<SqlType<JsonText?>> descriptor) =>
                    Sql.Select(Sql.JsonValue(Sql.Value(document, descriptor()), Sql.Literal("$.a.size()"))
                        .Returning(SqlTypes.NullableDecimal)).Single(s);
                object Descriptor(OrmSession s, JsonText? document, System.Func<SqlType<int>> type, System.Func<int> key) {
                    var t = Table.Define(Sql.Name("parent"));
                    return Sql.Select(Sql.JsonValue(Sql.Value(document), Sql.Literal("$.items")).Returning(SqlTypes.NullableText)
                        .DefaultOnEmpty(Sql.Case(SqlTypes.NullableText).When(t.Column("id", type()).Eq(key()), Sql.Literal("yes", SqlTypes.NullableText))
                            .Else(Sql.Literal("no", SqlTypes.NullableText)))).From(t).ToList(s);
                }
            }
            """;
        var source = SourceText.From(rejected, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("JsonOutcomeBoundary.cs"));
        var bindings = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(source.GetChecksum().AsSpan()), policy, profiles, bindings.Bindings, bindings.Matches, default);
            var descriptor = sites[^1].Diagnostic?.Source;
            if (descriptor is null || rejected.Substring(descriptor.Start, descriptor.Length) != "t.Column(\"id\", type()).Eq(key())")
                throw new InvalidDataException($"The custom SQL type must be retained on the original comparison: {sites[^1].Diagnostic}");
            if (sites.Any(site => site.Plan is not null) || !sites.Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC004", "ORMPC012", "ORMPC004"]))
                throw new InvalidDataException($"Unexpected JSON outcome boundary for {policy}: {string.Join(", ", sites.Select(s => s.Diagnostic?.Code))}");
        }
    }
}
