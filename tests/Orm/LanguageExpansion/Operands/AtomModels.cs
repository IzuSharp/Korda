using Korda.Orm;

internal static class AtomModels
{
    internal static void Run()
    {
        var text=Sql.Value("book",SqlTypes.Text);
        var pattern=Sql.Value("b%",SqlTypes.Text);
        var other=Sql.Value("new",SqlTypes.Text);
        var escaped=text.Like(pattern).Escape('!');
        var modified=escaped.WithPattern(other).WithPatternEscape(null);
        Check(escaped.GetPatternEscape()=='!' && modified.GetPatternEscape() is null && modified.GetPattern().Node==other.Node,"Escaped LIKE operand");
        var quantified=text.Like(Sql.Any(Sql.Select(pattern.As("p"))));
        var read=quantified.GetQuantifiedPattern(SqlTypes.Text);
        Check(read.Quantifier==Quantifier.Any && read.Query.Projection.Shape.Columns[0].Alias=="p","Quantified query projection");
        var q2=quantified.WithQuantifiedPattern(Sql.All(Sql.Select(other.As("z"))));
        Check(q2.GetQuantifiedPattern(SqlTypes.Text).Quantifier==Quantifier.All && q2.GetPatternValue().Node==text.Node,"Replace quantified query");
        foreach(var condition in new[]{text.ContainsIgnoreCase(pattern),text.NotLikeRegex(pattern),text.StartsWithIgnoreCase(pattern),text.NotSimilarTo(pattern)})
            Check(condition.WithPatternValue(other).GetPatternValue().Node==other.Node && condition.GetPattern().Node==pattern.Node,"Subject and search pattern");

        var a=Sql.Value(1,SqlTypes.Int32);
        var b=Sql.Value(2,SqlTypes.Int32);
        var ca=Sql.Cast(a,SqlTypes.Int64);
        Check(ca.GetCastField().Node==a.Node && ca.WithCastField(b).GetCastType().Descriptor==SqlTypes.Int64.Descriptor &&
            ca.WithCastType(SqlTypes.Int32).GetCastType().Descriptor==SqlTypes.Int32.Descriptor,"Cast target and source");
        var converted=Sql.TryCast(text,SqlTypes.NullableInt32);
        Check(converted.WithCastType(SqlTypes.NullableInt64).GetCastField().Node==text.Node,"TRY_CAST type witness");
        var coerce=Sql.Coerce(a,SqlTypes.NullableInt32);
        Check(coerce.WithCastField(b).GetCastField().Node==b.Node && coerce.Node is NullabilityNode,"Coercion remains metadata only");

        var lifted=a.Nullable();
        var liftedText=text.NullableReference();
        Check(lifted.TypeDescriptor.Nullability==SqlNullability.Nullable && liftedText.TypeDescriptor.Nullability==SqlNullability.Nullable &&
            ReferenceEquals(lifted.Captured,a.Captured) && ReferenceEquals(liftedText.Captured,text.Captured),"Nullable lifts keep captures");
        var omitted=Sql.Case(SqlTypes.Int32).When(a.Lt(b),a).End();
        var simpleOmitted=Sql.Case(a,SqlTypes.Text).When(1,text).EndReference();
        Check(omitted.Node is CaseNode { Else:null } && simpleOmitted.Node is CaseNode { Else:null } &&
            omitted.TypeDescriptor.Nullability==SqlNullability.Nullable && simpleOmitted.TypeDescriptor.Nullability==SqlNullability.Nullable,
            "Closing a CASE omits ELSE and admits SQL NULL");
        var first=Sql.Case(SqlTypes.Int32).When(a.Lt(b),a).Else(b);
        var pairs=first.GetSearchedBranches();
        var reordered=first.WithSearchedBranches(pairs.Concat(pairs).RemoveFirst());
        Check(reordered.GetSearchedBranches().Count==1 && reordered.GetCaseElse()!.Node==b.Node,"Searched CASE branch list");
        var simple=Sql.Case(a,SqlTypes.Int32).When(a,b).Else(a);
        Check(simple.WithCaseValue(b).GetCaseValue().Node==b.Node && simple.GetValueBranches().First!.Second.Node==b.Node,"Simple CASE");
        var decode=Sql.Decode(a,a,b,new IField[]{b,a});
        Check(decode.GetValueBranches().Count==2 && decode.GetCaseElse() is null,"Variadic DECODE with omitted default");
        var defaulted=decode.WithCaseElse(Sql.Literal<int?>(null,SqlTypes.NullableInt32));
        Check(defaulted.GetCaseElse() is not null && defaulted.WithCaseElse(null).GetCaseElse() is null,"Explicit SQL NULL versus absent default");
        Check(Sql.DecodeReference(1,1,"one",2,"two","other").GetValueBranches().Count==2,"Raw positional DECODE");
        var iif=Sql.Iif(a.Eq(b),a,b);
        Check(iif.WithIfTrue(b).GetIfTrue().Node==b.Node && iif.WithIfCondition(a.Ne(b)).GetIfCondition().Node is CompareNode,"IIF branches");
        var nextIif=iif.WithIfFalse(b);
        Check(nextIif.GetIfFalse().Node==b.Node && ReferenceEquals(nextIif.GetIfTrue().Node,iif.GetIfTrue().Node),
            "Replacing an IIF fallback preserves its prior true branch");
        var nvl=Sql.Nvl(a,b);
        Check(nvl.WithNvlDefault(a).GetNvlDefault().Node==a.Node && nvl.WithNullFunctionValue(b).GetNullFunctionValue().Node==b.Node,"NVL operand");
        Check(Sql.Nvl2(a,b,a).WithNvl2Value(b).GetNvl2Value().Node==b.Node,"NVL2 input");

        var profile=new SqlProfile(DatabaseFamily.PostgreSql,new(18,0),new(19,0),PlaceholderStyle.Numbered,
            System.Collections.Immutable.ImmutableDictionary<string,string>.Empty);
        var compound=Sql.NoCondition().AddConditions(ConditionOperator.Or,a.Eq(b),a.Lt(b));
        Check(compound.Node is JunctionNode {Operation:BooleanKind.Or} && compound.AddConditions(Array.Empty<Condition>()).Node==compound.Node,"Condition provider grouping");
        Check(compound.Or(Sql.Fragment(profile,"TRUE")).Node is JunctionNode,"Profile-owned predicate child");
        var flag=Sql.Literal<bool?>(null,SqlTypes.NullableBoolean);
        Check(Sql.Condition(flag).GetBooleanField().Node==flag.Node && Sql.Condition(flag).Not().GetNotField().Node==flag.Node &&
            Sql.Field(Sql.NoCondition()).GetCondition().Node is NoConditionNode, "Read original Boolean wrappers");
        foreach(var comparator in Enum.GetValues<SqlComparator>())
            Check(comparator.Inverse().Inverse()==comparator && comparator.ToKeyword().Text==comparator.ToSql(),"Comparator tokens and inverse");
        Check(SqlComparator.Like.Mirror() is null && SqlComparator.Greater.Mirror()==SqlComparator.Less &&
            SqlComparator.IsDistinctFrom.SupportsNulls() && !SqlComparator.In.SupportsQuantifier(),"Comparator metadata");
        Check(ConditionOperator.Xor.Identity().Node is TruthNode {Value:false},"Operator identity");

        var rows=Sql.Select(a.As("a"));
        Check(ReferenceEquals(Sql.Exists(rows).GetExistsQuery().AsQuery(rows.Projection).Node,rows.Node) &&
            ReferenceEquals(Sql.Unique(rows).GetUniqueQuery().AsScalarQuery(SqlTypes.Int32).Node,rows.Node),"Original predicate subquery");
        var queryOperand=Sql.Exists(rows).GetExistsQuery();
        Check(queryOperand.Columns.SequenceEqual(rows.Projection.Shape.Columns) &&
            SqlFieldOperand.From(a).Type==a.TypeDescriptor,"Scalar and subquery metadata preserve the ordered typed output");
        var any=Sql.Any(rows);
        Check(any.WithQuantifier(Quantifier.All).GetQuantifier()==Quantifier.All && any.GetQuery()==rows,"Quantifier replacement");
        var between=a.Between(a,b).WithSymmetric(true);
        Check(between.GetSymmetric() && !between.WithSymmetric(false).GetSymmetric(),"BETWEEN symmetry");
        Check(a.Gt(b).Converse().Node is CompareNode {Comparison:ComparisonKind.Lt} comparison && comparison.Left==b.Node,"Comparison converse");
        Check(a.In(a,b).GetInList().Count==2 && a.IsNull().WithNullTestField(b).GetNullTestField().Node==b.Node,"NULL and IN operands");
        var shape=Sql.Project<DynamicRecord>(a.As("a"),flag.As("b")).Shape;
        var record=new DynamicRecord(shape,[DynamicCells.Create(SqlTypes.Int32,1),DynamicCells.Create<bool?>(SqlTypes.NullableBoolean,null)]);
        Check(Sql.Condition(record,a,flag).Node is CompareNode,"Record condition skips SQL NULL columns");

        var coerced=rows.Coerce(a.As("mapped"));
        Check(ReferenceEquals(coerced.Node,rows.Node) && ReferenceEquals(coerced.Captured,rows.Captured) &&
            coerced.Projection.Shape.Members[0].Name=="mapped" && coerced.Projection.Shape.Columns[0].Alias=="a","Result mapping preserves physical SQL");
        var typedProjection=Sql.Select(a.As("typed_member")).Projection;
        var remapped=rows.Coerce(typedProjection);
        Check(ReferenceEquals(remapped.Node,rows.Node) && remapped.Projection.Shape.Columns[0].Alias=="a" &&
            remapped.Projection.Shape.Members[0].Name=="typed_member","Typed result coercion preserves physical output");
        var observed=new DynamicRecord(coerced.Projection.Shape,[DynamicCells.Create(SqlTypes.Int32,5)]);
        Check(observed.GetMember("mapped",SqlTypes.Int32)==5 && observed.Get("a",SqlTypes.Int32)==5,"Logical and physical output names");
        Check(a.In(new[]{observed,observed}).GetInList().Count==2 && a.NotIn(Array.Empty<DynamicRecord>()).Node is TruthNode {Value:true},"Materialized membership");
        var multi=Sql.Select(a,b);
        Check(multi.IsNull().GetNullTestQuery().Columns.Length == 2 &&
            multi.IsNotNull().GetNullTestQuery().Node == multi.Node && rows.IsNull().GetNullTestQuery().Node == rows.Node,
            "Scalar and row NULL predicates retain their declared source and degree");
        Check(ReferenceEquals(Sql.FirstNonNull(a),a) && Sql.FirstNonNull(a,b).Node is FunctionNode {Function:FunctionId.Coalesce} &&
            Sql.FirstNonNull(3).Node is ParameterNode, "Singleton COALESCE identity and typed variadic capture");
        var pair=new SqlModelPair<Field<int>,Field<int>>(a,b);
        var list=new SqlModelList<Field<int>>([a,b,a]);
        Check(list.SetAll(1,[a,b]).Count==4 && list.Remove(-1).Count==3 && list.Set(90,b).Count==3 &&
            list.RemoveLast().Last==b && list.Collect(x=>x.Count)==3 && pair.WithFirst(b).First==b,"Ordered immutable container");
        var map=new SqlModelMap<Field<int>,Field<int>>(new Dictionary<Field<int>,Field<int>>{[a]=b,[b]=a});
        Check(map.Tuples.First!.First==a && map.Tuples.Last!.Second==a,"Map iteration order");
    }
    private static void Check(bool valid,string description){if(!valid)throw new InvalidOperationException(description);}
}
