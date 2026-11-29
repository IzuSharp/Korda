namespace Korda.Orm;

/// <summary>An opaque, frozen parameter for a statically typed SQL operation.</summary>
public readonly struct CapturedParameter<T>
{
    internal CapturedParameter(SqlType<T> type, T value)
    {
        Type = type;
        Value = value;
        IsInitialized = true;
    }

    internal SqlType<T> Type { get; }
    internal T Value { get; }
    internal bool IsInitialized { get; }
}
