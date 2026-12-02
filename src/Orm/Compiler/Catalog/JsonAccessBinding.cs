using System.Collections.Immutable;
using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class JsonAccessBinding
{
    internal static bool NeedsReceivers(SignatureIdentity method) =>
        method.DeclaringType == "Korda.Orm.JsonModelOperations" && Operation(method.MethodName) is not null;

    private static (string Function, string Operand, bool Replace)? Operation(string method)
    {
        bool replace = method.StartsWith("WithJson", StringComparison.Ordinal);
        if (!replace && !method.StartsWith("GetJson", StringComparison.Ordinal)) return null;
        string member = method[(replace ? "WithJson".Length : "GetJson".Length)..];
        return member switch
        {
            "ArrayLengthField" => ("arraylength", "field", replace),
            "KeyExistsJson" => ("keyexists", "json", replace),
            "KeyExistsKey" => ("keyexists", "key", replace),
            "GetAttributeField" => ("getattribute", "field", replace),
            "GetAttributeAttribute" => ("getattribute", "attribute", replace),
            "GetAttributeAsTextField" => ("getattributeastext", "field", replace),
            "GetAttributeAsTextAttribute" => ("getattributeastext", "attribute", replace),
            "GetElementField" => ("getelement", "field", replace),
            "GetElementIndex" => ("getelement", "index", replace),
            "GetElementAsTextField" => ("getelementastext", "field", replace),
            "GetElementAsTextIndex" => ("getelementastext", "index", replace),
            "InsertField" => ("insert", "field", replace),
            "InsertPath" => ("insert", "path", replace),
            "InsertValue" => ("insert", "value", replace),
            "SetField" => ("set", "field", replace),
            "SetPath" => ("set", "path", replace),
            "SetValue" => ("set", "value", replace),
            "ReplaceField" => ("replace", "field", replace),
            "ReplacePath" => ("replace", "path", replace),
            "ReplaceValue" => ("replace", "value", replace),
            "RemoveField" => ("remove", "field", replace),
            "RemovePath" => ("remove", "path", replace),
            "KeysField" => ("keys", "field", replace),
            _ => null
        };
    }

    internal static ImmutableArray<ReceiverOperation> Read(JsonElement row, SignatureIdentity method)
    {
        var (function, operand, replace) = Operation(method.MethodName)!.Value;
        const string Field = "Korda.Orm.Field`1<!!0>";
        string[] parameters = replace ? [Field, "Korda.Orm.Field`1<!!1>"] : [Field];
        string doc = "M:Korda.Orm.JsonModelOperations." + method.MethodName + (replace ?
            "``2(Korda.Orm.Field{``0},Korda.Orm.Field{``1})" : "``1(Korda.Orm.Field{``0})");
        bool condition = function == "keyexists";
        int arity = parameters.Length;
        if (condition)
        {
            parameters = replace ? ["Korda.Orm.Condition", Field] : ["Korda.Orm.Condition"];
            arity = replace ? 1 : 0;
            doc = "M:Korda.Orm.JsonModelOperations." + method.MethodName + (replace
                ? "``1(Korda.Orm.Condition,Korda.Orm.Field{``0})" : "(Korda.Orm.Condition)");
        }
        string rule = function switch
        {
            "keyexists" => replace ? "condition.three-valued" : "field.erased-operand",
            "arraylength" => replace ? "field.receiver-descriptor" : "field.erased-operand",
            _ when function.StartsWith("get", StringComparison.Ordinal) => "document.closed-access",
            _ => "document.closed-change"
        };
        if (method.DocumentationId != doc || method.GenericArity != arity ||
            method.Assembly != "Korda.Orm.Language, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" ||
            !method.ParameterTypes.SequenceEqual(parameters) || method.RefKinds.Any(k => k != "none") ||
            method.ReturnType != (replace ? (condition ? "Korda.Orm.Condition" : Field) : "Korda.Orm.SqlFieldOperand") ||
            row.GetProperty("OperationId").ValueKind != JsonValueKind.Null || row.GetProperty("AvailabilityId").ValueKind != JsonValueKind.Null ||
            row.GetProperty("ReceiverRole").GetString() != (condition ? "None" : "Field") || row.GetProperty("ResultRuleId").GetString() != rule)
            throw CatalogValidator.Invalid("JSON model access requires the exact JSON/JSONB field overload and receiver routes.");
        return ReadRoutes(row, ["json", "jsonb"], kind => "model.e13." + kind + function + (replace ? ".replace-" : ".read-") + operand);
    }

    internal static ImmutableArray<ReceiverOperation> ReadRoutes(JsonElement row, string[] kinds, Func<string, string> operation, Func<string, string>? availability = null)
    {
        var routes = row.GetProperty("ReceiverOperations").EnumerateArray().ToArray();
        if (routes.Length != kinds.Length) throw CatalogValidator.Invalid("The shared declaration requires every declared receiver route.");
        var result = ImmutableArray.CreateBuilder<ReceiverOperation>(routes.Length);
        foreach (var (route, kind) in routes.Zip(kinds))
        {
            CatalogValidator.Keys(route, "ReceiverKind", "OperationId", "AvailabilityId");
            string op = operation(kind), cell = availability?.Invoke(kind) ?? op;
            if (route.GetProperty("ReceiverKind").GetString() != kind || route.GetProperty("OperationId").GetString() != op ||
                route.GetProperty("AvailabilityId").GetString() != cell)
                throw CatalogValidator.Invalid("The receiver, operation or availability entry does not match the declaration.");
            result.Add(new(kind, op, cell));
        }
        return result.MoveToImmutable();
    }
}
