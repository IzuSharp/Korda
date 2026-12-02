using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private Condition ReadQuantifiedRow(IInvocationOperation call)
    {
        var arguments = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        if (Read(arguments[0].Value, arguments[0].Parameter!.Type) is not IRowPayload row)
            throw ComparisonFailure(call);
        var op = call.TargetMethod.Name == nameof(ExtendedRowOperations.Compare) && arguments.Length == 3
            ? Read(arguments[1].Value, arguments[1].Parameter!.Type) as ComparisonKind?
            : Enum.TryParse<ComparisonKind>(call.TargetMethod.Name, out var named) ? named : null;
        if (op is null || Read(arguments[^1].Value, arguments[^1].Parameter!.Type) is not QuantifiedQuery<object> right)
            throw ComparisonFailure(call);
        return ExtendedRowOperations.Quantified(op.Value, row.Node, row.Node.Types, row.Node.ConversionIds, row.Captured, right);
    }
}
