using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadAdvancedJson(IOperation input, out object? value)
    {
        value = null;
        var method = input switch
        {
            IPropertyReferenceOperation property => property.Property.GetMethod,
            IInvocationOperation call => call.TargetMethod,
            _ => null
        };
        if (method is null || matcher.Match(method).Binding is not { ResultRuleId: "advanced.closed-json" } binding)
            return false;
        object? receiver = input is IInvocationOperation { Instance: { } instance } ? Read(instance, instance.Type!) : null;
        var arguments = new object?[method.Parameters.Length];
        if (input is IInvocationOperation invocation)
        {
            foreach (var argument in invocation.Arguments)
            {
                var parameter = argument.Parameter!;
                if (binding.ParameterRoles[parameter.Ordinal].Role == Model.ArgumentRole.StructuralConstant && !argument.Value.ConstantValue.HasValue)
                    throw new Unproved(argument.Value, "ORMPC004", "The JSON path component requires a constant name or index.");
                arguments[parameter.Ordinal] = Read(argument.Value, parameter.Type);
            }
        }
        value = (binding.OperationId, arguments) switch
        {
            ("advanced.json.path.root", []) => JsonPath.Root,
            ("advanced.json.path.property", [string name]) => JsonPath.Property(name),
            ("advanced.json.path.index", [int index]) => JsonPath.Index(index),
            ("advanced.json.path.then", [JsonPath suffix]) when receiver is JsonPath path => path.Then(suffix),
            ("advanced.json.value", [Field<JsonText> field, JsonPath path]) => Json.Value(field, path),
            ("advanced.json.value", [Field<JsonText?> field, JsonPath path]) => Json.Value(field, path),
            ("advanced.json.value", [Field<JsonbText> field, JsonPath path]) => Json.Value(field, path),
            ("advanced.json.value", [Field<JsonbText?> field, JsonPath path]) => Json.Value(field, path),
            ("advanced.json.text", [Field<JsonText> field, JsonPath path]) => Json.Text(field, path),
            ("advanced.json.text", [Field<JsonText?> field, JsonPath path]) => Json.Text(field, path),
            ("advanced.json.text", [Field<JsonbText> field, JsonPath path]) => Json.Text(field, path),
            ("advanced.json.text", [Field<JsonbText?> field, JsonPath path]) => Json.Text(field, path),
            ("advanced.json.exists", [Field<JsonText> field, JsonPath path]) => Json.Exists(field, path),
            ("advanced.json.exists", [Field<JsonText?> field, JsonPath path]) => Json.Exists(field, path),
            ("advanced.json.exists", [Field<JsonbText> field, JsonPath path]) => Json.Exists(field, path),
            ("advanced.json.exists", [Field<JsonbText?> field, JsonPath path]) => Json.Exists(field, path),
            _ => throw new Unproved(input, "ORMPC004", "The JSON operation requires a typed document and a closed path.")
        };
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId!);
        return true;
    }
}
