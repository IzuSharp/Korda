namespace Korda.Orm;

/// <summary>A validated JSON value intended for PostgreSQL's distinct JSONB SQL type.</summary>
public readonly struct JsonbText
{
    private readonly JsonText json;

    private JsonbText(JsonText json) => this.json = json;

    internal bool IsValidPostgreSqlJsonbInput() => json.IsValidPostgreSqlJsonbInput();

    /// <summary>Returns an independent copy of the validated UTF-8 content.</summary>
    public ReadOnlyMemory<byte> Utf8 => json.Utf8;

    /// <summary>Constructs a JSONB value from one complete JSON value.</summary>
    public static JsonbText Parse(string text) => new(JsonText.Parse(text));

    /// <summary>Constructs a JSONB value from one complete UTF-8 JSON value.</summary>
    public static JsonbText ParseUtf8(ReadOnlySpan<byte> utf8) => new(JsonText.ParseUtf8(utf8));

    /// <summary>Returns the validated text of this value.</summary>
    public override string ToString() => json.ToString();
}
