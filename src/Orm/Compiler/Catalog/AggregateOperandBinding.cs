using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class AggregateOperandBinding
{
    internal static bool Requires(SignatureIdentity method) =>
        method.DeclaringType == "Korda.Orm.AggregateModel" && method.MethodName is nameof(AggregateModel.GetAggregateDistinct) or
            nameof(AggregateModel.GetAggregateField) or nameof(AggregateModel.WithAggregateField) or
            nameof(AggregateModel.GetAggregateValue) or nameof(AggregateModel.WithAggregateValue);

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        const string field = "Korda.Orm.Field`1<!!0>";
        bool replace = method.MethodName.StartsWith("With", StringComparison.Ordinal);
        string[] parameters = replace ? [field, "Korda.Orm.IField"] : [field];
        string expectedResult = replace ? field : method.MethodName == nameof(AggregateModel.GetAggregateDistinct)
            ? "System.Boolean" : "Korda.Orm.SqlFieldOperand";
        string expectedDoc = "M:Korda.Orm.AggregateModel." + method.MethodName + "``1(Korda.Orm.Field{``0}" +
            (replace ? ",Korda.Orm.IField)" : ")");
        if (!Requires(method) || method.DocumentationId != expectedDoc || method.Assembly != typeof(AggregateModel).Assembly.FullName ||
            method.GenericArity != 1 || !method.ParameterTypes.SequenceEqual(parameters) || method.RefKinds.Any(kind => kind != "none") ||
            method.ReturnType != expectedResult || row.GetProperty("OperationId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null || row.GetProperty("ReceiverRole").GetString() != "Field" ||
            row.GetProperty("ResultRuleId").GetString() != "aggregate.closed-model")
            throw CatalogValidator.Invalid("The aggregate model requires its exact CLR declaration and operation families.");
        string[] kinds = method.MethodName switch
        {
            nameof(AggregateModel.GetAggregateDistinct) => ["general", "collection"],
            nameof(AggregateModel.GetAggregateValue) or nameof(AggregateModel.WithAggregateValue) => ["statistical", "collection"],
            _ => ["general", "statistical", "collection"]
        };
        return JsonAccessBinding.ReadRoutes(row, kinds, kind => "model." +
            (kind == "general" ? "e07" : kind == "statistical" ? "e08" : "e09") + "." +
            char.ToLowerInvariant(method.MethodName[0]) + method.MethodName[1..]);
    }
}
