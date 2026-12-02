using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class ParameterFactoryProof
{
    internal static bool UsesType(IInvocationOperation factory, ScalarValueType value, PostgresDeclarationRecipe? declaration,
        SemanticModel model, KnownMethodMatcher matcher)
    {
        if (matcher.Match(factory.TargetMethod).Binding is not { OperationId: "atom.a02.param", EvaluationRecipeId: "parameter.handle" } ||
            factory.TargetMethod.ReturnType is not INamedTypeSymbol { Name: "Param" }) return false;
        var name = factory.Arguments.FirstOrDefault(a => a.Parameter?.Name == "name");
        if (name is not null && name.Value.ConstantValue is not { HasValue: true, Value: string }) return false;
        var witness = factory.Arguments.FirstOrDefault(a => a.Parameter?.Name == "type");
        if (declaration is not null)
            return witness?.Value is IPropertyReferenceOperation { Property.Name: "Type" } property &&
                SymbolEqualityComparer.Default.Equals(property.Property.ContainingType.OriginalDefinition,
                    model.Compilation.GetTypeByMetadataName("Korda.Orm.PostgresTypeDeclaration`1")) &&
                PostgresDeclarationFactory.Resolve(property.Instance, matcher, model.Compilation, out _) == declaration;
        if (witness is null) return value.InferredDescriptor == value.Descriptor;
        return witness.Parameter!.Type.Name == "Field"
            ? NameInspectionLiteral.ReadAtomWitness(witness.Value, value, matcher)?.Descriptor == value.Descriptor
            : ScalarExpressionPlanner.UsesFixedDescriptor(model, witness.Value, value.Member);
    }
}
