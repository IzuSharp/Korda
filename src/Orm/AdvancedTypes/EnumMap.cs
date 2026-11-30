namespace Korda.Orm;

// Semantic source: jOOQ 3.21.10, org.jooq.Converter (Apache-2.0),
// commit 3c58109e7ab69772de75e640852935ee7e284177. The label map is supplied explicitly.
/// <summary>A case-sensitive, closed mapping between database labels and CLR enum values.</summary>
public sealed class EnumMap<TEnum> where TEnum : struct, Enum
{
    private readonly Dictionary<TEnum,string> labels = new();
    private readonly Dictionary<string,TEnum> values = new(StringComparer.Ordinal);

    private EnumMap(SqlName name, IEnumerable<(TEnum Value, string Label)> pairs)
    {
        Name = name;
        foreach (var (value, label) in pairs)
        {
            if (label is null || label.Contains('\0') || !labels.TryAdd(value, label) || !values.TryAdd(label, value))
                throw AdvancedTypeValidator.Invalid("enum", "labels");
        }
        if (values.Count == 0) throw AdvancedTypeValidator.Invalid("enum", "labels");
        Type = Sql.PostgresType<TEnum>(PostgresTypeFamily.Enum, name, "enum.labels",
            value => { _ = ToLabel(value); return value; }).Type;
    }

    /// <summary>The qualified name of the native database type.</summary>
    public SqlName Name { get; }

    /// <summary>The distinct SQL type and validated snapshot policy.</summary>
    public SqlType<TEnum> Type { get; }

    /// <summary>Copies the supplied pairs once, rejecting duplicate labels or enum aliases.</summary>
    public static EnumMap<TEnum> Create(SqlName name, IEnumerable<(TEnum Value, string Label)> pairs)
    {
        AdvancedTypeValidator.Qualified(name);
        ArgumentNullException.ThrowIfNull(pairs);
        return new(name, pairs);
    }

    /// <summary>Returns the exact database label of a declared enum value.</summary>
    public string ToLabel(TEnum value) => labels.TryGetValue(value, out var label) ? label :
        throw AdvancedTypeValidator.Invalid(Type.Descriptor.Id.Value, "enum.value");

    /// <summary>Returns the enum value for one exact database label.</summary>
    public TEnum FromLabel(string label) => label != null && values.TryGetValue(label, out var value) ? value :
        throw new KordaOrmException("KORM-TYPE-008", "EnumMap",
            $"Database label '{label}' is not declared by enum '{Type.Descriptor.Id.Value}'.");

    /// <summary>Creates a named portable enum-as-text conversion using only the supplied pairs.</summary>
    public StaticConversion<string,TEnum> AsText(string conversionId) =>
        StaticConversion<string,TEnum>.Create(conversionId, SqlTypes.Text, Type, ToLabel, FromLabel);
}
