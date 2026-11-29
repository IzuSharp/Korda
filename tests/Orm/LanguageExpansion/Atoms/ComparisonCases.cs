using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Korda.Orm;

internal static class ComparisonCases
{
    internal static void Verify(string directory)
    {
        var one = Sql.Literal<int?>(1);
        var two = Sql.Literal<int?>(2);
        var none = Sql.Literal<int?>(null);
        var table = Table.Define(Sql.Name("comparison_inputs"));
        var value = table.Column("n", SqlTypes.NullableInt32);
        var allRows = Sql.Select(value.As("n")).From(table);
        var noRows = allRows.Where(Sql.False());
        var onlyNulls = allRows.Where(value.IsNull());
        var scalar = Sql.Select(two);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var profile = ExpansionFixtureProfiles.For(family);
            var lines = new List<string>();
            int ordinary = 0;
            foreach (var operation in Enum.GetValues<ComparisonKind>())
            {
                bool expected = operation is ComparisonKind.Ne or ComparisonKind.Lt or ComparisonKind.Le or ComparisonKind.IsDistinctFrom;
                Emit("value-" + operation, one.Compare(operation, two), expected);
                Emit("scalar-" + operation, one.Compare(operation, scalar), expected);
                bool? nullExpected = operation switch { ComparisonKind.IsDistinctFrom => false, ComparisonKind.IsNotDistinctFrom => true, _ => null };
                Emit("null-" + operation, none.Compare(operation, Sql.Select(none)), nullExpected);
                if (operation is ComparisonKind.IsDistinctFrom or ComparisonKind.IsNotDistinctFrom) continue;
                ++ordinary;
                // comparison_inputs contains 1, 2, NULL, NULL, 2. An unresolved comparison is SQL UNKNOWN.
                bool? any = operation is ComparisonKind.Gt ? null : true;
                bool? all = operation is ComparisonKind.Le ? null : false;
                Emit("any-" + operation, one.Compare(operation, Sql.Any(allRows)), any);
                Emit("all-" + operation, one.Compare(operation, Sql.All(allRows)), all);
                Emit("empty-any-" + operation, none.Compare(operation, Sql.Any(noRows)), false);
                Emit("empty-all-" + operation, none.Compare(operation, Sql.All(noRows)), true);
            }
            if (ordinary != 6) throw new Exception("Unexpected ordinary comparator inventory.");
            Emit("null", none.IsNull(), true);
            Emit("nonnull", one.IsNotNull(), true);
            Emit("range", two.Between(one).And(two), true);
            Emit("not-range", two.NotBetween(one, two), false);
            Emit("sym", two.BetweenSymmetric(two).And(one), true);
            Emit("not-sym", two.NotBetweenSymmetric(two, one), false);
            Emit("sym-null", two.BetweenSymmetric(none, one), null);
            Emit("exists", Sql.Exists(allRows), true);
            Emit("not-exists", Sql.NotExists(noRows), true);
            Emit("unique", Sql.Unique(onlyNulls), true);
            Emit("not-unique", Sql.NotUnique(allRows), true);
            Emit("in-subquery", one.In(allRows), true);
            Emit("not-in-subquery", Sql.Literal<int?>(5).NotIn(allRows), null);
            Emit("in-fields", two.In(none, one, two), true);
            Emit("not-in-fields", two.NotIn(none, one), null);
            Emit("in-empty-fields", none.In(Array.Empty<Field<int?>>()), false);
            Emit("not-in-empty-fields", none.NotIn(Array.Empty<Field<int?>>()), true);
            int?[] raw = [3, null, 2];
            var captured = two.In(raw);
            raw[2] = 99;
            Emit("in-frozen-list", captured, true);
            Emit("not-in-list", two.NotIn(new int?[] { 5, null }), null);
            Emit("list-empty", none.In(Array.Empty<int?>()), false);
            Emit("not-list-empty", none.NotIn(Array.Empty<int?>()), true);
            var slot = Sql.ListParam("comparison", SqlTypes.NullableInt32);
            var repeated = one.In(slot).Or(two.NotIn(slot));
            Emit("list-reuse", repeated, true, ParameterValues.Empty.WithList(slot, new int?[] { 1, null }));
            Reject(() => Render(repeated, ParameterValues.Empty), "KORM-BIND-001");
            var arrayAny = one.Eq(Sql.Any(SqlTypes.NullableInt32, two, none));
            var arrayAll = two.Ge(Sql.All(SqlTypes.NullableInt32, one, two));
            Emit("array-any", arrayAny, null);
            Emit("array-all", arrayAll, true);
            Emit("array-empty-any", one.Eq(Sql.Any(SqlTypes.NullableInt32, Array.Empty<Field<int?>>())), false);
            Emit("array-empty-all", none.Ne(Sql.All(SqlTypes.NullableInt32, Array.Empty<Field<int?>>())), true);
            var arrayType = Sql.ArrayType(SqlTypes.NullableInt32);
            var fromQuery = Sql.Any(arrayType, Sql.Array(arrayType, onlyNulls));
            Emit("array-query", two.Eq(fromQuery), null);
            int?[] rawArray = [1, null];
            var arrayParam = one.Eq(Sql.Any(SqlTypes.NullableInt32, rawArray));
            rawArray[0] = 99;
            if (family == DatabaseFamily.PostgreSql)
                Emit("array-frozen", arrayParam, true);
            else
            {
                Reject(() => Render(arrayParam, arrayParam.Captured), "KORM-DIALECT-001");
                var changing = Sql.Sequence(Sql.Name("volatile_test"), SqlTypes.NullableInt32).NextVal();
                Reject(() => Render(changing.Eq(Sql.Any(SqlTypes.NullableInt32, two, none)), ParameterValues.Empty), "KORM-DIALECT-001");
            }
            if (family == DatabaseFamily.Sqlite) Reject(() => Render(one.Eq(allRows), ParameterValues.Empty), "KORM-DIALECT-006");
            Reject(() => one.Compare(ComparisonKind.IsDistinctFrom, Sql.Any(allRows)), "KORM-QUERY-002");
            File.WriteAllLines(Path.Combine(directory, "comparison-" + family + ".tsv"), lines);

            void Emit(string name, Condition condition, bool? expected, ParameterValues? bound = null)
            {
                var values = ParameterValues.MergeCaptured(condition.Captured, bound ?? ParameterValues.Empty);
                var (writer, sql) = Render(condition, values);
                values.ValidateBinding([.. writer.Lists.Values], [.. writer.Occurrences]);
                var cells = new Cells();
                foreach (var occurrence in writer.Occurrences) values.Accept(occurrence, cells);
                lines.Add(string.Join("\t", name, expected is null ? "NULL" : expected.Value ? "1" : "0",
                    string.Join(",", cells.Values), sql));
            }

            (ComparisonWriter, string) Render(Condition condition, ParameterValues values)
            {
                var query = Sql.Select(Sql.Field(condition).As("result"));
                QueryValidator.Validate(query.Node);
                var writer = new ComparisonWriter(profile, values.GetRenderShape());
                var lowered = ExpansionLowering.BeforeDialect(query.Node, profile, writer.Capabilities);
                writer.Visit(lowered, 0);
                return (writer, writer.ToString());
            }
        }
    }

    private static void Reject(Action action, string code)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new Exception("Missing comparison rejection " + code);
    }

    private sealed class Cells : IParameterValueVisitor
    {
        internal List<string> Values { get; } = [];
        public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) =>
            Values.Add(value switch
            {
                null => "NULL", int n => n.ToString(CultureInfo.InvariantCulture),
                SqlArray<int?> a => "{" + string.Join(":", Enumerable.Range(0, a.Count).Select(i => a[i]?.ToString(CultureInfo.InvariantCulture) ?? "NULL")) + "}",
                _ => throw new InvalidOperationException()
            });
    }
}

