using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Native AOT required.");
var first = Sql.Literal(1).As("v");
var one = Sql.Select(first);
var two = Sql.Select(Sql.Literal(2).As("v"));
var duplicate = one.UnionAll(one);
var cte = Sql.Cte("source", two);
var source = cte.As("src");
var secondReference = cte.As("other");
if (source.Id == secondReference.Id || ((CteReferenceNode)source.Node).Cte != ((CteReferenceNode)secondReference.Node).Cte)
    throw new InvalidOperationException("Two aliases must introduce separate relations over the same CTE.");
var builds = 0;
var recursive = Sql.RecursiveCte<int>("recursive_values", one.Projection.Shape, self =>
{
    ++builds;
    return one.UnionAll(Sql.Select(self.Column("v", SqlTypes.Int32)).From(self).Where(Sql.False()));
});
var recursiveRef = recursive.As("read_back");
var recursiveQuery = Sql.Select(recursiveRef.Column("v", SqlTypes.Int32)).From(recursiveRef).With(recursive);
Reject("KORM-SCOPE-001", () => Sql.RecursiveCte<int>("wrong_scope", one.Projection.Shape, self =>
    Sql.Select(self.Column("v", SqlTypes.Int32)).From(self).UnionAll(one)));
var from = Sql.Select(source.Column("v", SqlTypes.Int32)).From(source);
var named = Sql.WithRecursive("first", "renamed", "other")
    .As(Sql.Select(Sql.Literal(4).As("before"), Sql.Literal(8).As("after")));
var front = named.Definition.As("f");
var aliases = new[] { "value" };
var next = named.With("second", aliases)
    .As(Sql.Select(front.Column("other", SqlTypes.Int32)).From(front));
aliases[0] = "modified";
var end = next.Definition.As("s");
var staged = next.SelectDistinct(end.Column("value", SqlTypes.Int32)).From(end);
var ordered = (SelectNode)staged.Node;
if (ordered.Ctes.Length != 2 || !ordered.Ctes[0].ExplicitRecursiveKeyword || ordered.Ctes[0].Recursive ||
    named.Definition.Node.ExplicitRecursiveKeyword || ordered.Ctes[1].Columns.Columns[0].Alias != "value")
    throw new InvalidOperationException("The recursive header, definition identity or frozen names changed.");
Reject("KORM-SCOPE-002", () => named.With(named.Definition));
Reject("KORM-QUERY-002", () => Sql.With("bad", new[] { "a", "b" }).As(one));
Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.WithRecursive(next.Definition, named.Definition).SelectOne().Node));
var visits = new List<int>();
var callback = Sql.With("one-based", (field, ordinal) => { visits.Add(ordinal); return "c" + (ordinal + 1); })
    .As(Sql.Select(Sql.Literal(3), Sql.Literal(5)));
var callbackRef = callback.Definition.As("r");
var byCallback = callback.Select(callbackRef.Column("c2", SqlTypes.Int32)).From(callbackRef);
var declared = named.Definition.GetDerivedColumnList();
if (declared.GetTableName().Last() != "first" ||
    !declared.GetColumnNames().Select(name => name.Last()).SequenceEqual(["renamed", "other"]) ||
    !named.Definition.GetQuery().Select!.Projection.Shape.Columns.Select(column => column.Alias).SequenceEqual(["before", "after"]) ||
    named.Definition.GetQuery().Returning is not null || !cte.GetDerivedColumnList().GetColumnNames().IsEmpty ||
    cte.Materialize(CteMaterialization.Materialized).GetMaterialized() != CteMaterialization.Materialized)
    throw new InvalidOperationException("CTE model accessors lost the distinction between original and declared columns.");
if (!next.GetRecursive() || next.WithRecursive(false).GetRecursive() ||
    ((SelectNode)next.WithRecursive(false).SelectZero().Node).Ctes[0].ExplicitRecursiveKeyword ||
    !next.GetCommonTableExpressions().SequenceEqual(new Cte[] { named.Definition, next.Definition }))
    throw new InvalidOperationException("Replaying the WITH model changed its list, order or keyword.");
var dmlTarget = Table.Define(Sql.Name("dst"));
var col = dmlTarget.Column("id", SqlTypes.Int32);
var changed = Sql.Cte("changed", next.DeleteFrom(dmlTarget).AllRows().Returning(Sql.Project<int>(col)));
Reject("KORM-DIALECT-001", () => changed.Materialize(CteMaterialization.Materialized));
Reject("KORM-QUERY-004", () => cte.Materialize((CteMaterialization)99));
if (changed.Materialize(CteMaterialization.Default).GetQuery().Returning is null)
    throw new InvalidOperationException("The default CTE policy must preserve the returning command.");
