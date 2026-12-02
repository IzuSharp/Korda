using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

// A direct Render(...).Bind(...).First(...) has one origin and one consumer. An
// intermediate local, alias, member access, or unknown constructor cannot enter this proof.
internal static partial class ExplicitBindingProof
{
    internal static ExplicitScalarBinding? Recognize(IInvocationOperation terminal, SemanticModel model, KnownMethodMatcher matcher,
        CancellationToken token, out ScalarProblem? problem)
    {
        var membership = RecognizeMembership(terminal, model, matcher, token, out var listProblem);
        if (membership is not null || listProblem is not null) { problem = listProblem; return membership; }
        ScalarProblem? missing = null;
        var binding = terminal.TargetMethod.ContainingType.Name == "MutationExecutionExtensions"
            ? RecognizeSetting(terminal, model, matcher, token, out missing) : Find();
        problem = binding is null ? missing : null;
        return binding;

        ExplicitScalarBinding? Find()
        {
            if (ScalarTerminal.TryResolve(terminal, model.Compilation, out var combinedEndpoint) &&
                combinedEndpoint.ValueType is { } combinedResult && Receiver(terminal, out var combined) &&
                Match(combined, "execution.render-and-bind", out var combinedMethod) && Positional(terminal) &&
                combined.Arguments is [{ Value: IInvocationOperation mixedQuery }, { Value: IInvocationOperation selected }, { }] &&
                Positional(combined) && ProviderProfileFactory.IsTrusted(selected) &&
                mixedQuery.Descendants().OfType<IInvocationOperation>().Any(call => matcher.Match(call.TargetMethod).Binding?.ResultRuleId is "window.mixed" or "text.parameter" or "conditional.parameter" or "conditional.mixed" or "arithmetic.parameter" or "comparison.parameter" or "comparison.mixed" or "aggregate.percentile-parameter" or "aggregate.separator-parameter" or "array.parameter"))
                return ExplicitQueryProof.Read(terminal, combined, combined, mixedQuery, selected, combinedMethod!, combinedMethod!, combinedResult, model, matcher, token);
            if (!ScalarTerminal.TryResolve(terminal, model.Compilation, out var endpoint) ||
                !Receiver(terminal, out var bind) || !Match(bind, "execution.bind", out var bindMethod) ||
                !Receiver(bind, out var render) || !Match(render, "execution.render", out var renderMethod) ||
                render.Arguments is not [{ Value: IInvocationOperation query }, { Value: IInvocationOperation profile },
                    { ArgumentKind: ArgumentKind.DefaultValue }] ||
                !ProviderProfileFactory.IsTrusted(profile) || !Positional(render) || !Positional(query) ||
                !Positional(terminal) || !Positional(bind)) return null;
            var completeQuery = query;
            MethodBinding? page = null;
            ILocalReferenceOperation? pageHandle = null;
            if (query.TargetMethod.ContainingType.Name == nameof(FetchOperations) &&
                query.TargetMethod.Name is nameof(FetchOperations.Limit) or nameof(FetchOperations.Offset))
            {
                if (query.Arguments is not [{ Value: IInvocationOperation select }, { Value: ILocalReferenceOperation count }] ||
                    !Match(query, query.TargetMethod.Name == nameof(FetchOperations.Limit) ? "query.limit" : "query.offset", out page) ||
                    count.Type is not INamedTypeSymbol { Name: "Param", TypeArguments: [var number] } ||
                    number.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_Int64)) return null;
                pageHandle = count;
                query = select;
            }
            if (page is null && endpoint.ValueType is { } expressionType && query.Descendants().OfType<IInvocationOperation>().Any(call =>
                matcher.Match(call.TargetMethod).Binding?.ResultRuleId is "text.parameter" or "conditional.parameter" or "conditional.mixed" or "arithmetic.parameter" or "comparison.parameter" or "comparison.mixed" or "aggregate.percentile-parameter" or "aggregate.separator-parameter" or "array.parameter"))
                return ExplicitQueryProof.Read(terminal, render, bind, query, profile, renderMethod!, bindMethod!, expressionType, model, matcher, token);
            if (!Match(query, "select.projection", out var selectMethod) || !Positional(query) ||
                query.Arguments is not [{ Value: IInvocationOperation field }]) return null;

            var valueType = endpoint.ValueType ?? PostgresDeclarationFactory.EnumProjection(field, endpoint.RowType, matcher, model.Compilation);
            if (valueType is null) return null;
            if (page is null && query.Descendants().OfType<IInvocationOperation>().Any(call => matcher.Match(call.TargetMethod).Binding?.ResultRuleId == "window.parameter"))
                return ExplicitQueryProof.Read(terminal, render, bind, query, profile, renderMethod!, bindMethod!, valueType, model, matcher, token);

            var recipes = ImmutableArray.CreateBuilder<string>();
            var handles = ImmutableArray.CreateBuilder<ILocalReferenceOperation>();
            IInvocationOperation[] operands;
            MethodBinding? xor = null;
            if (valueType.Carrier == SpecialType.System_Int32 && Match(field, "scalar.bitXor", out xor) &&
                field.Arguments is [{ Value: IInvocationOperation left }, { Value: IInvocationOperation right }] && Positional(field))
                operands = [left, right];
            else operands = [field];
            PostgresDeclarationRecipe? declaration = null;
            foreach (var operand in operands)
            {
                ImmutableArray<MethodBinding> factoryBindings = [];
                bool ordinary = Match(operand, "atom.a02.value", out var value) && value!.EvaluationRecipeId == "parameter.reference";
                if (!ordinary && (operands.Length != 1 || value?.EvaluationRecipeId != "postgres.declaration.reference" ||
                    (declaration = PostgresDeclarationFactory.Resolve(operand.Instance, matcher, model.Compilation, out factoryBindings)) is null ||
                    operand.Type is not INamedTypeSymbol { TypeArguments: [var declaredRow] } ||
                    !SymbolEqualityComparer.Default.Equals(endpoint.RowType, declaredRow) || !value.ReceiverOperations.Contains(new(declaration.Member, declaration.OperationId, declaration.AvailabilityId)))) return null;
                if (declaration is not null) valueType = declaration.ValueType;
                if (operand.Arguments is not [{ Value: ILocalReferenceOperation local }] || !Positional(operand) ||
                    handles.Count > 0 && !SymbolEqualityComparer.Default.Equals(handles[0].Local, local.Local)) return null;
                handles.Add(local);
                recipes.AddRange(factoryBindings.Select(method => method.ReplayRecipeId!));
                recipes.Add(value!.ReplayRecipeId!);
            }
            if (operands.Length == 2) recipes.Add(xor!.ReplayRecipeId!);

            var handle = handles[0];
            if (handle.Local.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax(token) is not VariableDeclaratorSyntax variable ||
                variable.Initializer?.Value is not { } initializer || model.GetOperation(initializer, token) is not IInvocationOperation factory ||
                !Match(factory, "atom.a02.param", out _) || factory.Arguments is not [{ Value.ConstantValue.Value: string },
                    { Value: var type }] || !(declaration is null ? ScalarExpressionPlanner.KnownDescriptor(model, type, valueType.Member) :
                        type is IPropertyReferenceOperation { Property.Name: "Type" } property &&
                        SymbolEqualityComparer.Default.Equals(property.Property.ContainingType.OriginalDefinition,
                            model.Compilation.GetTypeByMetadataName("Korda.Orm.PostgresTypeDeclaration`1")) &&
                        PostgresDeclarationFactory.Resolve(property.Instance, matcher, model.Compilation, out _) == declaration) ||
                variable.Ancestors().OfType<BlockSyntax>().FirstOrDefault() is not { } block || !block.Span.Contains(terminal.Syntax.Span) ||
                handle.Local.RefKind != RefKind.None || HasWrite(block, handle.Local, model, token)) return null;
            recipes.Add(selectMethod!.ReplayRecipeId!);
            if (page is not null)
            {
                if (declaration is not null || !SymbolEqualityComparer.Default.Equals(handle.Local, pageHandle!.Local)) return null;
                handles.Add(pageHandle);
                recipes.Add(page.ReplayRecipeId!);
            }
            recipes.Add(renderMethod!.ReplayRecipeId!);
            recipes.Add(bindMethod!.ReplayRecipeId!);
            return new(render, bind, completeQuery, handles.ToImmutable(), profile, bind.Arguments[1].Value,
                bindMethod, valueType, recipes.ToImmutable()) { Declaration = declaration, Receiver = declaration is null ? null : field.Instance, Page = page };
        }

