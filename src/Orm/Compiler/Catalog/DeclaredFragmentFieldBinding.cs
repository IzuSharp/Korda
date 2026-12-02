using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class DeclaredFragmentFieldBinding
{
    internal const string Method = "M:Korda.Orm.SqlFragment.AsField``1(Korda.Orm.SqlType{``0})";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity signature)
    {
        if (signature.Assembly != typeof(SqlFragment).Assembly.FullName || signature.GenericArity != 1 ||
            signature.ParameterTypes is not ["Korda.Orm.SqlType`1<!!0>"] || signature.ReturnType != "Korda.Orm.Field`1<!!0>" ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ReceiverRole").GetString() != "Descriptor" || row.GetProperty("ResultRuleId").GetString() != "declared.closed-fragment")
            throw CatalogValidator.Invalid("Invalid declared fragment field binding.");
        var actual = row.GetProperty("ReceiverOperations").EnumerateArray().ToArray();
        ReceiverOperation[] expected = [new("Expression","declared.field","declared.field"),new("TypedHole","declared.inferred-field","declared.inferred-field")];
        if (actual.Length != expected.Length) throw CatalogValidator.Invalid("Both fragment field receivers are required.");
        foreach (var (entry, route) in actual.Zip(expected))
        {
            CatalogValidator.Keys(entry, "ReceiverKind","OperationId","AvailabilityId");
            if (entry.GetProperty("ReceiverKind").GetString() != route.ReceiverKind || entry.GetProperty("OperationId").GetString() != route.OperationId ||
                entry.GetProperty("AvailabilityId").GetString() != route.AvailabilityId) throw CatalogValidator.Invalid("Invalid declared field receiver.");
        }
        return [.. expected];
    }
}
