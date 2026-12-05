using System.Text;
using System.Text.Json;

namespace Korda.Orm;

/// <summary>One validated SQL JSON value with privately owned UTF-8 content.</summary>
public readonly struct JsonText
{
    private const int MaxBytes = 1_048_576;
    private static readonly UTF8Encoding Encoding = new(false, true);
    private readonly byte[]? bytes;

    private JsonText(byte[] validated) => bytes = validated;

    private byte[] Content => bytes ?? throw new KordaOrmException("KORM-TYPE-001", "JSON", "The JSON value is uninitialized.");

    internal ReadOnlyMemory<byte> ValidatedUtf8 => Content;

    internal bool IsValidPostgreSqlJsonbInput() => PostgreSqlJsonbInput.Accepts(Content);

    /// <summary>Returns an independent read-only copy of this JSON document's UTF-8 bytes.</summary>
    public ReadOnlyMemory<byte> Utf8 => Content.AsSpan().ToArray();

    /// <summary>Validates and stores one JSON value using strict UTF-8 encoding.</summary>
    public static JsonText Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        try
        {
            if (Encoding.GetByteCount(text) > MaxBytes) throw Invalid();
            return Validate(Encoding.GetBytes(text));
        }
        catch (EncoderFallbackException error) { throw Invalid(error); }
    }

    /// <summary>Copies and validates a single UTF-8 JSON value within the byte and depth budgets.</summary>
    public static JsonText ParseUtf8(ReadOnlySpan<byte> utf8)
    {
        if (utf8.Length > MaxBytes) throw Invalid();
        return Validate(utf8.ToArray());
    }

    private static JsonText Validate(byte[] input)
    {
        try
        {
            // The structural reader can skip unescaped string bytes without decoding them.
            Encoding.GetCharCount(input);
            var reader = new Utf8JsonReader(input, new JsonReaderOptions { MaxDepth = 64 });
            if (!reader.Read()) throw Invalid();
            do
            {
                // Force validation of escaped UTF-16 surrogate pairs as well as UTF-8 source bytes.
                if (reader.ValueIsEscaped && reader.TokenType is JsonTokenType.String or JsonTokenType.PropertyName)
                    _ = reader.GetString();
            } while (reader.Read());
        }
        catch (JsonException error) { throw Invalid(error); }
        catch (DecoderFallbackException error) { throw Invalid(error); }
        catch (InvalidOperationException error) { throw Invalid(error); }
        return new(input);
    }

    private static KordaOrmException Invalid(Exception? error = null) =>
        new("KORM-TYPE-002", "JSON", "JSON is invalid or exceeds the declared byte or depth budget.", error);

    /// <summary>Returns the original validated JSON text.</summary>
    public override string ToString() => Encoding.GetString(Content);
}
