using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal bool IncludesTypedAtom { get; private set; }

    private bool TryReadTypedAtom(IOperation input, out object? value)
    {
        value = null;
        if (input is not IInvocationOperation call ||
            matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "atom.typed-field", ReplayRecipeId: { } recipe } binding)
            return false;
        value = TypedAtomField(call, binding, arg => Read(arg.Value, arg.Parameter!.Type));
        recipes.Add(recipe);
        IncludesTypedAtom = true;
        IncludesStructuralQuery = true;
        return true;
    }

    internal static IField TypedAtomField(IInvocationOperation call, MethodBinding binding, Func<IArgumentOperation, object?> readWitness)
    {
        if (binding.OperationId is not { } operation || binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != "Korda.Orm.Sql." + call.TargetMethod.Name ||
            call.Type is not INamedTypeSymbol { TypeArguments: [var result] })
            throw new Unproved(call, "ORMPC012", "The typed atom needs its original public SQL operation.");
        var argument = call.Arguments.SingleOrDefault();
        SqlTypeDescriptor descriptor;
        if (argument is null)
        {
            var scalar = ScalarValueType.Find(result) ?? ScalarValueType.DocumentAtom(result);
            if (scalar is null) throw new Unproved(call, "ORMPC004", "The SQL atom needs a closed scalar result type.");
            descriptor = binding.OperationId == "atom.a02.domainValue" ? scalar.Descriptor : scalar.InferredDescriptor;
            if (binding.OperationId == "atom.a02.castNull" && result.IsReferenceType)
                descriptor = descriptor with { Nullability = SqlNullability.Nullable };
        }
        else
        {
            var witness = readWitness(argument);
            descriptor = witness switch
            {
                SqlTypeDescriptor declared => declared,
                IField field => field.TypeDescriptor,
                _ => throw new Unproved(argument.Value, "ORMPC004", "The SQL atom needs a proved field or descriptor.")
            };
        }
        return (IField)StructuralDocumentConstructor.WithType(descriptor, new TypedAtom(operation, argument is null), call);
    }

    private sealed record TypedAtom(string Operation, bool Inferred) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Operation switch
        {
            "atom.a02.castNull" => Sql.CastNull(type),
            "atom.a02.defaultValue" => Inferred ? Sql.DefaultValue<T>() : Sql.DefaultValue(type),
            "atom.a02.domainValue" => Inferred ? Sql.Value<T>() : Sql.Value(type),
            _ => throw new InvalidOperationException("Unexpected typed SQL atom.")
        };
    }
}
