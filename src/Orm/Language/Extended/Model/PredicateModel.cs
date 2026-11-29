using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A query operand contained in another expression, with its original query and captures.</summary>
public sealed class SqlQueryOperand
{
    internal QueryNode Node { get; }
    internal ParameterValues Captured { get; }
    /// <summary>The ordered result-column contract.</summary>
    public ImmutableArray<ResultColumn> Columns { get; }

    internal SqlQueryOperand(QueryNode node,ParameterValues source)
    {
        Node=node;Captured=ModelCaptures.From(source,[node]);
        Columns=[..KeyedMergeSemantics.Output(node).Select((p,i)=>new ResultColumn(i,p.Alias,p.Type,SqlSemanticBuilder.EffectiveConversion(p.Expression)))];
    }

    /// <summary>Recovers a scalar query by its exact SQL and CLR type.</summary>
    public Query<T> AsScalarQuery<T>(SqlType<T> type)=>OperandQueries.Scalar(Node,type,Captured);

    /// <summary>Recovers a typed query using its matching original projection as a witness.</summary>
    public Query<T> AsQuery<T>(Projection<T> projection)
    {
        ArgumentNullException.ThrowIfNull(projection);
        var supplied=QueryProjection.Items(projection);
        var original=KeyedMergeSemantics.Output(Node);
        if(!projection.Shape.Columns.SequenceEqual(Columns) || supplied.Length!=original.Length ||
            !supplied.Zip(original,(a,b)=>QueryExpressions.Equivalent(a.Expression,b.Expression)).All(ok=>ok))
            throw SqlSemanticBuilder.TypeMismatch("QueryOperand.Projection");
        return new(projection,Node,Captured);
    }
}

/// <summary>Inspects and immutably replaces operands in typed predicates.</summary>
public static class PredicateModel
{
    /// <summary>Reads the scalar input of IS NULL or IS NOT NULL.</summary>
    public static SqlFieldOperand GetNullTestField(this Condition value)=>value.Node is NullTestNode test?new(test.Expression,value.Captured):throw Invalid();
    /// <summary>Replaces the scalar input, preserving the original negation.</summary>
    public static Condition WithNullTestField(this Condition value,IField field)
    {
        if(value.Node is not NullTestNode test)throw Invalid();
        var input=QueryProjection.Payload(field);
        return new(test with { Expression=input.Node },input.Captured);
    }

    /// <summary>Reads the query tested by scalar-subquery IS NULL or IS NOT NULL.</summary>
    public static SqlQueryOperand GetNullTestQuery(this Condition condition)=>
        condition.Node is NullTestNode {Expression:ScalarSubqueryNode scalar}?new(scalar.Query,condition.Captured):throw Invalid();

    /// <summary>Reverses a strict or inclusive SQL ordering comparison and swaps both operands.</summary>
    public static Condition Converse(this Condition predicate)
    {
        if(predicate.Node is not CompareNode c)throw Invalid();
        var op=c.Comparison switch {ComparisonKind.Gt=>ComparisonKind.Lt,ComparisonKind.Ge=>ComparisonKind.Le,
            ComparisonKind.Le=>ComparisonKind.Ge,ComparisonKind.Lt=>ComparisonKind.Gt,
            ComparisonKind.Eq or ComparisonKind.Ne or ComparisonKind.IsDistinctFrom or ComparisonKind.IsNotDistinctFrom=>c.Comparison,_=>throw Invalid()};
        return new(c with {Comparison=op,Left=c.Right,Right=c.Left},predicate.Captured);
    }

    /// <summary>Reads the symmetry of a BETWEEN predicate.</summary>
    public static bool GetSymmetric(this Condition condition)=>Between(condition).Symmetric;
    /// <summary>Replaces the symmetry while preserving both bounds and negation.</summary>
    public static Condition WithSymmetric(this Condition condition,bool symmetric)
    {
        var (left,lower,upper,negated,_)=Between(condition);
        SqlNode node=symmetric?new PredicateNode(PredicateOperation.BetweenSymmetric,[left,lower,upper],PatternQuantifier.One,null):new BetweenNode(left,lower,upper,false);
        return new(negated?SqlSemanticBuilder.Not(node):node,condition.Captured);
    }
    private static (SqlNode Value,SqlNode Lower,SqlNode Upper,bool Negated,bool Symmetric) Between(Condition condition)
    {
        bool negated=condition.Node is NotNode;
        return (condition.Node is NotNode not?not.Expression:condition.Node) switch {
            BetweenNode b=>(b.Value,b.Lower,b.Upper,negated^b.Negated,false),
            PredicateNode {Operation:PredicateOperation.BetweenSymmetric,Arguments:[var a,var lo,var hi]}=>(a,lo,hi,negated,true),
            _=>throw Invalid()
        };
    }

