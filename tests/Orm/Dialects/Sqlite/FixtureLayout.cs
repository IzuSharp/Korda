using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm;

internal static class FixtureLayout
{
    internal static void Write(string directory, string name, ImmutableArray<ParameterOccurrence> parameters, ResultShape? result)
    {
        using var file = File.Create(Path.Combine(directory, name + ".json"));
        using var json = new Utf8JsonWriter(file);
        json.WriteStartObject();
        json.WriteStartArray("parameters");
        foreach (var parameter in parameters)
        {
            json.WriteStartObject();
            json.WriteNumber("slot", parameter.Slot.Value);
            json.WriteNumber("elementIndex", parameter.ElementIndex);
            json.WriteNumber("ordinal", parameter.Ordinal);
            json.WriteString("name", parameter.Name);
            json.WriteString("sqlType", parameter.Type.Id.Value);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteStartArray("result");
        foreach (var column in result?.Columns ?? [])
        {
            json.WriteStartObject();
            json.WriteNumber("ordinal", column.Ordinal);
            json.WriteString("alias", column.Alias);
            json.WriteString("sqlType", column.Type.Id.Value);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteEndObject();
    }
}
