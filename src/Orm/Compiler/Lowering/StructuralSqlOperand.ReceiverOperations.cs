using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    internal ImmutableDictionary<TextSpan, string>.Builder ReceiverOperations { get; } = ImmutableDictionary.CreateBuilder<TextSpan, string>();

    internal void RecordReceiverOperation(MethodBinding binding, IOperation call, string receiverKind)
    {
        var selected = binding.ReceiverOperations.SingleOrDefault(route => route.ReceiverKind == receiverKind)
            ?? throw new Unproved(call, "ORMPC004", "No registered SQL operation matches the actual model receiver.");
        ReceiverOperations[call.Syntax.Span] = selected.OperationId;
    }
}
