namespace Korda.Orm;

/// <summary>Distinguishes an indexed binding, a named binding and a structural literal.</summary>
public enum SqlParameterKind
{
    /// <summary>A logical slot without a caller-supplied name.</summary>
    Indexed,
    /// <summary>A logical slot with a caller-supplied diagnostic name.</summary>
    Named,
    /// <summary>A structural literal with no bound slot.</summary>
    Inlined
}

/// <summary>Inspects and replaces immutable SQL parameter expressions.</summary>
public static class ParameterOperations
{
    /// <summary>Gets the declared display name of a named slot.</summary>
    public static string? GetParamName<T>(this Param<T> slot) => slot.IsNamed ? slot.Name : null;

    /// <summary>Gets the declared display name, when the expression references a named slot.</summary>
    public static string? GetParamName<T>(this Field<T> value) => Source(value)?.GetParamName();

    /// <summary>Gets the input direction of a scalar binding.</summary>
    public static RoutineParameterMode GetParamMode<T>(this Param<T> slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        return RoutineParameterMode.Input;
    }

    /// <summary>Gets the input direction of a scalar binding or structural literal.</summary>
    public static RoutineParameterMode GetParamMode<T>(this Field<T> value)
    {
        _ = Source(value);
        return RoutineParameterMode.Input;
    }

    /// <summary>Gets the declared binding kind.</summary>
    public static SqlParameterKind GetParamType<T>(this Param<T> slot) =>
        slot.IsNamed ? SqlParameterKind.Named : SqlParameterKind.Indexed;

    /// <summary>Gets the expression's binding or literal kind.</summary>
    public static SqlParameterKind GetParamType<T>(this Field<T> value) => Source(value)?.GetParamType() ?? SqlParameterKind.Inlined;

    /// <summary>Returns whether a scalar parameter expression is an explicit structural literal.</summary>
    public static bool IsInline<T>(this Field<T> value) => Source(value) is null;

    /// <summary>Returns the logical slot for binding, preserving the caller's declared SQL type.</summary>
    public static Param<T> GetBoundParameter<T>(this Field<T> value) => Source(value) ??
        throw new KordaOrmException("KORM-QUERY-002", "Param", "A structural literal has no logical slot.");

    /// <summary>Replaces the value while preserving the receiver's declared type and binding mode.</summary>
    public static Field<T> WithValue<T>(this Field<T> original, T value)
    {
        var source = Source(original);
        if (source is null) return Sql.Literal(value, original.Type);
        return source.IsNamed ? Sql.Param(source.Name, value, original.Type) : Sql.Value(value, original.Type);
    }

    /// <summary>Applies an explicitly declared conversion before replacing the parameter.</summary>
    public static Field<T> WithConvertedValue<TSource,T>(this Field<T> original, TSource replacement, StaticConversion<TSource,T> conversion)
    {
        if (original.TypeDescriptor != conversion.UserType.Descriptor)
            throw SqlSemanticBuilder.TypeMismatch("Param.Convert");
        return original.WithValue(conversion.ConvertFromStore(replacement));
    }

    private static Param<T>? Source<T>(Field<T> field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field.Node switch
        {
            LiteralNode => null,
            ParameterNode node => new Param<T>(node.Slot, node.DeclaredName ?? "param", field.Type) { IsNamed = node.DeclaredName is not null },
            _ => throw new KordaOrmException("KORM-QUERY-002", "Param", "A scalar parameter or structural literal is required.")
        };
    }
}

public static partial class Sql
{
    /// <summary>Captures the initial value of a named, closed scalar slot.</summary>
    public static Field<T> Param<T>(string name, T value) => Param(name, value, GetDataType<T>());

    /// <summary>Captures the initial value of a named slot using a declared descriptor and snapshot policy.</summary>
    public static Field<T> Param<T>(string name, T value, SqlType<T> type)
    {
        var slot = Param(name, type);
        return new(type, SqlSemanticBuilder.Parameter(slot), ParameterValues.Empty.With(slot, value));
    }

    /// <summary>Checks an erased value against its explicitly declared, closed CLR and SQL type.</summary>
    public static Field<T> ValueAs<T>(object? value, SqlType<T> type) => Value(CheckedCarrier(value, type), type);

    /// <summary>Builds a structural literal from an erased input and its exact type witness.</summary>
    public static Field<T> LiteralAs<T>(object? value, SqlType<T> type) => Literal(CheckedCarrier(value, type), type);

    /// <summary>Captures the output of a declared pure conversion.</summary>
    public static Field<T> ValueAs<TSource,T>(TSource value, StaticConversion<TSource,T> conversion) =>
        Value(conversion.ConvertFromStore(value), conversion.UserType);

    /// <summary>Embeds the result of an explicitly declared pure conversion as a structural literal.</summary>
    public static Field<T> LiteralAs<TSource,T>(TSource value, StaticConversion<TSource,T> conversion) =>
        Literal(conversion.ConvertFromStore(value), conversion.UserType);

    private static T CheckedCarrier<T>(object? value, SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (value is T exact) return exact;
        if (value is null)
        {
            if (type.Descriptor.Nullability != SqlNullability.Nullable) throw Diagnostics.Required();
            return default!;
        }
        throw SqlSemanticBuilder.TypeMismatch("Param.Carrier");
    }
}