if (changed.GetQuery().Returning?.Projection.Shape.Columns[0].Alias != "id" || changed.GetQuery().Select is not null)
    throw new InvalidOperationException("The CTE accessor lost its returning statement or shape.");
if (((UpdateNode)next.Update(dmlTarget).Node).Ctes.Length != 2 ||
    ((DeleteNode)next.DeleteFrom(dmlTarget).Node).Ctes.Length != 2 ||
    ((InsertNode)next.InsertInto(dmlTarget, col).Values(3).Node).Ctes.Length != 2 ||
    next.MergeInto(dmlTarget).Using(end).On(col.Eq(end.Column("value", SqlTypes.Int32))).Merge.Ctes.Length != 2)
    throw new InvalidOperationException("A mutation lost its leading common table expressions.");
foreach (var family in Enum.GetValues<DatabaseFamily>())
{
    var path = Path.Combine(args[0], family.ToString());
    Directory.CreateDirectory(path);
    SelectCases.Execute(family, path);
    SelectRangeCases.Run(family, path);
    void Save<T>(string name, Query<T> query)
    {
        QueryValidator.Validate(query.Node);
        var w = new FixtureWriter(family);
        w.Visit(query.Node, 0);
        File.WriteAllText(Path.Combine(path, name + ".sql"), w.ToString());
    }
    Save("ordered-named-ctes", staged);
    Save("recursive-definition", recursiveQuery);
    Save("named-by-callback", byCallback);
    var witness = Sql.Value(123456, SqlTypes.Int32).As("v");
    var output = Sql.Project<int>(witness);
    var profile = new FixtureWriter(family).Profile;
    var fromDeclared = next.SelectFrom(profile, "(SELECT {0} AS v)", "declared", output, SqlTemplatePart.From(Sql.Literal(23)));
    var projected = ((SelectNode)fromDeclared.Node).Projection[0].Expression;
    if (projected is not ColumnNode { Name.Segments: ["v"] } || fromDeclared.Projection.Shape != output.Shape)
        throw new InvalidOperationException("The declared output must become a column of the local relation.");
    var witnessSlot = ((ParameterNode)((AliasNode)witness.Node).Expression).Slot;
    Reject("KORM-BIND-001", () => fromDeclared.Captured.ValidateBinding([], [new(witnessSlot, -1, 0, "v", SqlTypes.Int32.Descriptor)]));
    Save("cte-fragment-source", fromDeclared);
    var byName = Sql.With("declared_source", "v").As(Sql.Select(Sql.Literal(31)));
    Save("cte-named-source", byName.SelectFrom(Sql.Name("declared_source"), output));
    var qualified = (SelectNode)next.SelectFrom(Sql.Name("sales", "books"), output).Node;
    if (qualified.From is not TableNode { Name.Segments: ["sales", "books"] })
        throw new InvalidOperationException("A qualified table name was changed.");
    Save("cte-star", next.SelectFrom(end, end.Column("value", SqlTypes.Int32)));
    var mixed = next.Select(new ISelectFieldOrAsterisk[] { end.Asterisk(end.Column("value", SqlTypes.Int32)), Sql.Literal(3) }).From(end);
    if (mixed.Projection.Shape.Columns.Length != 2) throw new InvalidOperationException("The mixed select list lost a projected field.");
    var written = File.ReadAllText(Path.Combine(path, "ordered-named-ctes.sql"));
    if (!written.StartsWith("WITH RECURSIVE ", StringComparison.Ordinal))
        throw new InvalidOperationException("The explicit WITH RECURSIVE keyword was lost.");
    Save("intersect-left", one.UnionAll(two).IntersectDistinct(two));
    Save("except-right", one.ExceptDistinct(one.UnionDistinct(two)));
    Save("local-limit", one.LimitLiteral(0).UnionAll(two));
    Save("root-order", one.UnionAll(two).OrderBy(new SortField(first, SortDirection.Descending, NullOrder.Last)).LimitLiteral(1));
    Save("cte", from.UnionAll(one).With(cte).OrderBy(new SortField(first, SortDirection.Ascending, NullOrder.Unspecified)));
    if (family == DatabaseFamily.Sqlite)
    {
        Reject("KORM-DIALECT-001", () => new FixtureWriter(family).Visit(duplicate.ExceptAll(one).Node, 0));
        Reject("KORM-DIALECT-001", () => new FixtureWriter(family).Visit(duplicate.IntersectAll(one).Node, 0));
    }
    else
    {
        Save("except-all", duplicate.ExceptAll(one));
        Save("intersect-all", duplicate.IntersectAll(duplicate));
    }
    var hint = cte.Materialize(CteMaterialization.Materialized);
    var hinted = from.UnionAll(one).With(hint).OrderBy(new SortField(first, SortDirection.Ascending, NullOrder.Unspecified));
    var inlined = hint.Materialize(CteMaterialization.NotMaterialized);
    var reset = inlined.Materialize(CteMaterialization.Default);
    if (cte.GetMaterialized() != CteMaterialization.Default || hint.GetMaterialized() != CteMaterialization.Materialized ||
        inlined.GetMaterialized() != CteMaterialization.NotMaterialized || reset.GetMaterialized() != CteMaterialization.Default)
        throw new InvalidOperationException("Replacing the policy changed a previous CTE.");
    Save("materialization-cleared", from.With(reset));
    if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
    {
        Reject("KORM-DIALECT-001", () => new FixtureWriter(family).Visit(hinted.Node, 0));
        Reject("KORM-DIALECT-001", () => new FixtureWriter(family).Visit(from.With(inlined).Node, 0));
    }
    else
    {
        Save("materialized", hinted);
        Save("not-materialized", from.With(inlined));
    }
}
if (builds != 1)
    throw new InvalidOperationException("Aliasing or rendering the recursive CTE evaluated its builder again.");
