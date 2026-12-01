using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class ReturningBinding
{
    private static readonly string[] Kinds = ["delete", "insert", "update"];

    internal static bool IsFixed(SignatureIdentity method) =>
        method.Assembly == "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" &&
        method.DeclaringType == "Korda.Orm.DmlOperations" && method.MethodName == "ReturningResult" &&
        method.GenericArity is >= 1 and <= 22 && method.ParameterTypes.Length == method.GenericArity + 1 &&
        method.ParameterTypes[0] == "Korda.Orm.Mutation" &&
        method.ParameterTypes.Skip(1).SequenceEqual(Enumerable.Range(0, method.GenericArity).Select(i => $"Korda.Orm.Field`1<!!{i}>"));

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity signature)
    {
        if (!IsFixed(signature) || row.GetProperty("OperationId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ReceiverRole").GetString() != "Mutation")
            throw CatalogValidator.Invalid("Receiver-selected RETURNING requires a fixed mutation overload and null direct IDs.");
        int degree = signature.GenericArity;
        var arguments = Enumerable.Range(0, degree).ToArray();
        string resultType = degree == 1 ? "!!0" : $"Korda.Orm.Row`{degree}<{string.Join(",", arguments.Select(i => "!!" + i))}>";
        string parameters = string.Join(",", arguments.Select(i => $"Korda.Orm.Field{{``{i}}}"));
        if (signature.DocumentationId != $"M:Korda.Orm.DmlOperations.ReturningResult``{degree}(Korda.Orm.Mutation,{parameters})" ||
            signature.ReturnType != $"Korda.Orm.ReturningMutation`1<{resultType}>" || signature.RefKinds.Any(kind => kind != "none"))
            throw CatalogValidator.Invalid("Invalid fixed-degree RETURNING signature.");
        var result = ImmutableArray.CreateBuilder<ReceiverOperation>();
        foreach (var entry in row.GetProperty("ReceiverOperations").EnumerateArray())
        {
            CatalogValidator.Keys(entry, "ReceiverKind", "OperationId", "AvailabilityId");
            var kind = CatalogValidator.Text(entry.GetProperty("ReceiverKind"));
            var operation = CatalogValidator.Text(entry.GetProperty("OperationId"));
            var availability = CatalogValidator.Text(entry.GetProperty("AvailabilityId"));
            if (result.Count >= Kinds.Length || kind != Kinds[result.Count] || operation != $"returning.{kind}.fixed" || availability != operation)
                throw CatalogValidator.Invalid("Invalid fixed RETURNING receiver, operation or availability.");
            result.Add(new(kind, operation, availability));
        }
        if (result.Count != Kinds.Length) throw CatalogValidator.Invalid("Incomplete fixed RETURNING receiver table.");
        return result.ToImmutable();
    }
}
