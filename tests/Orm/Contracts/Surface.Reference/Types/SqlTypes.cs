namespace Korda.Orm;

public static class SqlTypes
{
    public static SqlType<T> Define<T>(SqlTypeDescriptor descriptor) => throw null!;
    public static SqlType<T> Define<T>(SqlTypeDescriptor descriptor, Func<T, T> snapshot) => throw null!;
    public static SqlType<T> Define<T>(SqlTypeDescriptor descriptor, SqlType<T> snapshotSource) => throw null!;
    public static SqlType<T?> Nullable<T>(SqlType<T> type) where T : struct => throw null!;
    public static SqlType<T?> NullableReference<T>(SqlType<T> type) where T : class => throw null!;
    public static SqlType<int> Int32 => throw null!;
    public static SqlType<long> Int64 => throw null!;
    public static SqlType<long?> NullableInt64 => throw null!;
    public static SqlType<string> Text => throw null!;
    public static SqlType<bool> Boolean => throw null!;
}
