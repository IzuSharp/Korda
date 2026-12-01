using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class SequenceOptionsBinding
{
    internal static bool Requires(SignatureIdentity method) =>
        method.DeclaringType == "Korda.Orm.SqlSequence`1" && method.MethodName == "WithOptions";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        const string field = "Korda.Orm.Field`1<!0>";
        const string parameter = "Korda.Orm.Field{`0}";
        if (!Requires(method) || method.Assembly != typeof(SqlSequence<>).Assembly.FullName || method.GenericArity != 0 ||
            method.DocumentationId != "M:Korda.Orm.SqlSequence`1.WithOptions(" + string.Join(',', Enumerable.Repeat(parameter, 5)) + ",System.Boolean)" ||
            !method.ParameterTypes.SequenceEqual([field, field, field, field, field, "System.Boolean"]) || method.RefKinds.Any(kind => kind != "none") ||
            method.ReturnType != "Korda.Orm.SqlSequence`1<!0>" || row.GetProperty("ReceiverRole").GetString() != "Descriptor" ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ResultRuleId").GetString() != "sequence.closed-options")
            throw CatalogValidator.Invalid("Sequence options require the exact typed declaration and consumer.");
        string Operation(string use) => use switch
        {
            "ddl" => "public.d06.sequence.options", "metadata" => "metadata.sequence.replace-options", _ => "sequence.declaration"
        };
        return JsonAccessBinding.ReadRoutes(row, ["ddl", "metadata", "sequence"], Operation, use => use == "sequence" ? "default" : Operation(use));
    }
}
