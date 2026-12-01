using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;

internal static partial class Program
{
    private static readonly Table Books = Table.Define(new(["books"])).As("t");
    private static readonly Table Incoming = Table.Define(new(["incoming"])).As("s");
    private static readonly Field<long> Id = Books.Column("id", SqlTypes.Int64);
    private static readonly Field<long> Price = Books.Column("price", SqlTypes.Int64);
    private static readonly Field<long> SourceId = Incoming.Column("id", SqlTypes.Int64);
    private static readonly Field<long> SourcePrice = Incoming.Column("price", SqlTypes.Int64);
    private static readonly SqlProfile Postgres = new(DatabaseFamily.PostgreSql, new(18, 0), new(19, 0),
        PlaceholderStyle.Numbered, ImmutableDictionary<string, string>.Empty);

    static partial void CheckDegrees(MergeNewRow row, Field<long>[] targets, Field<long>[] sources, ref bool ran);
    private static void AllDegrees()
    {
        var targets = Enumerable.Range(1, 22).Select(i => Books.Column("c" + i, SqlTypes.Int64)).ToArray();
        var sources = Enumerable.Range(1, 22).Select(i => Incoming.Column("v" + i, SqlTypes.Int64)).ToArray();
        var run = false;
        CheckDegrees(Start().WhenNotMatchedByTarget(), targets, sources, ref run);
        Check(run, "All generated typed degree cases must execute.");
    }
    private static MergeBuilder Start() => Sql.MergeInto(Books).Using(Incoming).On(Id.Eq(SourceId));

