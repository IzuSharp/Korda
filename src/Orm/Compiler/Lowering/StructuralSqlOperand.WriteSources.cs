using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal static bool ContainsWriteSource(IInvocationOperation call, KnownMethodMatcher matcher) =>
        call.DescendantsAndSelf().OfType<IInvocationOperation>().Any(part => matcher.Match(part.TargetMethod).Binding is
            { ResultRuleId: "mutation.closed-source" } or { OperationId: "merge.using-dual" });

    private bool TryReadWriteSource(IInvocationOperation call, out object? result)
    {
        result = null;
        var binding = matcher.Match(call.TargetMethod).Binding;
        if (binding is null) return false;
        if (binding.ResultRuleId != "mutation.closed-source" &&
            !(binding.OperationId is "delete.confirm-all-rows" or "update.confirm-all-rows" or "update.where" or "delete.where" &&
              (call.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is IInvocationOperation previous && ContainsWriteSource(previous, matcher) ||
               call.Parent is IArgumentOperation { Parameter.Ordinal: 0, Parent: IInvocationOperation next } &&
               matcher.Match(next.TargetMethod).Binding?.ResultRuleId == "mutation.closed-source")))
            return false;
        var args = new object?[call.TargetMethod.Parameters.Length];
        foreach (var arg in call.Arguments)
            args[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type);
        result = (binding.OperationId, args) switch
        {
            ("update.source", [UpdateBuilder update, SqlName name]) => update.From(name),
            ("update.source", [UpdateBuilder update, SqlFragment source, string alias, ResultShape shape]) => update.From(source, alias, shape),
            ("update.source", [UpdateBuilder update, SqlProfile profile, string sql, string alias, ResultShape shape, SqlTemplatePart[] parts]) =>
                update.From(profile, sql, alias, shape, parts),
            ("update.source", [UpdateBuilder update, SqlProfile profile, string sql, string alias, ResultShape shape, IField first, IField[] rest]) =>
                update.From(profile, sql, alias, shape, first, rest),
            ("delete.source", [DeleteBuilder delete, SqlName name]) => delete.Using(name),
            ("delete.source", [DeleteBuilder delete, SqlFragment source, string alias, ResultShape shape]) => delete.Using(source, alias, shape),
            ("delete.source", [DeleteBuilder delete, SqlProfile profile, string sql, string alias, ResultShape shape, SqlTemplatePart[] parts]) =>
                delete.Using(profile, sql, alias, shape, parts),
            ("delete.source", [DeleteBuilder delete, SqlProfile profile, string sql, string alias, ResultShape shape, IField first, IField[] rest]) =>
                delete.Using(profile, sql, alias, shape, first, rest),
            ("update.set", [UpdateBuilder update, IField column, Query<object> { Projection.Fields: [var output] } query]) =>
                update.Set(Sql.AssignField(column, ScalarField(query, output, call))),
            ("merge.with", [MergeBuilder merge, Cte[] definitions]) => merge.With(definitions),
            ("update.confirm-all-rows", [UpdateBuilder update]) => update.AllRows(),
            ("delete.confirm-all-rows", [DeleteBuilder delete]) => delete.AllRows(),
            ("update.where", [UpdateBuilder update, Condition guard]) => update.Where(guard),
            ("delete.where", [DeleteBuilder delete, Condition guard]) => delete.Where(guard),
            _ => null
        };
        if (result is null) return false;
        recipes.Add(binding.ReplayRecipeId!);
        return true;
    }
}
