using System.Collections.Immutable;
using System.Runtime.Loader;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class NestedProjectionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyDeclared(basis, profiles);
        VerifyPresence(basis, profiles);
        var source = new StringBuilder("using Korda.Orm; using Korda.Orm.Execution; using System.Collections.Immutable;\n");
        var queries = new List<(string Expression, int Degree)>();
        for (int degree = 1; degree <= 22; degree++)
        {
            string row = "Row<" + string.Join(", ", Enumerable.Repeat("int", degree)) + ">";
            source.AppendLine($"public sealed record Batch{degree}([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<{row}> Items);");
            // Named arguments evaluate from right to left here, while the SQL row retains its declared field order.
            var fields = string.Join(", ", Enumerable.Range(1, degree).Reverse().Select(i => $"f{i}: Sql.Value(values[{i - 1}])"));
            source.AppendLine($"public sealed record Closed{degree}([property: DbNested(ResultMemberKind.RequiredRow)] {row} Item);");
            foreach (var aggregate in new[] { "MultisetAgg", "MultisetAggDistinct" })
                queries.Add(($"Sql.Select(Sql.Project<Batch{degree}>(Sql.{aggregate}({fields}).As(\"Items\")))", degree));
            string mapping = $"new SqlRowMapping<{row},{row}>(ClrTypeIdentity.FromRuntime(typeof({row})).CanonicalName)";
            queries.Add(($"Sql.Select(Sql.Project<Closed{degree}>(Sql.Row({fields}).Mapping({mapping}).As(\"Item\")))", degree));
            queries.Add(($"Sql.Select(Sql.Project<Closed{degree}>(Sql.RowField(Sql.Row({fields})).As(\"Item\")))", degree));
            if (degree == 2)
                queries.Add(($"Sql.Select(Sql.Project<Closed2>(Sql.Row(new IField[] {{Sql.Value(values[0]),Sql.Value(values[1])}})" +
                    $".Mapping(new SqlRowMapping<DynamicRecord,{row}>(ClrTypeIdentity.FromRuntime(typeof({row})).CanonicalName)).As(\"Item\")))", degree));
        }
        foreach (string name in new[] { "MultisetAgg", "MultisetAggDistinct" })
        {
            queries.Add(($"Sql.Select(Sql.Project<Batch2>(Sql.{name}(Sql.Value(values[0]),Sql.Value(values[1]))" +
                ".WithAggregateFields(new IField[] { Sql.Value(values[3]), Sql.Value(values[2]) }).As(\"Items\")))", 2));
        }
        source.AppendLine("public sealed record DynamicBag([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<DynamicRecord> Items);");
        queries.Add(("Sql.Select(Sql.Project<DynamicBag>(Sql.MultisetAgg(new IField[] { Sql.Value(values[0]).As(\"old\") })" +
            ".WithAggregateFields(new IField[] { Sql.Value(values[1]).As(\"v\"), Sql.Value(values[2]).As(\"w\") }).As(\"Items\")))", 2));
        source.AppendLine("public sealed record MixedRow([property: DbNested(ResultMemberKind.RequiredRow)] Row<int,string,int?> Item);");
        queries.Add(("Sql.Select(Sql.Project<MixedRow>(Sql.RowField(Sql.Row(f3: Sql.Value((int?)null), " +
            "f2: Sql.Value(\"text\",SqlTypes.Text), f1: Sql.Value(values[0]))).As(\"Item\")))", 3));
        source.AppendLine("public sealed record MaybeRow([property: DbNested(ResultMemberKind.OptionalRow)] NestedRow<Row<int?,int?>> Item);");
        queries.Add(("Sql.Select(Sql.Project<MaybeRow>(Nested.NullOnAllNull(Sql.Project<Row<int?,int?>>(" +
            "Sql.Value((int?)values[1]),Sql.Value((int?)null))).As(\"Item\")))", 3));
        source.AppendLine("public sealed record ScalarBag([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<int> Items);");
        queries.Add(("Sql.Select(Sql.Project<Closed2>(Nested.Row(Sql.Project<Row<int,int>>(Sql.Value(values[1]),Sql.Value(values[0]))).As(\"Item\")))", 2));
        queries.Add(("Sql.Select(Sql.Project<ScalarBag>(Nested.Collect(Sql.Select(Sql.Value(values[0])).OrderBy(Sql.One()), options: null).As(\"Items\")))", 1));
        queries.Add(("Sql.Select(Sql.Project<ScalarBag>(Nested.Collect(options: new NestedOptions(maxDepth: 3, maxBytes: 96, maxItems: 5)," +
            " query: Sql.Select(Sql.Value(values[0])).OrderBy(Sql.One())).As(\"Items\")))", 1));
        queries.Add(("Sql.Select(Sql.Project<ScalarBag>(Nested.Multiset(Sql.Select(Sql.Value(values[0])).Where(Sql.True())).As(\"Items\")))", 1));
        queries.Add(("Sql.Select(Sql.Project<ScalarBag>(Sql.Multiset(Sql.Select(Sql.Value(values[0])).Where(Sql.True())).As(\"Items\")))", 1));
        queries.Add(("Sql.Select(Sql.Project<ScalarBag>(Sql.Select(Sql.Value(values[0])).Where(Sql.False()).AsMultiset().As(\"Items\")))", 1));
        queries.Add(("Sql.Select(Sql.Project<Batch2>(Sql.AsMultiset(alias: \"nested_bag\", query: Sql.Select(second: Sql.Value(values[1]), first: Sql.Value(values[0]))).As(\"Items\")))", 2));
        queries.Add(("Sql.Select(Sql.Project<ScalarBag>(Sql.AsMultiset(alias: Sql.Name(\"bag name\").QuotedName(), query: Sql.Select(Sql.Value(values[0]))).As(\"Items\")))", 1));
        queries.Add(("Sql.Select(Sql.Project<ScalarBag>(Sql.AsMultiset(alias: Sql.Value(values[1]).As(\"bag_name\"), query: Sql.Select(Sql.Value(values[0]))).As(\"Items\")))", 1));
        queries.Add(("Sql.Select(Sql.Project<ScalarBag>(Sql.Multiset(Sql.Multiset(Sql.Select(Sql.One()).Where(Sql.Value(values[0]).Eq(1)))" +
            ".GetMultisetSource().AsQuery(Sql.Project<int>(Sql.One()))).As(\"Items\")))", 1));
        for (int degree = 1; degree <= 22; degree++)
        {
            string keys = string.Join(", ", Enumerable.Range(1, degree).Reverse().Select(i => $"key{i}: Sql.Value(values[{i - 1}])"));
            queries.Add(($"Sql.Select(Sql.Project<ScalarBag>(Sql.Collect(Sql.Select(Sql.Value(values[0])).OrderBy({keys}).AddOrderBy()).As(\"Items\")))", 1));
        }
        queries.Add(("Sql.Select(Sql.Project<ScalarBag>(Sql.Multiset(Sql.Select(Sql.One()).OrderBy(Sql.Two()).OrderBy()).As(\"Items\")))", 1));
        string orderedSource = "Sql.Select(Sql.Value(values[0]))";
        string key = "Sql.Value(values[1])";
        string[] sorts =
        [
            key + ".Asc()", key + ".Desc(NullOrder.First)", key + ".Sort(SortDirection.Default)", key + ".SortDefault()",
            key + ".NullsFirst()", key + ".NullsLast()", key + ".Asc().NullsLast()", key + ".Desc().NullsFirst()",
            key + ".Desc().WithSortOrder(SortDirection.Ascending).WithNullOrdering(NullOrder.Last)",
            key + ".Asc().WithField(Sql.Value(values[2]))"
        ];
        foreach (string sort in sorts)
            queries.Add(($"Sql.Select(Sql.Project<ScalarBag>(Sql.Collect({orderedSource}.OrderBy({sort})).As(\"Items\")))", 1));
        string directed = key + ".Order(SortDirection.Descending, NullOrder.First)";
        queries.Add(($"Sql.Select(Sql.Project<ScalarBag>(Sql.Collect({orderedSource}.OrderBy(key1: {directed})).As(\"Items\")))", 1));
        foreach (var (owner, name, type, sequence) in new (string, string, string, bool)[] {
            ("OrderFields", "OrderBy", "IOrderField", false), ("OrderFields", "OrderBy", "IOrderField", true),
            ("OrderFields", "AddOrderBy", "IOrderField", false), ("OrderFields", "AddOrderBy", "IOrderField", true),
            ("QueryOperations", "OrderBy", "SortField", false), ("QueryOrderModel", "OrderBy", "SortField", true),
            ("QueryOrderModel", "AddOrderBy", "SortField", false), ("QueryOrderModel", "AddOrderBy", "SortField", true),
            ("QueryOrderModel", "WithOrderBy", "SortField", true) })
        {
            string array = $"new {type}[] {{ {key}.Asc(), Sql.Value(values[2]).Desc() }}";
            if (sequence) array = $"(System.Collections.Generic.IEnumerable<{type}>)" + array;
            queries.Add(($"Sql.Select(Sql.Project<ScalarBag>(Sql.Collect({owner}.{name}({orderedSource}, {array})).As(\"Items\")))", 1));
        }
        source.AppendLine("public static class NestedCases {");
        for (int i = 0; i < queries.Count; i++)
        {
            string query = queries[i].Expression;
            source.AppendLine($"public static object Read{i}(int[] values, OrmSession s) => {query}.Single(s);");
            source.AppendLine($"public static (TemplateId, string, ResultShape, ImmutableArray<ParameterOccurrence>) Make{i}(int[] values, SqlProfile p) {{");
            source.AppendLine($"return Ordinary.Render({query}, p); }}");
        }
        source.AppendLine("}");
        var text = SourceText.From(source.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "NestedProjection.cs");
        var helper = CSharpSyntaxTree.ParseText("""
            using Korda.Orm;
            using System.Collections.Immutable;
            public static class Ordinary
            {
                public static (TemplateId, string, ResultShape, ImmutableArray<ParameterOccurrence>) Render<T>(Query<T> query, SqlProfile profile)
                {
                    var template = SqlRenderer.Render(query, profile);
                    return (template.Id, template.Sql, template.Result, template.Parameters);
                }
            }
            """, path: "OrdinaryRenderer.cs");
        var compilation = basis.WithAssemblyName("NestedProjection").AddSyntaxTrees(tree, helper);
        using var image = new MemoryStream();
        var emit = compilation.Emit(image);
        if (!emit.Success) throw new InvalidOperationException(string.Join("\n", emit.Diagnostics));
        image.Position = 0;
        var context = new AssemblyLoadContext(nameof(NestedProjectionCases), isCollectible: true);
        try
        {
            var runtime = context.LoadFromStream(image).GetType("NestedCases")!;
            var catalog = MethodBindingCatalog.Core;
            var values = Enumerable.Range(1, 22).ToArray();
            foreach (var profile in profiles)
            {
                var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                    SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default);
                if (sites.Length != queries.Count) throw new InvalidOperationException("The fixed collection overload inventory changed.");
                for (int i = 0; i < sites.Length; i++)
                {
                    var ordinary = runtime.GetMethod("Make" + i)!.CreateDelegate<Func<int[], SqlProfile,
                        (TemplateId, string, ResultShape, ImmutableArray<ParameterOccurrence>)>>();
                    long firstSlot = Sql.Param("before", SqlTypes.Int32).Id.Value + 1;
                    (TemplateId id, string sql, ResultShape result, ImmutableArray<ParameterOccurrence> parameters) expected;
                    try { expected = ordinary(values, profile.Profile); }
                    catch (KordaOrmException failure)
                    {
                        if (sites[i].Plan is not null || sites[i].Diagnostic?.Message != failure.Message)
                            throw new InvalidOperationException($"Nested degree {queries[i].Degree}/{profile.Name} changed {failure.Message}.");
                        continue;
                    }
                    var plan = sites[i].Plan ?? throw new InvalidOperationException($"{profile.Name}/{queries[i]}: {sites[i].Diagnostic}");
                    var actual = plan.Variants.Single().Templates[profile.Name];
                    var nested = actual.Result?.Members.Single().Nested;
                    var expectedNested = expected.result.Members.Single().Nested!;
                    if (actual.TemplateId != expected.id || actual.Sql != expected.sql || nested is null ||
                        !actual.Result!.Columns.SequenceEqual(expected.result.Columns) ||
                        nested.Id != expectedNested.Id || nested.MappingId != expectedNested.MappingId || nested.Budget != expectedNested.Budget ||
                        !nested.RowColumns.SequenceEqual(expectedNested.RowColumns) || !nested.RowMembers.SequenceEqual(expectedNested.RowMembers) ||
                        !nested.JsonMembers.SequenceEqual(expectedNested.JsonMembers) || nested.RowColumns.Length != queries[i].Degree ||
                        !plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap.Select(t => (long)t.SourceId)
                            .SequenceEqual(expected.parameters.Select(p => p.Slot.Value - firstSlot)))
                        throw new InvalidOperationException($"Nested degree {queries[i].Degree}/{profile.Name} changed the ordinary typed layout or capture order.");
                }
            }
        }
        finally { context.Unload(); }
    }
    private static void VerifyPresence(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            public sealed record Envelope([property: DbNested(ResultMemberKind.OptionalRow)] NestedRow<Row<int?>> Child);
            public sealed record Bag([property: DbNested(ResultMemberKind.Collection)] System.Collections.Immutable.ImmutableArray<int> Items);
            public class Probes
            {
                public Envelope Read(OrmSession session)
                {
                    var child = Table.Define(Sql.Name("optional_rows"), [new(["id"], true, true)]);
                    return Sql.Select(Sql.Project<Envelope>(Nested.Optional(Sql.Project<Row<int?>>(
                        child.Column("number", SqlTypes.NullableInt32)), child.Column("id", SqlTypes.Int32)).As("Child")))
                        .From(child).Single(session);
                }
                public Envelope Unproved(OrmSession session)
                {
                    var child = Table.Define(Sql.Name("optional_rows"));
                    return Sql.Select(Sql.Project<Envelope>(Nested.Optional(Sql.Project<Row<int?>>(
                        child.Column("number", SqlTypes.NullableInt32)), child.Column("id", SqlTypes.Int32)).As("Child")))
                        .From(child).Single(session);
                }
                public Bag DynamicBudget(int max, OrmSession session) => Sql.Select(Sql.Project<Bag>(
                    Nested.Multiset(Sql.Select(Sql.One()), new NestedOptions(maxItems: max)).As("Items"))).Single(session);
                public Bag InvalidBudget(OrmSession session) => Sql.Select(Sql.Project<Bag>(
                    Nested.Multiset(Sql.Select(Sql.One()), new NestedOptions(maxBytes: 1)).As("Items"))).Single(session);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "KeyedPresence.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 4 || sites[0].Plan?.Variants.Single().Templates.Count != profiles.Length ||
            sites[0].Plan!.Variants.Single().Templates.Values.Any(t => t.Result?.Members.Single().Nested?.Presence != NestedPresencePolicy.Key) ||
            sites.Skip(1).Any(site => site.Plan is not null) ||
            !sites.Skip(1).Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC008", "ORMPC004", "ORMPC008"]))
            throw new InvalidOperationException("The nested presence key changed its plan or refusal: " +
                string.Join(", ", sites.Select(s => s.Diagnostic?.ToString() ?? "compiled")));
    }

    private static void VerifyDeclared(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using Korda.Orm; using Korda.Orm.Execution; using System.Collections.Immutable;
            [DbRow] public sealed record Child(int Number, string Name);
            public sealed record Single([property: DbNested(ResultMemberKind.RequiredRow)] Child Child);
            public sealed record Multiple([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<Child> Items);
            public sealed record Bag([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<int> Items);
            [DbRow] public sealed record ScopedPairs([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<Row<int, int>> Items);
            public class Cases {
                Single Valid(int n, string name, OrmSession s) => Sql.Select(Sql.Project<Single>(Sql.RowAsField(
                    Sql.Project<Child>(Sql.Value(name, SqlTypes.Text).As("Name"), Sql.Value(n).As("Number"))).As("Child"))).Single(s);
                Multiple List(int n, string name, OrmSession s) => Sql.Select(Sql.Project<Multiple>(Sql.MultisetAgg(
                    budget: null, row: Sql.Project<Child>(Sql.Value(n).As("Number"), Sql.Value(name, SqlTypes.Text).As("Name")), mappingId: null).As("Items"))).Single(s);
                Single Wrong(int n, OrmSession s) => Sql.Select(Sql.Project<Single>(Sql.RowAsField(
                    Sql.Project<Child>(Sql.Value(n).As("Number"), Sql.Value(n).As("Name"))).As("Child"))).Single(s);
                Single Missing(OrmSession s) => Sql.Select(Sql.Project<Single>(Sql.RowAsField(
                    Sql.Project<Child>(Sql.One().As("Number"))).As("Child"))).Single(s);
                Single Opaque(IField[] fields, OrmSession s) => Sql.Select(Sql.Project<Single>(Sql.RowAsField(Sql.Project<Child>(fields)).As("Child"))).Single(s);
                Multiple Budget(NestedBudget budget, OrmSession s) => Sql.Select(Sql.Project<Multiple>(Sql.MultisetAgg(
                    Sql.Project<Child>(Sql.One().As("Number"), Sql.Literal("x").As("Name")), budget: budget).As("Items"))).Single(s);
                Single Unknown(string id, OrmSession s) => Sql.Select(Sql.Project<Single>(Sql.RowAsField(
                    Sql.Project<Child>(Sql.One().As("Number"), Sql.Literal("x").As("Name")), mappingId: id).As("Child"))).Single(s);
                Single WrongType(OrmSession s) => Sql.Select(Sql.Project<Single>(Sql.Row(Sql.One().As("Number"), Sql.Literal("x").As("Name"))
                    .Mapping(new SqlRowMapping<Row<int,string>,Child>(ClrTypeIdentity.FromRuntime(typeof(string)).CanonicalName)).As("Child"))).Single(s);
                Single WrongId(OrmSession s) => Sql.Select(Sql.Project<Single>(Sql.Row(Sql.One().As("Number"), Sql.Literal("x").As("Name"))
                    .Mapping(new SqlRowMapping<Row<int,string>,Child>("custom")).As("Child"))).Single(s);
                Single UnknownMapping(SqlRowMapping<Row<int,string>,Child> mapping, OrmSession s) => Sql.Select(Sql.Project<Single>(
                    Sql.Row(Sql.One().As("Number"), Sql.Literal("x").As("Name")).Mapping(mapping).As("Child"))).Single(s);
                Bag OpaqueQuery(Query<int> query, OrmSession s) => Sql.Select(Sql.Project<Bag>(Sql.Multiset(query).As("Items"))).Single(s);
                Bag DynamicAlias(string alias, OrmSession s) => Sql.Select(Sql.Project<Bag>(Sql.Select(Sql.One()).AsMultiset(alias).As("Items"))).Single(s);
                Bag QueryBudget(NestedBudget budget, OrmSession s) => Sql.Select(Sql.Project<Bag>(Sql.Multiset(Sql.Select(Sql.One()), budget: budget).As("Items"))).Single(s);
                Bag UnnamedField(OrmSession s) => Sql.Select(Sql.Project<Bag>(Sql.Select(Sql.One()).AsMultiset(Sql.One()).As("Items"))).Single(s);
                Bag WrongSource(OrmSession s) => Sql.Select(Sql.Project<Bag>(Sql.Multiset(Sql.Multiset(Sql.Select(Sql.One()))
                    .GetMultisetSource().AsQuery(Sql.Project<int>(Sql.Two()))).As("Items"))).Single(s);
                Bag OpaqueSource(SqlMultisetSource<int> source, OrmSession s) => Sql.Select(Sql.Project<Bag>(
                    Sql.Multiset(source.AsQuery(Sql.Project<int>(Sql.One()))).As("Items"))).Single(s);
                Bag NoOrder(OrmSession s) => Sql.Select(Sql.Project<Bag>(Sql.Collect(Sql.Select(Sql.One()).OrderBy()).As("Items"))).Single(s);
                Bag UnknownOrder(OrmSession s, NullOrder order) => Sql.Select(Sql.Project<Bag>(Sql.Collect(Sql.Select(Sql.One()).OrderBy(Sql.Two().Asc(order))).As("Items"))).Single(s);
                Bag InvalidOrder(OrmSession s) => Sql.Select(Sql.Project<Bag>(Sql.Collect(Sql.Select(Sql.One()).OrderBy(Sql.Two().Desc((NullOrder)100))).As("Items"))).Single(s);
                Bag UnprovedSort(OrmSession s, SortField[] sort) => Sql.Select(Sql.Project<Bag>(Sql.Collect(Sql.Select(Sql.One()).OrderBy(sort)).As("Items"))).Single(s);
                Bag QualifiedName(OrmSession s) => Sql.Select(Sql.Project<Bag>(Sql.Select(Sql.One()).AsMultiset(Sql.Name("schema", "bag")).As("Items"))).Single(s);
                Bag UnknownName(OrmSession s, SqlName alias) => Sql.Select(Sql.Project<Bag>(Sql.Select(Sql.One()).AsMultiset(alias).As("Items"))).Single(s);
                Bag TableBag(OrmSession s)
                {
                    var table = Table.Define(Sql.Name("nested_data"));
                    var row = Sql.TableRow(table, Sql.Select(table.Column("id", SqlTypes.Int32)).Projection);
                    return Sql.Select(Sql.Project<Bag>(row.AsMultiset(Sql.Name("source")).As("Items"))).Single(s);
                }
                Bag UnknownTable(SqlTableRow<int> row, OrmSession s) =>
                    Sql.Select(Sql.Project<Bag>(Sql.Multiset(row).As("Items"))).Single(s);
                Bag ChangedTable(OrmSession s, bool change)
                {
                    var table = Table.Define(Sql.Name("nested_data"));
                    var row = Sql.TableRow(table, Sql.Select(table.Column("id", SqlTypes.Int32)).Projection);
                    if (change) row = Sql.TableRow(table, Sql.Select(table.Column("other", SqlTypes.Int32)).Projection);
                    return Sql.Select(Sql.Project<Bag>(row.AsMultiset().As("Items"))).Single(s);
                }
                int TableRecord(DynamicRecord input, OrmSession s)
                {
                    var table = Table.Define(Sql.Name("nested_data"));
                    var row = Sql.TableRow(table, Sql.Select(table.Column("id", SqlTypes.Int32)).Projection);
                    return Sql.Select(Sql.One()).Where(row.Record(input).Row.ValuesRow.Eq(Sql.Row(new IField[] { Sql.Literal(3) }))).FirstOrDefault(s);
                }
                int OutOfScopeRecord(DynamicRecord input, OrmSession s)
                {
                    var table = Table.Define(Sql.Name("nested_data"));
                    var row = Sql.TableRow(table, Sql.Select(table.Column("id", SqlTypes.Int32)).Projection);
                    return Sql.Select(Sql.One()).Where(row.Record(input).Row.FieldsRow.Eq(Sql.Row(new IField[] { Sql.Literal(3) }))).FirstOrDefault(s);
                }
                int Filtered(OrmSession s)
                {
                    var table = Table.Define(Sql.Name("nested_data"));
                    var row = Sql.TableRow(table, Sql.Select(table.Column("id", SqlTypes.Int32)).Projection);
                    return row.Query().Where(row.Eq(row)).First(s);
                }
                int Scoped(OrmSession s)
                {
                    var table = Table.Define(Sql.Name("nested_data"));
                    var row = Sql.TableRow(table, Sql.Select(table.Column("id", SqlTypes.Int32)).Projection);
                    var other = Sql.TableRow(table, Sql.Select(table.Column("counter", SqlTypes.Int32)).Projection);
                    return Sql.Select(row.AsField().Field.GetRow().Field(0, SqlTypes.Int32)).From(row.AsField().Table).Where(row.Ne(other)).First(s);
                }
                int Foreign(OrmSession s)
                {
                    var first = Table.Define(Sql.Name("nested_data"));
                    var second = Table.Define(Sql.Name("nested_data"));
                    var row = Sql.TableRow(first, Sql.Select(first.Column("id", SqlTypes.Int32)).Projection);
                    var other = Sql.TableRow(second, Sql.Select(second.Column("id", SqlTypes.Int32)).Projection);
                    return row.Query().Where(row.Eq(other)).First(s);
                }
                int Outside(OrmSession s)
                {
                    var table = Table.Define(Sql.Name("nested_data"));
                    var row = Sql.TableRow(table, Sql.Select(table.Column("id", SqlTypes.Int32)).Projection);
                    return Sql.Select(row.AsField().Field.GetRow().Field(1, SqlTypes.Int32)).From(row.AsField().Table).First(s);
                }
                ScopedPairs CapturedFilter(OrmSession session, int wanted)
                {
                    var table = Table.Define(Sql.Name("items"));
                    return Sql.Select(Sql.Project<ScopedPairs>(Sql.MultisetAgg(
                        table.Column("v", SqlTypes.Int32), table.Column("v", SqlTypes.Int32)).As("Items")))
                        .From(table).Where(table.Column("v", SqlTypes.Int32).Eq(Sql.Value(wanted))).Single(session);
                }
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "DeclaredNested.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 32 ||
            sites.Skip(27).Take(2).Any(site => site.Plan?.Variants.Single().Templates.Count != profiles.Length) ||
            sites[29].Diagnostic?.Code != "ORMPC003" || sites[30].Diagnostic?.Code != "ORMPC008")
            throw new InvalidOperationException("Scoped table rows must retain their physical relation, record predicate and component ordinal: " +
                string.Join(", ", sites.Skip(27).Select(site => site.Diagnostic?.Code ?? "compiled")));
        if (sites[31].Plan is not { Captures.Length: 1 } scoped ||
            scoped.Variants.Single().Templates.Count != profiles.Length ||
            scoped.Variants.Single().Templates.Values.Any(template => template.Parameters.Length != 1 ||
                template.Result?.Members.Single().Nested?.RowColumns.Length != 2))
            throw new InvalidOperationException("The scoped collection lost its captured predicate or pair shape: " + sites[31].Diagnostic);
        if (sites[25].Plan?.Captures.Length != 1 || sites[26].Diagnostic?.Code != "ORMPC003" || sites[22].Plan?.Variants.Single().Templates.Count != profiles.Length ||
            sites[23].Diagnostic?.Code != "ORMPC003" || sites[24].Diagnostic?.Code != "ORMPC004" || sites[20].Diagnostic?.Code != "ORMPC008" || sites[21].Diagnostic?.Code != "ORMPC004" || sites[17].Diagnostic?.Code != "ORMPC004" || sites[18].Diagnostic?.Code != "ORMPC008" || sites[19].Diagnostic?.Code != "ORMPC004" || sites[16].Diagnostic?.Code != "ORMPC008" || sites[14].Diagnostic?.Code != "ORMPC008" || sites[15].Diagnostic?.Code != "ORMPC003" || sites[13].Diagnostic?.Code != "ORMPC008" || sites[10].Diagnostic?.Code != "ORMPC003" || sites.Skip(2).Take(2).Concat(sites.Skip(7).Take(2)).Any(site => site.Diagnostic?.Code != "ORMPC014") ||
            sites.Skip(4).Take(3).Append(sites[9]).Concat(sites.Skip(11).Take(2)).Any(site => site.Diagnostic?.Code != "ORMPC004"))
            throw new InvalidOperationException("A wrong nested mapping or unproved argument lost its source diagnostic.");
        for (int i = 0; i < 2; i++)
        {
            var templates = sites[i].Plan?.Variants.Single().Templates ?? throw new InvalidOperationException(sites[i].Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                var member = templates[profile.Name].Result!.Members.Single();
                if (member.Kind != (i == 0 ? ResultMemberKind.RequiredRow : ResultMemberKind.Collection) ||
                    member.Nested is not { RowMembers.Length: 2 } child || member.Width != (i == 0 ? 2 : 1) ||
                    !child.RowMembers.Select(m => m.Name).SequenceEqual(i == 0 ? new[] { "Name", "Number" } : new[] { "Number", "Name" }))
                    throw new InvalidOperationException("The nested declaration changed its generated member layout.");
            }
        }
    }

}
