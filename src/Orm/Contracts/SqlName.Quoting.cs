using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Korda.Orm;

/// <summary>The explicit quoting instruction for an identifier or its component segments.</summary>
public enum SqlNameQuoting
{
    /// <summary>Uses the standard dialect quoting policy.</summary>
    Default,
    /// <summary>Quotes the segment explicitly.</summary>
    Quoted,
    /// <summary>Emits a validated bare identifier.</summary>
    Unquoted,
    /// <summary>Emits a validated bare system identifier.</summary>
    System,
    /// <summary>Different segments use different instructions.</summary>
    Mixed
}

public sealed partial record SqlName
{
    private readonly ImmutableArray<SqlNameQuoting> quoting;

    internal SqlName(ImmutableArray<string> segments, ImmutableArray<SqlNameQuoting> modes) : this(segments)
    {
        if (modes.Length != segments.Length)
            throw Diagnostics.Argument("KORM-SCOPE-002", "Name.Quoting", "Each name segment requires a quoting instruction.");
        quoting = Frozen.Copy(modes);
        ValidateModes(Segments);
    }

    private ImmutableArray<string> ValidateReplacement(ImmutableArray<string> segments)
    {
        var frozen = Validate(segments);
        ValidateModes(frozen);
        return frozen;
    }

    private void ValidateModes(ImmutableArray<string> segments)
    {
        if (quoting.IsDefault) return;
        if (quoting.Length != segments.Length)
            throw Diagnostics.Argument("KORM-SCOPE-002", "Name.Quoting", "Changing the segment count requires new quoting instructions.");
        for (int i = 0; i < segments.Length; i++)
            if (IsBare(i)) ValidateBare(segments[i]);
    }

    private static void ValidateBare(string segment)
    {
        bool first = true;
        foreach (var rune in segment.EnumerateRunes())
        {
            bool continuation = !first && (Rune.IsDigit(rune) ||
                Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark);
            if (rune.Value != '_' && !Rune.IsLetter(rune) && !continuation)
                throw Diagnostics.Argument("KORM-SCOPE-002", "Name.Unquoted", "A bare segment must be a single identifier beginning with a letter or underscore.");
            first = false;
        }
    }

    internal SqlNameQuoting Mode(int index) => quoting.IsDefault ? SqlNameQuoting.Default : quoting[index];
    internal bool IsBare(int index) => Mode(index) is SqlNameQuoting.Unquoted or SqlNameQuoting.System;

    internal SqlName SetMode(SqlNameQuoting mode) =>
        new(Segments, [.. Enumerable.Repeat(mode, Segments.Length)]);

    internal SqlName Slice(int start, int count) => quoting.IsDefault
        ? new(Segments.Slice(start, count))
        : new(Segments.Slice(start, count), quoting.Slice(start, count));

    internal SqlName Concat(SqlName other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var parts = Segments.AddRange(other.Segments);
        if (quoting.IsDefault && other.quoting.IsDefault) return new(parts);
        return new(parts, [.. Enumerable.Range(0, Segments.Length).Select(Mode),
                           .. Enumerable.Range(0, other.Segments.Length).Select(other.Mode)]);
    }

}
