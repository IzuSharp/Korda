using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record ScopedNestedQuery(DtoProjection Mapping, IArgumentOperation From, MethodBinding FromMethod,
    IArgumentOperation? Sort, MethodBinding? SortMethod)
{
    internal static ScopedNestedQuery? Recognize(IInvocationOperation root, ITypeSymbol row, SemanticModel model,
        KnownMethodMatcher matcher)
    {
        IArgumentOperation? sort = null;
        MethodBinding? order = null;
        if (matcher.Match(root.TargetMethod).Binding is { OperationId: "query.order", ReplayRecipeId: "Korda.Orm.QueryOperations.OrderBy" } binding &&
            root.Arguments is [{ Parameter.Ordinal: 0, Value: IInvocationOperation fromCall }, { Parameter.Ordinal: 1 } argument])
        {
            root = fromCall;
            sort = argument;
            order = binding;
        }
        if (root.Arguments is not [{ Parameter.Ordinal: 0, Value: IInvocationOperation select }, { Parameter.Ordinal: 1 } from] ||
            matcher.Match(root.TargetMethod).Binding is not { OperationId: "select.from", ReplayRecipeId: not null } source ||
            matcher.Match(select.TargetMethod).Binding?.OperationId != "select.projection" ||
            !select.Descendants().OfType<IInvocationOperation>().Any(call => call.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Nested") ||
            DtoProjectionProof.Prove(select, row, model, matcher, out _, scopedCollections: true) is not { OutputFields.Length: > 0 } mapping ||
            mapping.OutputFields.Any(field => matcher.Match(field.Field.TargetMethod).Binding?.ReplayRecipeId is not
                ("Korda.Orm.Nested.Optional" or "Korda.Orm.Nested.Collect" or "Korda.Orm.Nested.Multiset"))) return null;
        return new(mapping, from, source, sort, order);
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
                var binding = matcher.Match(call.TargetMethod).Binding!;
                bool optional = binding.OperationId == "nested.optional-row";
                var carrier = ((INamedTypeSymbol)call.Type!).TypeArguments.Single();
                var type = SqlTypeDescriptor.FromMetadata(new(optional ? "nested.optional" : "nested.collection"),
                    ClrIdentityBuilder.FromSymbol(carrier, source.SemanticModel!.Compilation), SqlNullability.NonNull, new());
                var mappingId = field.Member.Nested!.ElementIdentity;
                SqlNode node;
                if (optional)
                {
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
                    node = SqlSemanticBuilder.OptionalRow(children, type, (payload.ColumnSource as Table)?.Node, payload.Node, mappingId);
                }
                else
                {
                    Query<object>? child = null;
                    NestedBudget? budget = null;
                    foreach (var argument in call.Arguments)
                    {
                        if (argument.Parameter!.Ordinal == 0)
                            child = reader.Read(argument.Value, argument.Parameter.Type) as Query<object> ?? throw Closed(argument);
                        else if (!NestedQueryProof.ReadOptions(argument, out budget, out var diagnostic))
                            throw new StructuralSqlOperand.Unproved(argument, diagnostic, "The nested collection requires a known valid budget.");
                    }
                    if (child is null || !ReferenceEquals(child.Captured, ParameterValues.Empty)) throw Closed(call);
                    node = SqlSemanticBuilder.NestedCollection(child.Node, mappingId, budget, binding.OperationId == "nested.collect");
                }
                items.Add(new(node, field.Alias, type));
                columns.Add(SqlSemanticBuilder.ProjectColumn(SqlSemanticBuilder.Alias(node, field.Alias), type, columns.Count, ordinalAliases: false));
                recipes.Add(binding.ReplayRecipeId!);
                recipes.Add(field.AliasBinding.ReplayRecipeId!);
            }
            recipes.Add(Mapping.ProjectBinding.ReplayRecipeId!);
            recipes.Add(matcher.Match(Mapping.Select.TargetMethod).Binding!.ReplayRecipeId!);
            var table = reader.Read(From.Value, From.Parameter!.Type) as TableLike;
            if (table is null || !ReferenceEquals(table.Captured, ParameterValues.Empty)) throw Closed(From);
            recipes.Add(FromMethod.ReplayRecipeId!);
            QueryNode query = SqlSemanticBuilder.From(SqlSemanticBuilder.SelectProjection(items.MoveToImmutable()), table.Node);
            var shape = ResultShape.Flat(columns.MoveToImmutable());
            if (Sort is not null)
            {
                if (reader.Read(Sort.Value, Sort.Parameter!.Type) is not SortField[] sort) throw Closed(Sort);
                var (terms, captures) = QueryOperations.OrderTerms(sort);
                if (!ReferenceEquals(captures, ParameterValues.Empty)) throw Closed(Sort);
                query = SqlSemanticBuilder.OrderBy(query, terms);
                recipes.Add(SortMethod!.ReplayRecipeId!);
            }
            QueryValidator.Validate(query);
            problem = null;
            return new(source, new CompiledStatement(query, shape),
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
            new(value, "ORMPC004", "The nested projection requires proved physical inputs and a closed source relation.");
    }
}
