using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class ControlNameBinding
{
    private const string Get = "M:Korda.Orm.ControlStatementModel.GetName(Korda.Orm.SqlStatement)";
    private const string With = "M:Korda.Orm.ControlStatementModel.WithName(Korda.Orm.SqlStatement,Korda.Orm.SqlName)";

    internal static bool NeedsReceivers(string id) => id is Get or With;

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        bool replace = method.DocumentationId == With;
        string[] parameters = replace ? ["Korda.Orm.SqlStatement", "Korda.Orm.SqlName"] : ["Korda.Orm.SqlStatement"];
        if (!NeedsReceivers(method.DocumentationId) || method.DeclaringType != "Korda.Orm.ControlStatementModel" ||
            method.Assembly != "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" ||
            method.MethodName != (replace ? "WithName" : "GetName") || method.GenericArity != 0 ||
            !method.ParameterTypes.SequenceEqual(parameters) || !method.RefKinds.SequenceEqual(parameters.Select(_ => "none")) ||
            method.ReturnType != (replace ? "Korda.Orm.SqlStatement" : "Korda.Orm.SqlName") ||
            row.GetProperty("ReceiverRole").GetString() != "Statement" || row.GetProperty("OperationId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null)
            throw CatalogValidator.Invalid("Control statement name inspection requires its exact statement receiver.");
        var routes = row.GetProperty("ReceiverOperations").EnumerateArray().ToArray();
        string[] kinds = ["releasesavepoint", "savepoint", "setcommand"];
        if (routes.Length != kinds.Length) throw CatalogValidator.Invalid("Incomplete control name receiver table.");
        var result = ImmutableArray.CreateBuilder<ReceiverOperation>(routes.Length);
        foreach (var (entry, kind) in routes.Zip(kinds))
        {
            CatalogValidator.Keys(entry, "ReceiverKind", "OperationId", "AvailabilityId");
            string operation = "r02.model." + kind + (replace ? ".name.replace" : ".name");
            if (entry.GetProperty("ReceiverKind").GetString() != kind || entry.GetProperty("OperationId").GetString() != operation ||
                entry.GetProperty("AvailabilityId").GetString() != operation)
                throw CatalogValidator.Invalid("Incorrect control statement name operation or availability.");
            result.Add(new(kind, operation, operation));
        }
        return result.MoveToImmutable();
    }
}
