namespace Korda.Orm.Execution;

/// <summary>Captures typed inputs and outputs during a single Build callback.</summary>
public sealed class RawParameterBuilder
{
    internal RawParameterBuilder() { }
    private RawParameters? parameters = RawParameters.Empty;
    internal RawParameters Parameters => parameters ?? throw new InvalidOperationException("The parameter builder is closed.");
    internal void Close() => parameters = null;

    /// <summary>Captures one named input.</summary>
    public void Add<T>(string name, SqlType<T> type, T value) => parameters = Parameters.With(name, type, value);
    /// <summary>Captures one positional input.</summary>
    public void AddPosition<T>(int oneBasedOrdinal, SqlType<T> type, T value)
        => parameters = Parameters.WithPosition(oneBasedOrdinal, type, value);
    /// <summary>Adds a procedure output destination.</summary>
    public void AddOutput<T>(string name, SqlType<T> type, OutputValue<T> destination)
        => parameters = Parameters.WithOutput(name, type, destination);
    /// <summary>Captures a procedure input and output destination.</summary>
    public void AddInputOutput<T>(string name, SqlType<T> type, T input, OutputValue<T> destination)
        => parameters = Parameters.WithInputOutput(name, type, input, destination);
}