    /// <summary>Reads the left field of an explicit IN or NOT IN list.</summary>
    public static SqlFieldOperand GetInField(this Condition condition)=>new(Membership(condition).Arguments[0],condition.Captured);
    /// <summary>Reads the immutable explicit IN or NOT IN list, retaining element order.</summary>
    public static SqlModelList<SqlFieldOperand> GetInList(this Condition condition)=>
        new(Membership(condition).Arguments.Skip(1).Select(n=>new SqlFieldOperand(n,condition.Captured)));
    private static PredicateNode Membership(Condition condition)=>
        (condition.Node is NotNode n?n.Expression:condition.Node) is PredicateNode {Operation:PredicateOperation.InFields} member?member:throw Invalid();

    /// <summary>Reads the subquery contained by EXISTS.</summary>
    public static SqlQueryOperand GetExistsQuery(this Condition condition)=>condition.Node is ExistsNode exists?new(exists.Query,condition.Captured):throw Invalid();
    /// <summary>Replaces the subquery contained by EXISTS.</summary>
    public static Condition WithExistsQuery<T>(this Condition condition,Query<T> query)
    {
        GetExistsQuery(condition);return Sql.Exists(query);
    }

    /// <summary>Reads the original subquery tested by UNIQUE.</summary>
    public static SqlQueryOperand GetUniqueQuery(this Condition condition)=>condition.UniqueSource is {} query?new(query,condition.Captured):throw Invalid();
    /// <summary>Rebuilds a UNIQUE predicate over the replacement query.</summary>
    public static Condition WithUniqueQuery<T>(this Condition condition,Query<T> query)
    {
        GetUniqueQuery(condition);return Sql.Unique(query);
    }

    /// <summary>Reads ANY or ALL from a quantified SQL query.</summary>
    public static Quantifier GetQuantifier<T>(this QuantifiedQuery<T> value)=>value.Quantifier;
    /// <summary>Replaces ANY or ALL while keeping the query and declared shape.</summary>
    public static QuantifiedQuery<T> WithQuantifier<T>(this QuantifiedQuery<T> value,Quantifier quantifier)=>
        new(value.Query,Check(quantifier));
    /// <summary>Reads the original query of a quantified subquery.</summary>
    public static Query<T> GetQuery<T>(this QuantifiedQuery<T> value)=>value.Query;
    /// <summary>Replaces the query while keeping ANY or ALL.</summary>
    public static QuantifiedQuery<T> WithQuery<T>(this QuantifiedQuery<T> value,Query<T> query)=>new(query,value.Quantifier);

    /// <summary>Reads ANY or ALL from a quantified SQL array.</summary>
    public static Quantifier GetQuantifier<T>(this QuantifiedArray<T> value)=>value.Quantifier;
    /// <summary>Replaces ANY or ALL while keeping the closed array carrier.</summary>
    public static QuantifiedArray<T> WithQuantifier<T>(this QuantifiedArray<T> value,Quantifier quantifier)=>
        new(value.Array,value.Element,Check(quantifier));
    /// <summary>Reads the array-valued operand and its closed descriptor.</summary>
    public static SqlFieldOperand GetArray<T>(this QuantifiedArray<T> value)=>new(value.Array.Node,value.Array.Captured);
    /// <summary>Replaces the array using the exact descriptor of the original input.</summary>
    public static QuantifiedArray<T> WithArray<T,TArray>(this QuantifiedArray<T> value,Field<TArray> array)
    {
        SqlSemanticBuilder.RequireMatch(value.GetArray().Type,array.TypeDescriptor,"Quantified.Array");
        return new(array,value.Element,value.Quantifier);
    }

    private static Quantifier Check(Quantifier q)=>q is Quantifier.Any or Quantifier.All?q:throw Invalid();
    private static KordaOrmException Invalid()=>new("KORM-QUERY-002","Predicate.Model","Expected the requested predicate or quantifier.");
}
