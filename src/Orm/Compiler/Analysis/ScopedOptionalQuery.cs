using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record ScopedOptionalQuery(DtoProjection Mapping, IArgumentOperation From, MethodBinding FromMethod)
{
    internal static ScopedOptionalQuery? Recognize(IInvocationOperation root, ITypeSymbol row, SemanticModel model,
        KnownMethodMatcher matcher)
    {
        if (root.Arguments is not [{ Parameter.Ordinal: 0, Value: IInvocationOperation select }, { Parameter.Ordinal: 1 } from] ||
            matcher.Match(root.TargetMethod).Binding is not { OperationId: "select.from", ReplayRecipeId: not null } source ||
            matcher.Match(select.TargetMethod).Binding?.OperationId != "select.projection" ||
            !select.Descendants().OfType<IInvocationOperation>().Any(call => call.TargetMethod.Name == nameof(Nested.Optional)) ||
            DtoProjectionProof.Prove(select, row, model, matcher, out _) is not { OutputFields.Length: > 0 } mapping ||
            mapping.OutputFields.Any(field => field.Member.Nested?.Kind != "OptionalRow" ||
                matcher.Match(field.Field.TargetMethod).Binding?.ReplayRecipeId != "Korda.Orm.Nested.Optional")) return null;
        return new(mapping, from, source);
    }

    internal StructuralQuery? Prove(IInvocationOperation source, KnownMethodMatcher matcher, out ScalarProblem? problem)
    {
        using var ids = new RelationId.AllocationScope();
        var recipes = ImmutableArray.CreateBuilder<string>();
        var reader = new StructuralSqlOperand(matcher, recipes) { ReadProjectedColumns = true };
        try
        {
            var items = ImmutableArray.CreateBuilder<ProjectionItem>(Mapping.OutputFields.Length);
            var columns = ImmutableArray.CreateBuilder<ResultColumn>(Mapping.OutputFields.Length);
            foreach (var field in Mapping.OutputFields)
            {
                var call = field.Field;
                ImmutableArray<ProjectionItem> children = default;
                IField? key = null;
                foreach (var argument in call.Arguments)
                {
                    if (argument.Parameter!.Ordinal == 1) { key = ReadField(argument.Value); continue; }
                    var project = (IInvocationOperation)argument.Value;
                    var inputs = FixedRowComparison.SequenceElements(project.Arguments.Single().Value)!.Value;
                    var fields = inputs.Select(v => ReadField(FixedRowComparison.UnwrapField(v))).ToArray();
                    children = QueryProjection.Items(QueryProjection.Create<DynamicRecord>(fields, ordinalAliases: false));
                    recipes.Add(Mapping.ProjectBinding.ReplayRecipeId!);
                }
                var payload = (IFieldPayload)key!;
                var carrier = ((INamedTypeSymbol)call.Type!).TypeArguments.Single();
                var type = SqlTypeDescriptor.FromMetadata(new("nested.optional"),
                    ClrIdentityBuilder.FromSymbol(carrier, source.SemanticModel!.Compilation), SqlNullability.NonNull, new());
                var node = SqlSemanticBuilder.OptionalRow(children, type, (payload.ColumnSource as Table)?.Node,
                    payload.Node, field.Member.Nested!.ElementIdentity);
                items.Add(new(node, field.Alias, type));
                columns.Add(SqlSemanticBuilder.ProjectColumn(SqlSemanticBuilder.Alias(node, field.Alias), type, columns.Count, ordinalAliases: false));
                recipes.Add("Korda.Orm.Nested.Optional");
                recipes.Add(field.AliasBinding.ReplayRecipeId!);
            }
            recipes.Add(Mapping.ProjectBinding.ReplayRecipeId!);
            recipes.Add(matcher.Match(Mapping.Select.TargetMethod).Binding!.ReplayRecipeId!);
            var table = reader.Read(From.Value, From.Parameter!.Type) as TableLike;
            if (table is null || !ReferenceEquals(table.Captured, ParameterValues.Empty)) throw Closed(From);
            recipes.Add(FromMethod.ReplayRecipeId!);
            var query = SqlSemanticBuilder.From(SqlSemanticBuilder.SelectProjection(items.MoveToImmutable()), table.Node);
            QueryValidator.Validate(query);
            problem = null;
            return new(source, new CompiledStatement(query, ResultShape.Flat(columns.MoveToImmutable())),
                recipes.ToImmutable(), ids.Used, [.. reader.TableReads]) { ReceiverOperations = reader.ReceiverOperations.ToImmutable() };
        }
        catch (StructuralSqlOperand.Unproved failure) { problem = failure.Problem; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException)
        { problem = new(source, "ORMPC008", error.Message); }
        return null;

        IField ReadField(IOperation value) =>
            reader.Read(value, value.Type!) is IField field && ReferenceEquals(QueryProjection.Payload(field).Captured, ParameterValues.Empty)
                ? field : throw Closed(value);
        static StructuralSqlOperand.Unproved Closed(IOperation value) =>
            new(value, "ORMPC004", "The optional row requires proved physical columns, its presence key and a closed FROM relation.");
    }
}
