namespace Korda.Orm;

/// <summary>Reads and replaces the pair of operands of NULLIF and NVL.</summary>
public static class NullFunctionModel
{
    /// <summary>Reads the first expression of NULLIF or NVL.</summary>
    public static SqlFieldOperand GetNullFunctionValue<T>(this Field<T> expression)=>Read(expression,0);
    /// <summary>Reads the expression compared with the first argument of NULLIF.</summary>
    public static SqlFieldOperand GetNullIfOther<T>(this Field<T> expression)=>Read(expression,1,FunctionId.NullIf);
    /// <summary>Reads the fallback of a two-argument COALESCE or NVL.</summary>
    public static SqlFieldOperand GetNvlDefault<T>(this Field<T> expression)=>Read(expression,1,FunctionId.Coalesce);
    /// <summary>Replaces the first argument of NULLIF or NVL.</summary>
    public static Field<T> WithNullFunctionValue<T>(this Field<T> expression,IField value)=>Replace(expression,0,value);
    /// <summary>Replaces the comparison argument of NULLIF.</summary>
    public static Field<T> WithNullIfOther<T>(this Field<T> expression,IField other)=>Replace(expression,1,other,FunctionId.NullIf);
    /// <summary>Replaces the default of a two-argument COALESCE or NVL.</summary>
    public static Field<T> WithNvlDefault<T>(this Field<T> expression,IField other)=>Replace(expression,1,other,FunctionId.Coalesce);

    private static FunctionNode Function<T>(Field<T> field,FunctionId? kind)=>
        field.Node is FunctionNode {Function:FunctionId.NullIf or FunctionId.Coalesce,Arguments.Length:2} fn &&
        (kind is null || fn.Function==kind) ? fn : throw new KordaOrmException("KORM-QUERY-002","NullFunction","Expected a matching two-operand NULL function.");

    private static SqlFieldOperand Read<T>(Field<T> field,int index,FunctionId? kind=null)=>
        new(Function(field,kind).Arguments[index],field.Captured);

    private static Field<T> Replace<T>(Field<T> field,int index,IField replacement,FunctionId? kind=null)
    {
        var original=Function(field,kind);
        var payload=QueryProjection.Payload(replacement);
        var children=original.Arguments.SetItem(index,payload.Node);
        var retained=original.Arguments[1-index];
        var left=SqlSemanticBuilder.RelationalFieldType(children[0])??throw SqlSemanticBuilder.TypeMismatch("NullFunction.Left");
        var right=SqlSemanticBuilder.RelationalFieldType(children[1])??throw SqlSemanticBuilder.TypeMismatch("NullFunction.Right");
        SqlSemanticBuilder.RequireMatch(original.ResultType,left,"NullFunction.Result",allowNullablePair:true);
        if(original.Function==FunctionId.Coalesce && original.ResultType.Nullability==SqlNullability.NonNull &&
            left.Nullability!=SqlNullability.NonNull && right.Nullability!=SqlNullability.NonNull)
            throw SqlSemanticBuilder.TypeMismatch("NullFunction.ResultNullability");
        var node=SqlSemanticBuilder.NullFunction(original.Function,children[0],left,children[1],right,original.ResultType);
        return new(field.Type,node,ParameterValues.MergeCaptured(ModelCaptures.From(field.Captured,[retained]),payload.Captured));
    }
}
