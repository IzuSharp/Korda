using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record DeclaredJsonProjection(PostgresDeclarationRecipe Declaration, IInvocationOperation Returning,
    IArgumentOperation Source, MethodBinding ReturningMethod, MethodBinding SelectMethod, ImmutableArray<MethodBinding> DescriptorMethods)
{
    internal static DeclaredJsonProjection? Recognize(IInvocationOperation select, ITypeSymbol row, KnownMethodMatcher matcher, SemanticModel model)
    {
        if (matcher.Match(select.TargetMethod).Binding is not { OperationId: "select.projection" } selectMethod ||
            select.Arguments is not [{ Value: IInvocationOperation returning }] ||
            matcher.Match(returning.TargetMethod).Binding is not { SemanticRecipeId: "Korda.Orm.Sql.Returning", ResultRuleId: "field.target-descriptor" } returningMethod ||
            returning.Arguments.Length != 2 || returning.Type is not INamedTypeSymbol { TypeArguments: [var projected] } ||
            !SymbolEqualityComparer.Default.Equals(projected, row)) return null;
        var descriptor = returning.Arguments.Single(arg => arg.Parameter!.Ordinal == 1).Value;
        if (descriptor is not IPropertyReferenceOperation { Instance: IInvocationOperation factory, Property.GetMethod: { } getter } ||
            getter.OriginalDefinition.GetDocumentationCommentId() != "M:Korda.Orm.PostgresTypeDeclaration`1.get_Type" ||
            getter.ContainingAssembly.Identity.GetDisplayName() != typeof(PostgresTypeDeclaration<>).Assembly.FullName ||
            factory.Arguments.FirstOrDefault(arg => arg.Parameter?.Name == "snapshot")?.Value is not
                IDelegateCreationOperation { Target: IAnonymousFunctionOperation { Symbol.IsStatic: true } } ||
            PostgresDeclarationFactory.Resolve(factory, matcher, model.Compilation, out var methods) is not
                { EnumName: not null, CodecId: "enum.labels" } declaration) return null;
        return new(declaration, returning, returning.Arguments.Single(arg => arg.Parameter!.Ordinal == 0), returningMethod, selectMethod, methods);
    }

    internal CompiledStatement Read(StructuralSqlOperand reader, ImmutableArray<string>.Builder recipes)
    {
        if (reader.Read(Source.Value, Source.Parameter!.Type) is not IField field ||
            QueryProjection.Payload(field) is not { Node: JsonConstructionNode { Operation: FunctionId.JsonQuery or FunctionId.JsonbQuery or
                FunctionId.JsonValue or FunctionId.JsonbValue } operation } payload ||
            !ReferenceEquals(payload.Captured, ParameterValues.Empty))
            throw new StructuralSqlOperand.Unproved(Source.Value, "ORMPC004", "The declared SQL/JSON result needs a closed path receiver.");
        reader.RecordReceiverOperation(ReturningMethod, Returning, StructuralDocumentConstructor.ReceiverKind(field, Returning));
        recipes.AddRange(DescriptorMethods.Select(method => method.ReplayRecipeId!));
        recipes.Add(ReturningMethod.ReplayRecipeId!);
        recipes.Add(SelectMethod.ReplayRecipeId!);
        var type = Declaration.ValueType.Descriptor;
        var node = Sql.DocumentReturningNode(operation, type);
        var column = SqlSemanticBuilder.ProjectColumn(node, type, 0, ordinalAliases: false);
        return new(SqlSemanticBuilder.SelectProjection([new(node, column.Alias, type)]), ResultShape.Flat([column]));
    }
}
