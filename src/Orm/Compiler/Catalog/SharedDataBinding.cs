using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class SharedDataBinding
{
    internal static bool NeedsReceivers(SignatureIdentity method) =>
        method.DeclaringType == "Korda.Orm.SqlData" && method.MethodName == "get_Data" ||
        method.DeclaringType == "Korda.Orm.AggregateModifierOperations" && method.MethodName == "OrderBy";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        const string Field = "Korda.Orm.Field`1<!!0>";
        bool data = method.MethodName == "get_Data";
        bool array = method.ParameterTypes.Length == 2 && method.ParameterTypes[1] == "Korda.Orm.SortField[]";
        string[] parameters = data ? [] : [Field, array ? "Korda.Orm.SortField[]" : "System.Collections.Generic.IEnumerable`1<Korda.Orm.SortField>"];
        string doc = data ? "M:Korda.Orm.SqlData.get_Data" :
            "M:Korda.Orm.AggregateModifierOperations.OrderBy``1(Korda.Orm.Field{``0}," +
            (array ? "Korda.Orm.SortField[]" : "System.Collections.Generic.IEnumerable{Korda.Orm.SortField}") + ")";
        if (method.DocumentationId != doc || method.Assembly != "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" ||
            method.GenericArity != (data ? 0 : 1) || !method.ParameterTypes.SequenceEqual(parameters) || method.RefKinds.Any(k => k != "none") ||
            method.ReturnType != (data ? "System.String" : Field) || row.GetProperty("ReceiverRole").GetString() != (data ? "Descriptor" : "Field") ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ResultRuleId").GetString() != (data ? "document.serialized-data" : "aggregate.closed-order"))
            throw CatalogValidator.Invalid("The shared SQL declaration requires its precise CLR signature and declared operation routes.");
        string[] kinds = data ? ["serialized", "xml"] : ["array-or-group-concat", "json-array", "ordered", "xml"];
        return JsonAccessBinding.ReadRoutes(row, kinds, kind => (kind, data) switch
        {
            ("serialized", true) => "value.serialized-data",
            ("xml", true) => "document.xml-lexical",
            ("array-or-group-concat", false) => "aggregate.orderBy",
            ("json-array", false) => "document.aggregate-order",
            ("ordered", false) => "aggregate.modifier.orderBy",
            ("xml", false) => "document.xml-aggregate-order",
            _ => throw CatalogValidator.Invalid("Unexpected receiver kind.")
        }, kind => kind switch
        {
            "array-or-group-concat" => "aggregate.orderBy",
            "ordered" => "combined-aggregate",
            _ => "default"
        });
    }
}
