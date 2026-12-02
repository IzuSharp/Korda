using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object GuardedWrite(IInvocationOperation call, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings, Func<IOperation, object?>? resolve = null)
    {
        resolve ??= value => Declaration(value, matcher, bindings);
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        var receiver = resolve(args[0]);
        object result = (receiver, call.TargetMethod.Name) switch
        {
            (Table target, nameof(Sql.Update)) => Sql.Update(target),
            (Table target, nameof(Sql.DeleteFrom)) => Sql.DeleteFrom(target),
            (UpdateBuilder update, nameof(DmlOperations.AllRows)) => update.AllRows(),
            (DeleteBuilder delete, nameof(DmlOperations.AllRows)) => delete.AllRows(),
            (UpdateBuilder update, nameof(DmlOperations.SetNull)) => update.Set(MutationAssignments.Null(ClosedField(args[1], matcher, bindings))),
            (UpdateBuilder update, nameof(DmlOperations.Set)) when binding.OperationId == "update.set-row-query" =>
                update.Set(ClosedRow(args[1], matcher, bindings), ExistenceQuery(args[2], matcher, bindings)),
            (UpdateBuilder update, nameof(DmlOperations.Set)) when binding.OperationId == "update.set-row-value" =>
                update.Set(ClosedRow(args[1], matcher, bindings), ClosedRow(args[2], matcher, bindings)),
            (UpdateBuilder update, nameof(DmlOperations.Set)) when args.Length == 3 => update.Set(Sql.AssignField(
                ClosedField(args[1], matcher, bindings), ClosedField(args[2], matcher, bindings))),
            (UpdateBuilder update, nameof(DmlOperations.Set)) => update.Set(Elements(args[1], "Korda.Orm.Assignment")
                .Select(a => resolve(a) as Assignment ?? throw new UnprovenOperand()).ToArray()),
            _ => throw new UnprovenOperand()
        };
        bindings.Add(binding);
        return result;
    }
}