internal sealed class ComparisonWriter(SqlProfile profile, RenderShape shape) : ISqlWriter, IListPredicateWriter
{
    private readonly StringBuilder sql = new();
    private readonly Dictionary<RelationId, string> aliases = [];
    internal DialectCapabilitySet Capabilities { get; } = ExpansionCatalog.Describe(profile);
    public SqlProfile Profile => profile;
    internal Dictionary<SlotId, ListParameterShape> Lists { get; } = [];
    internal List<ParameterOccurrence> Occurrences { get; } = [];
    public ListParameterShape RequireList(SlotId slot, SqlTypeDescriptor element) => Lists[slot] = shape.GetList(slot);
    public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
    {
        var position = Occurrences.Count;
        Occurrences.Add(new(slot, index, position, "", type) { Constraint = constraint });
        return profile.Family == DatabaseFamily.PostgreSql ? "$" + (position + 1).ToString(CultureInfo.InvariantCulture) : "?";
    }

    public string Quote(SqlName name)
    {
        var quote = profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "`" : "\"";
        return string.Join(".", name.Segments.Select(segment => quote + segment.Replace(quote, quote + quote) + quote));
    }

    public void Write(string token) => sql.Append(token);
    public override string ToString() => sql.ToString();
    public void Visit(SqlNode node, int precedence)
    {
        if (ExpansionSqlWriter.TryWrite(node, this, precedence, Capabilities)) return;
        VisitCore(node, precedence);
    }

