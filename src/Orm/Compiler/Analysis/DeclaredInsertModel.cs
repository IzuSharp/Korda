using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object InsertModel(IOperation source, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        var call = source as IInvocationOperation;
        var property = source as IPropertyReferenceOperation;
        var method = call?.TargetMethod ?? property?.Property.GetMethod ?? throw new UnprovenOperand();
        var args = call?.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray() ?? [];
        var instance = call?.Instance ?? property?.Instance;
        string name = method.Name;
        object? result;
        if (name == "From")
        {
            result = method.ContainingType.Name switch
            {
                nameof(MutationSort) => Sort(args[0]),
                nameof(MutationField) => MutationField.From(ClosedField(args[0], matcher, bindings)),
                nameof(MutationAssignment) => MutationAssignment.From(Known<Assignment>(args[0])),
                nameof(MutationRow) => MutationRow.From(Fields(args[0])),
                nameof(MutationSelect) => MutationSelect.From(ClosedProjection(args[0], matcher, bindings, allowSourceAlias: true, allowScalarFields: true)),
                _ => throw new UnprovenOperand()
            };
        }
        else
        {
            var receiver = Declaration(instance ?? args[0], matcher, bindings);
            if (instance is null) args = args[1..];
            result = receiver switch
            {
                InsertBuilder insert => name switch
                {
                    nameof(MutationModel.GetInto) => insert.GetInto(),
                    nameof(MutationModel.WithInto) => insert.WithInto(Known<Table>(args[0])),
                    nameof(MutationModel.GetColumns) => insert.GetColumns(),
                    nameof(MutationModel.WithColumns) => insert.WithColumns(Items<MutationField>()),
                    nameof(MutationModel.GetValues) => insert.GetValues(),
                    nameof(MutationModel.WithValues) => insert.WithValues(Items<MutationRow>()),
                    nameof(MutationModel.GetSelect) => insert.GetSelect(),
                    nameof(MutationModel.WithSelect) => insert.WithSelect(Null(args[0]) ? null : Known<MutationSelect>(args[0])),
                    nameof(MutationModel.GetDefaultValues) => insert.GetDefaultValues(),
                    nameof(MutationModel.WithDefaultValues) => insert.WithDefaultValues(Flag()),
                    nameof(MutationModel.SourceOptions) => insert.SourceOptions(),
                    nameof(DmlOperations.OnConflict) => insert.OnConflict(Fields(args[0])),
                    nameof(DmlOperations.OnConflictConstraint) => insert.OnConflictConstraint(Name(args[0], matcher, bindings) ?? throw new UnprovenOperand()),
                    nameof(DmlOperations.OnAnyUniqueKey) => insert.OnAnyUniqueKey(),
                    nameof(DmlOperations.ConflictOptions) => insert.ConflictOptions(),
                    nameof(DmlOperations.ConflictUpdateWhere) => insert.ConflictUpdateWhere(Predicate()),
                    nameof(DmlOperations.Where) when ListOfConditions() => insert.Where(Conditions()),
                    nameof(DmlOperations.Where) => insert.Where(Predicate()),
                    nameof(DmlOperations.And) => insert.And(Predicate()),
                    nameof(DmlOperations.Or) => insert.Or(Predicate()),
                    nameof(DmlOperations.AndNot) => insert.AndNot(Predicate()),
                    nameof(DmlOperations.OrNot) => insert.OrNot(Predicate()),
                    nameof(DmlOperations.AddConditions) => insert.AddConditions(Operator(), Conditions()),
                    _ => throw new UnprovenOperand()
                },
                ConflictBuilder arbiter => name switch
                {
                    nameof(DmlOperations.ConflictOptions) => arbiter.ConflictOptions(),
                    nameof(DmlOperations.DoNothing) => arbiter.DoNothing(),
                    nameof(DmlOperations.DoUpdate) => arbiter.DoUpdate([.. Items<Assignment>()]),
                    nameof(DmlOperations.TargetWhere) => arbiter.TargetWhere(Predicate()),
                    nameof(DmlOperations.Where) when ListOfConditions() => arbiter.Where(Conditions()),
                    nameof(DmlOperations.Where) => arbiter.Where(Predicate()),
                    _ => throw new UnprovenOperand()
                },
                InsertConflictOptions options => name switch
                {
                    nameof(InsertConflictOptions.AsInsert) => options.AsInsert(),
                    nameof(InsertConflictOptions.OnDuplicateKeyIgnore) => options.OnDuplicateKeyIgnore(Flag()),
                    nameof(InsertConflictOptions.OnDuplicateKeyUpdate) => options.OnDuplicateKeyUpdate(Flag()),
                    nameof(InsertConflictOptions.GetOnDuplicateKeyUpdate) => options.GetOnDuplicateKeyUpdate(),
                    nameof(InsertConflictOptions.GetOnDuplicateKeyIgnore) => options.GetOnDuplicateKeyIgnore(),
                    nameof(InsertConflictOptions.GetOnConflict) => options.GetOnConflict(),
                    nameof(InsertConflictOptions.WithOnConflict) => options.WithOnConflict(Items<MutationField>()),
                    nameof(InsertConflictOptions.GetOnConflictWhere) => options.GetOnConflictWhere(),
                    nameof(InsertConflictOptions.WithOnConflictWhere) => options.WithOnConflictWhere(OptionalPredicate()),
                    nameof(InsertConflictOptions.GetUpdateSet) => options.GetUpdateSet(),
                    nameof(InsertConflictOptions.WithUpdateSet) => options.WithUpdateSet(Items<MutationAssignment>()),
                    nameof(InsertConflictOptions.GetUpdateWhere) => options.GetUpdateWhere(),
                    nameof(InsertConflictOptions.WithUpdateWhere) => options.WithUpdateWhere(OptionalPredicate()),
                    nameof(InsertConflictOptions.AddConditions) => options.AddConditions(Operator(), Conditions()),
                    _ => throw new UnprovenOperand()
                },
                InsertSourceOptions options => name switch
                {
                    nameof(InsertSourceOptions.GetDefaultValues) => options.GetDefaultValues(),
                    nameof(InsertSourceOptions.WithDefaultValues) => options.WithDefaultValues(Flag()),
                    nameof(InsertSourceOptions.AsInsert) => options.AsInsert(),
                    _ => throw new UnprovenOperand()
                },
                MutationSort sort => name switch
                {
                    "get_Direction" => sort.Direction,
                    "get_Nulls" => sort.Nulls,
                    "get_Field" => sort.Field,
                    _ => throw new UnprovenOperand()
                },
                MutationRow row when name == "get_Fields" => row.Fields,
                MutationField field when name == "get_Type" => field.Type,
                MutationField field when name == "get_ColumnName" => field.ColumnName,
                MutationSelect select when name == "get_Fields" => select.Fields,
                MutationSelect select when name == "get_Aliases" => select.Aliases,
                MutationAssignment assignment => name switch
                {
                    "get_Select" => assignment.Select,
                    "get_Targets" => assignment.Targets,
                    "get_Values" => assignment.Values,
                    "get_UsesSelect" => assignment.UsesSelect,
                    _ => throw new UnprovenOperand()
                },
                _ => throw new UnprovenOperand()
            };
        }
        bindings.Add(binding);
        return result ?? MissingMetadataMember.Value;

        MutationSort Sort(IOperation term)
        {
            if (term is not IInvocationOperation key || matcher.Match(key.TargetMethod).Binding is not { OperationId: "order.key" } sortBinding)
                throw new UnprovenOperand();
            var parts = key.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
            var direction = key.TargetMethod.Name switch
            {
                nameof(FieldOperations.Asc) => SortDirection.Ascending,
                nameof(FieldOperations.Desc) => SortDirection.Descending,
                nameof(SortFieldModel.SortDefault) => SortDirection.Default,
                _ => throw new UnprovenOperand()
            };
            var nulls = parts.Length == 1 ? NullOrder.Unspecified : parts[1].ConstantValue is { HasValue: true, Value: int n } ? (NullOrder)n : throw new UnprovenOperand();
            var result = MutationSort.From(FieldOperations.Order(ClosedField(parts[0], matcher, bindings), direction, nulls));
            bindings.Add(sortBinding);
            return result;
        }
        T Known<T>(IOperation v) where T : class => Declaration(v, matcher, bindings) as T ?? throw new UnprovenOperand();
        IEnumerable<T> Items<T>() where T : class => ModelItems<T>(args[0], matcher, bindings);
        IField[] Fields(IOperation v) => [.. Elements(v, "Korda.Orm.IField").Select(f => ClosedField(f, matcher, bindings))];
        Condition Predicate() => ClosedCondition(args[0], matcher, bindings);
        Condition? OptionalPredicate() => Null(args[0]) ? null : Predicate();
        Condition[] Conditions() => [.. Elements(args[^1], "Korda.Orm.Condition").Select(c => ClosedCondition(c, matcher, bindings))];
        bool ListOfConditions() => method.Parameters[^1].Type is IArrayTypeSymbol or INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T };
        bool Flag() => args[0].ConstantValue is { HasValue: true, Value: bool b } ? b : throw new UnprovenOperand();
        ConditionOperator Operator() => args.Length == 1 ? ConditionOperator.And :
            args[0].ConstantValue is { HasValue: true, Value: int kind } ? (ConditionOperator)kind : throw new UnprovenOperand();
        static bool Null(IOperation v) => v.ConstantValue is { HasValue: true, Value: null };
    }
}
