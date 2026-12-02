using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Requires Native AOT.");
var book=Table.Define(Sql.Name("Book"));
var id=book.Column("id",SqlTypes.Int32);
var score=book.Column("score",SqlTypes.Int32,"score/read");
var amount=book.Column("amount",SqlTypes.Decimal);
var other=book.Column("other",SqlTypes.Int32,"other/read");
var name=book.Column("name",SqlTypes.Text);
var captured=Sql.Value(4,SqlTypes.Int32);
var replacement=Sql.Value(7,SqlTypes.Int32);
var x=Sql.Corr(amount,captured).FilterWhere(id.Gt(captured));
Check(Same(x.GetAggregateX()!.AsField(SqlTypes.Int32),captured) && Same(x.GetAggregateY()!.AsField(SqlTypes.Decimal),amount),"Paired Y,X orientation");
var swapped=x.WithAggregateX(replacement);
Check(Same(swapped.GetAggregateX()!.AsField(SqlTypes.Int32),replacement) && Same(x.GetAggregateX()!.AsField(SqlTypes.Int32),captured), "Replace one operand immutably");
var only=Sql.Corr(amount,captured).WithAggregateX(replacement);
Check(ReferenceEquals(only.Captured.SelectCaptured([((ParameterNode)captured.Node).Slot]),ParameterValues.Empty),"Discard removed capture");
Check(!ReferenceEquals(swapped.Captured.SelectCaptured([((ParameterNode)captured.Node).Slot]),ParameterValues.Empty),"Keep shared surviving capture");
Check(swapped.WithFilterWhere(null).GetFilterWhere() is null && x.GetFilterWhere() is not null, "Clear and retain filters");
Check(Sql.Min(score).WithAggregateField(other).GetAggregateField()!.ConversionId=="other/read" &&
    SqlSemanticBuilder.EffectiveConversion(Sql.Min(score).WithAggregateField(other).Node)=="other/read","Update propagated conversions");
Check(Sql.Count().GetAggregateField() is null && Sql.Count().WithAggregateField(id).WithAggregateDistinct(true).GetAggregateDistinct(),"COUNT variants");
Check(Sql.Count(book).GetCountTable().Id==book.Id,"Physical table identity");
var list=Sql.ListAgg(name,",").OrderBy(id.Desc());
var noSeparator=list.WithAggregateSeparator(null);
Check(noSeparator.GetAggregateSeparator() is null && list.GetAggregateSeparator()!.Type==SqlTypes.Text.Descriptor,"Nullable separator");
var reordered=list.WithWithinGroupOrderBy([name.Asc()]);
Check(reordered.GetWithinGroupOrderBy() is [{Direction:SortDirection.Ascending}] && list.GetWithinGroupOrderBy() is [{Direction:SortDirection.Descending}],"Order replacement");
var p=Sql.PercentileCont(0.5).WithinGroupOrderBy(amount.Asc());
Fail("KORM-QUERY-004",()=>p.WithAggregatePercentile(Sql.Literal(2d,SqlTypes.Float64)));
Check(Sql.BoolAnd(id.Eq(captured)).WithAggregateCondition(id.Eq(replacement)).GetAggregateCondition().Node is CompareNode,"Predicate operand");
Check(Sql.Sum(captured).GetAggregateField()!.Type==SqlTypes.Int32.Descriptor,"Basic aggregate normalization");
var hypothetical=Sql.DenseRank(id).WithinGroupOrderBy(id.Asc());
Check(hypothetical.WithAggregateFields([other]).GetAggregateFields().Length==1,"Hypothetical row operands");
Fail("KORM-QUERY-004",()=>hypothetical.WithAggregateFields([id,score]));
Fail("KORM-TYPE-003",()=>Sql.Min(id).GetAggregateField()!.AsField(SqlTypes.Int64));
var rows = Sql.MultisetAggDistinct(captured, id).FilterWhere(id.Gt(replacement));
var updatedRows = rows.WithAggregateFields([score, id]);
Check(updatedRows.GetAggregateFields() is [var updatedFirst, var updatedSecond] &&
    Same(updatedFirst.AsField(SqlTypes.Int32), score) && Same(updatedSecond.AsField(SqlTypes.Int32), id) &&
    Same(rows.GetAggregateFields()[0].AsField(SqlTypes.Int32), captured), "Replace the nested aggregate row without modifying its original");
