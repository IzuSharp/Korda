using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Inspects and replaces the typed inputs of text and binary SQL predicates.</summary>
public static class PatternModel
{
    /// <summary>Reads the subject searched by a LIKE, pattern, prefix, suffix or containment predicate.</summary>
    public static SqlFieldOperand GetPatternValue(this Condition condition) =>
        new(Read(condition).Node.Arguments[0],condition.Captured);

    /// <summary>Replaces the subject, preserving the pattern, quantifier, escape and negation.</summary>
    public static Condition WithPatternValue(this Condition condition,IField value)
    {
        var (node,negated)=Read(condition);
        var payload=QueryProjection.Payload(value);
        var right=node.Arguments[1];
        AtomSemantics.RequirePatternType(value.TypeDescriptor,node.Operation);
        Match(value.TypeDescriptor,payload.Node,right);
        return Build(node with { Arguments=[payload.Node,right] },negated,condition.Captured,right,payload.Captured);
    }

    /// <summary>Reads the scalar pattern, searched content, prefix or suffix.</summary>
    public static SqlFieldOperand GetPattern(this Condition condition)
    {
        var (node,_)=Read(condition);
        if(node.Quantifier!=PatternQuantifier.One) throw Invalid("This predicate has a quantified pattern.");
        return new(node.Arguments[1],condition.Captured);
    }

    /// <summary>Replaces the scalar pattern, searched content, prefix or suffix.</summary>
    public static Condition WithPattern(this Condition condition,IField replacement)
    {
        var (node,negated)=Read(condition);
        if(node.Quantifier!=PatternQuantifier.One) throw Invalid("This predicate has a quantified pattern.");
        var left=node.Arguments[0];
        var payload=QueryProjection.Payload(replacement);
        AtomSemantics.RequirePatternType(replacement.TypeDescriptor,node.Operation);
        Match(replacement.TypeDescriptor,payload.Node,left);
        return Build(node with { Arguments=[left,payload.Node] },negated,condition.Captured,left,payload.Captured);
    }

    /// <summary>Reads ANY or ALL with its original one-column query, checking the projected carrier.</summary>
    public static QuantifiedQuery<T> GetQuantifiedPattern<T>(this Condition condition,SqlType<T> type)
    {
        var (node,_)=Read(condition);
        if(node.Arguments[1] is not QueryNode query || node.Quantifier==PatternQuantifier.One)
            throw Invalid("This predicate has a scalar pattern.");
        return new(OperandQueries.Scalar(query,type,condition.Captured),node.Quantifier==PatternQuantifier.Any ? Quantifier.Any : Quantifier.All);
    }

    /// <summary>Replaces a quantified pattern with a new ANY or ALL query and its captures.</summary>
    public static Condition WithQuantifiedPattern<T>(this Condition condition,QuantifiedQuery<T> pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var (node,negated)=Read(condition);
        if(node.Quantifier==PatternQuantifier.One) throw Invalid("This predicate has a scalar pattern.");
        var left=node.Arguments[0];
        var leftType=SqlSemanticBuilder.RelationalFieldType(left)??throw Invalid("Expected a typed pattern subject.");
        Match(leftType,left,pattern.Query.Node);
        return Build(node with { Arguments=[left,pattern.Query.Node],Quantifier=pattern.Quantifier==Quantifier.Any ? PatternQuantifier.Any : PatternQuantifier.All },
            negated,condition.Captured,left,pattern.Query.Captured);
    }

    /// <summary>Reads the optional structural LIKE or SIMILAR escape character.</summary>
    public static char? GetPatternEscape(this Condition condition)
    {
        var node=Read(condition).Node;
        RequireEscapable(node);
        return node.Escape;
    }

    /// <summary>Replaces or clears the LIKE or SIMILAR escape.</summary>
    public static Condition WithPatternEscape(this Condition condition,char? escape)
    {
        var (node,negated)=Read(condition);
        RequireEscapable(node);
        if(escape is not null) AtomSemantics.ValidateEscape(escape.Value);
        var updated=node with { Escape=escape };
        return new(negated?SqlSemanticBuilder.Not(updated):updated,condition.Captured);
    }

    private static void RequireEscapable(PredicateNode node)
    {
        if(node.Operation is not (PredicateOperation.Like or PredicateOperation.NotLike or PredicateOperation.LikeIgnoreCase
            or PredicateOperation.Similar or PredicateOperation.NotSimilar))
            throw Invalid("This predicate does not declare a character escape.");
    }

    private static void Match(SqlTypeDescriptor type,SqlNode field,SqlNode other)
    {
        if(other is QueryNode query)
        {
            var items=KeyedMergeSemantics.Output(query);
            if(items.Length!=1) throw Invalid("A quantified pattern requires a single projected field.");
            SqlSemanticBuilder.RequireMatch(type,items[0].Type,"Pattern.Query",allowNullablePair:true);
            SqlSemanticBuilder.SameConversion(field,items[0].Expression,"Pattern.Query.ConversionId");
        }
        else SqlSemanticBuilder.RequireMatch(type,SqlSemanticBuilder.RelationalFieldType(other) ??
            throw Invalid("Expected a typed pattern operand."),"Pattern.Input",allowNullablePair:true);
    }

    private static Condition Build(PredicateNode value,bool negated,ParameterValues original,SqlNode retained,ParameterValues addition) =>
        new(negated?SqlSemanticBuilder.Not(value):value,ParameterValues.MergeCaptured(ModelCaptures.From(original,[retained]),addition));

    private static (PredicateNode Node,bool Negated) Read(Condition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        bool negated=condition.Node is NotNode;
        var node=condition.Node is NotNode not?not.Expression:condition.Node;
        if(node is LikeNode basic)
            return (new(basic.Negated?PredicateOperation.NotLike:PredicateOperation.Like,[basic.Value,basic.Pattern],PatternQuantifier.One,basic.Escape),negated);
        if(node is PredicateNode { Arguments.Length:2 } pattern && pattern.Operation is PredicateOperation.Like or PredicateOperation.NotLike
            or PredicateOperation.LikeIgnoreCase or PredicateOperation.BinaryLike or PredicateOperation.BinaryNotLike or PredicateOperation.Similar or PredicateOperation.NotSimilar
            or PredicateOperation.Contains or PredicateOperation.ContainsIgnoreCase or PredicateOperation.StartsWith or PredicateOperation.StartsWithIgnoreCase
            or PredicateOperation.EndsWith or PredicateOperation.EndsWithIgnoreCase or PredicateOperation.Regex)
            return (pattern,negated);
        throw Invalid("Expected a text or binary pattern predicate.");
    }

    private static KordaOrmException Invalid(string message)=>new("KORM-QUERY-002","Pattern",message);
}

internal static class OperandQueries
{
    internal static Query<T> Scalar<T>(QueryNode query,SqlType<T> type,ParameterValues captures)
    {
        ArgumentNullException.ThrowIfNull(type);
        var item = ScalarItem(query, type.Descriptor);
        var projection=Sql.Project<T>(new Field<T>(type,new AliasNode(item.Expression,item.Alias),ModelCaptures.From(captures,[item.Expression])));
        return new(projection,query,ModelCaptures.From(captures,[query]));
    }

    internal static ProjectionItem ScalarItem(QueryNode query, SqlTypeDescriptor type)
    {
        var items = KeyedMergeSemantics.Output(query);
        return items is [var item] && item.Type == type ? item : throw SqlSemanticBuilder.TypeMismatch("QueryOperand");
    }
}
