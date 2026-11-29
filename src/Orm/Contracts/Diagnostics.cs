using System;

namespace Korda.Orm;

/// <summary>Describes a failed ORM operation using stable diagnostic metadata.</summary>
public sealed class KordaOrmException : Exception
{
    /// <summary>Constructs an error without embedding parameter values in its message.</summary>
    public KordaOrmException(string code, string operation, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
        Operation = operation;
    }

    /// <summary>The stable Korda diagnostic code.</summary>
    public string Code { get; }
    /// <summary>The operation that detected the error.</summary>
    public string Operation { get; }
    /// <summary>The logical expression path, when available.</summary>
    public string? ExpressionPath { get; init; }
    /// <summary>The zero-based result column, when available.</summary>
    public int? ColumnOrdinal { get; init; }
    /// <summary>The declared result alias, when available.</summary>
    public string? ColumnAlias { get; init; }
    /// <summary>The SQL profile in effect, when available.</summary>
    public SqlProfile? Profile { get; init; }
}

internal static class Diagnostics
{
    internal static ArgumentException Argument(string code, string name, string message) =>
        new ArgumentException(message, name) { Data = { ["KordaCode"] = code } };

    internal static ArgumentOutOfRangeException Range(string code, string name, string message) =>
        new ArgumentOutOfRangeException(name, message) { Data = { ["KordaCode"] = code } };

    internal static KordaOrmException Missing() => new("KORM-BIND-001", "Bind", "A required parameter is missing.");
    internal static KordaOrmException Conflict() => new("KORM-BIND-002", "Bind", "A parameter has conflicting identity, shape, or type.");
    internal static KordaOrmException Count() => new("KORM-BIND-003", "Bind", "The expanded list length differs from the template.");
    internal static KordaOrmException Required() => new("KORM-BIND-004", "Capture", "A required parameter cannot hold NULL.");
    internal static KordaOrmException Facet() => new("KORM-BIND-005", "Capture", "The parameter does not fit its declared SQL facets.");
}
