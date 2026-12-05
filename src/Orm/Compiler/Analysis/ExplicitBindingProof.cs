using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Lowering;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

// Each bound invocation has one terminal consumer. A retained, reusable template can
// supply separate Bind calls if its original declaration and live handle remain provable.
internal static partial class ExplicitBindingProof
{
    internal static ExplicitScalarBinding? Recognize(IInvocationOperation terminal, SemanticModel model, KnownMethodMatcher matcher,
        CancellationToken token, out ScalarProblem? problem)
    {
        var membership = RecognizeMembership(terminal, model, matcher, token, out var listProblem);
        if (membership is not null || listProblem is not null) { problem = listProblem; return membership; }
        ScalarProblem? missing = null;
        var binding = (terminal.TargetMethod.ContainingType.Name == "MutationExecutionExtensions" ||
            terminal.TargetMethod.Name == "AsCommand" && terminal.TargetMethod.Parameters[0].Type.Name == nameof(BoundMutation))
            ? RecognizeMutation(terminal, model, matcher, token) ?? RecognizeSetting(terminal, model, matcher, token, out missing)
                ?? RecognizeClosedCommand(terminal, model, matcher, token) : Find();
        problem = binding is null ? missing : null;
        return binding;

        ExplicitScalarBinding? Find()
        {
            if (!ScalarTerminal.TryResolve(terminal, model.Compilation, out var endpoint) ||
                !Receiver(terminal, out var bind) || !TerminalOrder(terminal) || !Positional(bind)) return null;
            bool combined = Match(bind, "execution.render-and-bind", out var bindMethod);
            var render = bind;
            var renderMethod = bindMethod;
            RetainedTemplate? retained = null;
            if (!combined)
            {
                if (!Match(bind, "execution.bind", out bindMethod)) return null;
                if (!Receiver(bind, out render) && (retained = ReadTemplate(bind, model, matcher, token, out render)) is null) return null;
                if (!Match(render, "execution.render", out renderMethod)) return null;
            }
            if (render.Arguments is not [{ Value: IInvocationOperation query }, { Value: IInvocationOperation profile }, var third] ||
                (!combined && third.ArgumentKind != ArgumentKind.DefaultValue) ||
                !ProviderProfileFactory.IsTrusted(profile) || !Positional(render) || !Positional(query)) return null;
            if (retained is null && StructuralSqlOperand.IsReturningCommand(query))
                return endpoint.ValueType is { } returningType
                    ? ExplicitQueryProof.Read(terminal, render, bind, query, profile, renderMethod!, bindMethod!, returningType, model, matcher, token)
                    : null;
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
            if (retained is null && page is null && endpoint.ValueType is null &&
                (ScopedNestedQuery.Projection(query, endpoint.RowType, model, matcher, out _) ??
                    ScopedNestedQuery.Recognize(query, endpoint.RowType, model, matcher)) is { } nested)
                return ExplicitQueryProof.Read(terminal, render, bind, query, profile, renderMethod!, bindMethod!, null, model, matcher, token, nested);
            if (retained is null && page is null && endpoint.ValueType is { } expressionType && query.Descendants().OfType<IInvocationOperation>().Any(call =>
                matcher.Match(call.TargetMethod).Binding?.ResultRuleId is "window.mixed" or "window.parameter" or "text.parameter" or "conditional.parameter" or "conditional.mixed" or "arithmetic.parameter" or "comparison.parameter" or "comparison.mixed" or "aggregate.percentile-parameter" or "aggregate.separator-parameter" or "array.parameter"))
                return ExplicitQueryProof.Read(terminal, render, bind, query, profile, renderMethod!, bindMethod!, expressionType, model, matcher, token);
            if (!Match(query, "select.projection", out var selectMethod) || !Positional(query) ||
                query.Arguments is not [{ Value: IInvocationOperation field }]) return null;

            var valueType = endpoint.ValueType ?? PostgresDeclarationFactory.PortableProjection(field, endpoint.RowType, matcher, model.Compilation);
            if (valueType is null) return null;
            if (retained is null && page is null && query.Descendants().OfType<IInvocationOperation>().Any(call => matcher.Match(call.TargetMethod).Binding?.ResultRuleId == "window.parameter"))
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
                    !SymbolEqualityComparer.Default.Equals(endpoint.RowType, declaredRow) || !value.ReceiverOperations.Contains(new(declaration.ReceiverKind, declaration.OperationId, declaration.AvailabilityId)))) return null;
                if (declaration is not null) valueType = declaration.ValueType;
                if (operand.Arguments is not [{ Value: ILocalReferenceOperation local }] || !Positional(operand)) return null;
                handles.Add(local);
                recipes.AddRange(factoryBindings.Select(method => method.ReplayRecipeId!));
                recipes.Add(value!.ReplayRecipeId!);
            }
            if (operands.Length == 2) recipes.Add(xor!.ReplayRecipeId!);

            BoundWindow? distinct = null;
            if (handles.Count == 2 && !SymbolEqualityComparer.Default.Equals(handles[0].Local, handles[1].Local))
            {
                if (page is not null || ExplicitQueryProof.ReadParameters(handles.ToImmutable(), 1, terminal, model, matcher, token) is not
                    { Parameters: [{ Field: Field<int> leftInput }, { Field: Field<int> rightInput }] parameters, Inputs: [0, 1] inputs })
                    return null;
                var body = Lowering.StructuralSqlOperand.PreserveShape(Sql.Select(Sql.BitXor(leftInput, rightInput)));
                distinct = new(body, parameters, inputs);
            }

            var handle = handles[0];
            if (handle.Local.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax(token) is not VariableDeclaratorSyntax variable ||
                variable.Initializer?.Value is not { } initializer || model.GetOperation(initializer, token) is not IInvocationOperation factory ||
                !ParameterFactoryProof.UsesType(factory, valueType, declaration, model, matcher) ||
                variable.Ancestors().OfType<BlockSyntax>().FirstOrDefault() is not { } block || !block.Span.Contains(terminal.Syntax.Span) ||
                handle.Local.RefKind != RefKind.None || HasWrite(block, handle.Local, model, token)) return null;
            recipes.Add(selectMethod!.ReplayRecipeId!);
            if (page is not null)
            {
                if (declaration is not null || !SymbolEqualityComparer.Default.Equals(handle.Local, pageHandle!.Local)) return null;
                handles.Add(pageHandle);
                recipes.Add(page.ReplayRecipeId!);
            }
            if (!combined) recipes.Add(renderMethod!.ReplayRecipeId!);
            recipes.Add(bindMethod!.ReplayRecipeId!);
            if (retained is not null && (declaration is not null || page is not null || handles.Count != 1)) return null;
            return new(render, bind, completeQuery, handles.ToImmutable(), profile, (combined ? third : bind.Arguments[1]).Value,
                bindMethod, valueType, recipes.ToImmutable())
            {
                Declaration = declaration, Receiver = declaration is null ? null : field.Instance,
                Page = page, Window = distinct, Retained = retained
            };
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

    private static bool TerminalOrder(IInvocationOperation call) => call.TargetMethod.Name == "AsCommand" || ScalarTerminal.HasExplicitMapping(call.TargetMethod) || Positional(call);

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
