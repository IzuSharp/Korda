using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class RetainedValuesInputs
{
    internal static StructuralInputQuery? Prove(IInvocationOperation root, KnownMethodMatcher matcher, out ScalarProblem? problem)
    {
        problem = null;
        if (matcher.Match(root.TargetMethod).Binding is not { OperationId: "select.from" } from ||
            root.Arguments.FirstOrDefault(a => a.Parameter!.Ordinal == 1) is not { } tableArg ||
            Local(tableArg.Value) is not { } owner || !StructuralSqlOperand.IsRetainedRelation(owner, matcher) ||
            root.Arguments.FirstOrDefault(a => a.Parameter!.Ordinal == 0)?.Value is not IInvocationOperation project ||
            matcher.Match(project.TargetMethod).Binding?.OperationId != "select.projection" ||
            project.Arguments.Any(a => Local(a.Value) is null && (a.Value is not IInvocationOperation column ||
                StructuralSqlOperand.RetainedColumnOwner(column, matcher) is null)))
            return null;
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var ids = new RelationId.AllocationScope();
        var reader = new StructuralSqlOperand(matcher, recipes) { FrozenValuesOwner = owner };
        try
        {
            if (reader.Read(root, root.Type!) is not Query<object> query || reader.FrozenValueSlots.Count == 0)
                return null;
            QueryValidator.Validate(query.Node);
            if (ids.Used != 0 || reader.TableReads.Count != project.Arguments.Length + 1)
                throw new StructuralSqlOperand.Unproved(root, "ORMPC004", "The retained VALUES projection requires fixed columns from one retained relation.");
            return new(root, root, from, [tableArg], [.. reader.FrozenValueSlots], query, recipes.ToImmutable())
            {
                RetainedValuesTable = owner, RetainedValueOrdinals = [.. reader.FrozenValueOrdinals],
                SurroundingTables = [.. reader.TableReads], ReceiverOperations = reader.ReceiverOperations.ToImmutable()
            };
        }
        catch (StructuralSqlOperand.Unproved invalid) { problem = invalid.Problem; }
        catch (Exception invalid) when (invalid is KordaOrmException or ArgumentException)
        {
            problem = new(root, "ORMPC008", invalid.Message);
        }
        return null;
    }

    private static ILocalReferenceOperation? Local(IOperation value)
    {
        while (value is IConversionOperation { OperatorMethod: null, Conversion.IsReference: true, IsImplicit: true } conversion)
            value = conversion.Operand;
        return value as ILocalReferenceOperation;
    }
}
