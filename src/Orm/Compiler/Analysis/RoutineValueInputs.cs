using System.Collections.Immutable;
using Korda.Orm.Generation.Model;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class RoutineValueInputs
{
    internal static StructuralInputQuery? Prove(IInvocationOperation root, ImmutableArray<IInvocationOperation> values, KnownMethodMatcher matcher,
        SemanticModel model, QuerySite site, CancellationToken token, out ScalarProblem? problem, RowPlan? mapping = null, ScopedMultisetQuery? multiset = null)
    {
        problem = new(root, "ORMPC004", "The routine requires independently reached, ordered SQL value captures and a closed declaration.");
        var planner = new ScalarExpressionPlanner(model, site, matcher, token) { RetainsCaptureTypeAtSource = true };
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var ids = new RelationId.AllocationScope();
        var reader = new StructuralSqlOperand(matcher, recipes)
        {
            ReadProjectedColumns = mapping is not null || multiset is not null,
            RoutineRelationScope = ids
        };
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        var ordered = values.OrderBy(v => v.Syntax.SpanStart).ToImmutableArray();
        try
        {
            int end = -1;
            foreach (var call in ordered)
            {
                var method = matcher.Match(call.TargetMethod).Binding;
                if (method is not { OperationId: "atom.a02.value", SemanticRecipeId: "Korda.Orm.Sql.Value", ReplayRecipeId: "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured", EvaluationRecipeId: "capture.after-inputs" } ||
                    call.Syntax.SpanStart < end || call.Arguments.Any(a => method.ParameterRoles[a.Parameter!.Ordinal].Role is not
                        (ArgumentRole.RuntimeValue or ArgumentRole.SqlTypeReference)))
                {
                    problem = new(call, "ORMPC004", "The routine value requires a scalar value and its exact SQL descriptor.");
                    return null;
                }
                if (planner.Build(call) is null || planner.Captures.Count != slots.Count + 1)
                {
                    problem = planner.Problem ?? new(call, "ORMPC004", "The SQL value requires one typed snapshot.");
                    return null;
                }
                end = call.Syntax.Span.End;
                var capture = planner.Captures[^1];
                var raw = call.Arguments.Single(a => a.Parameter!.Ordinal == capture.ParameterOrdinal);
                var scalar = ScalarValueType.Find(raw.Parameter!.Type) ?? DocumentScalar.Find(raw.Parameter.Type);
                if (scalar is null ||
                    capture.Descriptor != scalar.Descriptor && !(scalar.Member == nameof(SqlTypes.Text) && capture.Descriptor == SqlTypes.NullableText.Descriptor))
                {
                    problem = new(call, "ORMPC004", "The declared routine value needs a supported scalar descriptor.");
                    return null;
                }
                // A Roslyn descriptor has no runtime Type. Only the exact portable identity proved above
                // may select the ordinary SQL field factory in this compiler process.
                var descriptor = capture.Descriptor == SqlTypes.NullableText.Descriptor ? SqlTypes.NullableText.Descriptor : scalar.Descriptor;
                var parameter = SqlSemanticBuilder.Parameter(new SlotId(slots.Count + 1L), descriptor);
                reader.AddRoutineValue(call, StructuralArrayModel.RecoverField(new SqlFieldOperand(parameter, ParameterValues.Empty, descriptor),
                    descriptor, call));
                slots.Add(new(slots.Count, raw, descriptor, StructuralInputType.RoutineValue));
            }
            IStatementPart? body = multiset is null ? reader.Read(root, root.Type!) as Query<object> : multiset.Read(reader, matcher, recipes);
            if (body?.StatementNode is not QueryNode query || !reader.ReadAllRoutineValues || multiset is null && mapping is null && !reader.IncludesStructuralQuery)
            {
                problem = new(root, "ORMPC004", "The closed routine must consume each typed SQL value at its source position.");
                return null;
            }
            if (reader.IncludesArrayLambda || ids.Used != 0 && (ordered.Length != 1 || !StructuralQueryCompiler.WithinJoinTemplate(ordered[0], matcher)) ||
                !ReferenceEquals(body.StatementCaptures, ParameterValues.Empty))
            {
                problem = new(root, "ORMPC004", "The routine capture path requires a scalar query without inline relation allocation or other captures.");
                return null;
            }
            if (mapping is not null && !OrderedDtoQuery.Matches(mapping, body.DeclaredResult!))
            {
                problem = new(root, "ORMPC014", "The ordered projection is incompatible with its generated DTO mapping.");
                return null;
            }
            QueryValidator.Validate(query);
            problem = null;
            return new(root, ordered[0], matcher.Match(ordered[0].TargetMethod).Binding!, [], slots.ToImmutable(), body, recipes.ToImmutable())
                {
                    RoutineValues = ordered,
                    RelationCount = ids.Used,
                    RelationsBeforeRoutineValue = reader.RelationsBeforeRoutineValue,
                    ReceiverOperations = reader.ReceiverOperations.ToImmutable(),
                    SurroundingTables = [.. reader.TableReads],
                    DtoResultType = multiset?.Mapping.ResultTypeName ?? mapping?.TypeName,
                    NestedMapping = multiset?.Mapping
                };
        }
        catch (StructuralSqlOperand.Unproved error) { problem = error.Problem; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException) { problem = new(root, "ORMPC008", error.Message); }
        return null;
    }
}
