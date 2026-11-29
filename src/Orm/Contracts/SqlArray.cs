using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A one-dimensional SQL array which owns its elements in database sequence order.</summary>
public readonly struct SqlArray<T>
{
    private readonly SqlType<T>? elementType;
    private readonly ImmutableArray<T> values;

    private SqlArray(SqlType<T> type, ImmutableArray<T> values) => (elementType, this.values) = (type, values);

    /// <summary>The SQL type and copy policy of an array element.</summary>
    public SqlType<T> ElementType => elementType ?? throw Uninitialized();

    /// <summary>The number of elements, including SQL NULLs.</summary>
    public int Count => !values.IsDefault ? values.Length : throw Uninitialized();

    /// <summary>Reads an owned element at a zero-based sequence position.</summary>
    public T this[int index] => ParameterCapture.Capture(ElementType, values[index]).Value;

    /// <summary>Enumerates the source once and snapshots each element with the supplied SQL type.</summary>
    public static SqlArray<T> Create(SqlType<T> elementType, IEnumerable<T> values)
    {
        ArgumentNullException.ThrowIfNull(elementType);
        ArgumentNullException.ThrowIfNull(values);
        if (elementType.Snapshot is null)
            throw new KordaOrmException("KORM-BIND-005", "Array", "The array element type requires a snapshot policy.");
        var copy = ImmutableArray.CreateBuilder<T>();
        foreach (var value in values)
            copy.Add(ParameterCapture.Capture(elementType, value).Value);
        return new(elementType, copy.ToImmutable());
    }

    private static KordaOrmException Uninitialized() =>
        new("KORM-TYPE-001", "Array", "The SQL array is uninitialized.");
}
