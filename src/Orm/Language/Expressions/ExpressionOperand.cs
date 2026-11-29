namespace Korda.Orm;

internal static class ExpressionOperand
{
    internal static Field<T> Capture<T>(T value, SqlType<T> type) =>
        Compilation.CompiledSqlValues.FromCaptured(ParameterCapture.Capture(type, value));

    internal static Field<T> Parameter<T>(Param<T> parameter) =>
        new(parameter.Type, SqlSemanticBuilder.Parameter(parameter.Id, parameter.Type.Descriptor), ParameterValues.Empty);

    internal static SqlType<T> RequireValue<T>(SqlType<T?> type) where T : struct
    {
        var descriptor = type.Descriptor;
        return new(new(descriptor.Id, typeof(T), SqlNullability.NonNull, descriptor.Facets),
            type.Snapshot is { } copy ? item => copy(item) ?? throw Diagnostics.Required() : null);
    }

    internal static SqlType<T> RequireReference<T>(SqlType<T?> type) where T : class =>
        new(type.Descriptor with { Nullability = SqlNullability.NonNull },
            type.Snapshot is { } copy ? item => copy(item) ?? throw Diagnostics.Required() : null);

    internal static Field<T> WithType<T>(SqlType<T> type, IFieldPayload field) =>
        new(type, SqlSemanticBuilder.Nullability(field.Node, type.Descriptor,
            SqlSemanticBuilder.EffectiveConversion(field.Node)), field.Captured);
}

public static partial class Sql
{
    /// <summary>Declares a caller-bound scalar with a fresh logical identity.</summary>
    public static Param<T> Param<T>(string name, SqlType<T> type) => new(name, type);

    /// <summary>Declares a caller-bound list with a fresh logical identity.</summary>
    public static ListParam<T> ListParam<T>(string name, SqlType<T> elementType) => new(name, elementType);

    /// <summary>Embeds a structural SQL literal of the declared type.</summary>
    public static Field<T> Literal<T>(T value, SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        TypedLiteral? literal = null;
        CreateDocumentLiteral(value, type, ref literal);
        return new(type, SqlSemanticBuilder.Literal(literal ?? LiteralValue.Create(value, type), type.Descriptor), ParameterValues.Empty);
    }

    static partial void CreateDocumentLiteral<T>(T value, SqlType<T> type, ref TypedLiteral? literal);
}
