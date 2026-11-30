using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Native AOT required.");
var table = Table.Define(Sql.Name("pages"));
var value = table.Column("v", SqlTypes.Int32);
var query = Sql.Select(value.As("v")).From(table).OrderBy(value.Asc());
var same = Sql.Param("one-slot", SqlTypes.Int32);
var projected = Sql.Select(Sql.Value(same).As("v")).From(table).OrderBy(value.Asc());
var ordinary = projected.Limit(same).Offset(Sql.Literal(0));
var percentage = ordinary.Percent();
if (ordinary.GetLimitPercent() || !percentage.GetLimitPercent() || !percentage.WithTies().GetLimitWithTies() ||
    percentage.SetLimitPercent(false).GetLimitPercent() || ordinary.GetLimitWithTies()) throw new Exception("Independent FETCH options.");
Reject("KORM-QUERY-002", () => query.WithTies());
Reject("KORM-QUERY-002", () => Sql.Select(value).LimitLiteral(1).WithTies());
Reject("KORM-QUERY-002", () => query.LimitLiteral(101).Percent());
if (RelationalValidator.ProvesAtMostOne(query.LimitLiteral(1).WithTies().Node) ||
    RelationalValidator.ProvesAtMostOne(query.LimitLiteral(1).Percent().Node) ||
    !RelationalValidator.ProvesAtMostOne(query.LimitLiteral(0).WithTies().Node)) throw new Exception("Scalar cardinality proof.");

var declaredOrder = value.NullsLast().WithField(value.As("ordered"));
if (declaredOrder.GetName() != "ordered" || declaredOrder.GetSortOrder() != SortDirection.Default || declaredOrder.GetNullOrdering() != NullOrder.Last ||
    declaredOrder.GetField() is not Field<int> || SortDirection.Default.ToSql() != "" || SortDirection.Descending.ToKeyword().Text != "desc")
    throw new Exception("Default direction and sort metadata.");
if (query.OrderBy().GetOrderBy().Length != 0 || query.AddOrderBy().GetOrderBy().Length != 1 ||
    query.OrderBy(value, value.Desc()).GetOrderBy() is not [{ Direction: SortDirection.Default }, { Direction: SortDirection.Descending }])
    throw new Exception("Mixed explicit and implicit directions.");
var directed = value.Order(SortDirection.Descending);
var sortOperand = Sql.Window().OrderBy(directed.Term.NullsLast()).GetOrderBy().Single();
if (!ReferenceEquals(directed.Field, value) || directed.Term.GetSortOrder() != SortDirection.Descending ||
    sortOperand.Field.Type != SqlTypes.Int32.Descriptor || sortOperand.Direction != SortDirection.Descending ||
    sortOperand.Nulls != NullOrder.Last || sortOperand.AsSort(SqlTypes.Int32).GetNullOrdering() != NullOrder.Last)
    throw new Exception("Sort operands preserve their type, direction and NULL ordering.");
Reject("KORM-TYPE-003", () => sortOperand.AsSort(SqlTypes.Int64));
var degree22 = OrderFields.OrderBy(query, value.Order(SortDirection.Descending), value, value.Order(SortDirection.Descending), value, value.Order(SortDirection.Descending), value, value.Order(SortDirection.Descending), value, value.Order(SortDirection.Descending), value, value.Order(SortDirection.Descending), value, value.Order(SortDirection.Descending), value, value.Order(SortDirection.Descending), value, value.Order(SortDirection.Descending), value, value.Order(SortDirection.Descending), value, value.Order(SortDirection.Descending), value);
if (degree22.GetOrderBy().Length != 22 || degree22.GetOrderBy()[0].Direction != SortDirection.Descending)
    throw new Exception("Fixed-degree typed order field closure.");
var prefixCursor = query.OrderBy(value, value.Desc()).AddSeekAfter(Sql.Literal(2));
Reject("KORM-QUERY-002", () => QueryValidator.Validate(prefixCursor.Node));
var completedCursor = prefixCursor.AddSeekBefore(new List<IField> { Sql.Literal(1) });
QueryValidator.Validate(completedCursor.Node);
if (completedCursor.Node is not SelectNode { Seek.Direction: SeekDirection.Before, Seek.Keys.Length: 2 })
    throw new Exception("Appending a cursor must preserve its prefix and update its direction.");