if (!visits.SequenceEqual([0, 1]))
    throw new InvalidOperationException("The column callback must run exactly once per field before rendering.");
var cteInput = Sql.Value(17, SqlTypes.Int32);
var queryInput = Sql.Value(19, SqlTypes.Int32);
var parameterized = Sql.With("captured", "value").As(Sql.Select(cteInput)).Select(queryInput);
var replacement = Sql.With(Sql.Cte("old", Sql.Select(cteInput))).WithCommonTableExpressions([Sql.Cte("kept", Sql.Select(queryInput))]);
var newOwner = replacement.SelectOne();
ParameterOccurrence Occurrence(Field<int> field) => new(((ParameterNode)field.Node).Slot, -1, 0, "value", field.TypeDescriptor);
newOwner.Captured.ValidateBinding([], [Occurrence(queryInput)]);
Reject("KORM-BIND-001", () => newOwner.Captured.ValidateBinding([], [Occurrence(cteInput)]));
if (replacement.GetCommonTableExpressions()[0].GetDerivedColumnList().GetTableName().Last() != "kept")
    throw new InvalidOperationException("Replacing the definition list retained captures owned only by a removed CTE.");
var captureWriter = new FixtureWriter(DatabaseFamily.Sqlite);
captureWriter.Visit(parameterized.Node, 0);
if (!captureWriter.Slots.SequenceEqual(new[] { ((ParameterNode)cteInput.Node).Slot, ((ParameterNode)queryInput.Node).Slot }))
    throw new InvalidOperationException("CTE and terminal SELECT parameter occurrences were reordered.");
File.WriteAllText(Path.Combine(args[0], "cte-parameters.sql"), captureWriter.ToString());
var a = Sql.Value(2, SqlTypes.Int32);
var b = Sql.Value(1, SqlTypes.Int32);
var bound = Sql.Select(a.As("v")).UnionAll(Sql.Select(b.As("v"))).Limit(2).Offset(0);
var w = new FixtureWriter(DatabaseFamily.Sqlite);
w.Visit(bound.Node, 0);
var set = (SetNode)bound.Node;
var expected = new[] { a.Node, b.Node, set.Limit!, set.Offset! }.Cast<ParameterNode>().Select(p => p.Slot);
if (!w.Slots.SequenceEqual(expected)) throw new InvalidOperationException("Compound query lost final occurrence order.");
File.WriteAllText(Path.Combine(args[0], "bound.sql"), w.ToString());
Console.WriteLine("Set scopes, operand grouping, physical occurrences and profile gates passed.");

static void Reject(string code, Action action)
{
    try { action(); } catch (KordaOrmException e) when (e.Code == code) { return; }
    catch (ArgumentException e) when (Equals(e.Data["KordaCode"], code)) { return; }
    throw new InvalidOperationException("Expected " + code);
}

