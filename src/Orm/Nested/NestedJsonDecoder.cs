using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Unicode;

namespace Korda.Orm;

/// <summary>Reads one positional row, starting and ending on its array delimiters.</summary>
public delegate T NestedElementReader<T>(ref Utf8JsonReader reader, NestedReadContext context);

/// <summary>The original transport bytes and the declared shape for the current decoding operation.</summary>
public sealed record NestedReadContext(ReadOnlyMemory<byte> Payload, NestedShapeDescriptor Shape,
    string Path, int RemainingDepth)
{
    /// <summary>Enters a nested logical member while preserving the original payload.</summary>
    public NestedReadContext Child(NestedShapeDescriptor shape, string member)
    {
        var child = new NestedReadContext(Payload, shape, Path + "." + member,
            Math.Min(RemainingDepth - 1, shape.Budget.MaxDepth));
        if (child.RemainingDepth <= 0) throw NestedDiagnostics.Budget(child);
        return child;
    }
}

/// <summary>Decodes a bounded positional collection using a statically selected element reader.</summary>
public static class NestedJsonDecoder
{
    /// <summary>Reads one complete owned UTF-8 collection, including the final trailing-whitespace check.</summary>
    public static ImmutableArray<T> ReadCollection<T>(ReadOnlyMemory<byte> utf8,
        NestedReadContext context, NestedElementReader<T> readElement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(readElement);
        if (!utf8.Equals(context.Payload)) throw NestedDiagnostics.Payload(context);
        var limits = context.Shape.Budget;
        if (utf8.Length > limits.MaxBytes || context.RemainingDepth != limits.MaxDepth)
            throw NestedDiagnostics.Budget(context);
        if (!Utf8.IsValid(utf8.Span)) throw NestedDiagnostics.Payload(context);
        var reader = new Utf8JsonReader(utf8.Span, new JsonReaderOptions { MaxDepth = limits.MaxDepth });
        try
        {
            if (!reader.Read()) throw NestedDiagnostics.Payload(context);
            var elements = ReadCollectionValue(ref reader, context, readElement);
            if (reader.Read()) throw NestedDiagnostics.Payload(context);
            return elements;
        }
        catch (JsonException ex)
        {
            if (DepthExceeded(ref reader, utf8.Span, limits.MaxDepth))
                throw NestedDiagnostics.Budget(context);
            throw NestedDiagnostics.Payload(context, ex);
        }
    }

    /// <summary>Reads a collection on the current reader and leaves it on the closing delimiter.</summary>
    public static ImmutableArray<T> ReadCollectionValue<T>(ref Utf8JsonReader reader,
        NestedReadContext context, NestedElementReader<T> readElement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(readElement);
        if (context.RemainingDepth <= 0) throw NestedDiagnostics.Budget(context);
        if (reader.TokenType == JsonTokenType.StartObject)
            ReadError(ref reader, context);
        if (reader.TokenType != JsonTokenType.StartArray) throw NestedDiagnostics.Payload(context);
        int depth = reader.CurrentDepth;
        var result = ImmutableArray.CreateBuilder<T>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray && reader.CurrentDepth == depth)
                return result.ToImmutable();
            if (reader.TokenType != JsonTokenType.StartArray) throw NestedDiagnostics.Payload(context);
            if (result.Count >= context.Shape.Budget.MaxItems) throw NestedDiagnostics.Budget(context);
            T value;
            try
            {
                value = readElement(ref reader, context);
            }
            catch (Exception ex) when (ex is FormatException or InvalidOperationException or OverflowException)
            {
                throw NestedDiagnostics.Payload(context, ex);
            }
            if (reader.TokenType != JsonTokenType.EndArray || reader.CurrentDepth != depth + 1)
                throw NestedDiagnostics.Payload(context);
            result.Add(value);
        }
        throw NestedDiagnostics.Payload(context);
    }

    private static void ReadError(ref Utf8JsonReader reader, NestedReadContext context)
    {
        if (reader.Read() && reader.TokenType == JsonTokenType.PropertyName && reader.ValueTextEquals("$korda_error"u8)
            && reader.Read() && reader.TokenType == JsonTokenType.String && reader.ValueTextEquals("nested-budget"u8)
            && reader.Read() && reader.TokenType == JsonTokenType.EndObject)
            throw NestedDiagnostics.Budget(context);
        throw NestedDiagnostics.Payload(context);
    }

    // Utf8JsonReader reports malformed input and exhausted depth through the same exception.
    // Only inspect its failing opening delimiter. Whitespace and an intervening comma may
    // still be uncommitted when Read() detects the error.
    private static bool DepthExceeded(ref Utf8JsonReader reader, ReadOnlySpan<byte> bytes, int maxDepth)
    {
        int open = reader.CurrentDepth + (reader.TokenType is JsonTokenType.StartArray or JsonTokenType.StartObject ? 1 : 0);
        if (open < maxDepth) return false;
        var rest = bytes[(int)reader.BytesConsumed..];
        foreach (byte value in rest)
        {
            if (value is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or (byte)',') continue;
            return value is (byte)'[' or (byte)'{';
        }
        return false;
    }
}
