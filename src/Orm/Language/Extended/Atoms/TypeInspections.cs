namespace Korda.Orm;

/// <summary>Exposes closed, provider-independent SQL type metadata.</summary>
public static partial class DataTypeOperations
{
    /// <summary>Returns true for nullable and implicitly nullable declarations.</summary>
    public static bool Nullable(this SqlNullability value) => value != SqlNullability.NonNull;

    /// <summary>Returns the explicit SQL nullability of the supplied flag.</summary>
    public static SqlNullability NullabilityOf(bool nullable) => nullable ? SqlNullability.Nullable : SqlNullability.NonNull;

    /// <summary>Gets the field's complete declared SQL data type.</summary>
    public static SqlType<T> GetDataType<T>(this Field<T> field) => field.Type;

    /// <summary>Gets the exact CLR carrier of a field.</summary>
    public static Type GetCarrierType<T>(this Field<T> field) => field.TypeDescriptor.ClrType;

    /// <summary>Gets the exact CLR carrier of the SQL type.</summary>
    public static Type GetCarrierType<T>(this SqlType<T> type) => type.Descriptor.ClrType;

    /// <summary>Gets the identity carrier for an unconverted type.</summary>
    public static Type GetFromType<T>(this SqlType<T> type) => type.Descriptor.ClrType;

    /// <summary>Gets the identity carrier for an unconverted type.</summary>
    public static Type GetToType<T>(this SqlType<T> type) => type.Descriptor.ClrType;

    /// <summary>Gets the storage carrier of an explicit conversion.</summary>
    public static Type GetFromType<TStore,T>(this StaticConversion<TStore,T> conversion) => conversion.StoreType.Descriptor.ClrType;

    /// <summary>Gets the logical carrier of an explicit conversion.</summary>
    public static Type GetToType<TStore,T>(this StaticConversion<TStore,T> conversion) => conversion.UserType.Descriptor.ClrType;

    /// <summary>Constructs a SQL array declaration with this exact element type and ownership policy.</summary>
    public static SqlArrayType<SqlArray<T>,T> Array<T>(this SqlType<T> element) => Sql.ArrayType(element);

    /// <summary>Gets the closed SQL array carrier for this element type.</summary>
    public static Type GetArrayType<T>(this SqlType<T> element) => typeof(SqlArray<T>);

    /// <summary>Gets the declared SQL descriptor of one array element.</summary>
    public static SqlType<T> GetArrayComponentDataType<TArray,T>(this SqlArrayType<TArray,T> array) => array.Element;

    /// <summary>Gets the declared CLR carrier of one array element.</summary>
    public static Type GetArrayComponentType<TArray,T>(this SqlArrayType<TArray,T> array) => array.Element.Descriptor.ClrType;

    /// <summary>Gets the innermost declared SQL element descriptor.</summary>
    public static SqlTypeDescriptor GetArrayBaseDataType<TArray,T>(this SqlArrayType<TArray,T> array) =>
        array.Element.GetArrayBaseDataType();

    /// <summary>Gets the scalar type itself or the innermost declared element descriptor.</summary>
    public static SqlTypeDescriptor GetArrayBaseDataType<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value == "array" ? type.ArrayBaseType ?? throw SqlSemanticBuilder.UnsupportedType("Array.BaseDeclaration") : type.Descriptor;

    /// <summary>Gets the innermost CLR carrier of this type.</summary>
    public static Type GetArrayBaseType<T>(this SqlType<T> type) => type.GetArrayBaseDataType().ClrType;

    /// <summary>Gets the innermost declared CLR element carrier.</summary>
    public static Type GetArrayBaseType<TArray,T>(this SqlArrayType<TArray,T> array) => array.GetArrayBaseDataType().ClrType;

    /// <summary>Tests whether the declared SQL character type is fixed width.</summary>
    public static bool HasFixedLength<T>(this SqlType<T> type) => type.Descriptor.Id.Value is "char" or "nchar";

    /// <summary>Tests the SQL national character families.</summary>
    public static bool IsNString<T>(this SqlType<T> type) => type.Descriptor.Id.Value is "nchar" or "nvarchar" or "longnvarchar" or "nclob";

    /// <summary>Tests the large-object SQL type families.</summary>
    public static bool IsLob<T>(this SqlType<T> type) => type.Descriptor.Id.Value is "blob" or "clob" or "nclob";

    /// <summary>Tests the undifferentiated CLR object carrier.</summary>
    public static bool IsOther<T>(this SqlType<T> type) => type.Descriptor.ClrType == typeof(object);

    /// <summary>Tests for a qualified PostgreSQL enum declaration.</summary>
    public static bool IsEnum<T>(this SqlType<T> type) => type.Descriptor.Id.Value.StartsWith("pg.enum|", StringComparison.Ordinal);

    /// <summary>Tests for the declared SQL spatial carriers.</summary>
    public static bool IsSpatial<T>(this SqlType<T> type) => type.Descriptor.ClrType == typeof(SqlGeometry) || type.Descriptor.ClrType == typeof(SqlGeography);

    /// <summary>Tests for the declared nested collection SQL identity.</summary>
    public static bool IsMultiset<T>(this SqlType<T> type) => type.Descriptor.Id.Value == "nested.collection";

    /// <summary>Tests for a typed named composite record.</summary>
    public static bool IsQualifiedRecord<T>(this SqlType<T> type) => type.Descriptor.Id.Value.StartsWith("pg.composite|", StringComparison.Ordinal);

    /// <summary>Tests for a named user-defined record.</summary>
    public static bool IsUdtRecord<T>(this SqlType<T> type) => type.IsQualifiedRecord();

    /// <summary>Tests for a composite user-defined type.</summary>
    public static bool IsUdt<T>(this SqlType<T> type) => type.IsQualifiedRecord();

    /// <summary>Tests for positional SQL row values or named composite records.</summary>
    public static bool IsRecord<T>(this SqlType<T> type) => type.IsQualifiedRecord() || type.Descriptor.Id.Value == "nested.row";

    /// <summary>Tests whether the type identifies a physical row locator.</summary>
    public static bool IsRowId<T>(this SqlType<T> type) => type.Descriptor.Id.Value == "postgresql.tid";

    /// <summary>Tests associative array support in the pinned SQL type model.</summary>
    public static bool IsAssociativeArray<T>(this SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return false;
    }
}
