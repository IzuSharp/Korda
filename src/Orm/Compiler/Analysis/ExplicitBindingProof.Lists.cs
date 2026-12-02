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
        problem = new(query, "ORMPC004", "Explicit membership needs immutable typed list handles and a fixed arity for each list.");
        var handles = new List<ILocalReferenceOperation>();
        foreach (var use in calls)
        {
            if (!Positional(use) || use.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value is not ILocalReferenceOperation handle)
                return null;
            handles.Add(handle);
        }
        handles.Sort((a, b) => a.Syntax.SpanStart.CompareTo(b.Syntax.SpanStart));
        var counts = FixedListCounts(shape.Value, combined, model.Compilation);
        if (counts is null) return null;
        var lists = ImmutableArray.CreateBuilder<BoundListHandle>();
        var declarations = new Dictionary<ILocalSymbol, ListParameterShape>(SymbolEqualityComparer.Default);
        foreach (var handle in handles)
        {
            if (declarations.ContainsKey(handle.Local)) continue;
            if (!counts.TryGetValue(handle.Local, out var count) ||
                ProveListHandle(handle, terminal, model, matcher, token, new SlotId(lists.Count + 1), count) is not { } list) return null;
            lists.Add(list);
            declarations.Add(handle.Local, list.Shape);
        }
        var recipes = ImmutableArray.CreateBuilder<string>();
        var reader = new StructuralSqlOperand(matcher, recipes) { DeclaredLists = declarations, ReadProjectedColumns = true };
        using var ids = new RelationId.AllocationScope();
        try
        {
            if (reader.Read(query, query.Type!) is not Query<object> body || !reader.IncludesStructuralQuery ||
                reader.TableReads.Any(r => !query.Syntax.Span.Contains(r.Syntax.Span)) ||
                reader.IncludesArrayLambda || ids.Used != 0 || !ReferenceEquals(body.Captured, ParameterValues.Empty)) return null;
            recipes.Add(renderer!.ReplayRecipeId!);
            if (!combined) recipes.Add(binder.ReplayRecipeId!);
            var methods = recipes.ToImmutable();
            problem = null;
            return new(render, bind, query, [.. handles], profile.Value, combined ? shape.Value : bind.Arguments[1].Value, binder, row, methods)
                { Membership = new(body, lists.ToImmutable(), [.. handles.Concat(reader.TableReads).OrderBy(r => r.Syntax.SpanStart)], shape.Value) };
        }
        catch (StructuralSqlOperand.Unproved error) { problem = error.Problem; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException) { problem = new(query, "ORMPC008", error.Message); }
        return null;
    }
    private static BoundListHandle? ProveListHandle(ILocalReferenceOperation handle, IInvocationOperation terminal,
        SemanticModel model, KnownMethodMatcher matcher, CancellationToken token, SlotId slot, int count)
    {
        if (handle.Local.RefKind != RefKind.None ||
            handle.Local.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax(token) is not VariableDeclaratorSyntax variable ||
            variable.Initializer?.Value is not { } initializer || model.GetOperation(initializer, token) is not IInvocationOperation factory ||
            matcher.Match(factory.TargetMethod).Binding is not { OperationId: "atom.list-parameter", EvaluationRecipeId: "parameter.handle" } ||
            !SymbolEqualityComparer.Default.Equals(factory.TargetMethod.ContainingType, model.Compilation.GetTypeByMetadataName("Korda.Orm.Sql")) ||
            factory.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray() is not [{ Value.ConstantValue.Value: string }, var type] ||
            factory.TargetMethod.TypeArguments is not [var carrier] || ScalarValueType.Find(carrier) is not { } scalar ||
            variable.FirstAncestorOrSelf<BlockSyntax>() is not { } block || !block.Span.Contains(terminal.Syntax.Span) ||
            HasWrite(block, handle.Local, model, token)) return null;
        bool optionalText = scalar.Member == nameof(SqlTypes.Text) && ScalarExpressionPlanner.UsesFixedDescriptor(model, type.Value, nameof(SqlTypes.NullableText));
        if (!optionalText && !ScalarExpressionPlanner.UsesFixedDescriptor(model, type.Value, scalar.Member)) return null;
        return new(handle, carrier, new(slot, optionalText ? SqlTypes.NullableText.Descriptor : scalar.Descriptor, count));
    }

    private static Dictionary<ILocalSymbol, int>? FixedListCounts(IOperation source, bool combined, Microsoft.CodeAnalysis.Compilation compilation)
    {
        var owner = compilation.GetTypeByMetadataName(combined ? "Korda.Orm.ParameterValues" : "Korda.Orm.RenderShape");
        var counts = new Dictionary<ILocalSymbol, int>(SymbolEqualityComparer.Default);
        while (source is IInvocationOperation call && call.TargetMethod.Name == "WithList" &&
            SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, owner) && call.Instance is { } previous &&
            call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray() is [{ Value: ILocalReferenceOperation handle }, var extent])
        {
            int? count = combined ? FixedValues(extent.Value) :
                extent.Value.ConstantValue is { HasValue: true, Value: int n } && n >= 0 ? n : null;
            if (count is null) return null;
            // Walking outwards to inwards encounters the final assignment first.
            counts.TryAdd(handle.Local, count.Value);
            source = previous;
        }
        return combined || source is IPropertyReferenceOperation { Property: { IsStatic: true, Name: "Empty" } } empty &&
            SymbolEqualityComparer.Default.Equals(empty.Property.ContainingType, owner) ? counts : null;
    }

    private static int? FixedValues(IOperation value)
    {
        while (value is IConversionOperation { OperatorMethod: null } conversion) value = conversion.Operand;
        return value switch
        {
            IArrayCreationOperation { Initializer: { } array, Type: IArrayTypeSymbol { Rank: 1 } } => array.ElementValues.Length,
            ICollectionExpressionOperation { ConstructMethod: null } list when list.Elements.All(e => e is not ISpreadOperation) => list.Elements.Length,
            _ => null
        };
    }
}