Reject("KORM-QUERY-002", () => completedCursor.AddSeekBefore(Sql.Literal(0)));
Reject("KORM-QUERY-002", () => query.OrderBy(2));
var preferences = new[] { 2, 4, 2, 1 };
var preferred = query.OrderBy(value.SortAsc(preferences).NullsLast());
var reversed = query.OrderBy(value.SortDesc(preferences).NullsLast());
preferences[0] = 99;
if (query.OrderBy(value.SortAsc()).GetOrderBy().Length != 0 || query.AddOrderBy(value.SortDesc()).GetOrderBy().Length != 1 ||
    Sql.Window().OrderBy(value.SortAsc()).Node.Order.Length != 0) throw new Exception("Empty preference must omit its order key.");
if (preferred.Node is not SelectNode { OrderBy: [{ Expression: CaseNode { CaseKind: CaseKind.Simple, Branches.Length: 3, Else: null } }] })
    throw new Exception("Preference ordering must evaluate its operand once per simple CASE.");
var old = Sql.Value(91, SqlTypes.Int32);
var previous = query.OrderBy(old.Asc()).Limit(old).Offset(old);
var pageModel = previous.WithOrderBy([value.SortDefault()]).WithLimit(null).WithOffset(Sql.Literal(2));
if (pageModel.GetLimit() is not null || pageModel.GetOffset()?.AsField(SqlTypes.Int32).Node is not LiteralNode ||
    pageModel.GetOrderBy() is not [{ Direction: SortDirection.Default, Nulls: NullOrder.Unspecified }] ||
    !ReferenceEquals(pageModel.Captured.SelectCaptured(QueryExpressions.CapturedSlots(old.Node)), ParameterValues.Empty))
    throw new Exception("Replacing order and pagination must remove unreachable bindings.");
var mixedPage = query.Limit(Sql.Literal(1), 2L).AddOrderBy([value.Desc()]);
if (mixedPage.GetOffset()!.Type != SqlTypes.Int32.Descriptor || mixedPage.GetLimit()!.Type != SqlTypes.Int64.Descriptor ||
    mixedPage.GetOrderBy().Length != 2 || query.GetOrderBy().Length != 1) throw new Exception("Mixed limit and offset operands.");
