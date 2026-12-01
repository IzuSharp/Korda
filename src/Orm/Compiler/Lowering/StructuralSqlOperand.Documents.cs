using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadDocument(IOperation input, out object? value)
    {
        if (TryReadDocumentInputs(input, out value) || TryReadDocumentOutcome(input, out value)) return true;
        if (input is IConversionOperation { OperatorMethod: null, Type.SpecialType: SpecialType.System_Int32,
                Operand.Type: { } sourceType, Operand: var source } &&
            sourceType.ToDisplayString() == typeof(JsonNullOption).FullName &&
            sourceType.ContainingAssembly.Identity.GetDisplayName() == typeof(JsonNullOption).Assembly.FullName)
        {
            value = (int)(JsonNullOption)Read(source, sourceType)!;
            return true;
        }
        if (input is IPropertyReferenceOperation { Property: var property } &&
            property.ContainingType.ToDisplayString() == typeof(AdvancedTypeCatalog).FullName &&
            property.ContainingAssembly.Identity.GetDisplayName() == typeof(AdvancedTypeCatalog).Assembly.FullName)
        {
            value = property.Name switch
            {
                nameof(AdvancedTypeCatalog.Json) => AdvancedTypeCatalog.Json.Descriptor,
                nameof(AdvancedTypeCatalog.Jsonb) => AdvancedTypeCatalog.Jsonb.Descriptor,
                _ => null
            };
            return value is not null;
        }
        var method = input switch
        {
            IInvocationOperation call => call.TargetMethod,
            IPropertyReferenceOperation read => read.Property.GetMethod,
            _ => null
        };
        if (method is null || matcher.Match(method).Binding is not { } binding) return false;
        if (input is IInvocationOperation { Arguments: [], TargetMethod.TypeArguments: [var carrier] } &&
            binding.ReplayRecipeId == "Korda.Orm.Sql.GetDataType" && DocumentScalar.Find(carrier) is { } json)
        {
            recipes.Add(binding.ReplayRecipeId);
            value = json.Descriptor;
            return true;
        }
        if (input is IInvocationOperation { Arguments: [var field, var name] } && binding.ResultRuleId == "field.alias" &&
            binding.DocumentationId == "M:Korda.Orm.FieldOperations.As``1(Korda.Orm.Field{``0},System.String)" &&
            name.Value.ConstantValue is { HasValue: true, Value: string alias })
        {
            value = StructuralFieldDispatch.Visit(Read(field.Value, field.Parameter!.Type), new DocumentAlias(alias), input);
            recipes.Add(binding.ReplayRecipeId!);
            return true;
        }
        if (binding.ResultRuleId is not ("document.closed-constructor" or "document.closed-access") || binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != $"Korda.Orm.{method.ContainingType.MetadataName}.{method.Name}") return false;
        object? receiver = input switch
        {
            IPropertyReferenceOperation { Instance: { } owner } => Read(owner, owner.Type!),
            IInvocationOperation { Instance: { } owner } => Read(owner, owner.Type!),
            _ => null
        };
        var arguments = new object?[method.Parameters.Length];
        if (input is IInvocationOperation invocation)
            foreach (var argument in invocation.Arguments)
                arguments[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
        if (binding.ResultRuleId == "document.closed-access")
        {
            value = StructuralJsonAccess.Apply(method.Name, arguments, input);
            if (!binding.ReceiverOperations.IsEmpty)
                RecordReceiverOperation(binding, input, StructuralJsonAccess.ReceiverKind(arguments[0], input));
        }
        else
        {
            value = StructuralDocumentConstructor.Apply(method.Name, receiver, arguments, input);
            if (!binding.ReceiverOperations.IsEmpty)
                RecordReceiverOperation(binding, input, StructuralDocumentConstructor.ReceiverKind(arguments[0], input));
        }
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }

    private sealed record DocumentAlias(string Name) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => field.As(Name);
    }
}
