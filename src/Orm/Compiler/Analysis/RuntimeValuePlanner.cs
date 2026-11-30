using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class RuntimeValuePlanner
{
    // GetOperation can point inside checked(...) or a parenthesis. Retain the full
    // source argument, including the target-typed conversion chosen for that argument.
    internal static ExpressionSyntax SourceExpression(IArgumentOperation argument) =>
        argument.Syntax is ArgumentSyntax source ? source.Expression :
        argument.Value.Syntax is ExpressionSyntax expression ? expression :
        throw new InvalidOperationException("An invocation input has no C# source expression.");

    internal static BoundOperation Describe(IInvocationOperation operation, MethodBinding binding,
        SemanticModel model, CancellationToken token)
    {
        var values = ImmutableArray.CreateBuilder<IOperation>();
        var ordinals = ImmutableArray.CreateBuilder<int>();
        var conversions = ImmutableArray.CreateBuilder<Conversion>();
        IOperation? receiver = operation.Instance;
        foreach (var argument in operation.Arguments)
        {
            if (argument.ArgumentKind == ArgumentKind.DefaultValue) continue;
            if (argument.Parameter is null) throw new InvalidOperationException("Unbound argument.");
            if (operation.TargetMethod.IsExtensionMethod && argument.Parameter.Ordinal == 0 && receiver is null)
                receiver = argument.Value;
            values.Add(argument.Value);
            ordinals.Add(argument.Parameter.Ordinal);
            conversions.Add(model.GetConversion(SourceExpression(argument), token));
        }
        return new(binding.OperationId, receiver, values.ToImmutable(), ordinals.ToImmutable(),
            conversions.ToImmutable(), operation.Type!, operation.Syntax.Span);
    }
}
