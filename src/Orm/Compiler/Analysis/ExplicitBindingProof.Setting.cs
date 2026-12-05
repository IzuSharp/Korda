using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class ExplicitBindingProof
{
    private static ExplicitScalarBinding? RecognizeSetting(IInvocationOperation terminal, SemanticModel model, KnownMethodMatcher matcher,
        CancellationToken token, out ScalarProblem? problem)
    {
        problem = null;
        if (!Receiver(terminal, out var bind) || !TerminalOrder(terminal) || !Positional(bind) ||
            matcher.Match(bind.TargetMethod).Binding is not { } bindMethod) return null;
        bool combined = bindMethod.OperationId == "execution.render-and-bind";
        var render = combined ? bind : bind.Instance as IInvocationOperation;
        if (render is null || !Positional(render) ||
            matcher.Match(render.TargetMethod).Binding is not { } renderMethod ||
            render.Arguments is not [{ Value: IInvocationOperation query }, { Value: IInvocationOperation profile }, var third] ||
            render.TargetMethod.Parameters[0].Type.ToDisplayString() != "Korda.Orm.SqlStatement" ||
            !ProviderProfileFactory.IsTrusted(profile)) return null;
        if (!combined && (bindMethod.ReplayRecipeId != "Korda.Orm.RenderedMutationTemplate.Bind" ||
            renderMethod.OperationId != "execution.render" || third.ArgumentKind != ArgumentKind.DefaultValue ||
            bind.Arguments.Length != 1)) return null;
        var values = combined ? third.Value : bind.Arguments[0].Value;

        var recipes = ImmutableArray.CreateBuilder<string>();
        var candidate = query;
        bool? localScope = null;
        if (matcher.Match(candidate.TargetMethod).Binding is { OperationId: "r02.model.setcommand.local.replace" } scope &&
            candidate.Arguments is [{ Value: IInvocationOperation original }, { Value.ConstantValue: { HasValue: true, Value: bool local } }] && Positional(candidate))
        {
            localScope = local;
            candidate = original;
            recipes.Add(scope.ReplayRecipeId!);
        }
        var (binding, diagnostic) = matcher.Match(candidate.TargetMethod);
        if (diagnostic is not null) { problem = new(candidate, diagnostic, "The session setting requires an exact binding."); return null; }
        if (!Positional(candidate) || candidate.Arguments is not [var first, { Value: ILocalReferenceOperation handle }] ||
            handle.Type is not INamedTypeSymbol { TypeArguments: [var parameterType] } param ||
            !SymbolEqualityComparer.Default.Equals(param.OriginalDefinition, model.Compilation.GetTypeByMetadataName("Korda.Orm.Param`1")) ||
            ScalarValueType.Find(parameterType) is not { } valueType) return null;
        var argumentRecipes = ImmutableArray.CreateBuilder<string>();
        var operands = new StructuralSqlOperand(matcher, argumentRecipes);
        (ControlStatementKind Kind, SqlName Name) set;
        if (binding!.OperationId is "r02.entry.set" or "r02.entry.set-local")
        {
            if (!operands.TryRead(first, out var key, out problem)) return null;
            if (key is string text && (text.Length == 0 || text.Contains('\0')))
            {
                problem = new(first.Value, "ORMPC008", "The fixed session option has an invalid identifier.");
                return null;
            }
            SqlName? name = key switch { SqlName identifier => identifier, string segment => new SqlName([segment]), _ => null };
            if (name is null) return null;
            set = (binding.OperationId == "r02.entry.set" ? ControlStatementKind.Set : ControlStatementKind.SetLocal, name);
        }
        else if (binding.OperationId == "r02.model.setcommand.value.replace" && first.Value is IInvocationOperation initial &&
                 operands.ProveStatement(initial, out problem) is { Node: ControlStatementNode originalSet } &&
                 originalSet.Operation is ControlStatementKind.Set or ControlStatementKind.SetLocal)
            set = (originalSet.Operation, originalSet.Name!);
        else return null;
        if (operands.TableReads.Count != 0) return null;
        if (localScope.HasValue) set.Kind = localScope.Value ? ControlStatementKind.SetLocal : ControlStatementKind.Set;

        if (handle.Local.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax(token) is not VariableDeclaratorSyntax variable ||
            variable.Initializer?.Value is not { } initializer || model.GetOperation(initializer, token) is not IInvocationOperation factory ||
            !ParameterFactoryProof.UsesType(factory, valueType, null, model, matcher) ||
            variable.Ancestors().OfType<BlockSyntax>().FirstOrDefault() is not { } block || !block.Span.Contains(terminal.Syntax.Span) ||
            handle.Local.RefKind != RefKind.None || HasWrite(block, handle.Local, model, token)) return null;
        argumentRecipes.Add(binding.ReplayRecipeId!);
        argumentRecipes.AddRange(recipes);
        argumentRecipes.Add(renderMethod.ReplayRecipeId!);
        if (!combined) argumentRecipes.Add(bindMethod.ReplayRecipeId!);
        return new(render, bind, query, [handle], profile, values, bindMethod, valueType, argumentRecipes.ToImmutable()) { Setting = set };
    }
}
