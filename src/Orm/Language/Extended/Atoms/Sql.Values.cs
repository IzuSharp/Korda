namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Uses the receiving mutation column's SQL DEFAULT value.</summary>
    public static Field<T> DefaultValue<T>(SqlType<T> type) => new(type, new DefaultNode(type.Descriptor), ParameterValues.Empty);

    /// <summary>Uses a field as the type witness for the receiving mutation column's DEFAULT.</summary>
    public static Field<T> DefaultValue<T>(Field<T> type) => DefaultValue(type.Type);

    /// <summary>Creates a structural typed NULL explicitly cast to a nullable SQL type.</summary>
    public static Field<T> CastNull<T>(SqlType<T> type)
    {
        if (type.Descriptor.Nullability != SqlNullability.Nullable)
            throw SqlSemanticBuilder.TypeMismatch("CastNull.Result");
        return new(type, new CastNode(new LiteralNode(new TypedLiteral.NullValue(), type.Descriptor), type.Descriptor, null),
            ParameterValues.Empty);
    }

    /// <summary>Uses a field as the nullable target type for a cast NULL.</summary>
    public static Field<T> CastNull<T>(Field<T> type) => CastNull(type.Type);

    /// <summary>Reinterprets a field's compatible declared result without emitting SQL CAST.</summary>
    public static Field<TResult> Coerce<T,TResult>(Field<T> value, SqlType<TResult> type)
    {
        SqlSemanticBuilder.RequireMatch(value.TypeDescriptor, type.Descriptor, "Coerce.Type", allowNullablePair: true);
        if (value.TypeDescriptor.Nullability != SqlNullability.NonNull && type.Descriptor.Nullability == SqlNullability.NonNull)
            throw SqlSemanticBuilder.TypeMismatch("Coerce.Nullability");
        return ExpressionOperand.WithType(type, value);
    }

    /// <summary>Uses only the type metadata of the second operand to coerce the first.</summary>
    public static Field<TResult> Coerce<T,TResult>(Field<T> value, Field<TResult> type) => Coerce(value, type.Type);

    /// <summary>Casts a scalar field to a supported SQL target, yielding NULL on invalid input.</summary>
    public static Field<TResult> TryCast<T,TResult>(Field<T> value, SqlType<TResult> type)
    {
        if (type.Descriptor.Nullability != SqlNullability.Nullable ||
            type.Descriptor.Facets != new TypeFacets() || value.TypeDescriptor.Facets.Domain is not null ||
            value.TypeDescriptor.Id.Value != "text" || type.Descriptor.Id.Value is not ("int16" or "int32" or "int64"))
            throw SqlSemanticBuilder.UnsupportedType("TryCast.Type");
        string? conversion = type.Descriptor.Id.Value switch
        {
            "int16" => "cast.int16.checked",
            "int32" => "cast.int32.checked",
            _ => null
        };
        return new(type, new TryCastNode(value.Node, value.TypeDescriptor, type.Descriptor, conversion), value.Captured);
    }

    /// <summary>Captures the source value once and returns SQL NULL on invalid input.</summary>
    public static Field<TResult> TryCast<T,TResult>(T value, SqlType<T> source, SqlType<TResult> target) =>
        TryCast(ExpressionOperand.Capture(value, source), target);

    /// <summary>Escapes wildcard and escape characters using the pinned SQL LIKE convention.</summary>
    public static string Escape(string value, char escape)
    {
        ArgumentNullException.ThrowIfNull(value);
        AtomSemantics.ValidateEscape(escape);
        var token = escape.ToString();
        return value.Replace(token, token + token, StringComparison.Ordinal)
            .Replace("%", token + "%", StringComparison.Ordinal).Replace("_", token + "_", StringComparison.Ordinal);
    }

    /// <summary>Escapes a SQL field for literal text matching with a structural escape character.</summary>
    public static Field<string> Escape(Field<string> value, char escape)
    {
        AtomSemantics.ValidateEscape(escape);
        var token = escape.ToString();
        Field<string> Text(string text) => Literal(text, SqlTypes.Text);
        return Replace(Replace(Replace(value, Text(token), Text(token + token)),
            Text("%"), Text(token + "%")), Text("_"), Text(token + "_"));
    }
}
