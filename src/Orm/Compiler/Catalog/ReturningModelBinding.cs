using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class ReturningModelBinding
{
    internal static bool Requires(SignatureIdentity method) => Model(method) is not null;

    private static string? Model(SignatureIdentity method)
    {
        if (method.Assembly != "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" ||
            method.RefKinds.Any(kind => kind != "none")) return null;
        return (method.DeclaringType, method.MethodName, method.GenericArity, method.ParameterTypes) switch
        {
            ("Korda.Orm.DmlOperations", "Returning", 1, ["Korda.Orm.Mutation", "Korda.Orm.TableIdentity`1<!!0>"]) => "identity",
            ("Korda.Orm.DmlOperations", "Returning", 0, ["Korda.Orm.Mutation"]) => "all",
            ("Korda.Orm.DmlOperations", "Returning" or "ReturningResult", 0, ["Korda.Orm.Mutation",
                "Korda.Orm.IFieldOrAsterisk[]" or "System.Collections.Generic.IEnumerable`1<Korda.Orm.IFieldOrAsterisk>"]) => "fields",
            ("Korda.Orm.MutationModel", "GetReturning", 1, ["Korda.Orm.ReturningMutation`1<!!0>"]) => "get-returning",
            ("Korda.Orm.MutationModel", "WithReturning", 2, ["Korda.Orm.ReturningMutation`1<!!0>", "Korda.Orm.Projection`1<!!1>"]) => "with-returning",
            _ => null
        };
    }

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity signature)
    {
        var model = Model(signature);
        if (model is null || row.GetProperty("OperationId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null || row.GetProperty("ReceiverRole").GetString() != "Mutation" ||
            row.GetProperty("ResultRuleId").GetString() != "mutation.returning-model")
            throw CatalogValidator.Invalid("Invalid returning model receiver declaration.");
        string[] kinds = model == "identity" ? ["insert", "store", "update"] : signature.MethodName == "Returning" ? ["delete", "insert", "store", "update"] : ["delete", "insert", "update"];
        var entries = row.GetProperty("ReceiverOperations").EnumerateArray().ToArray();
        if (entries.Length != kinds.Length) throw CatalogValidator.Invalid("Incomplete returning model receiver declaration.");
        var result = ImmutableArray.CreateBuilder<ReceiverOperation>(kinds.Length);
        foreach (var (entry, kind) in entries.Zip(kinds))
        {
            CatalogValidator.Keys(entry, "ReceiverKind", "OperationId", "AvailabilityId");
            var operation = model is "all" or "fields" or "identity" ? $"returning.{kind}.{model}" : $"{kind}.model-{kind}-returning-{model}";
            if (entry.GetProperty("ReceiverKind").GetString() != kind || entry.GetProperty("OperationId").GetString() != operation ||
                entry.GetProperty("AvailabilityId").GetString() != operation) throw CatalogValidator.Invalid("Incorrect returning model operation or profile cell.");
            result.Add(new(kind, operation, operation));
        }
        return result.MoveToImmutable();
    }
}