var clearedPage = query.LimitLiteral(1).Percent().WithTies().WithLimit(null);
if (clearedPage.GetLimitPercent() || clearedPage.GetLimitWithTies()) throw new Exception("Releasing the count releases its dependent flags.");
Reject("KORM-QUERY-002", () => query.LimitLiteral(1).WithTies().WithOrderBy([]));
Reject("KORM-QUERY-002", () => query.LimitLiteral(25).Percent().WithLimit(Sql.Value(50L, SqlTypes.Int64)));
Reject("KORM-QUERY-001", () => query.WithOffset(value));
Reject("KORM-QUERY-001", () => query.Limit(-1, 2));
foreach (string path in Directory.GetFiles(args[1], "*.json"))
{
    using var document = JsonDocument.Parse(File.ReadAllText(path));
    var domain = document.RootElement.GetProperty("ProfileDomain");
    string Get(string name) => domain.GetProperty(name).GetString()!;
    var profile = new SqlProfile(Enum.Parse<DatabaseFamily>(Get("Family")), Version.Parse(Get("MinimumVersion")),
        Version.Parse(Get("MaximumExclusive")), Enum.Parse<PlaceholderStyle>(Get("Placeholders")),
        domain.GetProperty("RequiredSettings").EnumerateObject().ToImmutableDictionary(v => v.Name, v => v.Value.ValueKind == JsonValueKind.Array ? v.Value[0].GetString()! : v.Value.GetString()!));
    var folder = Path.Combine(args[0], profile.Family.ToString());
    Directory.CreateDirectory(folder);
    if (profile.Family == DatabaseFamily.PostgreSql)
        Reject("KORM-DIALECT-001", () => Render(query.LimitLiteral(1).WithTies().ForUpdate().SkipLocked()));
    var writeChecked = query.Where(value.Gt(Sql.Literal(0))).WithCheckOption();
    Reject("KORM-DIALECT-001", () => Render(writeChecked));
    void View<T>(string name, Query<T> viewQuery)
    {
        var ddl = Sql.CreateView(name).As(viewQuery).ToCommand();
        var w = new Writer(profile);
        w.Visit(ddl.Node, 0);
        File.WriteAllText(Path.Combine(folder, name + ".sql"), w.ToString());
    }
    if (profile.Family == DatabaseFamily.Sqlite)
        Reject("KORM-DIALECT-004", () => View("check_view", writeChecked));
    else View("check_view", writeChecked);
    View("readonly_view", writeChecked.WithReadOnly());
    View("readonly_distinct", query.Distinct().WithReadOnly());
    var omitted = Render(query.OrderBy(value.SortDefault())).ToString();
    if (omitted.Contains(" ASC") || omitted.Contains(" DESC")) throw new Exception("Explicit default direction emitted a keyword.");
    Bound("preferred", preferred);
    Bound("reversed", reversed);
    void Bound(string name, Query<int> q)
    {
        var w = Render(q);
        File.WriteAllText(Path.Combine(folder, name + ".sql"), w.ToString());
        var visitor = new IntegerVisitor();
        foreach (var occurrence in w.Occurrences) q.Captured.Accept(occurrence, visitor);
        File.WriteAllText(Path.Combine(folder, name + ".args"), string.Join(",", visitor.Values));
    }
    Save("ordinal-page", query.OrderBy(1).LimitLiteral(34).Percent());
    Save("ordinal-compound", query.UnionAll(Sql.Select(Sql.Literal(8).As("v"))).OrderBy(1).LimitLiteral(3));
    Save("model-order", query.WithOrderBy([value.NullsLast().WithSortOrder(SortDirection.Descending)]).Limit(Sql.Literal(1), Sql.Literal(3)));
    Save("model-compound", query.UnionAll(Sql.Select(Sql.Literal(8).As("v"))).OrderBy(value.SortDefault()).Limit(Sql.Literal(0), Sql.Literal(2)));
    Save("ties", query.LimitLiteral(2).WithTies());
    Save("ties-offset", query.LimitLiteral(1).Offset(Sql.Literal(2)).WithTies());
    Save("zero", query.LimitLiteral(0).Offset(Sql.Literal(2)).WithTies());
    Save("percent", query.LimitLiteral(34).Percent());
    Save("offset-percent", query.LimitLiteral(34).Offset(Sql.Literal(3)).Percent());
    Save("ties-percent", query.LimitLiteral(17).Percent().WithTies());
    Save("all", query.LimitLiteral(100).Percent());
    Save("distinct", query.Distinct().LimitLiteral(34).Percent());
    Save("compound", query.UnionAll(Sql.Select(Sql.Literal(1).As("v"))).OrderBy(value.Asc()).LimitLiteral(10).Percent().WithTies());
    var binder = Render(percentage);
    if (!binder.Occurrences.Any(o => o.Slot == same.Id && o.Constraint == ParameterValueConstraint.None) ||
        !binder.Occurrences.Any(o => o.Slot == same.Id && o.Constraint == ParameterValueConstraint.PercentageInt32))
        throw new Exception("The same slot needs distinct per-use constraints.");
    var uses = binder.Occurrences.ToImmutableArray();
    foreach (var amount in new[] { 0, 100 }) ParameterValues.Empty.With(same, amount).ValidateBinding([], uses);
    foreach (var amount in new[] { -1, 101 }) Reject("KORM-BIND-005", () => ParameterValues.Empty.With(same, amount).ValidateBinding([], uses));
    var direct = Render(ordinary.UnionAll(ordinary).Limit(same));
    if (!direct.Occurrences.Any(o => o.Slot == same.Id && o.Constraint == ParameterValueConstraint.None) ||
        direct.Occurrences[^1].Constraint != ParameterValueConstraint.NonNegativeInt32) throw new Exception("Compound row count constraint.");
    var wide = Sql.Param("offset64", SqlTypes.Int64);
    var wideQuery = Render(query.UnionAll(query).Offset(wide));
    if (wideQuery.Occurrences[^1].Constraint != ParameterValueConstraint.NonNegativeInt64) throw new Exception("Int64 offset constraint.");
    Reject("KORM-BIND-005", () => ParameterValues.Empty.With(wide, -1L).ValidateBinding([], [.. wideQuery.Occurrences]));

    Writer Render<T>(Query<T> q)
    {
        QueryValidator.Validate(q.Node);
        var lowered = (QueryNode)ExpansionLowering.BeforeDialect(q.Node, profile, ExpansionCatalog.Describe(profile));
        QueryValidator.Validate(lowered);
        var w = new Writer(profile);
        w.Visit(lowered, 0);
        return w;
    }
    void Save<T>(string name, Query<T> q) => File.WriteAllText(Path.Combine(folder, name + ".sql"), Render(q).ToString());
}
Console.WriteLine("FETCH cardinality, slot identity, use-site rebinding and structural lowering passed.");

static void Reject(string code, Action action)
{
    try { action(); } catch (KordaOrmException ex) when (ex.Code == code) { return; }
    catch (ArgumentException ex) when (Equals(ex.Data["KordaCode"], code)) { return; }
    throw new Exception("Expected " + code);
}

