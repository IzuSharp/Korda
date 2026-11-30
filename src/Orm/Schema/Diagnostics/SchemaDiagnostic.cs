using System;
using System.Linq;
using System.Collections.Immutable;

namespace Korda.Orm.Schema;

/// <summary>The effect of a schema diagnostic on snapshot availability.</summary>
public enum SchemaDiagnosticSeverity
{
    /// <summary>The warning case.</summary>
    Warning,
    /// <summary>The error case.</summary>
    Error,
}

/// <summary>A stable diagnostic with a safe message and JSON pointer.</summary>
public sealed record SchemaDiagnostic(string Code, SchemaDiagnosticSeverity Severity,
    string Message, string JsonPointer, SchemaId? ObjectId = null);

/// <summary>The normalized snapshot when valid, accompanied by its structural diagnostics.</summary>
public sealed record SchemaReadResult
{
    /// <summary>Pairs valid metadata with warnings, or structural failure with error diagnostics.</summary>
    public SchemaReadResult(SchemaSnapshot? Snapshot, ImmutableArray<SchemaDiagnostic> Diagnostics)
    {
        if (Diagnostics.IsDefault || (Snapshot is null) != Diagnostics.Any(static d => d.Severity == SchemaDiagnosticSeverity.Error))
            throw new ArgumentException("A snapshot requires initialized diagnostics without errors.", nameof(Diagnostics));
        this.Snapshot = Snapshot;
        this.Diagnostics = Diagnostics;
    }
    /// <summary>The validated snapshot, if available.</summary>
    public SchemaSnapshot? Snapshot { get; }
    /// <summary>Validation diagnostics in stable order.</summary>
    public ImmutableArray<SchemaDiagnostic> Diagnostics { get; }
    /// <summary>Deconstructs the result into its snapshot and diagnostics.</summary>
    public void Deconstruct(out SchemaSnapshot? snapshot, out ImmutableArray<SchemaDiagnostic> diagnostics)
        => (snapshot, diagnostics) = (Snapshot, Diagnostics);
}

/// <summary>Raised when an invalid in-memory snapshot is supplied for serialization.</summary>
public sealed class SchemaValidationException : Exception
{
    /// <summary>Retains the validation failures without exposing schema values in the message.</summary>
    public SchemaValidationException(ImmutableArray<SchemaDiagnostic> diagnostics)
        : base("Schema validation failed.") => Diagnostics = diagnostics;

    /// <summary>The same diagnostic vocabulary returned by the read API.</summary>
    public ImmutableArray<SchemaDiagnostic> Diagnostics { get; }
}