    public void VisitCore(SqlNode node, int precedence)
    {
        switch (node)
        {
            case SelectNode select:
                if (select.From is TableNode t) aliases[t.Relation] = t.Alias ?? t.Name.Segments[^1];
                if (select.From is DerivedTableNode d) aliases[d.Relation] = d.Alias;
                Write("SELECT ");
                for (int i = 0; i < select.Projection.Length; i++)
                {
                    if (i > 0) Write(", ");
                    var item = select.Projection[i];
                    Visit(item.Expression, 0); Write(" AS " + Quote(new([item.Alias])));
                }
                if (select.From is not null) { Write(" FROM "); Visit(select.From, 0); }
                if (select.Where is not null) { Write(" WHERE "); Visit(select.Where, 0); }
                for (int i = 0; i < select.GroupBy.Length; i++)
                {
                    Write(i == 0 ? " GROUP BY " : ", ");
                    Visit(select.GroupBy[i], 0);
                }
                if (select.Having is not null) { Write(" HAVING "); Visit(select.Having, 0); }
                break;
            case DerivedTableNode derived:
                Write("("); Visit(derived.Query, 0); Write(") AS " + Quote(new([derived.Alias]))); break;
            case TableNode table: Write(Quote(table.Name)); break;
            case ColumnNode column: Write(Quote(new([aliases[column.Relation], column.Name.Segments[^1]]))); break;
            case LiteralNode { Value: TypedLiteral.IntegerValue n }: Write(n.Value.ToString(CultureInfo.InvariantCulture)); break;
            case LiteralNode { Value: TypedLiteral.BooleanValue b }: Write(b.Value ? "TRUE" : "FALSE"); break;
            case LiteralNode { Value: TypedLiteral.NullValue }: Write("NULL"); break;
            case ParameterNode p: Write(NextParameter(p.Slot, -1, p.Type, p.Constraint)); break;
            case FunctionNode { Function: FunctionId.Count, Arguments.IsEmpty: true }: Write("COUNT(*)"); break;
            case FunctionNode { Function: FunctionId.Max, Arguments: [var arg] }: Write("MAX("); Visit(arg, 0); Write(")"); break;
            case FunctionNode { Function: FunctionId.Coalesce, Arguments: [var first, var second] }:
                Write("COALESCE("); Visit(first, 0); Write(", "); Visit(second, 0); Write(")"); break;
            case TruthNode truth: Write(truth.Value == true ? "TRUE" : truth.Value == false ? "FALSE" : "NULL"); break;
            case NotNode not: Write("(NOT "); Visit(not.Expression, 0); Write(")"); break;
            case JunctionNode j: Write("("); Visit(j.Left, 0); Write(j.Operation == BooleanKind.And ? " AND " : " OR "); Visit(j.Right, 0); Write(")"); break;
            case CaseNode searched:
                Write("CASE"); foreach (var branch in searched.Branches) { Write(" WHEN "); Visit(branch.Test, 0); Write(" THEN "); Visit(branch.Result, 0); }
                if (searched.Else is not null) { Write(" ELSE "); Visit(searched.Else, 0); } Write(" END"); break;
            default: throw new InvalidOperationException("Unexpected comparison fixture operand " + node.Kind);
        }
    }
}
