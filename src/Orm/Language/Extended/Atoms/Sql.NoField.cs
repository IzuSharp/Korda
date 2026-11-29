namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Omits an optional field clause, or projects SQL NULL with a nullable text result.</summary>
    public static Field<string?> NoField() => Omitted(SqlTypes.NullableText);

    /// <summary>Uses the nullable descriptor of the predefined value carrier for a projected NULL.</summary>
    public static Field<T?> NoField<T>() where T : struct => NoField(GetDataType<T>());

    /// <summary>Uses the closed reference carrier for a projected NULL.</summary>
    public static Field<T?> NoFieldReference<T>() where T : class? => NoFieldReference(GetDataType<T>());

    /// <summary>Uses the nullable form of a declared SQL value type.</summary>
    public static Field<T?> NoField<T>(SqlType<T> type) where T : struct => Omitted(SqlTypes.Nullable(type));

    /// <summary>Preserves an already nullable SQL value type.</summary>
    public static Field<T?> NoField<T>(SqlType<T?> type) where T : struct => Omitted(type);

    /// <summary>Uses the nullable form of the reference type.</summary>
    public static Field<T?> NoFieldReference<T>(SqlType<T> type) where T : class? => Omitted(SqlTypes.NullableReference(type));

    /// <summary>Uses only the value field's type, independently of the field's captured values.</summary>
    public static Field<T?> NoField<T>(Field<T> field) where T : struct => NoField(field.Type);

    /// <summary>Uses only the nullable field's SQL type.</summary>
    public static Field<T?> NoField<T>(Field<T?> field) where T : struct => NoField(field.Type);

    /// <summary>Uses the nullable SQL type of the reference field.</summary>
    public static Field<T?> NoFieldReference<T>(Field<T> field) where T : class? => NoFieldReference(field.Type);

    private static Field<T> Omitted<T>(SqlType<T> type) =>
        new(type, new LiteralNode(new TypedLiteral.NullValue(), type.Descriptor) { IsOmittedField = true }, ParameterValues.Empty);
}
