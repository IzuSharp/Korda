using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class JsonOutcomeBinding
{
    internal const string ReturningId = "M:Korda.Orm.Sql.Returning``2(Korda.Orm.Field{``0},Korda.Orm.SqlType{``1})";
    internal static bool NeedsReceivers(SignatureIdentity method) => method.DocumentationId == ReturningId || method.DeclaringType == "Korda.Orm.JsonModelOperations" && method.MethodName is
        "GetJsonOnEmpty" or "WithJsonOnEmpty" or "GetJsonOnError" or "WithJsonOnError" or "GetJsonReturning" or "WithoutJsonReturning";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        const string field = "Korda.Orm.Field`1<!!0>";
        if (method.DocumentationId == ReturningId)
        {
            const string recipe = "Korda.Orm.Sql.Returning";
            if (method.Assembly != typeof(Sql).Assembly.FullName || method.DeclaringType != "Korda.Orm.Sql" ||
                method.MethodName != "Returning" || method.GenericArity != 2 ||
                !method.ParameterTypes.SequenceEqual([field, "Korda.Orm.SqlType`1<!!1>"]) ||
                !method.RefKinds.SequenceEqual(["none", "none"]) || method.ReturnType != "Korda.Orm.Field`1<!!1>" ||
                row.GetProperty("ReceiverRole").GetString() != "Field" || row.GetProperty("ResultRuleId").GetString() != "field.target-descriptor" ||
                row.GetProperty("SemanticRecipeId").GetString() != recipe || row.GetProperty("ReplayRecipeId").GetString() != recipe ||
                row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null)
                throw CatalogValidator.Invalid("SQL/JSON RETURNING requires its declared result type and model receivers.");
            return JsonAccessBinding.ReadRoutes(row, ["field", "jsonarray", "jsonarrayagg", "jsonarrayquery", "jsonobject", "jsonobjectagg", "jsonquery", "jsonvalue"],
                kind => kind == "field" ? "document.returning" : "model.e13." + kind + ".replace-returning",
                kind => kind == "field" ? "default" : "model.e13." + kind + ".replace-returning");
        }
        bool returning = method.MethodName.EndsWith("Returning", StringComparison.Ordinal);
        bool write = !method.MethodName.StartsWith("Get", StringComparison.Ordinal);
        bool clear = returning && write;
        int arity = clear ? 2 : 1;
        string metadata = returning ? "Korda.Orm.SqlTypeDescriptor" : "Korda.Orm.JsonPathOutcome";
        string[] parameters = write ? [field, clear ? "Korda.Orm.SqlType`1<!!1>" : metadata] : [field];
        string result = clear ? "Korda.Orm.Field`1<!!1>" : write ? field : metadata;
        string id = "M:Korda.Orm.JsonModelOperations." + method.MethodName + "``" + arity + "(Korda.Orm.Field{``0}" +
            (clear ? ",Korda.Orm.SqlType{``1})" : write ? ",Korda.Orm.JsonPathOutcome)" : ")");
        if (method.DocumentationId != id || method.GenericArity != arity || !method.ParameterTypes.SequenceEqual(parameters) ||
            method.RefKinds.Any(k => k != "none") || method.ReturnType != result ||
            method.Assembly != "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" ||
            row.GetProperty("ReceiverRole").GetString() != "Field" || row.GetProperty("ResultRuleId").GetString() != "document.closed-outcome" ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null)
            throw CatalogValidator.Invalid("A JSON result model requires the exact field declaration and receiver routes.");
        string[] kinds = returning ? ["jsonarray", "jsonarrayagg", "jsonarrayquery", "jsonobject", "jsonobjectagg", "jsonquery", "jsonvalue"] : ["jsonquery", "jsonvalue"];
        string component = returning ? "returning" : method.MethodName.EndsWith("Empty", StringComparison.Ordinal) ? "onempty" : "onerror";
        return JsonAccessBinding.ReadRoutes(row, kinds, kind => "model.e13." + kind + (write ? ".replace-" : ".read-") + component);
    }
}
