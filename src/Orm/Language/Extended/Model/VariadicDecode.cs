using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Chooses among alternating search/result fields with an optional final fallback.</summary>
    public static Field<T?> Decode<TValue,T>(Field<TValue> value,Field<TValue> search,Field<T> result,params IField[] more) where T:struct =>
        VariadicDecode(value,search,result,SqlTypes.Nullable(result.Type),more);
    /// <summary>Chooses among reference result fields with an optional final fallback.</summary>
    public static Field<T?> DecodeReference<TValue,T>(Field<TValue> value,Field<TValue> search,Field<T> result,params IField[] more) where T:class? =>
        VariadicDecode(value,search,result,ReferenceResult(result.Type),more);
    /// <summary>Captures each alternating search and result using the type of its declared position.</summary>
    public static Field<T?> Decode<TValue,T>(TValue value,TValue search,T result,params object?[] more) where T:struct =>
        DecodeInputs(Value(value,GetDataType<TValue>()),Value(search,GetDataType<TValue>()),Value(result,GetDataType<T>()),more);
    /// <summary>Captures each search and reference result with an optional final fallback.</summary>
    public static Field<T?> DecodeReference<TValue,T>(TValue value,TValue search,T result,params object?[] more) where T:class? =>
        DecodeReferenceInputs(Value(value,GetDataType<TValue>()),Value(search,GetDataType<TValue>()),Value(result,GetDataType<T>()),more);

    internal static Field<T?> DecodeInputs<TValue,T>(Field<TValue> value,Field<TValue> search,Field<T> result,object?[] more) where T:struct =>
        VariadicDecode(value,search,result,SqlTypes.Nullable(result.Type),Tail(search,result,more));
    internal static Field<T?> DecodeReferenceInputs<TValue,T>(Field<TValue> value,Field<TValue> search,Field<T> result,object?[] more) where T:class? =>
        VariadicDecode(value,search,result,ReferenceResult(result.Type),Tail(search,result,more));

    private static IField[] Tail(IField search,IField result,object?[] more)
    {
        ArgumentNullException.ThrowIfNull(more);
        var fields=new IField[more.Length];
        for(int i=0;i<more.Length;i++)
            fields[i]=DeclaredFieldInputs.Capture((i%2==0 && i+1<more.Length)?search:result,more[i]);
        return fields;
    }

    internal static Field<TResult> VariadicDecode<TResult>(IField value,IField search,IField result,SqlType<TResult> output,IField[] more)
    {
        ArgumentNullException.ThrowIfNull(more);
        var args=ImmutableArray.CreateBuilder<SqlNode>();
        var input=QueryProjection.Payload(value);
        var captures=input.Captured;
        args.Add(input.Node);
        Add(search,value);Add(result,result);
        for(int i=0;i<more.Length;i++)Add(more[i],(i%2==0 && i+1<more.Length)?value:result);
        bool implicitElse=more.Length%2==0;
        if(implicitElse)args.Add(new LiteralNode(new TypedLiteral.NullValue(),output.Descriptor));
        var node=SqlSemanticBuilder.Function(FunctionId.Decode,args.ToImmutable(),output.Descriptor,SqlSemanticBuilder.EffectiveConversion(QueryProjection.Payload(result).Node),false)
            with {DecodeHasImplicitElse=implicitElse};
        return new(output,node,captures);

        void Add(IField supplied,IField declaration)
        {
            var field=QueryProjection.Payload(supplied);
            SqlSemanticBuilder.RequireMatch(declaration.TypeDescriptor,supplied.TypeDescriptor,"Decode.Tail",allowNullablePair:true);
            SqlSemanticBuilder.SameConversion(QueryProjection.Payload(declaration).Node,field.Node,"Decode.Conversion");
            args.Add(field.Node);captures=ParameterValues.MergeCaptured(captures,field.Captured);
        }
    }
}

public static partial class FieldOperations
{
    /// <summary>Chooses from field-valued search/result pairs with an optional final fallback.</summary>
    public static Field<T?> Decode<TValue,T>(this Field<TValue> value,Field<TValue> search,Field<T> result,params IField[] more) where T:struct =>
        Sql.Decode(value,search,result,more);
    /// <summary>Chooses from field-valued pairs with nullable reference results.</summary>
    public static Field<T?> DecodeReference<TValue,T>(this Field<TValue> value,Field<TValue> search,Field<T> result,params IField[] more) where T:class? =>
        Sql.DecodeReference(value,search,result,more);
    /// <summary>Captures the search and result data using their declared position in DECODE.</summary>
    public static Field<T?> Decode<TValue,T>(this Field<TValue> value,TValue search,T result,params object?[] more) where T:struct =>
        Sql.DecodeInputs(value,Sql.Value(search,value.Type),Sql.Value(result,Sql.GetDataType<T>()),more);
    /// <summary>Captures search and reference result data using their declared position in DECODE.</summary>
    public static Field<T?> DecodeReference<TValue,T>(this Field<TValue> value,TValue search,T result,params object?[] more) where T:class? =>
        Sql.DecodeReferenceInputs(value,Sql.Value(search,value.Type),Sql.Value(result,Sql.GetDataType<T>()),more);
}
