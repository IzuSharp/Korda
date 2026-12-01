using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private SqlNode TemporalNode(ScalarExpressionPlan expression, FunctionId function, SqlTypeDescriptor result)
    {
        var values = new List<(SqlNode Node, SqlTypeDescriptor Type)>(2);
        int child = 0;
        foreach (var role in expression.Binding.ParameterRoles)
        {
            if (role.Role is ArgumentRole.StructuralConstant or ArgumentRole.SqlTypeReference) continue;
            if (expression.RawOperands.SingleOrDefault(r => r.ParameterOrdinal == role.ParameterOrdinal) is { } raw)
            {
                var type = captures[raw.CaptureOrdinal].Descriptor;
                values.Add((Captured(raw.CaptureOrdinal, type), type));
            }
            else
            {
                var operand = expression.Operands[child++];
                var type = (INamedTypeSymbol)operand.Invocation.Type!;
                var field = For(ScalarValueType.Find(type.TypeArguments[0])!).Field(operand);
                values.Add((QueryProjection.Payload(field).Node, field.TypeDescriptor));
            }
        }

        var first = values[0];
        try
        {
            if (function is FunctionId.Extract or FunctionId.ExtractLarge)
                return SqlSemanticBuilder.TemporalExtract(function, first.Node, first.Type, expression.DatePart!.Value, result);
            if (function == FunctionId.Trunc)
                return SqlSemanticBuilder.TemporalTrunc(first.Node, first.Type, expression.DatePart!.Value);
            var second = values[1];
            if (expression.Binding.OperationId is "duration.localDateTimeDiff" or "duration.timestampDiff")
                return SqlSemanticBuilder.TemporalDuration(function, first.Node, first.Type, second.Node, second.Type);
            if (TemporalParts.IsDifference(function))
                return SqlSemanticBuilder.TemporalDifference(function, first.Node, first.Type, second.Node, second.Type,
                    expression.DatePart!.Value, result);
            return SqlSemanticBuilder.TemporalShift(function, first.Node, first.Type, second.Node, second.Type,
                expression.DatePart, result);
        }
        catch (KordaOrmException error) when (error.Code is "KORM-QUERY-002" or "KORM-TYPE-001")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }
}
