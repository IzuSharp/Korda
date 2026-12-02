using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Korda.Orm.Generation.Emission;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class SchemaProjectionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ReferenceInput> references, ImmutableArray<SchemaInput> inputs,
        ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            using Example.Archive;
            class Queries {
                long Read(OrmSession s) => Sql.Select(Tables.Archive.Id).From(Tables.Archive.Table).First(s);
                long Named(Func<OrmSession> open) => QueryExecutionExtensions.First(session: open(), query:
                    QueryOperations.From(table: Tables.Archive.Table, query: Sql.Select(field: Tables.Archive.Id)));
                long Unknown(Example.Archive.TableRefs.Archive input, OrmSession s) => Sql.Select(input.Id).From(Tables.Archive.Table).First(s);
                long WrongRelation(Table source, OrmSession s) => Sql.Select(Tables.Archive.Id).From(source).First(s);
                long NameWithoutSchemaOwner(OrmSession s) => Sql.Select(Tables.Archive.Id).From(new SqlName(["Archive"])).First(s);
            }
            """;
        string program = inputs.IsEmpty ? "extern alias alternate;\n" + source + """

            class DistinctModels {
                long Mixed(OrmSession s) => Sql.Select(Tables.Archive.Id).From(alternate::Example.Archive.Tables.Archive.Table).First(s);
            }
            """ : source;
        var queries = Enumerable.Range(2, 21).Select(degree => (Method: "Select", Degree: degree))
            .Concat(Enumerable.Range(1, 22).Select(degree => (Method: "SelectDistinct", Degree: degree))).ToArray();
        var wide = queries.Select(test =>
        {
            string type = test.Degree == 1 ? "long" : $"Row<{string.Join(',', Enumerable.Repeat("long", test.Degree))}>";
            return $"{type} {test.Method}{test.Degree}(OrmSession s) => Sql.{test.Method}(" +
                $"{string.Join(',', Enumerable.Repeat("Tables.Archive.Id", test.Degree))}).From(Tables.Archive.Table).First(s);";
        });
        program += "\nclass WideQueries {" + string.Join("\n", wide) + """
            int Direct(OrmSession s, int value) => Sql.SelectDistinct(Sql.Value(value)).First(s);
            int Filter(OrmSession s) => Sql.SelectDistinct(Sql.Two()).Where(Sql.True()).Single(s);
            }
            """;
        var text = SourceText.From(program, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("Queries.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length > 0) throw new Exception(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var schemas = CompiledSchemaReader.Read(compilation, references, inputs, default);
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default, schemas: schemas);
        VerifyEffectfulGetters(basis, schemas, profiles);
        int originalCount = inputs.IsEmpty ? 6 : 5;
        if (sites.Length != originalCount + queries.Length + 2 || sites.Skip(2).Take(2).Any(s => s.Diagnostic?.Code != "ORMPC003") ||
            sites[4].Diagnostic?.Code != "ORMPC004" || inputs.IsEmpty && sites[5].Diagnostic?.Code != "ORMPC003" ||
            sites.Skip(2).Take(originalCount - 2).Any(s => s.Plan is not null))
            throw new Exception("Unexpected schema projection classifications: " + string.Join(", ", sites.Take(originalCount).Select(s => s.Diagnostic?.Code ?? "Compiled")));
        var declaration = Table.Define(new SqlName(["Archive"]));
        var id = declaration.Column("Id", SqlTypes.Int64);
        var expected = Sql.Select(id).From(declaration.WithColumns(id));
        for (int i = 0; i < 2; i++)
        {
            var site = sites[i].Plan ?? throw new Exception(sites[i].Diagnostic?.Message);
            foreach (var profile in profiles) ScalarExpressionCases.Compare(site, profile, expected);
            var spans = site.EvaluationSteps.Where(s => s.Kind == EvaluationStepKind.SchemaBarrier)
                .Select(s => text.ToString(s.SourceSpan));
            string[] order = i == 0 ? ["Tables.Archive.Id", "Tables.Archive.Table"] : ["Tables.Archive.Table", "Tables.Archive.Id"];
            if (!spans.SequenceEqual(order) || site.EvaluationSteps[i == 0 ? 2 : 0].Kind != EvaluationStepKind.TerminalArgument)
                throw new Exception("A generated schema getter crossed another original evaluation boundary.");
        }
        var replacements = new List<SiteReplacement>();
        var table = declaration.WithColumns(id);
        foreach (var (test, site) in queries.Zip(sites.Skip(originalCount)))
        {
            var plan = site.Plan ?? throw new Exception(site.Diagnostic?.Message);
            var degree = test.Degree;
            var select = typeof(Sql).GetMethods().Single(m => m.Name == test.Method && m.GetGenericArguments().Length == degree &&
                m.GetParameters().Length == degree && m.GetParameters().All(p => p.ParameterType.IsGenericType && p.ParameterType.GetGenericTypeDefinition() == typeof(Field<>)));
            var method = select.MakeGenericMethod(Enumerable.Repeat(typeof(long), degree).ToArray());
            var ordinary = method.Invoke(null, Enumerable.Repeat<object>(id, degree).ToArray())!;
            var check = typeof(SchemaProjectionCases).GetMethod(nameof(CompareProjection),
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.MakeGenericMethod(method.ReturnType.GetGenericArguments()[0]);
            foreach (var profile in profiles) check.Invoke(null, [plan, profile, ordinary, table, degree]);
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason)) throw new Exception(reason);
            replacements.Add(replacement);
        }
        foreach (var (site, expectedQuery) in sites.TakeLast(2).Zip(new[] {
            Sql.SelectDistinct(Sql.Value(1)), Sql.SelectDistinct(Sql.Two()).Where(Sql.True()) }))
        {
            var plan = site.Plan ?? throw new Exception(site.Diagnostic?.Message);
            foreach (var profile in profiles) ScalarExpressionCases.Compare(plan, profile, expectedQuery);
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new Exception(reason);
            replacements.Add(edit);
        }
        RewriteVerifier.Apply(compilation, replacements);
    }

    private static void CompareProjection<T>(CompiledSitePlan plan, ProfileCandidate profile, Query<T> query, Table from, int degree)
    {
        var ordinary = SqlRenderer.Render(query.From(from), profile.Profile);
        var compiled = plan.Variants.Single().Templates[profile.Name];
        if (ordinary.Result.Columns.Length != degree || ordinary.Id != compiled.TemplateId || ordinary.Sql != compiled.Sql ||
            !ordinary.Result.Members.SequenceEqual(compiled.Result!.Members) || !ordinary.Result.Columns.SequenceEqual(compiled.Result.Columns))
            throw new Exception($"SELECT degree {degree} differs from the ordinary projection on {profile.Name}.");
    }

    internal static void Carriers(CSharpCompilation basis, SchemaSnapshot snapshot, SchemaInput original, ImmutableArray<ProfileCandidate> profiles)
    {
        Check(nameof(SqlTypes.Boolean), SqlTypes.Boolean, new());
        Check(nameof(SqlTypes.Int32), SqlTypes.Int32, new());
        Check(nameof(SqlTypes.Float64), SqlTypes.Float64, new());
        Check(nameof(SqlTypes.Text), SqlTypes.Define<string>(new SqlTypeDescriptor(SqlTypes.Text.Descriptor.Id, typeof(string),
            SqlNullability.NonNull, new TypeFacets(Length: 31)), SqlTypes.Text), new(Length: 31));
        Check(nameof(SqlTypes.Decimal), SqlTypes.Define<decimal>(new SqlTypeDescriptor(SqlTypes.Decimal.Descriptor.Id, typeof(decimal),
            SqlNullability.NonNull, new TypeFacets(Precision: 14, Scale: 4)), SqlTypes.Decimal), new(Precision: 14, Scale: 4));

        Check(nameof(SqlTypes.Boolean), SqlTypes.NullableBoolean, new(), nullable: true);
        Check(nameof(SqlTypes.Int32), SqlTypes.NullableInt32, new(), nullable: true);
        Check(nameof(SqlTypes.Int64), SqlTypes.NullableInt64, new(), nullable: true);
        Check(nameof(SqlTypes.Float64), SqlTypes.NullableFloat64, new(), nullable: true);
        Check(nameof(SqlTypes.Text), SqlTypes.Define<string?>(new SqlTypeDescriptor(SqlTypes.Text.Descriptor.Id, typeof(string),
            SqlNullability.Nullable, new TypeFacets(Length: 31)), SqlTypes.NullableText), new(Length: 31), nullable: true);
        Check(nameof(SqlTypes.Decimal), SqlTypes.Define<decimal?>(new SqlTypeDescriptor(SqlTypes.Decimal.Descriptor.Id, typeof(decimal?),
            SqlNullability.Nullable, new TypeFacets(Precision: 14, Scale: 4)), SqlTypes.NullableDecimal), new(Precision: 14, Scale: 4), nullable: true);

        void Check<T>(string member, SqlType<T> expectedType, SchemaTypeFacets facets, bool nullable = false)
        {
            var relation = snapshot.Relations.Single();
            var updated = snapshot with
            {
                Types = [snapshot.Types.Single() with { Binding = new((Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T)).FullName!, "Korda.Orm.SqlTypes." + member, null) }],
                Relations = [relation with { Columns = [relation.Columns.Single() with { Facets = facets, Nullable = nullable, Options = new(false, false) }] }]
            };
            var projected = SchemaSourceEmitter.GenerateDeclarations(updated);
            const string code = """
                using Korda.Orm; using Korda.Orm.Execution; using Example.Archive;
                class Consumer { object Read(OrmSession s) => Sql.Select(Tables.Archive.Id).From(Tables.Archive.Table).First(s); }
                """;
            var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("Carriers.cs"));
            var generatedModel = basis.AddSyntaxTrees(projected.Select(s => CSharpSyntaxTree.ParseText(s.Text, path: s.HintName)));
            SchemaInput input = original with { Fingerprint = SchemaSnapshotCodec.Fingerprint(updated) };
            if (!nullable && member == nameof(SqlTypes.Int32))
                SchemaComparisonCases.Verify(generatedModel, [], [input], profiles, "int", SqlTypes.Int32, 17);
            var compilation = generatedModel.AddSyntaxTrees(tree);
            var schemas = CompiledSchemaReader.Read(compilation, [], [input], default);
            var catalog = MethodBindingCatalog.Core;
            var site = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default, schemas: schemas).Single();
            var plan = site.Plan ?? throw new Exception(site.Diagnostic?.Message);
            var table = Table.Define(new SqlName(["Archive"]));
            var column = table.Column("Id", expectedType);
            foreach (var profile in profiles) ScalarExpressionCases.Compare(plan, profile, Sql.Select(column).From(table.WithColumns(column)));
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason)) throw new Exception(reason);
            RewriteVerifier.Apply(compilation, [replacement]);
        }
    }
    private static void VerifyEffectfulGetters(CSharpCompilation basis, ImmutableArray<CompiledSchemaModel> schemas,
        ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm; using Korda.Orm.Execution; using Example.Archive;
            class Getters {
                static Table Archive { get { throw new System.Exception("host accessed user table"); } }
                static Field<long> Id { get { throw new System.Exception("host accessed user field"); } }
                static long ReadTable(OrmSession s) => Sql.Select(Tables.Archive.Id).From(Archive).First(s);
                static long ReadField(OrmSession s) => Sql.Select(Id).From(Tables.Archive.Table).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "UserSchemaGetters.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var entries = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default, schemas: schemas);
            var level = policy == SqlPrecompilePolicy.Require ? ProtocolSeverity.Error : ProtocolSeverity.Info;
            if (entries.Length != 2 || entries.Any(site => site.Plan is not null || site.Diagnostic?.Code != "ORMPC003" || site.Diagnostic.Severity != level))
                throw new InvalidOperationException("User table and field accessors require ordinary source evaluation: " +
                    string.Join(", ", entries.Select(site => site.Diagnostic?.ToString())));
        }
    }


}
