using System.Collections.Immutable;
using System.Runtime.Loader;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class RowComparisonCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string[] comparisons = ["Eq", "Ne", "Lt", "Le", "Gt", "Ge", "IsNull", "IsNotNull",
            "Between", "NotBetween", "BetweenSymmetric", "NotBetweenSymmetric", "In", "NotIn", "IsDistinctFrom", "IsNotDistinctFrom"];
        Rejections(basis, profiles);
        for (int degree = 1; degree <= 22; degree++)
        {
            var code = new StringBuilder("using Korda.Orm; using Korda.Orm.Execution; public static class Cases {\n");
            string[] carriers = ["sbyte", "byte", "short", "ushort", "uint"];
            string Value(string side, int i, bool mixed) => mixed && degree == carriers.Length
                ? $"({carriers[i - 1]}){side}[{i - 1}]" : $"{side}[{i - 1}]";
            string Fields(string side, bool mixed = true) => string.Join(", ", Enumerable.Range(1, degree).Reverse().Select(i =>
                $"f{i}: Sql.Value({Value(side, i, mixed)})"));
            string Values(string side, bool mixed = true) => string.Join(", ", Enumerable.Range(1, degree).Reverse()
                .Select(i => $"v{i}: {Value(side, i, mixed)}"));
            string Record(string side) => "new Row<" + string.Join(",", Enumerable.Range(1, degree).Select(i =>
                degree == carriers.Length ? carriers[i - 1] : "int")) + ">(" + string.Join(", ", Enumerable.Range(1, degree)
                .Reverse().Select(i => $"Value{i}: {Value(side, i, mixed: true)}")) + ")";
            string recordType = "Row<" + string.Join(",", Enumerable.Range(1, degree).Select(i =>
                degree == carriers.Length ? carriers[i - 1] : "int")) + ">";
            string sqlRowType = recordType.Replace("Row<", "RowExpression<");
            var lists = new Dictionary<string, string>();
            foreach (string mode in new[] { "In", "NotIn" })
            {
                lists[mode + "SqlArray"] = $"{Row("a")}.{mode}(new[] {{ {Row("a")}, {Row("b")} }})";
                lists[mode + "ExpandedSqlRows"] = $"{Row("a")}.{mode}({Row("a")}, {Row("b")})";
                lists[mode + "SqlEnumerable"] = $"{Row("a")}.{mode}((System.Collections.Generic.IEnumerable<{sqlRowType}>)new[] {{ {Row("a")}, {Row("b")} }})";
                lists[mode + "EmptySqlRows"] = $"{Row("a")}.{mode}(new {sqlRowType}[] {{ }})";
                lists[mode + "RecordArray"] = $"{Row("a")}.{mode}(new[] {{ {Record("a")}, {Record("b")} }})";
                lists[mode + "ExpandedRecords"] = $"{Row("a")}.{mode}({Record("a")}, {Record("b")})";
                lists[mode + "RecordEnumerable"] = $"{Row("a")}.{mode}((System.Collections.Generic.IEnumerable<{recordType}>)new[] {{ {Record("a")}, {Record("b")} }})";
                lists[mode + "EmptyRecords"] = $"{Row("a")}.{mode}(new {recordType}[] {{ }})";
            }
            string RawRow(string side, bool mixed) => $"Sql.RowValues({Values(side, mixed)})";
            string Row(string side, bool mixed = true) => $"Sql.Row({Fields(side, mixed)})";
            string[] fieldComparisons = ["Eq", "Ne", "Gt", "Ge", "Lt", "Le", "IsDistinctFrom", "IsNotDistinctFrom"];
            var staged = new Dictionary<string, string>();
            foreach (string range in new[] { "Between", "NotBetween", "BetweenSymmetric", "NotBetweenSymmetric" })
                foreach (var (lowerName, lower) in new[] { ("Row", Row("b")), ("Fields", Fields("b")), ("Raw", Values("b")), ("Record", Record("b")) })
                {
                    string step = $"{Row("a")}.{range}({lower})";
                    staged["Staged" + range + lowerName + "Row"] = $"{step}.And(upper: {Row("a")})";
                    staged["Staged" + range + lowerName + "Record"] = $"ExtendedRowOperations.And(upper: {Record("a")}, step: {step})";
                    staged["DirectRecord" + range] = $"{Row("a")}.{range}(upper: {Record("b")}, lower: {Record("a")})";
                    staged["Staged" + range + lowerName + "Fields"] = $"ExtendedRowOperations.And({Fields("a")}, step: {step})";
                    staged["Staged" + range + lowerName + "Raw"] = $"ExtendedRowOperations.And({Values("a")}, step: {step})";
                }
            string[] operations = [.. staged.Keys, .. lists.Keys, "RawValues", "MixedRawValues", .. comparisons, .. fieldComparisons.Select(op => "WithFields" + op),
                .. fieldComparisons.Select(op => "WithRecord" + op), .. fieldComparisons.Select(op => "TokenRecord" + op),
                .. fieldComparisons.Select(op => "WithRaw" + op), .. fieldComparisons.Select(op => "TokenRaw" + op),
                .. fieldComparisons.Select(op => "TokenRow" + op), .. fieldComparisons.Select(op => "TokenFields" + op),
                .. Enumerable.Range(1, degree).Select(i => $"Field{i}"), .. Enumerable.Range(1, degree).Select(i => $"RecordField{i}")];
            foreach (var op in operations)
            {
                string condition = op switch
                {
                    _ when staged.TryGetValue(op, out string? range) => range,
                    _ when lists.TryGetValue(op, out string? list) => list,
                    "RawValues" => $"{RawRow("a", false)}.Eq({Row("b", false)})",
                    "MixedRawValues" => $"{RawRow("a", true)}.Eq({RawRow("b", true)})",
                    "IsNull" or "IsNotNull" or "In" or "NotIn" => $"{Row("a")}.{op}()",
                    "Between" or "NotBetween" or "BetweenSymmetric" or "NotBetweenSymmetric" =>
                        $"{Row("a")}.{op}(upper: {Row("b")}, lower: {Row("a")})",
                    _ when op.StartsWith("WithRecord", StringComparison.Ordinal) => $"{Row("a")}.{op[10..]}({Record("b")})",
                    _ when op.StartsWith("TokenRecord", StringComparison.Ordinal) =>
                        $"ExtendedRowOperations.Compare(right: {Record("b")}, comparison: ComparisonKind.{op[11..]}, left: {Row("a")})",
                    _ when op.StartsWith("WithRaw", StringComparison.Ordinal) => $"{Row("a")}.{op[7..]}({Values("b")})",
                    _ when op.StartsWith("TokenRaw", StringComparison.Ordinal) =>
                        $"ExtendedRowOperations.Compare({Values("b")}, comparison: ComparisonKind.{op[8..]}, left: {Row("a")})",
                    _ when op.StartsWith("TokenRow", StringComparison.Ordinal) =>
                        $"ExtendedRowOperations.Compare(right: {Row("b")}, comparison: ComparisonKind.{op[8..]}, left: {Row("a")})",
                    _ when op.StartsWith("TokenFields", StringComparison.Ordinal) =>
                        $"{Row("a")}.Compare({Fields("b")}, comparison: ComparisonKind.{op[11..]})",
                    _ when op.StartsWith("WithFields", StringComparison.Ordinal) => $"{Row("a")}.{op[10..]}({Fields("b")})",
                    _ => $"{Row("a")}.{op}({Row("b")})"
                };
                string query = op.StartsWith("Field", StringComparison.Ordinal)
                    ? $"Sql.Select({Row("a", mixed: false)}.{op}())" : op.StartsWith("RecordField", StringComparison.Ordinal)
                    ? $"Sql.Select({Row("a", mixed: false)}.Record(new Row<{string.Join(",", Enumerable.Repeat("int", degree))}>({string.Join(",", Enumerable.Range(0, degree).Select(i => $"b[{i}]"))})).{op[6..]}())" : $"Sql.Select(Sql.One()).Where({condition})";
                code.AppendLine($"public static Query<int> Make{op}(int[] a, int[] b) => {query};");
                code.AppendLine($"public static int {op}(int[] a, int[] b, OrmSession s) => {query}.FirstOrDefault(s);");
            }
            code.AppendLine("}");
            var source = SourceText.From(code.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(source, path: $"Row{degree}.cs");
            var compilation = basis.WithAssemblyName($"RowCase{degree}").WithOptions(basis.Options.WithOutputKind(OutputKind.DynamicallyLinkedLibrary))
                .AddSyntaxTrees(tree);
            using var image = new MemoryStream();
            var emitted = compilation.Emit(image);
            if (!emitted.Success) throw new InvalidOperationException(string.Join("\n", emitted.Diagnostics));
            image.Position = 0;
            var context = new AssemblyLoadContext($"row-{degree}", isCollectible: true);
            try
            {
                var ordinary = context.LoadFromStream(image).GetType("Cases")!;
                var catalog = MethodBindingCatalog.Core;
                var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                    SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
                if (sites.Length != operations.Length) throw new InvalidOperationException($"Missing comparison for degree {degree}.");
                foreach (var (site, op) in sites.Zip(operations))
                {
                    var make = ordinary.GetMethod("Make" + op)!.CreateDelegate<Func<int[], int[], Query<int>>>();
                    var values = Enumerable.Range(1, degree).ToArray();
                    long firstSlot = Sql.Param("first", SqlTypes.Int32).Id.Value + 1;
                    Query<int> query;
                    try { query = make(values, values); }
                    catch (KordaOrmException error) when (error.Code == "KORM-TYPE-004")
                    {
                        if (site.Plan is not null || site.Diagnostic is not { Code: "ORMPC008" } diagnostic || diagnostic.Message != error.Message)
                            throw new InvalidOperationException($"Row {degree} {op} hid ordinary type validation.");
                        continue;
                    }
                    var plan = site.Plan ?? throw new InvalidOperationException(site.Diagnostic?.Message);
                    int rowCount = op.StartsWith("Field", StringComparison.Ordinal) || op is "IsNull" or "IsNotNull" or "In" or "NotIn" ? 1 : op.Contains("Between", StringComparison.Ordinal) ? 3 : 2;
                    if (lists.ContainsKey(op)) rowCount = op.Contains("Empty", StringComparison.Ordinal) ? 1 : 3;
                    if (plan.Captures.Length != degree * rowCount) throw new InvalidOperationException("Distinct row captures were lost.");
                    foreach (var profile in profiles)
                    {
                        var expected = SqlRenderer.Render(query, profile.Profile);
                        var actual = plan.Variants.Single().Templates[profile.Name];
                        var physical = plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap;
                        // Both row constructors evaluate named arguments in reverse order. Slot IDs reflect this source order.
                        if (expected.Sql != actual.Sql || expected.Id != actual.TemplateId ||
                            !expected.AppliedRuleIds.SequenceEqual(actual.AppliedRuleIds) ||
                            !expected.Parameters.Select(p => (p.Name, p.Ordinal, p.Type, p.Slot.Value - firstSlot))
                                .SequenceEqual(actual.Parameters.Select(p => (p.Name, p.Ordinal, p.Type, p.Slot.Value - 1))) ||
                            !physical.Select(p => (long)p.SourceId).SequenceEqual(expected.Parameters.Select(p => p.Slot.Value - firstSlot)))
                            throw new InvalidOperationException($"Row {degree} {op} lost its layout or template on {profile.Name}.");
                    }
                }
            }
            finally { context.Unload(); }
        }
    }
    private static void Rejections(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Unproved {
                RowExpression<int,int> FromApplication() => Sql.Row(Sql.One(), Sql.Two());
                int Foreign(OrmSession s) => Sql.Select(Sql.One()).Where(
                    FromApplication().Eq(Sql.Row(Sql.One(), Sql.Two()))).FirstOrDefault(s);
                RowBetweenAnd<RowExpression<int>> FromApplicationStage() => Sql.Row(Sql.One()).Between(Sql.Row(Sql.Two()));
                int ForeignStage(OrmSession s) => Sql.Select(Sql.One()).Where(
                    FromApplicationStage().And(upper: Sql.Row(Sql.One()))).FirstOrDefault(s);
                int Dynamic(OrmSession s, ComparisonKind kind) => Sql.Select(Sql.One()).Where(
                    Sql.Row(Sql.One()).Compare(kind, Sql.Row(Sql.Two()))).FirstOrDefault(s);
                int Invalid(OrmSession s) => Sql.Select(Sql.One()).Where(
                    Sql.Row(Sql.One()).Compare((ComparisonKind)99, f1: Sql.Two())).FirstOrDefault(s);
                int UnknownCollection(OrmSession s, int[] source) => Sql.Select(Sql.One()).Where(Sql.Row(Sql.One())
                    .In(SqlRows.ToRowArray(source, value => Sql.Value(value)))).FirstOrDefault(s);
                int UnknownSelector(OrmSession s, System.Func<int, Field<int>> select) => Sql.Select(Sql.One()).Where(Sql.Row(Sql.One())
                    .In(SqlRows.ToRowList(new[] { 1 }, select))).FirstOrDefault(s);
                int UnknownBoxed(OrmSession s, object value) => Sql.Select(Sql.One()).Where(
                    Sql.Row(new IField[] { Sql.One() }).Eq(new object?[] { value })).FirstOrDefault(s);
                int UnknownDynamicFields(OrmSession s, IField[] fields) => Sql.Select(Sql.One()).Where(
                    Sql.Row(new IField[] { Sql.One() }).In(Sql.SelectDynamic(fields))).FirstOrDefault(s);
                int UnknownDynamicAlias(OrmSession s, string alias) => Sql.Select(Sql.One()).Where(
                    Sql.Row(new IField[] { Sql.One() }).In(Sql.SelectDynamic(Sql.One().As(alias)))).FirstOrDefault(s);
                int UnknownSqlList(OrmSession s, RowExpression<int,int>[] values) => Sql.Select(Sql.One()).Where(
                    Sql.Row(Sql.One(), Sql.Two()).In(values)).FirstOrDefault(s);
                int UnknownList(OrmSession s, Row<int,int>[] values) => Sql.Select(Sql.One()).Where(
                    Sql.Row(Sql.One(), Sql.Two()).In(values)).FirstOrDefault(s);
            }
            """;
        var source = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: "UnprovedRows.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidOperationException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 11 || sites.Any(s => s.Plan is not null) ||
                !sites.Select(s => s.Diagnostic?.Code).SequenceEqual(["ORMPC003", "ORMPC003", "ORMPC004", "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC004", "ORMPC004", "ORMPC004", "ORMPC004", "ORMPC004"]))
                throw new InvalidOperationException("An unproved or unbound row took the fixed-row plan.");
        }
    }

}
