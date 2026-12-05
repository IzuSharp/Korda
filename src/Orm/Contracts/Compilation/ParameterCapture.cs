using System;
using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Korda.Orm;

/// <summary>Captures and validates the private values used by runtime and compiled SQL.</summary>
public static class ParameterCapture
{
    /// <summary>Checks the declared SQL facets and snapshots a non-null value exactly once.</summary>
    public static CapturedParameter<T> Capture<T>(SqlType<T> type, T value)
    {
        ArgumentNullException.ThrowIfNull(type);
        ValidateValue(type.Descriptor, value);
        if (value is null)
            return new(type, value);

        var snapshot = type.Snapshot ?? throw new KordaOrmException(
            "KORM-BIND-005", "Capture", "The parameter type has no snapshot policy.");
        T copy;
        try
        {
            copy = snapshot(value);
        }
        catch (Exception error)
        {
            throw new KordaOrmException("KORM-BIND-005", "Capture", "The parameter snapshot policy failed.", error);
        }
        ValidateValue(type.Descriptor, copy);
        return new(type, copy);
    }

    /// <summary>Enumerates and snapshots the elements of one SQL list in order.</summary>
    public static ImmutableArray<CapturedParameter<T>> CaptureList<T>(SqlType<T> type, IEnumerable<T> values)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(values);
        var tokens = ImmutableArray.CreateBuilder<CapturedParameter<T>>();
        foreach (var item in values) tokens.Add(Capture(type, item));
        return tokens.DrainToImmutable();
    }

    /// <summary>Freezes and checks an existing SQL list without snapshotting its tokens again.</summary>
    public static ImmutableArray<CapturedParameter<T>> FreezeList<T>(SqlType<T> type, ImmutableArray<CapturedParameter<T>> tokens)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (tokens.IsDefault) throw Diagnostics.Missing();
        var frozen = ImmutableArray.Create(tokens.AsSpan());
        foreach (var token in frozen)
        {
            if (!token.IsInitialized) throw Diagnostics.Missing();
            if (token.Type.Descriptor != type.Descriptor) throw Diagnostics.Conflict();
        }
        return frozen;
    }

    /// <summary>Enforces the pagination guard at its source operation before capturing the value.</summary>
    public static CapturedParameter<int> NonNegativeInt32(SqlType<int> type, int value, string parameterName)
    {
        if (value < 0)
            throw Diagnostics.Range("KORM-QUERY-001", parameterName, "Pagination requires a nonnegative count.");
        return Capture(type, value);
    }

    /// <summary>Resolves a temporal JSON selector using its already frozen text capture.</summary>
    public static ParameterOccurrence ResolveTemporalPath(in CapturedParameter<string> path, ParameterOccurrence occurrence)
    {
        if (!path.IsInitialized) throw Diagnostics.Missing();
        if (occurrence?.JsonTemporalMember is not { PathSlot: not null, Name: null } member ||
            path.Type.Descriptor.Id.Value != "text" || path.Type.Descriptor.Nullability != SqlNullability.NonNull)
            throw Diagnostics.Conflict();
        bool mysql = occurrence.Constraint == ParameterValueConstraint.MySqlJsonTemporalMember;
        bool checkedScalar = mysql && !member.IsQuery && member.ResultType.Id.Value != "timestamptz";
        if (mysql && !checkedScalar && !SqliteMemberIndexPath.Accepts(path.Value, allowNullCharacter: false, allowArrayWildcard: member.UnwrappedQuery))
            throw new KordaOrmException("KORM-DIALECT-001", "document.mysql-family.json-path.temporal-path",
                "The bound selector is outside the supported MySQL-family temporal path grammar.");
        if (!mysql && !SqliteMemberIndexPath.Accepts(path.Value, allowArrayWildcard: true))
            throw new KordaOrmException("KORM-DIALECT-001", "document.sqlite.json-path.path",
                "The bound SQLite temporal path requires members, nonnegative indices or array wildcards.");
        return occurrence with { JsonTemporalMember = member with { ResolvedPath = path.Value } };
    }

    /// <summary>Checks an already frozen value against one occurrence without invoking its copy policy.</summary>
    public static void Validate<T>(in CapturedParameter<T> value, ParameterOccurrence occurrence)
    {
        ArgumentNullException.ThrowIfNull(occurrence);
        if (!value.IsInitialized)
            throw Diagnostics.Missing();
        if (value.Type.Descriptor != occurrence.Type)
            throw Diagnostics.Conflict();
        ParameterConstraintValidator.Validate(value.Type, value.Value, occurrence);
    }

    internal static void ValidateValue<T>(SqlTypeDescriptor descriptor, T value)
    {
        if (value is null)
        {
            if (descriptor.Nullability == SqlNullability.NonNull)
                throw Diagnostics.Required();
            return;
        }

        var facets = descriptor.Facets;
        if (value is string text)
        {
            var input = text.AsSpan();
            int length = 0;
            while (!input.IsEmpty)
            {
                if (Rune.DecodeFromUtf16(input, out _, out int consumed) != OperationStatus.Done)
                    throw Diagnostics.Facet();
                length++;
                input = input[consumed..];
            }
            if (length > facets.Length)
                throw Diagnostics.Facet();
        }
        else if (value is byte[] bytes && bytes.Length > facets.Length)
            throw Diagnostics.Facet();
        else if (value is decimal number && facets.Precision is int precision)
            ValidateDecimal(number, precision, facets.Scale ?? 0);
        else if (value is DateTime date && descriptor.Id.Value is "timestamp" or "timestamptz")
        {
            var requiredKind = descriptor.Id.Value == "timestamp" ? DateTimeKind.Unspecified : DateTimeKind.Utc;
            if (date.Kind != requiredKind)
                throw Diagnostics.Facet();
            ValidateTicks(date.Ticks, facets.Precision);
        }
        else if (value is DateTimeOffset instant && descriptor.Id.Value == "timestamptz")
        {
            if (instant.Offset != TimeSpan.Zero)
                throw Diagnostics.Facet();
            ValidateTicks(instant.Ticks, facets.Precision);
        }
        else if (value is SqlOffsetTime offsetTime && descriptor.Id.Value == "timetz")
        {
            long quantum = 1;
            for (int p = facets.Precision ?? 6; p < 9; p++) quantum *= 10;
            if (offsetTime.NanosecondsOfDay % quantum != 0)
                throw Diagnostics.Facet();
        }
        else if (value is TimeSpan duration && descriptor.Id.Value == "interval-day-second")
            ValidateTicks(duration.Ticks, facets.Precision ?? 6, maximumPrecision: 7);
        else if (value is TimeOnly time && descriptor.Id.Value == "time")
            ValidateTicks(time.Ticks, facets.Precision);
    }

    private static void ValidateTicks(long ticks, int? precision, int maximumPrecision = 6)
    {
        if (precision is not int places)
            return;
        if (places < 0 || places > maximumPrecision)
            throw Diagnostics.Facet();
        long unit = 1;
        for (int i = places; i < 7; i++)
            unit *= 10;
        if (ticks % unit != 0)
            throw Diagnostics.Facet();
    }

    private static void ValidateDecimal(decimal number, int precision, int scale)
    {
        // Fixed-point formatting avoids exponent expansion and supports the full decimal range.
        Span<char> buffer = stackalloc char[32];
        if (!decimal.Abs(number).TryFormat(buffer, out int written, "0.############################", CultureInfo.InvariantCulture))
            throw Diagnostics.Facet();
        var digits = buffer[..written];
        int point = digits.IndexOf('.');
        int integerDigits = digits[0] == '0' ? 0 : point < 0 ? written : point;
        int fractionalDigits = point < 0 ? 0 : written - point - 1;
        if (integerDigits > precision - scale || fractionalDigits > scale)
            throw Diagnostics.Facet();
    }
}
