using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;

internal static partial class ArrayQueryCases
{
    internal static void VerifySetAggregates(CSharpCompilation compilation, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(compilation, profiles, SetAggregateExamples(), ["aggregate.row-count", "aggregate.stored-value",
            "aggregate.boolean-value", "aggregate.text-value"], "SetAggregates");
        VerifyCases(compilation, profiles,
        [
            Case(() => Sql.Select(Sql.Mode().WithinGroupOrderBy(Sql.Literal((short)-7)))),
            Case(() => Sql.Select(Sql.Mode().WithinGroupOrderBy(Sql.Literal((int?)23), SortDirection.Descending, NullOrder.Last))),
            Case(() => Sql.Select(Sql.Mode().WithinGroupOrderByReference(Sql.Literal("cedar"), SortDirection.Descending))),
            Case(() => Sql.Select(Sql.Min(Sql.One()).FilterWhere(Sql.False()))),
            Case(() => Sql.Select(Sql.Min(Sql.One()).FilterWhere(Sql.Fragment(SqliteProfile.Create(), "{0} = 2",
                new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Two()) })))),
            Case(() => Sql.Select(Sql.Min(Sql.One()).FilterWhere(PostgreSqlProfile.Create(), "{0} = 2",
                new SqlTemplatePart[] { SqlTemplatePart.From(Sql.Two()) }))),
            Case(() => Sql.Select(Sql.Min(Sql.One()).FilterWhere(Sql.True(), Sql.False()))),
            Case(() => Sql.Select(Sql.Min(Sql.One()).FilterWhere((IEnumerable<Condition>)[Sql.True(), Sql.True()]))),
            Case(() => Sql.Select(Sql.Min(Sql.One()).FilterWhere(Sql.Literal(true)))),
            Case(() => Sql.Select(Sql.Min(Sql.One()).FilterWhere(Sql.Literal((bool?)null))))
        ], ["aggregate.deferred-mode", "aggregate.filter"], "DeferredModeAndFilter");
        VerifyCases(compilation, profiles,
        [
            Case(() => Sql.Exists(Sql.Select(Sql.Two())).GetExistsQuery().AsScalarQuery(SqlTypes.Int32)),
            Case(() => Sql.Exists(Sql.Select(Sql.One())).GetExistsQuery().AsQuery(Sql.Select(Sql.One()).Projection)),
            Case(() => Sql.Select(Sql.Field(Sql.Exists(Sql.Exists(Sql.Select(Sql.One(), Sql.Two())).GetExistsQuery()
                .AsQuery(Sql.Select(Sql.One(), Sql.Two()).Projection)))))
        ], ["query.operand-witness"], "QueryOperandWitnesses");
        var models = new Dictionary<ArrayCase, string[]>
        {
            [Case(() => Sql.Select(Sql.Corr(Sql.Literal(11), Sql.Two()).WithAggregateX(Sql.Literal(19)).GetAggregateX()!.AsField(SqlTypes.Int32)))] = [],
            [Case(() => Sql.Select(Sql.RegrCount(Sql.Literal((short)5), Sql.Two()).WithAggregateY(Sql.Literal((short)-7)).GetAggregateY()!.AsField(SqlTypes.Int16)))] = [],
            [Case(() => Sql.Select(Sql.PercentileCont(Sql.Literal(0.25)).WithAggregatePercentile(Sql.Literal(0.75)).GetAggregatePercentile()!.AsField(SqlTypes.Float64)))] = [],
            [Case(() => Sql.Select(Sql.Min(Sql.Two()).WithAggregateField(Sql.One()).GetAggregateField()!.AsField(SqlTypes.Int32)))] = ["model.e07.withAggregateField", "model.e07.getAggregateField"],
            [Case(() => Sql.Select(Sql.Mode(Sql.Two()).WithAggregateField(Sql.One()).GetAggregateField()!.AsField(SqlTypes.Int32)))] = ["model.e08.withAggregateField", "model.e08.getAggregateField"],
            [Case(() => Sql.Select(Sql.ListAgg(Sql.Literal("a")).WithAggregateField(Sql.Literal("b")).GetAggregateField()!.AsField(SqlTypes.Text)))] = ["model.e09.withAggregateField", "model.e09.getAggregateField"],
            [Case(() => Sql.Select(Sql.MinBy(Sql.One(), Sql.Two()).WithAggregateBy(Sql.One()).GetAggregateBy()!.AsField(SqlTypes.Int32)))] = [],
            [Case(() => Sql.Select(Sql.MaxBy(Sql.One(), Sql.Two()).WithAggregateValue(Sql.Two()).GetAggregateValue()!.AsField(SqlTypes.Int32)))] = ["model.e08.withAggregateValue", "model.e08.getAggregateValue"],
            [Case(() => Sql.Select(Sql.BitAndAgg(Sql.One()).WithAggregateValue(Sql.Two()).GetAggregateValue()!.AsField(SqlTypes.Int32)))] = ["model.e09.withAggregateValue", "model.e09.getAggregateValue"],
            [Case(() => Sql.Select(Sql.ListAgg(Sql.Literal("a")).WithAggregateSeparator(Sql.Literal(":")).GetAggregateSeparator()!.AsField(SqlTypes.Text)))] = [],
            [Case(() => Sql.Select(Sql.Field(Sql.Every(Sql.True()).WithAggregateCondition(Sql.False()).GetAggregateCondition())))] = [],
            [Case(() => Sql.Select(Sql.Field(Sql.Min(Sql.One()).WithFilterWhere(Sql.False()).GetFilterWhere()!)))] = [],
            [Case(() => Sql.Select(Sql.Literal(Sql.MinDistinct(Sql.One()).WithAggregateDistinct(false).GetAggregateDistinct())))] = ["model.e07.getAggregateDistinct"],
            [Case(() => Sql.Select(Sql.Literal(Sql.ListAggDistinct(Sql.Literal("a")).GetAggregateDistinct())))] = ["model.e09.getAggregateDistinct"],
        };
        VerifyCases(compilation, profiles, models.Keys, ["aggregate.closed-model"], "AggregateOperands", receiverRoutes: models);
        VerifyCases(compilation, profiles, [Case(() => Sql.Select(Sql.Literal(new byte[] { 0, 127, 255 })))],
            ["literal.closed-binary"], "ClosedBinaryLiteral");
        AggregateBoundaries(compilation, profiles);
        var table = Table.Define(Sql.Name("orm_aggregate_set"));
        VerifyCases(compilation, profiles,
        [
            Case(() => Sql.Select(Sql.Count(Sql.Count(table).GetCountTable())).From(table)),
            Case(() => Sql.Select(Sql.Count(table.Asterisk())).From(table)),
            Case(() => Sql.Select(Sql.Count(table)).From(table)),
            Case(() => Sql.Select(Sql.CountDistinct(table.Asterisk())).From(table)),
            Case(() => Sql.Select(Sql.CountDistinct(table)).From(table)),
            Case(() => Sql.Select(Sql.CountLarge(table.Asterisk())).From(table)),
            Case(() => Sql.Select(Sql.CountLarge(table)).From(table)),
            Case(() => Sql.Select(Sql.CountLargeDistinct(table.Asterisk())).From(table)),
            Case(() => Sql.Select(Sql.CountLargeDistinct(table)).From(table)),
            Case(() => Sql.Select(Sql.Count(Sql.Asterisk())).From(table))
        ], ["aggregate.table-count"], "TableCounts", declarations: "var table = Table.Define(Sql.Name(\"orm_aggregate_set\"));");
    }

    private static void AggregateBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class InvalidAggregate
            {
                string Unmapped(OrmSession s) => Sql.Select(Sql.GroupConcat(Sql.Literal("x")).WithAggregateField(Sql.Literal("y")).GetAggregateField()!.AsField(SqlTypes.Text)).First(s);
                byte[]? Bytes(OrmSession s, System.Func<byte[]> value) => Sql.Select(Sql.Literal(value())).FirstOrDefault(s);
                int WrongAxis(OrmSession s) => Sql.Select(Sql.Min(Sql.One()).GetAggregateX()!.AsField(SqlTypes.Int32)).Single(s);
                double Fraction(OrmSession s) => Sql.Select(Sql.PercentileCont(Sql.Literal(0.5)).WithAggregatePercentile(Sql.Literal(1.1)).GetAggregatePercentile()!.AsField(SqlTypes.Float64)).Single(s);
                string WrongType(OrmSession s) => Sql.Exists(Sql.Select(Sql.One())).GetExistsQuery().AsScalarQuery(SqlTypes.Text).Single(s);
                int WrongShape(OrmSession s) => Sql.Exists(Sql.Select(Sql.One())).GetExistsQuery().AsQuery(Sql.Select(Sql.Two()).Projection).Single(s);
                long Star(OrmSession s) => Sql.Select(Sql.CountDistinct(Sql.Asterisk())).First(s);
                string Separator(OrmSession s) => Sql.Select(Sql.Min(Sql.One()).GetAggregateSeparator()!.AsField(SqlTypes.Text)).First(s);
                int Changed(OrmSession s) => Sql.Select(Sql.Min(Sql.One()).WithAggregateField(Sql.Literal("text")).GetAggregateField()!.AsField(SqlTypes.Int32)).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("InvalidAggregate.cs"));
        var catalog = MethodBindingCatalog.Core;
        string[] ordinary = [
            Error(() => Sql.Min(Sql.One()).GetAggregateX(), "KORM-QUERY-004"),
            Error(() => Sql.PercentileCont(Sql.Literal(0.5)).WithAggregatePercentile(Sql.Literal(1.1)), "KORM-QUERY-004"),
            Error(() => Sql.Exists(Sql.Select(Sql.One())).GetExistsQuery().AsScalarQuery(SqlTypes.Text), "KORM-TYPE-003"),
            Error(() => Sql.Exists(Sql.Select(Sql.One())).GetExistsQuery().AsQuery(Sql.Select(Sql.Two()).Projection), "KORM-TYPE-003"),
            Error(() => Sql.CountDistinct(Sql.Asterisk()), "KORM-QUERY-002"),
            Error(() => Sql.Min(Sql.One()).GetAggregateSeparator(), "KORM-QUERY-004"),
            Error(() => Sql.Min(Sql.One()).WithAggregateField(Sql.Literal("text")), "KORM-TYPE-003")
        ];
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(text.GetChecksum().AsSpan()), policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != ordinary.Length + 2 || sites.Any(s => s.Plan is not null) || sites.Take(2).Any(s => s.Diagnostic?.Code != "ORMPC004") ||
                !sites.Skip(2).All(s => s.Diagnostic?.Code == "ORMPC008") || !sites.Skip(2).Select(s => s.Diagnostic!.Message).SequenceEqual(ordinary))
                throw new InvalidDataException("Aggregate input diagnostics: " + string.Join(", ", sites.Select(s =>
                    s.Diagnostic?.ToString() ?? "routes: " + string.Join("/", s.Plan!.StructuralQuery?.ReceiverOperations.Values ?? []) + "; templates: " + string.Join(", ", s.Plan!.Variants.SelectMany(v => v.Templates.Values).Select(t => t.Sql)))));
        }

        static string Error(Action run, string code)
        {
            try { run(); }
            catch (KordaOrmException e) when (e.Code == code) { return e.Message; }
            throw new InvalidDataException("Expected " + code);
        }
    }

    private static IEnumerable<ArrayCase> SetAggregateExamples() =>
    [
        Case(() => Sql.Select(Sql.Field(Sql.ArrayAgg(Sql.One()).IsNull()))),
        Case(() => Sql.Select(Sql.Field(Sql.ArrayAggDistinct(Sql.Literal((int?)null)).IsNotNull()))),
        Case(() => Sql.Select(Sql.BinaryListAgg(Sql.Literal("a")))),
        Case(() => Sql.Select(Sql.BinaryListAggDistinct(Sql.Literal("b")))),
        Case(() => Sql.Select(Sql.BinaryListAgg(Sql.Literal("a"), Sql.Literal(new byte[] { 44 })))),
        Case(() => Sql.Select(Sql.BinaryListAggDistinct(Sql.Literal("b"), Sql.Literal(new byte[] { 47 })))),
        Case(() => Sql.Select(Sql.GroupConcat(Sql.Literal("a")).Separator(Sql.Literal(";")))),
        Case(() => Sql.Select(Sql.AnyValue(Sql.Two()))),
        Case(() => Sql.Select(Sql.AnyValue(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.AnyValueReference(Sql.Literal("cedar")))),
        Case(() => Sql.Select(Sql.BitAndAgg(Sql.Two()))),
        Case(() => Sql.Select(Sql.BitAndAgg(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.BitNandAgg(Sql.Two()))),
        Case(() => Sql.Select(Sql.BitNandAgg(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.BitNorAgg(Sql.Two()))),
        Case(() => Sql.Select(Sql.BitNorAgg(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.BitOrAgg(Sql.Two()))),
        Case(() => Sql.Select(Sql.BitOrAgg(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.BitXNorAgg(Sql.Two()))),
        Case(() => Sql.Select(Sql.BitXNorAgg(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.BitXorAgg(Sql.Two()))),
        Case(() => Sql.Select(Sql.BitXorAgg(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.BoolAnd(Sql.One().Gt(Sql.Zero())))),
        Case(() => Sql.Select(Sql.BoolAnd(Sql.Literal(true)))),
        Case(() => Sql.Select(Sql.BoolAnd(Sql.Literal((bool?)null)))),
        Case(() => Sql.Select(Sql.BoolOr(Sql.One().Gt(Sql.Zero())))),
        Case(() => Sql.Select(Sql.BoolOr(Sql.Literal(true)))),
        Case(() => Sql.Select(Sql.BoolOr(Sql.Literal((bool?)null)))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(new IField[] {Sql.One(), Sql.Two()})))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17), Sql.Literal(18))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17), Sql.Literal(18), Sql.Literal(19))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17), Sql.Literal(18), Sql.Literal(19), Sql.Literal(20))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17), Sql.Literal(18), Sql.Literal(19), Sql.Literal(20), Sql.Literal(21))))),
        Case(() => Sql.Select(Sql.CountDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17), Sql.Literal(18), Sql.Literal(19), Sql.Literal(20), Sql.Literal(21), Sql.Literal(22))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(new IField[] {Sql.One(), Sql.Two()})))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17), Sql.Literal(18))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17), Sql.Literal(18), Sql.Literal(19))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17), Sql.Literal(18), Sql.Literal(19), Sql.Literal(20))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17), Sql.Literal(18), Sql.Literal(19), Sql.Literal(20), Sql.Literal(21))))),
        Case(() => Sql.Select(Sql.CountLargeDistinct(Sql.Row(Sql.Literal(1), Sql.Literal(2), Sql.Literal(3), Sql.Literal(4), Sql.Literal(5), Sql.Literal(6), Sql.Literal(7), Sql.Literal(8), Sql.Literal(9), Sql.Literal(10), Sql.Literal(11), Sql.Literal(12), Sql.Literal(13), Sql.Literal(14), Sql.Literal(15), Sql.Literal(16), Sql.Literal(17), Sql.Literal(18), Sql.Literal(19), Sql.Literal(20), Sql.Literal(21), Sql.Literal(22))))),
        Case(() => Sql.Select(Sql.Every(Sql.One().Gt(Sql.Zero())))),
        Case(() => Sql.Select(Sql.Every(Sql.Literal(true)))),
        Case(() => Sql.Select(Sql.Every(Sql.Literal((bool?)null)))),
        Case(() => Sql.Select(Sql.ListAgg(Sql.Literal("cedar")))),
        Case(() => Sql.Select(Sql.ListAgg(Sql.Literal("cedar"), Sql.Literal(",")))),
        Case(() => Sql.Select(Sql.ListAggDistinct(Sql.Literal("cedar")))),
        Case(() => Sql.Select(Sql.ListAggDistinct(Sql.Literal("cedar"), Sql.Literal(",")))),
        Case(() => Sql.Select(Sql.Max(Sql.Two()))),
        Case(() => Sql.Select(Sql.Max(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.MaxBy(Sql.Two(), Sql.One()))),
        Case(() => Sql.Select(Sql.MaxBy(Sql.Literal((int?)3), Sql.One()))),
        Case(() => Sql.Select(Sql.MaxByReference(Sql.Literal("cedar"), Sql.One()))),
        Case(() => Sql.Select(Sql.MaxDistinct(Sql.Two()))),
        Case(() => Sql.Select(Sql.MaxDistinct(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.MaxDistinctReference(Sql.Literal("cedar")))),
        Case(() => Sql.Select(Sql.MaxReference(Sql.Literal("cedar")))),
        Case(() => Sql.Select(Sql.Min(Sql.Two()))),
        Case(() => Sql.Select(Sql.Min(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.MinBy(Sql.Two(), Sql.One()))),
        Case(() => Sql.Select(Sql.MinBy(Sql.Literal((int?)3), Sql.One()))),
        Case(() => Sql.Select(Sql.MinByReference(Sql.Literal("cedar"), Sql.One()))),
        Case(() => Sql.Select(Sql.MinDistinct(Sql.Two()))),
        Case(() => Sql.Select(Sql.MinDistinct(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.MinDistinctReference(Sql.Literal("cedar")))),
        Case(() => Sql.Select(Sql.MinReference(Sql.Literal("cedar")))),
        Case(() => Sql.Select(Sql.Mode(Sql.Two()))),
        Case(() => Sql.Select(Sql.Mode(Sql.Literal((int?)3)))),
        Case(() => Sql.Select(Sql.ModeReference(Sql.Literal("cedar")))),
        Case(() => Sql.Select(Sql.StringAgg(Sql.Literal("cedar")))),
        Case(() => Sql.Select(Sql.StringAgg(Sql.Literal("cedar"), Sql.Literal(",")))),
        Case(() => Sql.Select(Sql.StringAggDistinct(Sql.Literal("cedar")))),
        Case(() => Sql.Select(Sql.StringAggDistinct(Sql.Literal("cedar"), Sql.Literal(",")))),
    ];
}
