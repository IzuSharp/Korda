using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Reads and replaces the immutable branches of CASE, IIF, NVL2 and DECODE.</summary>
public static class CaseModel
{
    /// <summary>Reads the scalar input of simple CASE or null-safe DECODE.</summary>
    public static SqlFieldOperand GetCaseValue<T>(this Field<T> value)
    {
        var (operand,_,_)=Values(value);
        return operand;
    }

    /// <summary>Replaces the scalar input while retaining the original matching policy.</summary>
    public static Field<T> WithCaseValue<T>(this Field<T> expression,IField value)
    {
        var (_,branches,decode)=Values(expression);
        return ValueCase(expression,SqlFieldOperand.From(value),branches,GetCaseElse(expression),decode);
    }

    /// <summary>Reads ordered scalar match/result pairs, including duplicates.</summary>
    public static SqlModelList<SqlModelPair<SqlFieldOperand,SqlFieldOperand>> GetValueBranches<T>(this Field<T> expression)=>
        Values(expression).Branches;

    /// <summary>Replaces all ordered CASE or DECODE match/result pairs.</summary>
    public static Field<T> WithValueBranches<T>(this Field<T> expression,IEnumerable<SqlModelPair<SqlFieldOperand,SqlFieldOperand>> branches)
    {
        var (input,_,decode)=Values(expression);
        return ValueCase(expression,input,new(branches),GetCaseElse(expression),decode);
    }

    /// <summary>Reads the ordered predicate/result pairs of a searched CASE.</summary>
    public static SqlModelList<SqlModelPair<Condition,SqlFieldOperand>> GetSearchedBranches<T>(this Field<T> expression)
    {
        if(expression.Node is not CaseNode { CaseKind:CaseKind.Searched } node)throw Invalid();
        return new(node.Branches.Select(b=>new SqlModelPair<Condition,SqlFieldOperand>(
            new(b.Test,ModelCaptures.From(expression.Captured,[b.Test])),new(b.Result,expression.Captured))));
    }

    /// <summary>Replaces all searched CASE branches in source order.</summary>
    public static Field<T> WithSearchedBranches<T>(this Field<T> expression,IEnumerable<SqlModelPair<Condition,SqlFieldOperand>> branches)
    {
        if(expression.Node is not CaseNode { CaseKind:CaseKind.Searched })throw Invalid();
        return Searched(expression,new(branches),GetCaseElse(expression));
    }

    /// <summary>Reads the optional ELSE expression, preserving an explicit SQL NULL.</summary>
    public static SqlFieldOperand? GetCaseElse<T>(this Field<T> expression)
    {
        var other=expression.Node switch {
            CaseNode c=>c.Else,
            FunctionNode {Function:FunctionId.Decode} fn=>fn.DecodeHasImplicitElse?null:fn.Arguments[^1],
            _=>throw Invalid()
        };
        return other is null?null:new(other,expression.Captured);
    }

    /// <summary>Replaces ELSE or removes it from a result whose type admits SQL NULL.</summary>
    public static Field<T> WithCaseElse<T>(this Field<T> expression,IField? fallback)
    {
        var alternative=fallback is null?null:SqlFieldOperand.From(fallback);
        if(expression.Node is CaseNode {CaseKind:CaseKind.Searched})
            return Searched(expression,GetSearchedBranches(expression),alternative);
        var (operand,branches,decode)=Values(expression);
        return ValueCase(expression,operand,branches,alternative,decode);
    }

    /// <summary>Reads the single predicate of IIF.</summary>
    public static Condition GetIfCondition<T>(this Field<T> expression)=>Single(expression).First;
    /// <summary>Replaces the predicate of IIF.</summary>
    public static Field<T> WithIfCondition<T>(this Field<T> expression,Condition condition)=>
        Searched(expression,new([Single(expression).WithFirst(condition)]),GetCaseElse(expression));
    /// <summary>Reads the result selected when IIF is TRUE or NVL2's input is present.</summary>
    public static SqlFieldOperand GetIfTrue<T>(this Field<T> expression)=>Single(expression).Second;
    /// <summary>Replaces the result selected by the first branch.</summary>
    public static Field<T> WithIfTrue<T>(this Field<T> expression,IField whenTrue)=>
        Searched(expression,new([Single(expression).WithSecond(SqlFieldOperand.From(whenTrue))]),GetCaseElse(expression));
    /// <summary>Reads the fallback result of IIF or NVL2.</summary>
    public static SqlFieldOperand GetIfFalse<T>(this Field<T> expression)
    {
        Single(expression);
        return GetCaseElse(expression)??throw Invalid();
    }
    /// <summary>Replaces the fallback result of IIF or NVL2.</summary>
    public static Field<T> WithIfFalse<T>(this Field<T> expression,IField whenFalse)
    {
        Single(expression);
        return WithCaseElse(expression,whenFalse);
    }

    /// <summary>Reads the operand tested for NULL by NVL2.</summary>
    public static SqlFieldOperand GetNvl2Value<T>(this Field<T> expression) =>
        Single(expression).First.Node is NullTestNode {Negated:true} test ? new(test.Expression,expression.Captured) : throw Invalid();

    /// <summary>Replaces the operand whose NULL state selects the NVL2 branch.</summary>
    public static Field<T> WithNvl2Value<T>(this Field<T> expression,IField input)
    {
        GetNvl2Value(expression);
        var field=QueryProjection.Payload(input);
        return WithIfCondition(expression,new Condition(new NullTestNode(field.Node,true),field.Captured));
    }

    private static SqlModelPair<Condition,SqlFieldOperand> Single<T>(Field<T> expression)
    {
        var pairs=GetSearchedBranches(expression);
        return pairs.Count==1?pairs[0]:throw Invalid();
    }

