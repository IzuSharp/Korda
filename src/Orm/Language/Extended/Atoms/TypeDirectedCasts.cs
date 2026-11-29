namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Casts a field to the predefined SQL type identified by a closed CLR result carrier.</summary>
    public static Field<TResult> Cast<TResult>(IField field)
    {
        var source = QueryProjection.Payload(field);
        var target = GetDataType<TResult>();
        return new(target, SqlSemanticBuilder.ExplicitCast(source.Node, field.TypeDescriptor, target.Descriptor), source.Captured);
    }

    /// <summary>Captures a source value and casts it to a predefined SQL result carrier.</summary>
    public static Field<TResult> Cast<T,TResult>(T value) => Cast(ExpressionOperand.Capture(value, GetDataType<T>()), GetDataType<TResult>());

    /// <summary>Coerces compatible SQL metadata to the predefined result carrier without emitting SQL CAST.</summary>
    public static Field<TResult> Coerce<TResult>(IField field)
    {
        var source = QueryProjection.Payload(field);
        var target = GetDataType<TResult>();
        SqlSemanticBuilder.RequireMatch(field.TypeDescriptor, target.Descriptor, "Coerce.Type", allowNullablePair: true);
        if (field.TypeDescriptor.Nullability != SqlNullability.NonNull && target.Descriptor.Nullability == SqlNullability.NonNull)
            throw SqlSemanticBuilder.TypeMismatch("Coerce.Nullability");
        return ExpressionOperand.WithType(target, source);
    }

    /// <summary>Captures a scalar and applies a compatible predefined result carrier.</summary>
    public static Field<TResult> Coerce<T,TResult>(T value) => Coerce(ExpressionOperand.Capture(value, GetDataType<T>()), GetDataType<TResult>());
}
