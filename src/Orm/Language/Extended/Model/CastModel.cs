namespace Korda.Orm;

/// <summary>Inspects and replaces operands of CAST, TRY_CAST and checked coercions.</summary>
public static class CastModel
{
    /// <summary>Reads the type witness of the resulting SQL field.</summary>
    public static SqlType<T> GetCastType<T>(this Field<T> expression)
    {
        Source(expression.Node);
        return expression.Type;
    }

    /// <summary>Reads the scalar field receiving a cast or type coercion.</summary>
    public static SqlFieldOperand GetCastField<T>(this Field<T> expression)=>new(Source(expression.Node),expression.Captured);

    /// <summary>Replaces the source field and revalidates the existing target type.</summary>
    public static Field<T> WithCastField<T>(this Field<T> expression,IField replacement)
    {
        Source(expression.Node);
        var payload=QueryProjection.Payload(replacement);
        return Rebuild(expression.Node,payload.Node,replacement.TypeDescriptor,expression.Type,payload.Captured);
    }

    /// <summary>Replaces the target type and returns the corresponding typed result.</summary>
    public static Field<TResult> WithCastType<T,TResult>(this Field<T> expression,SqlType<TResult> type)
    {
        var input=GetCastField(expression);
        return Rebuild(expression.Node,input.Node,input.Type,type,input.Captured);
    }

    private static SqlNode Source(SqlNode expression)=>expression switch {
        CastNode cast=>cast.Value, TryCastNode cast=>cast.Value, NullabilityNode coerce=>coerce.Value,
        _=>throw new KordaOrmException("KORM-QUERY-002","Cast.Model","Expected CAST, TRY_CAST or a coercion.")
    };

    private static Field<T> Rebuild<T>(SqlNode original,SqlNode input,SqlTypeDescriptor source,SqlType<T> target,ParameterValues captured)
    {
        SqlNode node;
        if(original is CastNode) node=SqlSemanticBuilder.ExplicitCast(input,source,target.Descriptor);
        else if(original is TryCastNode) node=SqlSemanticBuilder.TryCastOperand(input,source,target.Descriptor);
        else
        {
            SqlSemanticBuilder.RequireMatch(source,target.Descriptor,"Coerce.Type",allowNullablePair:true);
            if(source.Nullability!=SqlNullability.NonNull && target.Descriptor.Nullability==SqlNullability.NonNull)throw SqlSemanticBuilder.TypeMismatch("Coerce.Nullability");
            node=SqlSemanticBuilder.Nullability(input,target.Descriptor,SqlSemanticBuilder.EffectiveConversion(input));
        }
        return new(target,node,captured);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static TryCastNode TryCastOperand(SqlNode value,SqlTypeDescriptor source,SqlTypeDescriptor target)
    {
        if (target.Nullability != SqlNullability.Nullable ||
            target.Facets != new TypeFacets() || source.Facets.Domain is not null ||
            source.Id.Value != "text" || target.Id.Value is not ("int16" or "int32" or "int64"))
            throw SqlSemanticBuilder.UnsupportedType("TryCast.Type");
        string? conversion = target.Id.Value switch
        {
            "int16" => "cast.int16.checked",
            "int32" => "cast.int32.checked",
            _ => null
        };
        return new(value,source,target,conversion);
    }
}
