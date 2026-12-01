using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal bool IncludesArrayLambda { get; private set; }

    private readonly Dictionary<IParameterSymbol, IField> lambdaArguments = new(SymbolEqualityComparer.Default);

    private bool TryReadArrayLambda(IOperation input, out object? value)
    {
        value = null;
        if (input is IParameterReferenceOperation argument && lambdaArguments.TryGetValue(argument.Parameter, out var field))
        {
            value = field;
            return true;
        }

        var method = input switch
        {
            IInvocationOperation call => call.TargetMethod,
            IPropertyReferenceOperation property => property.Property.GetMethod,
            _ => null
        };
        if (method is null) return false;
        var binding = matcher.Match(method).Binding;
        if (binding?.ResultRuleId != "array.closed-lambda")
        {
            if (lambdaArguments.Count == 0 || input is not IInvocationOperation comparison ||
                binding?.ReplayRecipeId != "Korda.Orm.FieldOperations." + method.Name ||
                method.OriginalDefinition.GetDocumentationCommentId() !=
                    $"M:Korda.Orm.FieldOperations.{method.Name}``1(Korda.Orm.Field{{``0}},Korda.Orm.Field{{``0}})" ||
                method.Name is not ("Eq" or "Ne" or "Lt" or "Gt" or "Le" or "Ge")) return false;
            var args = new object?[2];
            foreach (var child in comparison.Arguments) args[child.Parameter!.Ordinal] = Read(child.Value, child.Parameter.Type);
            value = StructuralArrayLambdas.Compare(method.Name, args, comparison);
            recipes.Add(binding.ReplayRecipeId);
            return true;
        }

        if (binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != $"Korda.Orm.{method.ContainingType.MetadataName}.{method.Name}") return false;
        if (input is IInvocationOperation operation)
        {
            var args = new object?[method.Parameters.Length];
            foreach (var child in operation.Arguments)
            {
                var parameter = child.Parameter!;
                args[parameter.Ordinal] = parameter.Type is INamedTypeSymbol { DelegateInvokeMethod: not null }
                    ? ReadArrayCallback(child.Value)
                    : Read(child.Value, parameter.Type);
            }
            value = StructuralArrayLambdas.Apply(method.ContainingType.Name, method.Name, args, operation);
        }
        else if (input is IPropertyReferenceOperation { Instance: { } instance })
            value = StructuralArrayLambdas.ReadProperty(method.Name, Read(instance, instance.Type!), input);
        else return false;
        IncludesArrayLambda = true;
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }

    private StructuralArrayLambdas.Callback ReadArrayCallback(IOperation input)
    {
        if (input is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda } ||
            lambda.Syntax is not LambdaExpressionSyntax { Body: ExpressionSyntax } || lambda.Symbol.IsAsync ||
            lambda.Symbol.Parameters is not [{ RefKind: RefKind.None } parameter] ||
            lambda.Body.Operations is not [IReturnOperation { ReturnedValue: { } body }] ||
            body.DescendantsAndSelf().Any(op => op is ILocalReferenceOperation or IInstanceReferenceOperation))
            throw StructuralArrayLambdas.Unknown(input);

        return new(lambda.Symbol.ReturnType, supplied =>
        {
            lambdaArguments.Add(parameter, supplied);
            try { return Read(body, lambda.Symbol.ReturnType); }
            finally { lambdaArguments.Remove(parameter); }
        });
    }
}
