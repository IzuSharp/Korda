using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed partial class ScalarExpressionPlanner
{
    private ScalarExpressionPlan? BuildTableRecord(IInvocationOperation call, MethodBinding binding, int? parentGroup)
    {
        if (call.Instance is not ILocalReferenceOperation source || call.Arguments is not [var argument] ||
            NameInspectionLiteral.ReadTableRow(source, matcher) is not { } query)
            return Reject(call, "ORMPC003", "Capturing a table record requires an unchanged local table row declaration.");
        var projection = query.Projection;
        var types = projection.Shape.Columns.Select(column => column.Type).ToImmutableArray();
        if (types.Any(type => type != ScalarValueType.Of(type).Descriptor && type != SqlTypes.NullableText.Descriptor))
            return Reject(call, "ORMPC012", "The retained record component needs its exact portable capture descriptor.");
        int group = nextGroup++;
        var evaluation = RuntimeValuePlanner.Describe(call, binding, model, token);
        int read = Steps.Count;
        Steps.Add(new(read, EvaluationStepKind.SchemaBarrier, source.Syntax.Span, [], source.Type!));
        var inputs = ImmutableArray.CreateBuilder<EvaluationGroupInput>();
        inputs.Add(new(0, read, EvaluationInputKind.Barrier, source.Type!, source, source.Syntax.Span,
            model.GetConversion((ExpressionSyntax)source.Syntax, token), -1, null, null, null));
        inputs.Add(Input(argument, evaluation, 1, EvaluationInputKind.RawValue, [], null));
        var captures = FinishGroup(call, binding, evaluation, inputs, group, parentGroup, receiverTypes: types);
        return new(binding, call, new RetainedRecordSource(source, projection.Fields), null, [], captures)
            { RecordConversions = [.. projection.Shape.Columns.Select(column => column.ConversionId)] };
    }
}
