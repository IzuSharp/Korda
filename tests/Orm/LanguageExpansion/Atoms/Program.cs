using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Run this fixture as a Native AOT executable.");
var directory = args.Single();
ValueCarrierCases.Verify(directory);
ParameterModeCases.Verify();
ComparisonCases.Verify(directory);
MetadataCases.Verify(directory);
ColumnTypeCases.Verify(directory);
LogicalTypeCases.Verify();
DialectTypeCases.Verify(directory);
IdentifierCases.Verify(directory);
GenerationCases.Verify(directory);
DeclarationProfiles.Verify(directory);
ProfileCases.Write(directory);
Field<string> S(string s) => Sql.Literal(s, SqlTypes.Text);
Field<int> I(int n) => Sql.Literal(n, SqlTypes.Int32);
var author = Table.Define(new(["order"]));
var age = author.Column("age", SqlTypes.Int32);
var def = Sql.DefaultValue(age);
var update = Sql.Update(author).Set(age, def).AllRows();
DmlValidator.Validate(update.Node, [], "Update");
Fail("KORM-QUERY-001", () => QueryValidator.Validate(Sql.Select(def.As("illegal")).Node));
Fail("KORM-QUERY-001", () => DmlValidator.Validate(Sql.Update(author).Set(age, Sql.One()).Where(age.Eq(def)).Node, [], "Update"));
Fail("KORM-QUERY-001", () => DmlValidator.Validate(Sql.Update(author).Set(age, Sql.Coalesce(def, age)).AllRows().Node, [], "Update"));
var q = Sql.Select(age.As("v")).From(author);
QueryValidator.Validate(Sql.Select(Sql.Field(Sql.Unique(q)).As("unique")).Node);
Check(Sql.Unique(q).Node is NotNode { Expression: ExistsNode }, "Null-excluding grouped uniqueness");
Check(Sql.NoCondition().Or(Sql.False()).Node is TruthNode { Value: false }, "NoCondition is neutral in OR");
Check(q.Where(Sql.NoCondition()).Node is SelectNode { Where: null }, "NoCondition omits optional SELECT predicate");
Fail("KORM-QUERY-003", () => DmlValidator.Validate(Sql.Update(author).Set(age, def).Where(Sql.NoCondition()).Node, [], "Update"));
Check(Sql.Field(Sql.NoCondition()).Node is LiteralNode { Value: TypedLiteral.NullValue }, "NoCondition as field is NULL");
Check(age.Lt(q).Node is CompareNode { Right: ScalarSubqueryNode sq } && sq.ResultType == SqlTypes.NullableInt32.Descriptor,
    "Scalar comparisons preserve nullable result carrier for empty SELECT");
string[] names = ["schema", "order"];
var name = Sql.Name(names); names[1] = "changed";
Check(name.Segments[1] == "order", "Names snapshot the segment sequence");
Check(Sql.DefaultValue<int>().Node is DefaultNode && Sql.CastNull<int>().TypeDescriptor == SqlTypes.NullableInt32.Descriptor,
    "Inferred defaults and cast-NULL keep their distinct SQL nodes");
Check(Sql.Value<int>(3).Node is ParameterNode && Sql.Literal<int>(3).Node is LiteralNode
    && Sql.Literal('x').TypeDescriptor == SqlTypes.Text.Descriptor, "Closed typed capture differs from structural inline data");
