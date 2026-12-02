using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class ExplicitBindingProof
{
    private static ExplicitScalarBinding? RecognizeMembership(IInvocationOperation terminal, SemanticModel model, KnownMethodMatcher matcher,
        CancellationToken token, out ScalarProblem? problem)
    {
        problem = null;
        if (!ScalarTerminal.TryResolve(terminal, model.Compilation, out var endpoint) || endpoint.ValueType is not { } row ||
            !Receiver(terminal, out var bind) || matcher.Match(bind.TargetMethod).Binding is not { } binder) return null;
        bool combined = binder.OperationId == "execution.render-and-bind";
        var render = bind;
        if (!combined && (binder.OperationId != "execution.bind" || !Receiver(bind, out render))) return null;
        var renderer = matcher.Match(render.TargetMethod).Binding;
        if (renderer?.OperationId != (combined ? "execution.render-and-bind" : "execution.render") ||
            !TerminalOrder(terminal) || !Positional(render) || !Positional(bind) || render.Arguments is not
                [{ Value: IInvocationOperation query }, var profile, var shape]) return null;
        var calls = query.Descendants().OfType<IInvocationOperation>().Where(c => matcher.Match(c.TargetMethod).Binding?.ResultRuleId == "comparison.declared-list").ToArray();
        if (calls.Length == 0) return null;
        problem = new(query, "ORMPC004", "The explicit list requires one immutable typed handle and a fixed arity at its binding boundary.");
        if (calls is not [var membership] || !Positional(membership) ||
            membership.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value is not ILocalReferenceOperation handle ||
            handle.Local.RefKind != RefKind.None || handle.Local.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax(token) is not VariableDeclaratorSyntax variable ||
            variable.Initializer?.Value is not { } initializer || model.GetOperation(initializer, token) is not IInvocationOperation factory ||
            matcher.Match(factory.TargetMethod).Binding is not { OperationId: "atom.list-parameter", EvaluationRecipeId: "parameter.handle" } ||
            !SymbolEqualityComparer.Default.Equals(factory.TargetMethod.ContainingType, model.Compilation.GetTypeByMetadataName("Korda.Orm.Sql")) ||
            factory.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray() is not [{ Value.ConstantValue.Value: string }, var type] ||
            factory.TargetMethod.TypeArguments is not [var carrier] || ScalarValueType.Find(carrier) is not { } scalar ||
            variable.FirstAncestorOrSelf<BlockSyntax>() is not { } block || !block.Span.Contains(terminal.Syntax.Span) ||
            HasWrite(block, handle.Local, model, token)) return null;
        bool optionalText = scalar.Member == nameof(SqlTypes.Text) && ScalarExpressionPlanner.UsesFixedDescriptor(model, type.Value, nameof(SqlTypes.NullableText));
        if (!optionalText && !ScalarExpressionPlanner.UsesFixedDescriptor(model, type.Value, scalar.Member)) return null;
        var descriptor = optionalText ? SqlTypes.NullableText.Descriptor : scalar.Descriptor;

        if (shape.Value is not IInvocationOperation evidence || evidence.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray() is not
            [{ Value: ILocalReferenceOperation same }, var extent] || !SymbolEqualityComparer.Default.Equals(same.Local, handle.Local) ||
            !SymbolEqualityComparer.Default.Equals(evidence.TargetMethod.ContainingType, model.Compilation.GetTypeByMetadataName(
                combined ? "Korda.Orm.ParameterValues" : "Korda.Orm.RenderShape")) || evidence.TargetMethod.Name != "WithList") return null;
        int? count;
        if (combined)
        {
            IOperation finite = extent.Value;
            while (finite is IConversionOperation { OperatorMethod: null } conversion) finite = conversion.Operand;
            count = finite switch
            {
                IArrayCreationOperation { Initializer: { } array, Type: IArrayTypeSymbol { Rank: 1 } } => array.ElementValues.Length,
                ICollectionExpressionOperation { ConstructMethod: null } list when list.Elements.All(e => e is not ISpreadOperation) => list.Elements.Length,
                _ => null
            };
        }
        else
        {
            if (evidence.Instance is not IPropertyReferenceOperation { Property: { IsStatic: true, Name: "Empty" } } empty ||
                !SymbolEqualityComparer.Default.Equals(empty.Property.ContainingType, evidence.TargetMethod.ContainingType)) return null;
            count = extent.Value.ConstantValue is { HasValue: true, Value: int n } && n >= 0 ? n : null;
        }
        if (count is null) return null;
        var recipes = ImmutableArray.CreateBuilder<string>();
        var reader = new StructuralSqlOperand(matcher, recipes) { DeclaredList = (handle.Local, descriptor) };
        using var ids = new RelationId.AllocationScope();
        try
        {
            if (reader.Read(query, query.Type!) is not Query<object> body || !reader.IncludesStructuralQuery || reader.TableReads.Count != 0 ||
                reader.IncludesArrayLambda || ids.Used != 0 || !ReferenceEquals(body.Captured, ParameterValues.Empty)) return null;
            recipes.Add(renderer!.ReplayRecipeId!);
            if (!combined) recipes.Add(binder.ReplayRecipeId!);
            var methods = recipes.ToImmutable();
            problem = null;
            return new(render, bind, query, [handle], profile.Value, combined ? shape.Value : bind.Arguments[1].Value, binder, row, methods)
                { Membership = new(body, carrier, descriptor, count.Value, shape.Value) };
        }
        catch (StructuralSqlOperand.Unproved error) { problem = error.Problem; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException) { problem = new(query, "ORMPC008", error.Message); }
        return null;
    }
}
