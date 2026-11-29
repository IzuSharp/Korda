namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Returns the sole field unchanged, or uses COALESCE on two or more fields.</summary>
    public static Field<T> FirstNonNull<T>(Field<T> first,params Field<T>[] remaining)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(remaining);
        return remaining.Length==0?first:Coalesce([first,..remaining]);
    }

    /// <summary>Captures the supplied values once, preserving the single-value COALESCE identity.</summary>
    public static Field<T> FirstNonNull<T>(T first,params T[] remaining)
    {
        ArgumentNullException.ThrowIfNull(remaining);
        var type=GetDataType<T>();
        return FirstNonNull(Value(first,type),remaining.Select(v=>Value(v,type)).ToArray());
    }
}
