using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class JsonConstructorBinding
{
    internal static bool NeedsReceivers(SignatureIdentity method) => method.DeclaringType == "Korda.Orm.JsonModelOperations" &&
        method.MethodName is "GetJsonNullOption" or "WithJsonNullOption" or "GetJsonBaseType" or "WithJsonBaseType";

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        const string Field = "Korda.Orm.Field`1<!!0>";
        bool replace = method.MethodName is "WithJsonNullOption" or "WithJsonBaseType";
        bool nullOption = method.MethodName is "GetJsonNullOption" or "WithJsonNullOption";
        string[] parameters = replace ? [Field, nullOption ? "Korda.Orm.JsonNullOption" : "Korda.Orm.SqlType`1<!!1>"] : [Field];
        int arity = replace && !nullOption ? 2 : 1;
        string metadata = nullOption ? "Korda.Orm.JsonNullOption" : "Korda.Orm.SqlTypeDescriptor";
        string id = "M:Korda.Orm.JsonModelOperations." + method.MethodName + "``" + arity + "(Korda.Orm.Field{``0}" +
            (replace ? nullOption ? ",Korda.Orm.JsonNullOption)" : ",Korda.Orm.SqlType{``1})" : ")");
        if (method.DocumentationId != id || method.GenericArity != arity || !method.ParameterTypes.SequenceEqual(parameters) ||
            method.RefKinds.Any(k => k != "none") || method.ReturnType != (replace ? Field : metadata) ||
            method.Assembly != "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ReceiverRole").GetString() != "Field" || row.GetProperty("ResultRuleId").GetString() != "document.closed-constructor")
            throw CatalogValidator.Invalid("JSON constructor metadata requires the exact model declaration and registered receiver kinds.");
        string[] kinds = nullOption ? ["jsonarray", "jsonarrayagg", "jsonarrayquery", "jsonobject", "jsonobjectagg"] :
            ["jsonarray", "jsonarrayquery", "jsonobject", "jsonquery", "jsonvalue"];
        return JsonAccessBinding.ReadRoutes(row, kinds, kind => "model.e13." + kind +
            (replace ? ".replace-" : ".read-") + (nullOption ? "onnull" : "type"));
    }
}
