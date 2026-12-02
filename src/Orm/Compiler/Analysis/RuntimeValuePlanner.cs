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
    internal static ExpressionSyntax SourceExpression(IArgumentOperation argument)
    {
        if (argument.Syntax is ArgumentSyntax source) return source.Expression;
        if (argument.Parent?.Syntax is InvocationExpressionSyntax call)
            foreach (var item in call.ArgumentList.Arguments)
                if (item.Expression.Span.Contains(argument.Value.Syntax.Span)) return item.Expression;
        // An implicitly supplied receiver in a reduced extension call is outside its argument list.
        return argument.Value.Syntax as ExpressionSyntax ??
            throw new InvalidOperationException("An invocation input has no C# source expression.");
    }

    // Roslyn gives the implicit params collection the span of the entire invocation.
    // Recover each original argument, including checked contexts that surround its operation.
    internal static ExpressionSyntax ExpandedExpression(IArgumentOperation argument, IOperation element) =>
        ((InvocationExpressionSyntax)argument.Parent!.Syntax).ArgumentList.Arguments
            .Single(item => item.Expression.Span.Contains(element.Syntax.Span)).Expression;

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
        return new(binding.OperationId ?? binding.DocumentationId, receiver, values.ToImmutable(), ordinals.ToImmutable(),
            conversions.ToImmutable(), operation.Type!, operation.Syntax.Span);
    }
}
