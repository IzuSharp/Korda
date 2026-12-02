using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private sealed record OperatorArguments(StructuralOperatorView Model);
    private sealed record OperatorConstructor(StructuralOperatorView Model);
    private sealed record ReorderField(string Name) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Name == nameof(CommutativeOperators.Swap) ? field.Swap() : field.Converse();
    }

    private sealed record ScalarProducer(FunctionId Operation, IField[] Fields) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => ScalarFunctions.Create(Operation, type, Fields);
    }

    private object? ReadOperatorOperand(IOperation source, ITypeSymbol type) =>
        TryReadOperatorScalar(source, out var result) ? result : Read(source, type);

    private bool TryReadOperatorScalar(IOperation source, out object? result)
    {
        result = null;
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding ||
            !ScalarFunctionRecipes.TryGet(binding, out var function) || binding.ParameterRoles.Any(p => p.Role != Model.ArgumentRole.SqlChild) ||
            ScalarFunctionRecipes.Signature(function, call.TargetMethod) is not { } signature ||
            signature.Variadic && call.TargetMethod.Parameters.Any(p => p.IsParams ||
                p.Type.OriginalDefinition.GetDocumentationCommentId() != "T:Korda.Orm.Field`1" ||
                p.Type.ContainingAssembly.Identity.GetDisplayName() != typeof(Field<>).Assembly.FullName) ||
            call.TargetMethod.ReturnType is not INamedTypeSymbol { TypeArguments: [var carrier] })
            return false;
        var operands = new IField[call.TargetMethod.Parameters.Length];
        foreach (var arg in call.Arguments)
            operands[arg.Parameter!.Ordinal] = ReadOperatorOperand(arg.Value, arg.Parameter.Type) as IField ?? throw StructuralOperatorView.Unproved(arg.Value);
        bool nullable = carrier.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T || carrier.NullableAnnotation == NullableAnnotation.Annotated;
        var descriptor = ScalarFunctions.Descriptor(signature.Result, nullable);
        recipes.Add(binding.ReplayRecipeId!);
        result = StructuralDocumentConstructor.WithType(descriptor, new ScalarProducer(function, [.. ScalarFunctionRecipes.SqlOperandOrder(call.TargetMethod, operands.ToImmutableArray())]), source);
        return true;
    }

    private bool TryReadOperatorPosition(IOperation input, out object? result)
    {
        result = null;
        if (input is IConversionOperation { OperatorMethod: null, Conversion.IsReference: true, Type: { } target,
                Operand: IPropertyReferenceOperation { Property.IsIndexer: true, Instance: IInvocationOperation source,
                    Arguments: [{ Value.ConstantValue: { HasValue: true, Value: int position } }] } item } &&
            matcher.Match(source.TargetMethod).Binding?.OperationId == "model.operator-arguments" &&
            source.TargetMethod.ContainingType.TypeArguments is [INamedTypeSymbol argsType, _] &&
            item.Property.ContainingAssembly.Name == "System.Collections.Immutable" &&
            item.Property.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Immutable.ImmutableArray<T>")
        {
            // The original generic tuple supplies the CLR identity that GetArguments boxes at this position.
            var declared = argsType.IsTupleType && (uint)position < (uint)argsType.TupleElements.Length
                ? argsType.TupleElements[position].Type
                : position == 0 && argsType.TypeArguments is [var single] ? single : null;
            if (declared is null || !SymbolEqualityComparer.Default.Equals(declared, target))
                throw StructuralOperatorView.Unproved(input);
            result = Read(item, item.Type!);
            return true;
        }
        if (input is IPropertyReferenceOperation { Instance: IInvocationOperation getter } property &&
            property.Property.ContainingAssembly.Name == "System.Collections.Immutable" &&
            property.Property.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Immutable.ImmutableArray<T>" &&
            matcher.Match(getter.TargetMethod).Binding?.OperationId == "model.operator-arguments" &&
            Read(getter, getter.Type!) is OperatorArguments values)
        {
            result = (property.Property.Name, property.Arguments) switch
            {
                ("Length", []) => values.Model.Count,
                (_, [var index]) when property.Property.IsIndexer && index.Value.ConstantValue.Value is int i =>
                    (uint)i < (uint)values.Model.Count ? values.Model.Get(i) : throw new Unproved(index.Value, "ORMPC008", new IndexOutOfRangeException().Message),
                _ => throw StructuralOperatorView.Unproved(input)
            };
            return true;
        }

        if (input is not IInvocationOperation call) return false;
        // Construct the registered SQL node even when it is a sibling of the operator model.
        // Its evaluation, including each occurrence of RAND(), remains in the database.
        if (call.Arguments.IsEmpty && matcher.Match(call.TargetMethod).Binding?.ResultRuleId == "scalar.zero-operand" &&
            TryReadOperatorScalar(call, out result)) return true;
        if (call.TargetMethod.MethodKind == MethodKind.DelegateInvoke && call.Instance is IInvocationOperation get &&
            matcher.Match(get.TargetMethod).Binding?.OperationId == "model.operator-constructor" &&
            Read(get, get.Type!) is OperatorConstructor constructor && call.Arguments is [var argument])
        {
            IOperation tuple = argument.Value;
            if (tuple is IConversionOperation { OperatorMethod: null } convert) tuple = convert.Operand;
            ImmutableArray<object?> elements;
            if (tuple is ITupleOperation terms)
                elements = [.. terms.Elements.Select(t => ReadOperatorOperand(t, t.Type!))];
            else if (constructor.Model.Count == 1 && tuple is IInvocationOperation
                { TargetMethod: { IsStatic: true, Arity: 1, Name: "Create" } create, Arguments: [var one] } &&
                create.ContainingType.ToDisplayString() == "System.ValueTuple" &&
                create.ContainingAssembly.Identity.Equals(create.ReturnType.BaseType?.ContainingAssembly.Identity))
                elements = [ReadOperatorOperand(one.Value, one.Parameter!.Type)];
            else if (tuple is IDefaultValueOperation && constructor.Model.Count == 0) elements = [];
            else throw StructuralOperatorView.Unproved(argument);
            result = constructor.Model.Construct(elements, input);
            return true;
        }
        var method = call.TargetMethod;
        if (matcher.Match(method).Binding is not { ResultRuleId: "operator.closed" } binding ||
            binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != "Korda.Orm." + method.ContainingType.Name + "." + method.Name) return false;
        object? receiver = call.Instance is { } owner ? Read(owner, owner.Type!) : null;
        var args = new object?[method.Parameters.Length];
        foreach (var arg in call.Arguments) args[arg.Parameter!.Ordinal] = ReadOperatorOperand(arg.Value, arg.Parameter.Type);
        if (method.ContainingType.Name == nameof(ScalarOperatorModels) || method.ContainingType.Name == nameof(StructuredOperatorModels))
        {
            if (args.Length is < 1 or > 5 || args.Skip(1).Any(a => a is not SqlTypeDescriptor)) throw StructuralOperatorView.Unproved(input);
            result = new StructuralOperatorFactory(method.Name, args[0], [.. args.Skip(1).Cast<SqlTypeDescriptor>()], input).Create();
        }
        else if (method.ContainingType.Name == nameof(SqlOperatorPositions) && args[0] is StructuralOperatorView view &&
            view.Count + 1 == method.Arity && method.Name[^1] is >= '1' and <= '8')
        {
            int index = method.Name[^1] - '1';
            if (index >= view.Count) throw StructuralOperatorView.Unproved(input);
            result = (binding.OperationId, args.Length) switch
            {
                ("model.operator-get", 1) => view.Get(index),
                ("model.operator-replace", 2) => view.With(index, args[1], input),
                _ => throw StructuralOperatorView.Unproved(input)
            };
        }
        else if (method.ContainingType.Name == nameof(CommutativeOperators) && args.Length == 1)
            result = args[0] is Condition condition && method.Name == nameof(CommutativeOperators.Swap)
                ? condition.Swap() : StructuralFieldDispatch.Visit(args[0], new ReorderField(method.Name), input);
        else if (receiver is StructuralOperatorView model && args.Length == 0)
            result = method.Name switch
            {
                nameof(SqlOperatorModel<ValueTuple, object>.GetArguments) => new OperatorArguments(model),
                nameof(SqlOperatorModel<ValueTuple, object>.GetConstructor) => new OperatorConstructor(model),
                _ => throw StructuralOperatorView.Unproved(input)
            };
        else throw StructuralOperatorView.Unproved(input);
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }
}
