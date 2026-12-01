using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private sealed record CaseState(SqlNode? Value, CaseNode? Case);

    private CaseState CaseStage(ScalarExpressionPlan expression)
    {
        var plan = (ScalarCaseStage)expression.ConstantValue!;
        string name = expression.Invocation.TargetMethod.Name;
        var operands = expression.Operands;
        int index = 0;
        var state = expression.Invocation.Instance is not null ? CaseStage(operands[index++]) : new CaseState(null, null);
        SqlNode? test = null, result = null;
        SqlTypeDescriptor? resultType = null;
        try
        {
            foreach (var parameter in expression.Invocation.TargetMethod.Parameters)
            {
                int ordinal = parameter.Ordinal;
                var role = expression.Binding.ParameterRoles[ordinal].Role;
                if (role == ArgumentRole.SqlTypeReference) continue;
                SqlNode node;
                SqlTypeDescriptor? descriptor = null;
                if (role == ArgumentRole.RuntimeValue)
                {
                    int slot = expression.RawOperands.Single(r => r.ParameterOrdinal == ordinal).CaptureOrdinal;
                    descriptor = captures[slot].Descriptor;
                    node = Captured(slot, descriptor);
                }
                else
                {
                    var child = operands[index++];
                    if (parameter.Type.Name is "CaseBuilder" or "SimpleCaseBuilder")
                    {
                        state = CaseStage(child);
                        continue;
                    }
                    if (parameter.Name is "test" or "condition")
                    {
                        test = ConditionOperand(child).Node;
                        continue;
                    }
                    if (parameter.Type.Name == "Query")
                    {
                        var query = ScalarSubquery(child);
                        var column = query.Projection.Shape.Columns.Single();
                        descriptor = plan.Result!;
                        node = SqlSemanticBuilder.ScalarSubquery(query.Node, descriptor, column.ConversionId);
                    }
                    else
                    {
                        var field = ProjectedField(child, FieldCarrier(child)!, null);
                        descriptor = field.TypeDescriptor;
                        node = QueryProjection.Payload(field).Node;
                    }
                }
                switch (parameter.Name)
                {
                    case "value": state = state with { Value = node }; break;
                    case "match":
                        SqlSemanticBuilder.RequireMatch(plan.Value!, descriptor!, "Case.When");
                        test = node;
                        break;
                    case "result": (result, resultType) = (node, descriptor); break;
                }
            }
            if (name.StartsWith("End", StringComparison.Ordinal))
                return state with { Case = SqlSemanticBuilder.CaseEnd(state.Case!, plan.Result!) };
            if (name.StartsWith("Else", StringComparison.Ordinal))
                return state with { Case = SqlSemanticBuilder.CaseElse(state.Case!, result!, resultType!) };
            var current = state.Case;
            if (current is null && plan.Result is { } type)
                current = SqlSemanticBuilder.Case(state.Value is null ? CaseKind.Searched : CaseKind.Simple, state.Value, [], null, type, null);
            if (name.StartsWith("When", StringComparison.Ordinal))
                current = SqlSemanticBuilder.CaseWhen(current!, test!, result!, resultType!);
            return state with { Case = current };
        }
        catch (KordaOrmException error) { throw new ScalarValidationException(expression.Invocation, error); }
    }
}
