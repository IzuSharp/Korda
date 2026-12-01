using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private Field<T> Aggregate<T>(ScalarExpressionPlan expression, AggregateId id, SqlType<T> result)
    {
        var arguments = expression.Operands.Select(operand =>
        {
            var type = (INamedTypeSymbol)operand.Invocation.Type!;
            return For(ScalarValueType.Find(type.TypeArguments[0])!).Field(operand);
        }).ToArray();
        string? operation = expression.Binding.OperationId;
        try
        {
            if (id is AggregateId.Sum or AggregateId.Avg)
            {
                var parameter = (INamedTypeSymbol)expression.Invocation.TargetMethod.Parameters[0].Type;
                string inputId = ScalarValueType.Find(parameter.TypeArguments[0])!.Descriptor.Id.Value;
                var field = Sql.NumericAggregate(arguments[0], result, id == AggregateId.Sum ? FunctionId.Sum : FunctionId.Avg, inputId);
                return operation is "aggregate.sumDistinct" or "aggregate.avgDistinct" ? Sql.DistinctAggregate(field) : field;
            }
            if (id == AggregateId.Count && (arguments.Length == 0 || operation is "aggregate.count" or "aggregate.countDistinct"))
            {
                var nodes = arguments.Select(field => QueryProjection.Payload(field).Node).ToImmutableArray();
                return new(result, SqlSemanticBuilder.Function(FunctionId.Count, nodes, result.Descriptor, null,
                    operation == "aggregate.countDistinct"), ParameterValues.Empty);
            }
            if (id is AggregateId.Count or AggregateId.ApproxCountDistinct or AggregateId.ApproxCountLargeDistinct)
                return Sql.AggregateField(id, result, operation == "aggregate.countLargeDistinct", null, arguments);
            return Sql.NumericSetAggregate(id, result, operation == "aggregate.productDistinct", arguments);
        }
        catch (KordaOrmException error) when (error.Code is "KORM-QUERY-002" or "KORM-TYPE-001")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }
}
