using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record ScopedMultisetQuery(DtoProjection Mapping, IArgumentOperation From, IArgumentOperation Predicate,
    MethodBinding SelectMethod, MethodBinding FromMethod, MethodBinding WhereMethod)
{
    internal static ScopedMultisetQuery? Recognize(IInvocationOperation root, ITypeSymbol row, SemanticModel model, KnownMethodMatcher matcher)
    {
        if (matcher.Match(root.TargetMethod).Binding is not { SemanticRecipeId: "Korda.Orm.QueryOperations.Where", OperationId: "select.where" } where ||
            root.Arguments is not [{ Parameter.Ordinal: 0, Value: IInvocationOperation from }, { Parameter.Ordinal: 1 } predicate] ||
            matcher.Match(from.TargetMethod).Binding is not { SemanticRecipeId: "Korda.Orm.QueryOperations.From", OperationId: "select.from" } source ||
            from.Arguments is not [{ Parameter.Ordinal: 0, Value: IInvocationOperation select }, { Parameter.Ordinal: 1 } table] ||
            matcher.Match(select.TargetMethod).Binding is not { OperationId: "select.projection" } projection ||
            DtoProjectionProof.Prove(select, row, model, matcher, out _) is not { OutputFields.Length: > 0 } mapping ||
            mapping.OutputFields.Any(field => field.Member.Nested is not { Kind: "Collection" } ||
                !FixedRowComparison.PositionalAggregate(field.Field.TargetMethod) && !ScalarFieldCompiler.VariableAggregate(field.Field.TargetMethod)))
            return null;
        return new(mapping, table, predicate, projection, source, where);
    }

    internal CompiledStatement Read(StructuralSqlOperand reader, KnownMethodMatcher matcher, ImmutableArray<string>.Builder recipes)
    {
        var items = ImmutableArray.CreateBuilder<ProjectionItem>(Mapping.OutputFields.Length);
        var columns = ImmutableArray.CreateBuilder<ResultColumn>(Mapping.OutputFields.Length);
        foreach (var output in Mapping.OutputFields)
        {
            var call = output.Field;
            if (matcher.Match(call.TargetMethod).Binding is not { OperationId: "nested.multiset-agg" or "nested.multiset-agg-distinct",
                ReplayRecipeId: { } recipe } method || call.Type is not INamedTypeSymbol { TypeArguments: [var carrier] })
                throw Invalid(call);
            IField[] fields;
            if (ScalarFieldCompiler.VariableAggregate(call.TargetMethod))
            {
                if (FixedRowComparison.SequenceElements(call.Arguments.Single().Value) is not { } sequence)
                    throw Invalid(call);
                fields = [.. sequence.Select(element => Field(FixedRowComparison.UnwrapField(element)))];
            }
            else
            {
                fields = new IField[call.Arguments.Length];
                foreach (var arg in call.Arguments)
                    fields[arg.Parameter!.Ordinal] = Field(arg.Value);
            }
            var projected = QueryProjection.Create<DynamicRecord>(fields, ordinalAliases: true);
            var type = SqlTypeDescriptor.FromMetadata(new("nested.collection"), ClrIdentityBuilder.FromSymbol(carrier, call.SemanticModel!.Compilation),
                SqlNullability.NonNull, new());
            var aggregate = SqlSemanticBuilder.CollectionAggregate(QueryProjection.Items(projected), output.Member.Nested!.ElementIdentity,
                null, type, method.OperationId == "nested.multiset-agg-distinct");
            var named = SqlSemanticBuilder.Alias(aggregate, output.Alias);
            items.Add(new(aggregate, output.Alias, type));
            columns.Add(SqlSemanticBuilder.ProjectColumn(named, type, columns.Count, ordinalAliases: false));
            recipes.Add(recipe);
            recipes.Add(output.AliasBinding.ReplayRecipeId!);
        }
        recipes.Add(Mapping.ProjectBinding.ReplayRecipeId!);
        recipes.Add(SelectMethod.ReplayRecipeId!);
        var select = SqlSemanticBuilder.SelectProjection(items.MoveToImmutable());
        if (reader.Read(From.Value, From.Parameter!.Type) is not Table table ||
            reader.Read(Predicate.Value, Predicate.Parameter!.Type) is not Condition where ||
            !ReferenceEquals(table.Captured, ParameterValues.Empty) || !ReferenceEquals(where.Captured, ParameterValues.Empty))
            throw Invalid(From);
        recipes.Add(FromMethod.ReplayRecipeId!);
        recipes.Add(WhereMethod.ReplayRecipeId!);
        var body = SqlSemanticBuilder.Where(SqlSemanticBuilder.From(select, table.Node), where.Node);
        return new(body, ResultShape.Flat(columns.MoveToImmutable()));

        IField Field(IOperation operand) => reader.Read(operand, operand.Type!) is IField field &&
            ReferenceEquals(QueryProjection.Payload(field).Captured, ParameterValues.Empty) ? field : throw Invalid(operand);
    }

    private static StructuralSqlOperand.Unproved Invalid(IOperation at) =>
        new(at, "ORMPC004", "The scoped multiset requires known projected fields, a retained table and a closed filter.");
}
