using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadGrouping(IOperation input, out object? result)
    {
        result = null;
        if (input is not IInvocationOperation call ||
            matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "query.grouping" } binding ||
            binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != $"Korda.Orm.{call.TargetMethod.ContainingType.Name}.{call.TargetMethod.Name}") return false;

        var operands = new object?[call.TargetMethod.Parameters.Length];
        foreach (var argument in call.Arguments)
            operands[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
        result = (call.TargetMethod.Name, operands) switch
        {
            (nameof(Sql.EmptyGroupingSet), []) => Sql.EmptyGroupingSet(),
            (nameof(Sql.Rollup), [IField[] keys]) => Sql.Rollup(keys),
            (nameof(Sql.Rollup), [IFieldOrRow[] keys]) => Sql.Rollup(keys),
            (nameof(Sql.Cube), [IField[] keys]) => Sql.Cube(keys),
            (nameof(Sql.Cube), [IFieldOrRow[] keys]) => Sql.Cube(keys),
            (nameof(Sql.GroupingSets), [IField[] keys]) => Sql.GroupingSets(keys),
            (nameof(Sql.GroupingSets), [IField[][] sets]) => Sql.GroupingSets(sets),
            (nameof(Sql.GroupingSets), [IReadOnlyCollection<IField>[] sets]) => Sql.GroupingSets(sets),
            (nameof(Sql.Grouping), [IField key]) => Sql.Grouping(key),
            (nameof(GroupingOperations.GroupBy), [Query<object> query, IGroupField[] keys]) => query.GroupBy(keys),
            (nameof(GroupingOperations.GroupBy), [Query<object> query, IReadOnlyCollection<IGroupField> keys]) => query.GroupBy(keys),
            (nameof(GroupingOperations.AddGroupBy), [Query<object> query, IGroupField[] keys]) => query.AddGroupBy(keys),
            (nameof(GroupingOperations.AddGroupBy), [Query<object> query, IReadOnlyCollection<IGroupField> keys]) => query.AddGroupBy(keys),
            (nameof(GroupingOperations.GroupByDistinct), [Query<object> query, IGroupField[] keys]) => query.GroupByDistinct(keys),
            (nameof(GroupingOperations.GroupByDistinct), [Query<object> query, IReadOnlyCollection<IGroupField> keys]) => query.GroupByDistinct(keys),
            (nameof(GroupingOperations.WithGroupBy), [Query<object> query, IReadOnlyCollection<IGroupField> keys]) => query.WithGroupBy(keys),
            (nameof(GroupingOperations.WithGroupByDistinct), [Query<object> query, bool distinct]) => query.WithGroupByDistinct(distinct),
            (nameof(GroupingOperations.GetGroupBy), [Query<object> query]) => query.GetGroupBy(),
            (nameof(GroupingOperations.GetGroupByDistinct), [Query<object> query]) => query.GetGroupByDistinct(),
            _ => throw new Unproved(call, "ORMPC004", "Grouping requires ordered fields, rows or grouping sets from a known query.")
        };
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }
}