    public static void Main(string[] args)
    {
        Check(!RuntimeFeature.IsDynamicCodeSupported, "Native AOT required.");
        AllDegrees();
        KeyedCases(args.Length == 1 ? args[0] : null);
        FragmentCases(args.Length == 1 ? args[0] : null);
        var start = Start();
        var matched = start.WhenMatched().ThenUpdate(Sql.Set(Price, SourcePrice));
        var upsert = matched.WhenNotMatchedByTarget().ThenInsert(Id, Price).Values(SourceId, SourcePrice);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var profile = ExpansionFixtureProfiles.For(family);
            var modelEntries = ExpansionCatalog.Describe(profile).Entries
                .Where(e => e.OperationId.StartsWith("merge.model-", StringComparison.Ordinal)).ToArray();
            Check(modelEntries.Length == 31 && modelEntries.All(e => e.State == SqlCapabilityState.Native && e.ReasonId is null),
                "Every pure MERGE model operation is available for inspection and replacement.");
            var changed = upsert.WithOn(Id.Gt(SourceId)).WithWhenMatched(upsert.GetWhenMatched());
            Check(changed.GetOn().Node is CompareNode { Comparison: ComparisonKind.Gt } && changed.GetInto().Id == Books.Id,
                "MERGE model replacement preserves the target and changes only the requested predicate.");
            if (family == DatabaseFamily.PostgreSql)
                Check(Write(changed, profile).Contains("MERGE INTO", StringComparison.Ordinal), "PG18 renders the rebuilt statement.");
            else Fail("KORM-DIALECT-001", () => Write(changed, profile));
        }
        var remove = upsert.WhenNotMatchedBySource().ThenDelete();
        var nothing = matched.WhenNotMatchedByTarget().ThenDoNothing();
        var deleteFirst = upsert.WhenNotMatchedBySource().ThenUpdate(Sql.Set(Price, Price));
        var normalized = matched.DeleteWhere(Price.Gt(Sql.Literal(12L, SqlTypes.Int64)))
            .WhenNotMatchedByTarget().ThenInsert(Id, Price).Values(SourceId, SourcePrice);
        Check(matched.Merge.Clauses.Length == 1 && normalized.Merge.Clauses.Select(c => c.Action.Kind)
            .SequenceEqual([MergeActionKind.Delete, MergeActionKind.Update, MergeActionKind.Insert]), "deleteWhere ordering");
        Check(deleteFirst.Merge.Clauses.Length == 3, "immutable clauses");
        Fail("KORM-QUERY-002", () => Write(start));
        Fail("KORM-QUERY-002", () => matched.WhenMatched().ThenDelete());
        Fail("KORM-QUERY-002", () => start.WhenMatched().ThenUpdate(Array.Empty<Assignment>()));
        Fail("KORM-SCOPE-001", () => Write(start.WhenNotMatchedBySource().ThenUpdate(Sql.Set(Price, SourcePrice))));
        Fail("KORM-SCOPE-001", () => Write(start.WhenNotMatchedByTarget().ThenInsert(Id).Values(Id)));
        Fail("KORM-SCOPE-001", () => Write(start.WhenNotMatchedByTarget(Id.Eq(SourceId)).ThenDoNothing()));
        Fail("KORM-QUERY-002", () => start.WhenNotMatchedByTarget().ThenInsert(Id, Id));
        Fail("KORM-QUERY-002", () => start.WhenNotMatchedByTarget().ThenInsert((IField[])[Id, Price]).Values(SourceId));
        Fail("KORM-QUERY-002", () => start.WhenMatched().ThenUpdate(Sql.Set(SourceId, Id)));
        Fail("KORM-SCOPE-002", () => Write(Sql.MergeInto(Books).Using(Books).On(Id.Eq(Id)).WhenMatched().ThenDelete()));
        foreach (var family in new[] { DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
            Fail("KORM-DIALECT-001", () => Write(upsert, Postgres with { Family = family }));
        Fail("KORM-DIALECT-001", () => Write(upsert, Postgres with { MinimumVersion = new(17, 0) }));
        var assigned = Start().WhenMatchedThenUpdate().Set(Price, SourcePrice);
        var shortcut = assigned.WhenNotMatchedThenInsert(Id, Price).Values(SourceId, SourcePrice);
        Check(Write(shortcut) == Write(upsert), "typed INSERT shortcut uses the same SQL");
        var incremental = assigned.WhenNotMatchedThenInsert().Set(Id, SourceId).Set(Price, SourcePrice);
        Check(Write(incremental) == Write(upsert), "assignment-form INSERT retains the source columns");
        var dictionary = new Dictionary<IField, object?> { [Id] = SourceId, [Price] = 9L };
        var mapped = assigned.WhenNotMatchedThenInsert().Set(dictionary);
        dictionary[Price] = 100L;
        var payload = (MergeInsert)mapped.Merge.Clauses[^1].Action;
        var bound = mapped.Captured.GetCaptured(new Param<long>(((ParameterNode)payload.Values[1]).Slot, "read", SqlTypes.Int64));
        Check(bound.Value == 9L && payload.Columns.Length == 2, "dictionary ordering and immediate snapshot");
        var touched = start.WhenMatchedThenUpdate().Set([Sql.Set(Price, SourcePrice)]);
        Check(((MergeUpdate)touched.Merge.Clauses[0].Action).Assignments is [{ Target.Name.Segments: ["price"] }],
            "the touched field set leaves other record values untouched");
        var changedFilter = assigned.Where(Id.Eq(SourceId));
        Check(changedFilter.Merge.Clauses[0].Condition is CompareNode && assigned.Merge.Clauses[0].Condition is null,
            "post-action predicate is an immutable replacement");
        var filtered = start.WhenMatched(Id.Eq(SourceId)).ThenDelete().Where(Price.Gt(SourcePrice));
        Check(filtered.Merge.Clauses[0].Condition is CompareNode { Comparison: ComparisonKind.Gt },
            "a later WHERE replaces the original candidate condition");
        Fail("KORM-QUERY-002", () => assigned.Set(Price, 7L));
        Fail("KORM-QUERY-002", () => assigned.Or(Id.Eq(SourceId)));
        Fail("KORM-QUERY-002", () => start.WhenMatched().ThenUpdate().SetNull(Id));
        var nullablePrice = Books.Column("price", SqlTypes.NullableInt64);
        Check(start.WhenMatched().ThenUpdate().SetNull(nullablePrice).Merge.Clauses[0].Action is
            MergeUpdate { Assignments: [{ Value: LiteralNode { Value: TypedLiteral.NullValue } }] }, "typed NULL assignment");
        Check(Start().AndNot(Price.Gt(SourcePrice)).Merge.On is JunctionNode { Operation: BooleanKind.And },
            "negated conjunction is part of ON");
        var dual = Sql.MergeInto(Books).UsingDual().On(Sql.True()).WhenMatched().ThenDelete();
        DmlValidator.Validate(dual.Merge, [], "Merge.UsingDual");
        var correlated = Sql.Select(SourceId).From(Incoming);
        DmlValidator.Validate(Start().AndExists(correlated).WhenMatchedThenDelete().Merge, [], "Merge.Exists");
        var projection = Sql.Project<PriceRow>(Id, Price);
        var returning = upsert.Returning(projection);
        var removeReturning = remove.Returning(projection);
        Fail("KORM-QUERY-002", () => Write(remove.Returning(Sql.Project<long>(SourceId))));
        var nullableSource = remove.Returning(Sql.Project<long?>(SourceId.Nullable()));
        Check(nullableSource.Projection.Shape.Columns[0].Type.Nullability == SqlNullability.Nullable, "nullable result");
        Write(nullableSource);
        var defaults = start.WhenNotMatchedByTarget().ThenInsertDefaultValues();
        Check(Write(defaults).Contains("INSERT DEFAULT VALUES", StringComparison.Ordinal), "defaults");
        var identity = start.WhenNotMatchedByTarget().OverridingSystemValue(Id).ThenInsert(Id).Values(42L);
        Check(Write(identity).Contains("OVERRIDING SYSTEM VALUE VALUES ($1)", StringComparison.Ordinal), "captured identity");
        Fail("KORM-QUERY-002", () => start.WhenNotMatchedByTarget().OverridingUserValue(Id).ThenInsert(Price).Values(8L));
        Fail("KORM-QUERY-002", () => start.WhenNotMatchedByTarget().OverridingUserValue(Id).ThenInsertDefaultValues());
        var negated = start.WhenMatched(Price.Gt(SourcePrice)).ThenDoNothing().WhenMatched().ThenDelete();
        Check(Write(negated).Contains("THEN DO NOTHING WHEN MATCHED THEN DELETE", StringComparison.Ordinal), "ordered predicates");
        Check(Write(returning).Contains("RETURNING \"t\".\"id\" AS \"id\", \"t\".\"price\" AS \"price\"", StringComparison.Ordinal),
            "declared aliases");
        if (args.Length == 1)
        {
            Directory.CreateDirectory(args[0]);
            File.WriteAllText(Path.Combine(args[0], "upsert.sql"), Write(returning));
            File.WriteAllText(Path.Combine(args[0], "remove.sql"), Write(removeReturning));
            File.WriteAllText(Path.Combine(args[0], "nothing.sql"), Write(nothing.Returning(projection)));
            File.WriteAllText(Path.Combine(args[0], "delete-first.sql"), Write(normalized.Returning(projection)));
            File.WriteAllText(Path.Combine(args[0], "duplicate.sql"), Write(upsert));
        }
        Console.WriteLine("MERGE clause scopes, typed value rows, PG18 grammar and returning shapes passed.");
    }

    private static string Write(MergeBuilder command, SqlProfile? profile = null) => Render(command.Merge, profile ?? Postgres);
    private static string Write<T>(ReturningMutation<T> command) => Render((MergeNode)command.Node, Postgres);
    private static string Render(MergeNode node, SqlProfile profile)
    {
        var writer = new FixtureWriter(profile);
        MergeRenderer.Write(node, writer);
        return writer.Text;
    }

    private static void Check(bool passed, string note) { if (!passed) throw new InvalidOperationException(note); }
    private static void Fail(string code, Action action)
    {
        try { action(); } catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
    private sealed record PriceRow(long Id, long Price);

    // The product MERGE writer delegates scalar and relation grammar through the renderer contract.
    // Supply just the leaf forms used by the PostgreSQL fixtures until the core renderer is integrated.
    private sealed class FixtureWriter(SqlProfile profile) : ISqlWriter
    {
        private readonly StringBuilder sql = new();
        private readonly Dictionary<RelationId, string> names = new() { [Books.Id] = "t", [Incoming.Id] = "s" };
        internal Dictionary<CteId, string> Definitions { get; } = [];
        private int slots;
        public string Text => sql.ToString();
        public SqlProfile Profile { get; } = profile;
        public string Quote(SqlName name) => string.Join(".", name.Segments.Select(s => "\"" + s.Replace("\"", "\"\"") + "\""));
        public void Write(string text) => sql.Append(text);
        public void VisitCore(SqlNode node, int precedence) => Visit(node, precedence);
        public string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint) =>
            "$" + (++slots).ToString(CultureInfo.InvariantCulture);

        public void Visit(SqlNode node, int precedence)
        {
            switch (node)
            {
                case MergeNode merge:
                    MergeRenderer.Write(merge, this);
                    break;
                case SqlFragmentNode fragment:
                    SqlFragmentWriter.Write(fragment, this);
                    break;
                case TableNode table:
                    names[table.Relation] = table.Alias ?? table.Name.Segments[^1];
                    Write(Quote(table.Name));
                    if (table.Alias is not null) Write(" AS " + Quote(new([table.Alias])));
                    break;
                case ColumnNode column:
                    string alias = names[column.Relation];
                    Write(Quote(new([alias])) + "." + Quote(column.Name));
                    break;
                case CteReferenceNode reference:
                    names[reference.Relation] = reference.Alias;
                    Write(Quote(new([Definitions[reference.Cte]])) + " AS " + Quote(new([reference.Alias])));
                    break;
                case DerivedTableNode derived:
                    names[derived.Relation] = derived.Alias;
                    Write("("); Visit(derived.Query, 0); Write(") AS " + Quote(new([derived.Alias])));
                    break;
                case SelectNode select:
                    if (select.From is CteReferenceNode cte) names[cte.Relation] = cte.Alias;
                    if (select.From is TableNode from) names[from.Relation] = from.Alias ?? from.Name.Segments[^1];
                    Write("SELECT ");
                    foreach (var (item, index) in select.Projection.Select((item, index) => (item, index)))
                    {
                        if (index > 0) Write(", ");
                        Visit(item.Expression, 0); Write(" AS " + Quote(new([item.Alias])));
                    }
                    if (select.From is { } relation) { Write(" FROM "); Visit(relation, 0); }
                    break;
                case JunctionNode junction:
                    Write("("); Visit(junction.Left, 0);
                    Write(junction.Operation == BooleanKind.And ? " AND " : " OR ");
                    Visit(junction.Right, 0); Write(")");
                    break;
                case CompareNode comparison:
                    Visit(comparison.Left, 0);
                    Write(comparison.Comparison switch { ComparisonKind.Eq => " = ", ComparisonKind.Gt => " > ",
                        _ => throw new InvalidOperationException("Unknown fixture comparison.") });
                    Visit(comparison.Right, 0);
                    break;
                case NullabilityNode lifted: Visit(lifted.Value, 0); break;
                case LiteralNode { Value: TypedLiteral.IntegerValue number }:
                    Write(number.Value.ToString(CultureInfo.InvariantCulture)); break;
                case ParameterNode parameter:
                    Write(NextParameter(parameter.Slot, -1, parameter.Type, ParameterValueConstraint.None)); break;
                case ReturningProjectionNode projection:
                    for (int i = 0; i < projection.Items.Length; i++)
                    {
                        if (i != 0) Write(", ");
                        var item = projection.Items[i];
                        Visit(item.Expression, 0);
                        Write(" AS " + Quote(new([item.Alias])));
                    }
                    break;
                default: throw new InvalidOperationException("Unsupported fixture node: " + node.Kind);
            }
        }
    }
}