// The production dispatcher supplies FETCH, compounds, windows, arithmetic and constrained
// markers. This fixture implements the base SELECT grammar needed to execute the resulting tree.
sealed class Writer(SqlProfile profile) : ISqlWriter
{
    private readonly StringBuilder sql = new();
    private readonly Dictionary<RelationId, string> aliases = [];
    internal List<ParameterOccurrence> Occurrences { get; } = [];
    public SqlProfile Profile => profile;
    public void Write(string part) => sql.Append(part);
    public string Quote(SqlName name)
    {
        string q = profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "\u0060" : "\"";
        return string.Join(".", name.Segments.Select(value => q + value.Replace(q, q + q) + q));
    }
    public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
    {
        Occurrences.Add(new(slot, index, Occurrences.Count, "p" + Occurrences.Count, type) { Constraint = constraint });
        return profile.Family == DatabaseFamily.PostgreSql ? "$" + Occurrences.Count.ToString(CultureInfo.InvariantCulture) : "?";
    }
    public void Visit(SqlNode node, int precedence)
    {
        if (!ExpansionSqlWriter.TryWrite(node, this, precedence, ExpansionCatalog.Describe(profile))) VisitCore(node, precedence);
    }
    public void VisitCore(SqlNode node, int precedence)
    {
        switch (node)
        {
            case SelectNode s:
                if (s.From is DerivedTableNode derived) aliases[derived.Relation] = derived.Alias;
                if (s.From is TableNode physical) aliases[physical.Relation] = physical.Alias ?? physical.Name.Segments[^1];
                Write(s.Distinct.Kind == SelectDistinctKind.All ? "SELECT " : "SELECT DISTINCT ");
                for (int i = 0; i < s.Projection.Length; i++)
                {
                    var field = s.Projection[i];
                    if (i > 0) Write(", ");
                    Visit(field.Expression, 0);
                    Write(" AS " + Quote(new([field.Alias])));
                }
                if (s.From is not null) { Write(" FROM "); Visit(s.From, 0); }
                if (s.Where is not null) { Write(" WHERE "); Visit(s.Where, 0); }
                if (!s.OrderBy.IsEmpty)
                {
                    Write(" ");
                    WindowSpecificationWriter.Write(new([], s.OrderBy, null), this);
                }
                QueryTailWriter.Write(s.Limit, s.Offset, false, this);
                break;
            case DerivedTableNode d: Write("("); Visit(d.Query, 0); Write(") AS " + Quote(new([d.Alias]))); break;
            case TableNode t: Write(Quote(t.Name)); break;
            case ColumnNode c: Write(Quote(new([aliases[c.Relation], c.Name.Segments[^1]]))); break;
            case AliasNode a: Visit(a.Expression, 0); break;
            case LiteralNode { Value: TypedLiteral.IntegerValue i }: Write(i.Value.ToString(CultureInfo.InvariantCulture)); break;
            case ParameterNode p: Write(NextParameter(p.Slot, -1, p.Type, p.Constraint)); break;
            case JunctionNode j: Write("("); Visit(j.Left, 0); Write(j.Operation == BooleanKind.And ? " AND " : " OR "); Visit(j.Right, 0); Write(")"); break;
            case CompareNode c:
                Write("("); Visit(c.Left, 0);
                Write(c.Comparison switch { ComparisonKind.Gt => " > ", ComparisonKind.Lt => " < ", ComparisonKind.Le => " <= ", _ => throw new Exception() });
                Visit(c.Right, 0); Write(")"); break;
            case CaseNode c:
                Write("CASE");
                if (c.Operand is not null) { Write(" "); Visit(c.Operand, 0); }
                foreach (var arm in c.Branches) { Write(" WHEN "); Visit(arm.Test, 0); Write(" THEN "); Visit(arm.Result, 0); }
                if (c.Else is not null) { Write(" ELSE "); Visit(c.Else, 0); }
                Write(" END"); break;
            case OverNode o: Visit(o.Function, 0); Write(" OVER ("); Visit(o.InlineWindow!, 0); Write(")"); break;
            case FunctionNode f when f.Function is FunctionId.RowNumber or FunctionId.Rank:
                Write(f.Function == FunctionId.RowNumber ? "ROW_NUMBER()" : "RANK()"); break;
            default: throw new InvalidOperationException("Unexpected FETCH fixture node " + node.Kind);
        }
    }
    public override string ToString() => sql.ToString();
}

sealed class IntegerVisitor : IParameterValueVisitor
{
    internal List<int> Values { get; } = [];
    public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) =>
        Values.Add(value is int number ? number : throw new Exception("Expected a fixture integer."));
}
