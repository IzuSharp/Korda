namespace Korda.Orm;

/// <summary>A statically registered physical storage type and its two-way logical conversion.</summary>
public sealed class SqlFieldBinding<TStore, T>
{
    /// <summary>The physical and logical conversion supplied by the schema.</summary>
    public StaticConversion<TStore,T> Conversion { get; }
    internal SqlFieldBinding(StaticConversion<TStore,T> conversion) => Conversion = conversion;

    /// <summary>Converts one logical input and freezes it into a scalar slot of the physical type.</summary>
    public Field<TStore> Bind(T value) => Sql.Value(Conversion.ConvertToStore(value), Conversion.StoreType);

    /// <summary>Converts a result after its registered physical reader has decoded it.</summary>
    public T Read(TStore value) => Conversion.ConvertFromStore(value);
}

/// <summary>Exposes the static conversion and binding of a typed field.</summary>
public static class TypedBindings
{
    /// <summary>Reads the identity conversion of an unconverted SQL field.</summary>
    public static StaticConversion<T,T> GetConverter<T>(this Field<T> field)
    {
        if (SqlSemanticBuilder.EffectiveConversion(field.Node) is not null) throw SqlSemanticBuilder.TypeMismatch("Field.Converter");
        var policy = field.TypeDescriptor.Nullability == SqlNullability.Nullable ? NullConversionPolicy.Propagate : NullConversionPolicy.Reject;
        return StaticConversion<T,T>.Create("identity." + field.TypeDescriptor.Id.Value, field.Type, field.Type, value => value, value => value, policy);
    }

    /// <summary>Checks the original field conversion against its registered closed implementation.</summary>
    public static StaticConversion<TStore,T> GetConverter<TStore,T>(this Field<T> field, StaticConversion<TStore,T> registered)
    {
        ArgumentNullException.ThrowIfNull(registered);
        if (field.TypeDescriptor != registered.UserType.Descriptor || SqlSemanticBuilder.EffectiveConversion(field.Node) != registered.Id)
            throw SqlSemanticBuilder.TypeMismatch("Field.Converter");
        return registered;
    }

    /// <summary>Gets the identity binding for a field using its registered physical carrier.</summary>
    public static SqlFieldBinding<T,T> GetBinding<T>(this Field<T> field) => new(field.GetConverter());

    /// <summary>Gets the two-way binding after checking its declared conversion identity.</summary>
    public static SqlFieldBinding<TStore,T> GetBinding<TStore,T>(this Field<T> field, StaticConversion<TStore,T> registered) =>
        new(field.GetConverter(registered));
}

/// <summary>A closed record represented by consecutive physical columns of a flat projection.</summary>
public sealed class SqlEmbeddableType<TRow>
{
    /// <summary>The original field order, descriptors, result mapping and captures.</summary>
    public Projection<TRow> Projection { get; }
    internal SqlEmbeddableType(Projection<TRow> projection)
    {
        SqlSemanticBuilder.RequireFlat(projection.Shape, projection.Fields.Length);
        if (projection.Fields.IsEmpty) throw new KordaOrmException("KORM-QUERY-002", "Embeddable", "An embedded record needs at least one physical field.");
        Projection = projection;
    }

    /// <summary>Selects the underlying physical columns with their declared CLR record projection.</summary>
    public Query<TRow> Select() => Sql.Select(Projection);
}

/// <summary>Distinguishes a physically flattened record from a scalar SQL type.</summary>
public static class EmbeddableTypes
{
    /// <summary>Declares a flat record whose fields remain separate physical SQL columns.</summary>
    public static SqlEmbeddableType<TRow> AsEmbeddable<TRow>(this Projection<TRow> fields) => new(fields);

    /// <summary>Tests a closed flattened record declaration.</summary>
    public static bool IsEmbeddable<TRow>(this SqlEmbeddableType<TRow> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return true;
    }

    /// <summary>Scalar SQL type declarations occupy a single physical column.</summary>
    public static bool IsEmbeddable<T>(this SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return false;
    }
}
