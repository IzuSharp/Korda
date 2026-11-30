namespace Korda.Orm;

public static partial class Sql
{
    static partial void CreateDocumentLiteral<T>(T value, SqlType<T> type, ref TypedLiteral? literal)
    {
        // Preserve the precise declared document ID alongside its original UTF-8
        // text payload. A foreign SQL type sharing a CLR carrier keeps its own grammar.
        string? text = value switch
        {
            JsonText json when type.Descriptor.Id.Value == "json" => json.ToString(),
            JsonbText json when type.Descriptor.Id.Value == "pg.jsonb" => json.ToString(),
            SqlXml xml when type.Descriptor.Id.Value == "xml" => xml.Data,
            _ => null
        };
        if (text is null) return;
        ParameterCapture.ValidateValue(type.Descriptor, value);
        literal = new TypedLiteral.TextValue(text);
    }
}