var same = Sql.Param("pattern", SqlTypes.Text);
var repeated = Sql.Value(same);
Check(repeated.Like(repeated).Node is PredicateNode { Arguments: [ParameterNode a, ParameterNode b] } && a.Slot == b.Slot, "Repeated bind identity");
Fail("KORM-QUERY-002", () => S("s").Like("s").Escape('\0'));
Check(Sql.Escape("%!_", '!') == "!%!!!_", "Wildcard escape order");
var n = Sql.Literal<int?>(null, SqlTypes.NullableInt32);
var boolean = Sql.Field(Sql.Unknown());
var comparisons = Sql.Row(I(3), I(4)).BetweenSymmetric(Sql.Row(I(5), I(6)), Sql.Row(I(1), I(2)));
var emptyList = Sql.Row(I(1), I(2)).NotIn(Array.Empty<RowExpression<int,int>>());
Check(emptyList.Node is TruthNode { Value: true }, "Empty NOT IN");
var items = new[] { Sql.Row(I(1), I(2)), Sql.Row(I(3), I(4)) };
var rows = Sql.Row(I(3), I(4)).In(items);
items[1] = Sql.Row(I(7), I(9));
Check(rows.Node is PredicateNode { Arguments.Length: 3 }, "Membership snapshots structural arrays");
var quantified = I(4).Eq(Sql.Any(SqlTypes.Int32, 3, 4));
Check(quantified.Node is QuantifiedComparisonNode { Degree: 1, Source: ComparisonSource.Array, Right: ParameterNode }, "Array is one bound slot");
Fail("KORM-TYPE-003", () => Sql.Coerce(n, SqlTypes.Int32));
Check(Sql.Coerce(I(2), SqlTypes.NullableInt32).Node is NullabilityNode, "Coerce has no SQL CAST");
var typed = Sql.TryCast(S("junk"), SqlTypes.NullableInt32);
Check(typed.TypeDescriptor == SqlTypes.NullableInt32.Descriptor, "TRY_CAST preserves nullable type");
var blank = Table.Define(Sql.Name("blank"));
var columnA = blank.Column("a", SqlTypes.NullableInt32);
var columnB = blank.Column("b", SqlTypes.NullableInt32);
var star = blank.Asterisk(columnA, columnB);
var present = Sql.Count(star);
var distinctStar = Sql.CountLargeDistinct(star);
QueryValidator.Validate(Sql.Select(present.As("n")).From(blank).Node);
Fail("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(present.As("n")).Node));
Fail("KORM-QUERY-002", () => Sql.CountDistinct(Sql.Asterisk()));
Fail("KORM-QUERY-002", () => Sql.Count(star.Except(columnB)));
var pending = Sql.Choose(I(2));
var arms = pending.When(I(1), I(10)).When(I(2), I(20));
Check(arms.Node.Branches.Length == 2 && pending.When(I(3), I(30)).Node.Branches.Length == 1,
    "Deferred CASE scopes keep independent immutable branches");
var mapped = pending.MapFields(new[] { new KeyValuePair<Field<int>,Field<int>>(I(2), I(42)) }).Else(I(0));
Check(Sql.Case().When(Sql.Unknown(), Sql.Select(I(1).As("n"))).Node.ResultType == SqlTypes.NullableInt32.Descriptor,
    "Deferred scalar subquery CASE infers nullable carrier");
Fail("KORM-QUERY-002", () => pending.MapFields(Array.Empty<KeyValuePair<Field<int>,Field<int>>>()));
Check(Sql.GetDataType<int?>().Descriptor == SqlTypes.NullableInt32.Descriptor, "Closed SQL descriptor lookup");
var cteQuery = Sql.Select(I(2).As("original"), S("text").As("caption"));
var cteName = Sql.Name("group");
var cte = cteName.Fields("renamed", "order").AsMaterialized(cteQuery);
var cteRef = cte.As("rows");
var projectedCte = Sql.Select(cteRef.Column("order", SqlTypes.Text)).From(cteRef).With(cte);
QueryValidator.Validate(projectedCte.Node);
Check(cte.Node.Materialization == CteMaterialization.Materialized && cte.Node.Columns.Columns[0].Alias == "renamed"
    && !(ReferenceEquals(cteQuery.Projection.Shape, cte.Node.Columns)), "Fixed CTE declarations retain aliases and type");
var mutableNames = new[] { "a", "b" };
var variableCte = cteName.Fields(mutableNames);
mutableNames[0] = "changed";
Check(variableCte.As(cteQuery).Node.Columns.Columns[0].Alias == "a", "Erased CTE declarations snapshot names");
Fail("KORM-QUERY-002", () => variableCte.As(Sql.Select(I(2))));
Fail("KORM-SCOPE-002", () => cteName.Fields("a", "a"));
var qualifiedName = Sql.Name("a").Append(Sql.Name("b", "c"));
Check(qualifiedName.PartsCount() == 3 && qualifiedName.QualifierQualified() && qualifiedName.Qualifier()!.Last() == "b",
    "Identifier qualification remains segment based");
Check(Sql.Condition(ConditionOperator.Or, Sql.False(), Sql.Unknown()).Node is TruthNode { Value: null },
    "Structural Boolean connective uses SQL UNKNOWN");
Check(Sql.Cast<long>(I(2)).TypeDescriptor == SqlTypes.Int64.Descriptor, "Type-directed cast uses closed type metadata");
Fail("KORM-TYPE-003", () => Sql.Coerce<int>(n));
Check(S("yes").IsTrue().Node is PredicateNode { Arguments.Length: 17 } && I(5).IsFalse().Node is CompareNode,
    "String affirmative membership and numeric truth use separate SQL operations");
var snapshot = cteQuery.Projection;
Check(snapshot.Field("original", SqlTypes.Int32).Type == SqlTypes.Int32 && snapshot.IndexOf(Sql.Name("caption")) == 1,
    "Projection aliases resolve to typed fields");
Check(ProjectionMetadata.Fields(snapshot, 1, 0, 1).Length == 3 && snapshot.FieldStream().Count() == 2 && snapshot.FieldsRow().Node.Items.Length == 2,
    "Projection metadata preserves order and repeated ordinals");
Fail("KORM-MAP-002", () => snapshot.Field("missing"));
Fail("KORM-TYPE-003", () => snapshot.Field("caption", SqlTypes.Int32));
var precise = SqlTypes.Decimal.Precision(6, 2);
Check(precise.IsNumeric() && precise.IsDecimal() && precise.Scale() == 2 && precise.Precision() == 6 &&
    SqlTypes.Decimal.PrecisionDefined() == false && SqlTypes.Text.Length(8).Length() == 8, "Immutable type facets");
Fail("KORM-TYPE-004", () => SqlTypes.Int32.Length(2));
SqlNode[] ordinary =
[
    S("Ada").Like(S("A%")).Node,
    S("A%_!da").Contains(S("%_!")).Node,
    S("OpenAI").StartsWithIgnoreCase(S("OPEN")).Node,
    S("100%").Like(S("100!%")).Escape('!').Node,
    Sql.False().Xor(Sql.Unknown()).Node,
    I(2).BetweenSymmetric( I(3)).And(I(1)).Node,
    rows.Node, comparisons.Node, Sql.Field(n, n, n).Node,
    Sql.Choose(I(1), I(7), I(9)).Node, Sql.Choose(I(7), I(1)).Node,
    Sql.Iif(Sql.Unknown(), I(1), I(2)).Node,
    Sql.Decode(n, n, I(7), I(8)).Node,
    Sql.Greatest(I(2), I(1)).Node, Sql.Least(I(2), I(-1)).Node,
    Sql.Row(I(1), I(4)).Overlaps(Sql.Row(I(4), I(9))).Node,
    Sql.Condition(boolean).Node
];
foreach (var family in Enum.GetValues<DatabaseFamily>())
{
    var w = new FixtureWriter(family);
    var expressions = ordinary.Select(w.Render).ToList();
    var collation = family switch
    {
        DatabaseFamily.PostgreSql => "C", DatabaseFamily.Sqlite => "BINARY",
        _ => "utf8mb4_bin"
    };
    File.WriteAllLines(Path.Combine(directory, family.ToString() + ".case.sql"),
        new[] { w.Render(arms.Else(I(0)).Node), w.Render(mapped.Node), w.Render(S("A").Collate(Sql.Collation(collation)).Node),
                w.Render(Sql.Decode(n, I(9), (Sql.Literal<int?>(2, SqlTypes.NullableInt32), I(20)), (n, I(42))).Node),
                w.Render(S("ENABLED").IsTrue().Node), w.Render(S("not-a-truth-value").IsFalse().Node) });
    if (family == DatabaseFamily.PostgreSql)
    {
        File.WriteAllLines(Path.Combine(directory, "stars.sql"),
            new[] { Sql.CountLarge(Sql.Asterisk()), present, distinctStar }.Select(f => w.Render(f.Node)));
        expressions.Add(w.Render(typed.Node));
        expressions.Add(w.Render(Sql.TryCast(S("2147483648"), SqlTypes.NullableInt32).Node));
        expressions.Add(w.Render(Sql.TryCast(S("-42"), SqlTypes.NullableInt32).Node));
        expressions.Add(w.Render(S("Ada").LikeRegex(S("^Ad")).Node));
        expressions.Add(w.Render(S("Ada").SimilarTo(S("(Ad)%")).Node));
        expressions.Add(w.Render(Sql.Literal(new byte[] { 65, 66 }, SqlTypes.Binary)
            .BinaryLike(Sql.Literal(new byte[] { 65, 37 }, SqlTypes.Binary)).Node));
    }
    else
        Fail("KORM-DIALECT-001", () => w.Render(typed.Node));
    if (family == DatabaseFamily.Sqlite)
    {
        Fail("KORM-DIALECT-001", () => w.Render(S("a").LikeRegex(S("a")).Node));
        Fail("KORM-DIALECT-001", () => w.Render(def.Node));
        Fail("KORM-DIALECT-001", () => w.Render(quantified.Node));
    }
    else Check(w.Render(def.Node) == "DEFAULT", "Contextual default emission");
    File.WriteAllLines(Path.Combine(directory, family.ToString() + ".sql"), expressions);
}
Console.WriteLine("Native typed atom, scope, conversion, capture and profile checks passed.");

static void Check(bool value, string detail) { if (!value) throw new Exception(detail); }
static void Fail(string code, Action action)
{
    try { action(); } catch (KordaOrmException e) when (e.Code == code) { return; }
    catch (ArgumentException e) when (Equals(e.Data["KordaCode"], code)) { return; }
    throw new Exception($"Expected {code}.");
}

internal sealed class FixtureWriter(DatabaseFamily family, IDialectRules? rules = null) : ISqlWriter
{
    private readonly StringBuilder result = new();
    private readonly DialectCapabilitySet capabilities = ExpansionCatalog.Describe(ExpansionFixtureProfiles.For(family));
    private readonly Dictionary<RelationId, string> names = [];
    public SqlProfile Profile { get; } = new(family, family switch
    {
        DatabaseFamily.MySql => new(8,4), DatabaseFamily.MariaDb => new(11,8),
        DatabaseFamily.Sqlite => new(3,45), _ => new(18,0)
    }, family switch { DatabaseFamily.MySql => new(8,5), DatabaseFamily.MariaDb => new(11,9),
        DatabaseFamily.Sqlite => new(4,0), _ => new(19,0) }, PlaceholderStyle.Numbered, ImmutableDictionary<string,string>.Empty) { Rules = rules };
    public string Render(SqlNode n) { result.Clear(); Visit(n, 0); return result.ToString(); }
    public void Write(string text) => result.Append(text);
    public string Quote(SqlName name)
    {
        string quote = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "`" : "\"";
        return string.Join(".", name.Segments.Select(s => quote + s.Replace(quote, quote + quote) + quote));
    }
    public string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint) =>
        throw new Exception("Execution fixtures use structural literals.");
    public void VisitCore(SqlNode node, int precedence) => Visit(node, precedence);
    public void Visit(SqlNode node, int precedence)
    {
        if (node is DdlCommandNode && DdlStatementRenderer.TryWrite(node, this)) return;
        if (node is NestedRowNode row) { MultisetAggregateWriter.WriteRow(row, this); return; }
        if (AtomSqlWriter.TryWrite(node, this) || AggregateSqlWriter.TryWrite(node, this, capabilities)) return;
        if (node is FunctionNode { Function: FunctionId.Replace } replace && ScalarFunctionWriter.TryWrite(replace, this)) return;
        switch (node)
        {
            case NullTestNode n: Write("("); Visit(n.Expression, 0); Write(n.Negated ? " IS NOT NULL)" : " IS NULL)"); break;
            case FunctionNode { Function: FunctionId.Count, Arguments.Length: 0 }: Write("count(*)"); break;
            case SelectNode q:
                if (q.From is DerivedTableNode derived) names[derived.Relation] = derived.Alias;
                if (q.From is TableNode table) names[table.Relation] = table.Alias ?? table.Name.Segments[^1];
                Write("SELECT ");
                for (int i = 0; i < q.Projection.Length; i++)
                {
                    if (i != 0) Write(", ");
                    Visit(q.Projection[i].Expression, 0); Write(" AS " + Quote(Sql.Name(q.Projection[i].Alias)));
                }
                if (q.From is not null) { Write(" FROM "); Visit(q.From, 0); }
                if (q.Where is not null) { Write(" WHERE "); Visit(q.Where, 0); }
                break;
            case TableNode t: Write(Quote(t.Name)); break;
            case ColumnNode c: Write(Quote(Sql.Name(names[c.Relation], c.Name.Segments[^1]))); break;
            case DerivedTableNode d: Write("("); Visit(d.Query, 0); Write(") AS " + Quote(Sql.Name(d.Alias))); break;
            case ScalarSubqueryNode q: SubqueryWriter.Scalar(q, this); break;
            case ExistsNode e: SubqueryWriter.Exists(e, this); break;
            case FunctionNode { Function: FunctionId.Min or FunctionId.Max } fn:
                Write(fn.Function == FunctionId.Min ? "MIN(" : "MAX("); Visit(fn.Arguments[0], 0); Write(")"); break;
            case CompareNode { Comparison: ComparisonKind.Eq } c:
                Write("("); Visit(c.Left, 0); Write(" = "); Visit(c.Right, 0); Write(")"); break;
            case LiteralNode { Value: TypedLiteral.IntegerValue i }: Write(i.Value.ToString(CultureInfo.InvariantCulture)); break;
            case LiteralNode { Value: TypedLiteral.TextValue t }: Write("'" + t.Value.Replace("'", "''") + "'"); break;
            case LiteralNode { Value: TypedLiteral.BytesValue bytes }:
                var hex = Convert.ToHexString(bytes.Value.AsSpan());
                Write(family == DatabaseFamily.PostgreSql ? "decode('" + hex + "', 'hex')" : "X'" + hex + "'"); break;
            case LiteralNode { Value: TypedLiteral.NullValue }: Write("NULL"); break;
            case RowValueNode r:
                Write("(");
                for (int i = 0; i < r.Items.Length; i++) { if (i != 0) Write(", "); Visit(r.Items[i], 0); }
                Write(")"); break;
            case BetweenNode b:
                Write("("); Visit(b.Value, 0); Write(" BETWEEN "); Visit(b.Lower, 0); Write(" AND "); Visit(b.Upper, 0); Write(")"); break;
            case CompareNode { Comparison: ComparisonKind.IsNotDistinctFrom } c:
                Write("("); Visit(c.Left, 0); Write(family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? " <=> " : " IS NOT DISTINCT FROM ");
                Visit(c.Right, 0); Write(")"); break;
            default: throw new Exception($"Unexpected test leaf {node.Kind}");
        }
    }
}
