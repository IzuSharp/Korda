using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>An immutable ordered pair of model parts.</summary>
public sealed class SqlModelPair<TFirst,TSecond> where TFirst:class where TSecond:class
{
    /// <summary>The first model part.</summary>
    public TFirst First { get; }
    /// <summary>The second model part.</summary>
    public TSecond Second { get; }
    /// <summary>Constructs a pair with both parts present.</summary>
    public SqlModelPair(TFirst first,TSecond second) =>
        (First,Second)=(first??throw new ArgumentNullException(nameof(first)),second??throw new ArgumentNullException(nameof(second)));
    /// <summary>Replaces the first part while retaining the second.</summary>
    public SqlModelPair<TFirst,TSecond> WithFirst(TFirst first)=>new(first,Second);
    /// <summary>Replaces the second part while retaining the first.</summary>
    public SqlModelPair<TFirst,TSecond> WithSecond(TSecond second)=>new(First,second);
}

/// <summary>A frozen, ordered list of SQL model parts with positional replacement operations.</summary>
public sealed class SqlModelList<T>:IReadOnlyList<T> where T:class
{
    private readonly ImmutableArray<T> items;
    /// <summary>Copies the incoming model parts in order, retaining duplicates.</summary>
    public SqlModelList(IEnumerable<T> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        items=ImmutableArray.CreateRange(parts.ToArray());
        if(items.Any(item=>item is null))throw new ArgumentException("Every model part must be present.",nameof(parts));
    }
    /// <summary>The number of parts.</summary>
    public int Count=>items.Length;
    /// <summary>Gets the part at its zero-based position.</summary>
    public T this[int index]=>items[index];
    /// <summary>The first part when present.</summary>
    public T? First=>items.IsEmpty?null:items[0];
    /// <summary>The last part when present.</summary>
    public T? Last=>items.IsEmpty?null:items[^1];

    /// <summary>Collects the ordered parts into a caller-selected result.</summary>
    public TResult Collect<TResult>(Func<IReadOnlyList<T>,TResult> collector)=>collector(this);
    /// <summary>Appends the supplied parts in their iteration order.</summary>
    public SqlModelList<T> Concat(IEnumerable<T> parts)=>new(items.AddRange(parts));
    /// <summary>Removes the part at the requested position if present.</summary>
    public SqlModelList<T> Remove(int position)=>(uint)position<(uint)Count?new(items.RemoveAt(position)):this;
    /// <summary>Removes the first part if present.</summary>
    public SqlModelList<T> RemoveFirst()=>Remove(0);
    /// <summary>Removes the last part if present.</summary>
    public SqlModelList<T> RemoveLast()=>Remove(Count-1);
    /// <summary>Replaces one existing part. A missing position leaves the list unchanged.</summary>
    public SqlModelList<T> Set(int position,T part)=>(uint)position<(uint)Count?new(items.SetItem(position,part)):this;
    /// <summary>Splices zero or more parts in place of one existing part.</summary>
    public SqlModelList<T> SetAll(int position,IEnumerable<T> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        if((uint)position>=(uint)Count)return this;
        var result=items.ToBuilder();
        result.RemoveAt(position);
        result.InsertRange(position,parts);
        return new(result);
    }
    /// <summary>Enumerates the frozen parts in source order.</summary>
    public IEnumerator<T> GetEnumerator()=>((IEnumerable<T>)items).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
}

/// <summary>Ordered model metadata for a map with unique keys.</summary>
public sealed class SqlModelMap<TKey,TValue> where TKey:class where TValue:class
{
    private readonly SqlModelList<SqlModelPair<TKey,TValue>> entries;
    /// <summary>Freezes the order in which the map enumerates its entries.</summary>
    public SqlModelMap(IReadOnlyDictionary<TKey,TValue> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        entries=new(source.Select(pair=>new SqlModelPair<TKey,TValue>(pair.Key,pair.Value)));
    }
    /// <summary>Gets the ordered immutable key-value pairs.</summary>
    public SqlModelList<SqlModelPair<TKey,TValue>> Tuples=>entries;
}
