using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Korda.Orm.Compiler.Analysis;

internal sealed partial class ScalarExpressionPlanner
{
    internal void FreezeAssignments(ImmutableArray<AssignmentWriteGroup> groups)
    {
        foreach (var group in groups)
        {
            var operation = RuntimeValuePlanner.Describe(group.Call, group.Binding, model, token);
            var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
            foreach (var cell in group.Cells)
            {
                int step = Steps.Count;
                var source = (ExpressionSyntax)cell.Expression.Syntax;
                Steps.Add(new(step, EvaluationStepKind.Value, source.Span, [], cell.Carrier));
                inputs.Add(new(inputs.Count, step, EvaluationInputKind.RawValue, cell.Carrier, cell.Expression, source.Span,
                    model.GetConversion(source, token), cell.ParameterOrdinal, inputs.Count, null, null));
            }
            FinishGroup(group.Call, group.Binding, operation, inputs, nextGroup++, null,
                elementTypes: [.. group.Cells.Select(cell => cell.Descriptor)]);
        }
    }
}