    private static (SqlFieldOperand Value,SqlModelList<SqlModelPair<SqlFieldOperand,SqlFieldOperand>> Branches,bool Decode) Values<T>(Field<T> expression)
    {
        SqlNode operand;
        bool decode;
        var pairs=new List<SqlModelPair<SqlFieldOperand,SqlFieldOperand>>();
        if(expression.Node is FunctionNode {Function:FunctionId.Decode} fn)
        {
            operand=fn.Arguments[0];decode=true;
            for(int i=1;i<fn.Arguments.Length-1;i+=2)Add(fn.Arguments[i],fn.Arguments[i+1]);
        }
        else if(expression.Node is CaseNode {CaseKind:CaseKind.Simple,Operand:{} input} simple)
        {
            operand=input;decode=false;
            foreach(var branch in simple.Branches)Add(branch.Test,branch.Result);
        }
        else if(expression.Node is CaseNode {CaseKind:CaseKind.Searched,Branches:[{Test:CompareNode {Comparison:ComparisonKind.IsNotDistinctFrom} comparison} branch]})
        {
            operand=comparison.Left;decode=true;Add(comparison.Right,branch.Result);
        }
        else throw Invalid();
        return (new(operand,expression.Captured),new(pairs),decode);
        void Add(SqlNode match,SqlNode result)=>pairs.Add(new(new(match,expression.Captured),new(result,expression.Captured)));
    }

    private static Field<T> Searched<T>(Field<T> expression,SqlModelList<SqlModelPair<Condition,SqlFieldOperand>> branches,SqlFieldOperand? alternative)
    {
        ValidateResults(expression.TypeDescriptor,branches.Select(b=>b.Second),alternative);
        var captures=ParameterValues.Empty;
        var pairs=ImmutableArray.CreateBuilder<CaseBranchNode>(branches.Count);
        foreach(var branch in branches)
        {
            pairs.Add(new(branch.First.Node,branch.Second.Node));
            captures=ParameterValues.MergeCaptured(ParameterValues.MergeCaptured(captures,branch.First.Captured),branch.Second.Captured);
        }
        var node=SqlSemanticBuilder.Case(CaseKind.Searched,null,pairs.MoveToImmutable(),alternative?.Node,expression.TypeDescriptor,branches[0].Second.ConversionId);
        return new(expression.Type,node,ParameterValues.MergeCaptured(captures,alternative?.Captured??ParameterValues.Empty));
    }

    private static Field<T> ValueCase<T>(Field<T> expression,SqlFieldOperand input,SqlModelList<SqlModelPair<SqlFieldOperand,SqlFieldOperand>> branches,
        SqlFieldOperand? alternative,bool decode)
    {
        ValidateResults(expression.TypeDescriptor,branches.Select(b=>b.Second),alternative);
        var captures=input.Captured;
        var pairs=ImmutableArray.CreateBuilder<CaseBranchNode>(branches.Count);
        foreach(var branch in branches)
        {
            SqlSemanticBuilder.RequireMatch(input.Type,branch.First.Type,"Case.Match",allowNullablePair:true);
            SqlSemanticBuilder.SameConversion(input.Node,branch.First.Node,"Case.MatchConversion");
            pairs.Add(new(branch.First.Node,branch.Second.Node));
            captures=ParameterValues.MergeCaptured(ParameterValues.MergeCaptured(captures,branch.First.Captured),branch.Second.Captured);
        }
        string? conversion=branches[0].Second.ConversionId;
        SqlNode node;
        if(decode)
        {
            var arguments=ImmutableArray.CreateBuilder<SqlNode>();
            arguments.Add(input.Node);
            foreach(var pair in pairs){arguments.Add(pair.Test);arguments.Add(pair.Result);}
            arguments.Add(alternative?.Node??new LiteralNode(new TypedLiteral.NullValue(),expression.TypeDescriptor));
            node=SqlSemanticBuilder.Function(FunctionId.Decode,arguments.ToImmutable(),expression.TypeDescriptor,conversion,false)
                with {DecodeHasImplicitElse=alternative is null};
        }
        else node=SqlSemanticBuilder.Case(CaseKind.Simple,input.Node,pairs.MoveToImmutable(),alternative?.Node,expression.TypeDescriptor,conversion);
        return new(expression.Type,node,ParameterValues.MergeCaptured(captures,alternative?.Captured??ParameterValues.Empty));
    }

    private static void ValidateResults(SqlTypeDescriptor result,IEnumerable<SqlFieldOperand> inputs,SqlFieldOperand? alternative)
    {
        using var iter=inputs.GetEnumerator();
        if(!iter.MoveNext())throw Invalid();
        var first=iter.Current;
        do {Validate(iter.Current);}while(iter.MoveNext());
        if(alternative is not null)Validate(alternative);
        if(alternative is null && result.Nullability==SqlNullability.NonNull)
            throw SqlSemanticBuilder.TypeMismatch("Case.MissingElse");
        void Validate(SqlFieldOperand field)
        {
            SqlSemanticBuilder.RequireMatch(result,field.Type,"Case.Result",allowNullablePair:true);
            if(result.Nullability==SqlNullability.NonNull && field.Type.Nullability!=SqlNullability.NonNull)
                throw SqlSemanticBuilder.TypeMismatch("Case.ResultNullability");
            SqlSemanticBuilder.SameConversion(first.Node,field.Node,"Case.ConversionId");
        }
    }

    private static KordaOrmException Invalid()=>new("KORM-QUERY-002","Case.Model","Expected the requested CASE form and at least one branch.");
}