        bool Match(IInvocationOperation call, string id, out MethodBinding? binding)
        {
            var match = matcher.Match(call.TargetMethod);
            binding = match.Binding;
            if (match.Diagnostic is { } code && call.TargetMethod.ContainingAssembly.Name is ("Korda.Orm.Language" or "Korda.Orm.Rendering"))
                missing ??= new(call, code, "The explicit binding region needs one exact catalogue binding.");
            return binding?.OperationId == id;
        }
    }

    private static bool Positional(IInvocationOperation call) => call.Syntax is InvocationExpressionSyntax invocation &&
        invocation.ArgumentList.Arguments.All(a => a.NameColon is null);

    private static bool Receiver(IInvocationOperation call, out IInvocationOperation receiver)
    {
        receiver = null!;
        if (call.Arguments.Length < 2 || call.Arguments[0].Value is not IInvocationOperation inner ||
            call.Syntax is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } ||
            member.Expression != inner.Syntax) return false;
        receiver = inner;
        return true;
    }

    internal static bool HasWrite(BlockSyntax block, ILocalSymbol local, SemanticModel model, CancellationToken token)
    {
        foreach (var id in block.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (id.Identifier.ValueText != local.Name || !SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(id, token).Symbol, local)) continue;
            if (id.Ancestors().Any(node => node is AssignmentExpressionSyntax assignment && assignment.Left.Span.Contains(id.Span) ||
                node is RefExpressionSyntax || node is ArgumentSyntax argument && argument.RefKindKeyword.RawKind != 0))
                return true;
        }
        return false;
    }
}