Check(updatedRows.Node is AggregateCallNode { Operation: AggregateId.MultisetAggDistinct, Filter: not null } &&
    ReferenceEquals(updatedRows.Captured.SelectCaptured([((ParameterNode)captured.Node).Slot]), ParameterValues.Empty) &&
    !ReferenceEquals(updatedRows.Captured.SelectCaptured([((ParameterNode)replacement.Node).Slot]), ParameterValues.Empty),
    "Discard captures of replaced fields and retain captures required by the original aggregate filter");
Fail("KORM-TYPE-003", () => rows.WithAggregateFields([score]));
Fail("KORM-TYPE-003", () => rows.WithAggregateFields([name, id]));
var dynamicRows = Sql.MultisetAgg(new IField[] { id.As("original") });
var resized = dynamicRows.WithAggregateFields([replacement.As("v"), name.As("label")]);
var layout = SqlSemanticBuilder.RequireCollectionShape((AggregateCallNode)resized.Node);
Check(layout.JsonMembers.Select(member => member.Name).SequenceEqual(["v", "label"]) &&
    dynamicRows.GetAggregateFields().Length == 1 && resized.GetAggregateFields().Length == 2,
    "A dynamic collection takes its field count and member names from the replacement");
var win=Sql.Window().OrderBy(id.Asc());
var named=win.As("w");
var lag=Sql.Lag(id,captured,id);
var simple=Sql.Lag(id,captured).WithWindowOffset(replacement).Over(named);
Check(Same(simple.GetWindowOffset()!,replacement) && simple.GetWindowName()!.Segments.Single()=="w" &&
    simple.GetWindowDefinition()!.Node.Definition==win.Node && simple.GetWindowSpecification() is null,"Window definition vs name");
var inline=simple.WithWindowSpecification(win);
Check(inline.GetWindowName() is null && inline.GetWindowDefinition() is null && inline.GetWindowSpecification()!.Node==win.Node,"Exclusive window alternatives");
Check(inline.WithWindowSpecification(null).GetWindowSpecification() is null, "Clear OVER");
Check(Same(Sql.Ntile(captured).WithTiles(replacement).GetTiles(),replacement),"NTILE operand");
var nth=Sql.NthValue(id,captured).FromLast().WithFromFirstOrLast(WindowValueOrigin.First).WithNullTreatment(NullTreatment.IgnoreNulls);
Check(nth.GetFromFirstOrLast()==WindowValueOrigin.First && nth.GetNullTreatment()==NullTreatment.IgnoreNulls,"Replace window modifiers");
Check(Same(lag.GetWindowDefault()!.AsField(SqlTypes.Int32),id),"Fallback inspection");
Fail("KORM-QUERY-004",()=>lag.WithWindowDefault(null));
var profile=new SqlProfile(DatabaseFamily.PostgreSql,new(18,0),new(19,0),PlaceholderStyle.Numbered,ImmutableDictionary<string,string>.Empty);
Check(Sql.Sum(id).FilterWhere(profile,"{0} > {1}",SqlTemplatePart.From(id),SqlTemplatePart.From(captured)).GetFilterWhere()!.Node is SqlFragmentNode,"Profile-owned filter template");
AtomModels.Run();
OperatorModels.Run();
Console.WriteLine("PASS immutable aggregate, window, pattern, CASE and collection operands");
static void Check(bool ok,string why) { if(!ok)throw new InvalidOperationException(why); }
static bool Same<T>(Field<T> a,Field<T> b)=>QueryExpressions.Equivalent(a.Node,b.Node);
static void Fail(string code,Action action) { try { action(); } catch(KordaOrmException e) when(e.Code==code){return;} throw new InvalidOperationException("Expected "+code); }