internal sealed class FixtureWriter(DatabaseFamily family) : ISqlWriter
{
    private readonly StringBuilder buffer = new();
    private readonly Dictionary<CteId, string> ctes = [];
    internal List<SlotId> Slots { get; } = [];
    public SqlProfile Profile { get; } = ExpansionFixtureProfiles.For(family);
    public void Write(string sql) => buffer.Append(sql);
    public void Visit(SqlNode node, int precedence)
    {
        if (SelectComparisonWriter.TryWrite(node, this)) return;
        if (node is ScalarSubqueryNode scalar) { SubqueryWriter.Scalar(scalar, this); return; }
        if (node is SqlFragmentNode fragmentValue) { SqlFragmentWriter.Write(fragmentValue, this); return; }
        if (node is QueryNode { SelectOption: not null } or SelectNode { Hint: not null, Ctes.IsEmpty: true })
        {
            if (!ExpansionSqlWriter.TryWrite(node, this, precedence, ExpansionCatalog.Describe(Profile))) throw new InvalidOperationException("Missing SELECT modifier support.");
            return;
        }
        switch (node)
        {
            case SetNode set:
                foreach (var cte in set.Ctes) ctes[cte.Id] = cte.Name;
                CompoundQueryWriter.Write(set, this);
                break;
            case SelectNode { Ctes.IsEmpty: false } s:
                foreach (var cte in s.Ctes) ctes[cte.Id] = cte.Name;
                CteClauseWriter.WriteSelect(s, this, precedence);
                break;
            case SelectNode s:
                Write(s.Distinct.Kind == SelectDistinctKind.All ? "SELECT " : "SELECT DISTINCT ");
                for (var i = 0; i < s.Projection.Length; ++i)
                {
                    if (i > 0) Write(", ");
                    Visit(s.Projection[i].Expression, 0);
                    Write(" AS " + Name(s.Projection[i].Alias));
                }
                if (s.From is not null) { Write(" FROM "); Visit(s.From, 0); }
                foreach (var join in s.Joins)
                {
                    if (join.JoinKind != JoinKind.Cross) throw new InvalidOperationException("Unexpected join in fixture.");
                    Write(" CROSS JOIN "); Visit(join.Right, 0);
                }
                if (s.Where is not null) { Write(" WHERE "); Visit(s.Where, 0); }
                if (s.Having is not null) { Write(" HAVING "); Visit(s.Having, 0); }
                if (s.Limit is not null) { Write(" LIMIT "); Visit(s.Limit, 0); }
                break;
            case SelectNullTestNode test: SelectNullTestWriter.Write(test, this); break;
            case LiteralNode { Value: TypedLiteral.NullValue }: Write("NULL"); break;
            case TruthNode truth: Write(truth.Value switch { true => "TRUE", false => "FALSE", null => "NULL" }); break;
            case CompareNode compare:
                Write("("); Visit(compare.Left, 0);
                Write(compare.Comparison switch { ComparisonKind.Eq => " = ", ComparisonKind.Gt => " > ", _ => throw new InvalidOperationException() });
                Visit(compare.Right, 0); Write(")"); break;
            case NotNode not: Write("NOT ("); Visit(not.Expression, 0); Write(")"); break;
            case JunctionNode junction:
                Write("("); Visit(junction.Left, 0); Write(junction.Operation == BooleanKind.And ? " AND " : " OR "); Visit(junction.Right, 0); Write(")"); break;
            case FunctionNode { Function: FunctionId.Count, Arguments.IsEmpty: true }: Write("COUNT(*)"); break;
            case SqlFragmentTableNode fragment: SqlFragmentWriter.WriteTable(fragment, this); break;
            case TableNode table:
                Write(Quote(table.Name));
                if (table.Alias is not null) Write(" AS " + Name(table.Alias));
                break;
            case CteReferenceNode c: Write(Name(ctes[c.Cte]) + " AS " + Name(c.Alias)); break;
            case ColumnNode c: Write(Quote(c.Name)); break;
            case AliasNode a: Visit(a.Expression, 0); break;
            case LiteralNode { Value: TypedLiteral.IntegerValue i }: Write(i.Value.ToString(CultureInfo.InvariantCulture)); break;
            case ParameterNode p: Write(NextParameter(p.Slot, -1, p.Type, ParameterValueConstraint.None)); break;
            default: throw new InvalidOperationException("Unexpected fixture node " + node.Kind);
        }
    }
    public void VisitCore(SqlNode node, int precedence) => Visit(node, precedence);
    public string Quote(SqlName name) => string.Join(".", name.Segments.Select(Name));
    private string Name(string value)
    {
        string quote = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "\u0060" : "\"";
        return quote + value.Replace(quote, quote + quote, StringComparison.Ordinal) + quote;
    }
    public string NextParameter(SlotId slot, int index, SqlTypeDescriptor type, ParameterValueConstraint constraint)
    {
        Slots.Add(slot);
        return "?" + Slots.Count.ToString(CultureInfo.InvariantCulture);
    }
    public override string ToString() => buffer.ToString();
}
