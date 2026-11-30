using System.Collections.Immutable;
using System.Data;

namespace Korda.Orm.Execution;

/// <summary>An immutable bag of typed parameters captured independently of a connection.</summary>
public sealed class RawParameters
{
    internal ImmutableArray<RawParameterCell> Cells { get; }
    private RawParameters(ImmutableArray<RawParameterCell> cells) => Cells = cells;

    /// <summary>An empty parameter list.</summary>
    public static RawParameters Empty { get; } = new([]);

    /// <summary>Captures one named input.</summary>
    public RawParameters With<T>(string name, SqlType<T> type, T value)
        => Append(Name(name), 0, type, value, ParameterDirection.Input, null);

    /// <summary>Captures one input with an explicit one-based position.</summary>
    public RawParameters WithPosition<T>(int oneBasedOrdinal, SqlType<T> type, T value)
    {
        if (oneBasedOrdinal < 1) throw PositionError();
        return Append("", oneBasedOrdinal, type, value, ParameterDirection.Input, null);
    }

    /// <summary>Adds a single-use destination for a procedure output.</summary>
    public RawParameters WithOutput<T>(string name, SqlType<T> type, OutputValue<T> destination)
        => Append(Name(name), 0, type, default!, ParameterDirection.Output, ExecutionArgument.NotNull(destination));

    /// <summary>Captures the input and its single-use output destination.</summary>
    public RawParameters WithInputOutput<T>(string name, SqlType<T> type, T input, OutputValue<T> destination)
        => Append(Name(name), 0, type, input, ParameterDirection.InputOutput, ExecutionArgument.NotNull(destination));

    /// <summary>Captures a sequence of parameters and closes the builder.</summary>
    public static RawParameters Build(Action<RawParameterBuilder> add)
    {
        ArgumentNullException.ThrowIfNull(add);
        var builder = new RawParameterBuilder();
        try { add(builder); return builder.Parameters.Completed(); }
        finally { builder.Close(); }
    }

    private static string Name(string name)
    {
        if (string.IsNullOrEmpty(name) || !(char.IsAsciiLetter(name[0]) || name[0] == '_') ||
            name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_')) throw NameError();
        return name;
    }

    private RawParameters Append<T>(string name, int position, SqlType<T> type, T value,
        ParameterDirection direction, OutputValue<T>? output)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (Cells.Length != 0 && (position == 0) != (Cells[0].Position == 0)) throw PositionError();
        if (position == 0 && Cells.Any(c => c.Name == name)) throw NameError();
        if (position != 0 && Cells.Any(c => c.Position == position)) throw PositionError();
        if (output is not null && Cells.Any(c => ReferenceEquals(c.Output, output)))
            throw new KordaOrmException("KORM-EXEC-OUTPUT", "Capture", "An output destination occurs twice.");
        var captured = direction == ParameterDirection.Output ? default : ParameterCapture.Capture(type, value);
        return new(Cells.Add(new RawParameterCell<T>(name, position, type, captured, direction, output)));
    }

    internal RawParameters Completed()
    {
        if (Cells.Length == 0 || Cells[0].Position == 0) return this;
        var ordered = Cells.Sort(static (a, b) => a.Position.CompareTo(b.Position));
        if (ordered[^1].Position != ordered.Length) throw PositionError();
        return new(ordered);
    }

    internal static KordaOrmException NameError() => new("KORM-RAW-002", "Capture", "Invalid or duplicate Raw parameter name.");
    internal static KordaOrmException PositionError() => new("KORM-RAW-004", "Capture", "Invalid or unsupported Raw parameter style or position.");
}
