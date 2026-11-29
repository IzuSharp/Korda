using System.Text.Json.Serialization;

namespace Korda.Orm.Conformance;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, GenerationMode = JsonSourceGenerationMode.Metadata,
    RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
    AllowOutOfOrderMetadataProperties = true)]
[JsonSerializable(typeof(OracleCase))]
[JsonSerializable(typeof(SourceIndex))]
[JsonSerializable(typeof(DatabaseError))]
[JsonSerializable(typeof(OracleValue[][]))]
internal sealed partial class CaseJsonContext : JsonSerializerContext { }
