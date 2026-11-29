namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Captures a scalar with its statically registered CLR-to-SQL carrier.</summary>
    public static Field<T> Value<T>(T value) => ExpressionOperand.Capture(value, GetDataType<T>());

    /// <summary>Embeds a structural literal with a registered CLR-to-SQL carrier.</summary>
    public static Field<T> Literal<T>(T value) => Literal(value, GetDataType<T>());

    /// <summary>Embeds a single character as a structural SQL text literal.</summary>
    public static Field<string> Literal(char value) => Literal(value.ToString(), SqlTypes.Text);

    /// <summary>Uses the default of a mutation column with a predefined closed SQL carrier.</summary>
    public static Field<T> DefaultValue<T>() => DefaultValue(GetDataType<T>());

    /// <summary>Constructs SQL NULL cast to a predefined nullable scalar carrier.</summary>
    public static Field<T?> CastNull<T>() where T : struct => CastNull(SqlTypes.Nullable(GetDataType<T>()));

    /// <summary>Constructs SQL NULL cast to a predefined nullable reference carrier.</summary>
    public static Field<T?> CastNullReference<T>() where T : class => CastNull(ReferenceResult(GetDataType<T>()));

    /// <summary>Declares a named binding using a predefined closed SQL carrier.</summary>
    public static Param<T> Param<T>(string name) => Param(name, GetDataType<T>());

    /// <summary>Declares an anonymous binding with a predefined closed SQL carrier.</summary>
    public static Param<T> Param<T>() => Param(GetDataType<T>());
}
