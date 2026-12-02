using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record QueryBranch(IOperation Selector, ImmutableArray<IInvocationOperation?> Definitions);
internal sealed record FiniteQueryRegion(LocalQueryRegion Local, IInvocationOperation? Initial, ImmutableArray<QueryBranch> Branches)
{
    internal IEnumerable<IInvocationOperation> Definitions => (Initial is null ? Enumerable.Empty<IInvocationOperation>() : [Initial])
        .Concat(Branches.SelectMany(b => b.Definitions).OfType<IInvocationOperation>());

    internal static FiniteQueryRegion? Resolve(SemanticModel model, ILocalReferenceOperation local, IInvocationOperation terminal, CancellationToken token)
    {
        if (local.Syntax is not IdentifierNameSyntax use || local.Local.RefKind != RefKind.None ||
            local.Local.DeclaringSyntaxReferences is not [var reference] || reference.GetSyntax(token) is not VariableDeclaratorSyntax variable ||
            variable.Parent is not VariableDeclarationSyntax { Variables.Count: 1 } declaration ||
            declaration.Parent is not LocalDeclarationStatementSyntax { Modifiers.Count: 0, UsingKeyword.RawKind: 0 } start ||
            start.Parent is not BlockSyntax { Parent: MethodDeclarationSyntax method } block || method.Body != block ||
            terminal.Syntax.FirstAncestorOrSelf<StatementSyntax>() is not ReturnStatementSyntax finish || finish.Parent != block ||
            block.Statements.IndexOf(finish) <= block.Statements.IndexOf(start) ||
            model.AnalyzeControlFlow(start, finish) is not { Succeeded: true, EntryPoints.IsEmpty: true } ||
            ControlFlowGraph.Create(method, model, token) is not { } flow) return null;
        var region = Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(start.SpanStart, terminal.Syntax.Span.End);
        var statements = block.Statements.Skip(block.Statements.IndexOf(start)).TakeWhile(s => s != finish).ToArray();
        if (statements.Append(finish).Any(s => s.ContainsDirectives || s.DescendantNodesAndSelf().Any(n =>
            n is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or AwaitExpressionSyntax or GotoStatementSyntax))) return null;
        var initial = variable.Initializer is { } initializer ? model.GetOperation(initializer.Value, token) as IInvocationOperation : null;
        if (variable.Initializer is not null && initial is null) return null;
        var reads = new HashSet<IdentifierNameSyntax> { use };
        var branches = ImmutableArray.CreateBuilder<QueryBranch>();
        foreach (var statement in statements.Skip(1))
        {
            if (statement is IfStatementSyntax condition)
            {
                var yes = Arm(condition.Statement);
                var no = condition.Else is null ? null : Arm(condition.Else.Statement);
                if (yes is null || condition.Else is not null && no is null ||
                    no is null && initial is null && branches.Count == 0 ||
                    model.GetOperation(condition.Condition, token) is not { Type.SpecialType: SpecialType.System_Boolean } predicate) return null;
                branches.Add(new(predicate, [no, yes]));
            }
            else if (statement is SwitchStatementSyntax choice && model.GetOperation(choice.Expression, token) is { } selector &&
                selector.Type?.SpecialType is SpecialType.System_Int32 or SpecialType.System_String)
            {
                var arms = ImmutableArray.CreateBuilder<IInvocationOperation?>();
                bool hasDefault = false;
                foreach (var section in choice.Sections)
                {
                    if (section.Labels is not [var label] || section.Statements is not [var assignment, BreakStatementSyntax] || Arm(assignment) is not { } arm ||
                        label is not DefaultSwitchLabelSyntax && (label is not CaseSwitchLabelSyntax constant || !model.GetConstantValue(constant.Value, token).HasValue)) return null;
                    hasDefault |= label is DefaultSwitchLabelSyntax;
                    arms.Add(arm);
                }
                // Index zero denotes no assignment for an unmatched switch without a default.
                if (!hasDefault)
                {
                    if (initial is null && branches.Count == 0) return null;
                    arms.Insert(0, null);
                }
                if (arms.Count < 2) return null;
                branches.Add(new(selector, arms.ToImmutable()));
            }
            else return null;
        }
        if (branches.Count == 0) return null;
        foreach (var name in block.DescendantNodes().OfType<IdentifierNameSyntax>())
            if (name.Identifier.ValueText == local.Local.Name && !reads.Contains(name) &&
                SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name, token).Symbol, local.Local)) return null;
        var definitions = branches.SelectMany(b => b.Definitions).OfType<IInvocationOperation>().ToList();
        if (initial is not null) definitions.Add(initial);
        var expected = definitions.Select(d => d.Syntax).Append(terminal.Syntax).ToHashSet();
        foreach (var basic in flow.Blocks.Where(b => b.IsReachable))
        {
            var ops = basic.Operations.SelectMany(o => o.DescendantsAndSelf());
            if (basic.BranchValue is { } branch) ops = ops.Concat(branch.DescendantsAndSelf());
            var relevant = ops.OfType<IInvocationOperation>().Select(o => o.Syntax).Where(expected.Contains).ToArray();
            if (relevant.Length == 0) continue;
            if (LocalQueryProof.Reenters(basic)) return null;
            expected.ExceptWith(relevant);
        }
        if (expected.Count != 0) return null;
        var first = initial ?? definitions.OrderBy(d => d.Syntax.SpanStart).First();
        return new(new(local.Local, declaration.Type, first, use, region), initial, branches.ToImmutable());

        IInvocationOperation? Arm(StatementSyntax statement)
        {
            if (statement is BlockSyntax { Statements: [var single] }) statement = single;
            if (statement is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Left: IdentifierNameSyntax destination } assign } ||
                !assign.IsKind(SyntaxKind.SimpleAssignmentExpression) || model.GetOperation(assign, token) is not
                    ISimpleAssignmentOperation { IsRef: false, Target: ILocalReferenceOperation target, Value: IInvocationOperation definition } ||
                !SymbolEqualityComparer.Default.Equals(target.Local, local.Local)) return null;
            reads.Add(destination);
            if (definition.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is
                ILocalReferenceOperation { Syntax: IdentifierNameSyntax receiver } input &&
                SymbolEqualityComparer.Default.Equals(input.Local, local.Local))
                reads.Add(receiver);
            return definition;
        }
    }
}
