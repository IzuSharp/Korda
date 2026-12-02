using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    internal static ClosedMutationCommand? ReadClosedMutationCommand(IInvocationOperation call, KnownMethodMatcher matcher, out string diagnostic, bool completeInsertStage = false)
    {
        diagnostic = "ORMPC004";
        var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
        try
        {
            var assignments = new AssignmentWriteInputs(call);
            matcher = new KnownMethodMatcher(matcher, assignments);
            IOperation retained = call;
            Mutation? command;
            FrozenMutationValues? values = null;
            if (matcher.Match(call.TargetMethod).Binding is { ResultRuleId: "mutation.typed-values" or "mutation.captured-limit" } binding)
                (command, values, retained) = FrozenWrite(call, binding, matcher, bindings);
            else if (call.TargetMethod.Name == nameof(InsertRowsN.AsInsert) && call.Instance is IInvocationOperation input &&
                matcher.Match(input.TargetMethod).Binding is { ResultRuleId: "mutation.typed-values" } rowBinding &&
                matcher.Match(call.TargetMethod).Binding is { ResultRuleId: "insert.closed-rows" } complete)
            {
                (command, values, retained) = FrozenWrite(input, rowBinding, matcher, bindings);
                values = values with { InputCall = input };
                bindings.Add(complete);
            }
            else
                command = Declaration(call, matcher, bindings) switch
                {
                    InsertSetRows rows when completeInsertStage => rows.AsInsert(),
                    InsertConflictUpdate update when completeInsertStage => update.AsInsert(),
                    Mutation mutation => mutation,
                    _ => null
                };
            if (command is not (KeyedMerge or MergeBuilder or InsertBuilder or UpdateBuilder or DeleteBuilder) ||
                !ReferenceEquals(command.Captured, ParameterValues.Empty)) return null;

            var reads = ImmutableArray.CreateBuilder<ILocalReferenceOperation>();
            foreach (var part in retained.DescendantsAndSelf())
            {
                if (assignments.Groups.Any(group => group.Cells.Any(cell => cell.Expression.Syntax.Span.Contains(part.Syntax.Span)))) continue;
                if (part is ILocalReferenceOperation local)
                {
                    // Only pre-existing immutable declarations may move into the frozen replay arguments.
                    if (local.Local.RefKind != RefKind.None || local.Type is not INamedTypeSymbol type ||
                        type.ContainingNamespace.ToDisplayString() != "Korda.Orm" ||
                        type.Name is not ("Field" or nameof(WithClause) or nameof(UpdateBuilder) or nameof(DeleteBuilder) or nameof(Table) or nameof(MergeBuilder) or nameof(MergeModelAction) or nameof(InsertBuilder) or nameof(InsertConflictOptions) or nameof(InsertSourceOptions) or nameof(InsertSetRows) or nameof(InsertConflictUpdate) or nameof(ConflictBuilder))) return null;
                    reads.Add(local);
                }
                else if (part is IPropertyReferenceOperation prop &&
                    prop.Property.ContainingType.ToDisplayString() != "Korda.Orm.SqlTypes" &&
                    !assignments.MapSetters.Contains(prop)) return null;
                else if (part is IAnonymousFunctionOperation or IDelegateCreationOperation or IParameterReferenceOperation ||
                    part is IConversionOperation { OperatorMethod: not null }) return null;
            }
            return new(call, command, reads.ToImmutable(), [.. bindings.Select(b => b.ReplayRecipeId ?? throw new UnprovenOperand())]) { Values = values, AssignmentGroups = [.. assignments.Groups] };
        }
        catch (UnprovenOperand) { return null; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException)
        { diagnostic = "ORMPC008"; return null; }
    }
}
