using System.Collections.Immutable;
using Korda.Orm.Generation.Model;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class RoutineValueInputs
{
    internal static bool IsInput(IInvocationOperation call, KnownMethodMatcher matcher)
    {
        // A field recovered from a predicate model evaluates its receiver before the raw argument.
        // Its comparison.captured recipe already preserves that order in StructuralInputPlanner.
        var binding = StructuralQueryCompiler.InputBinding(call, matcher);
        return binding is { OperationId: "atom.a02.value", EvaluationRecipeId: "capture.after-inputs",
            SemanticRecipeId: "Korda.Orm.Sql.Value", ReplayRecipeId: "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured" } ||
            IsRawComparison(call, binding, matcher) || AssignmentValue(call, binding) is not null;
    }

    // The raw setter snapshots after every C# argument has been evaluated.
    // A trailing value can therefore be frozen at its argument without crossing the receiver.
    private static IArgumentOperation? AssignmentValue(IInvocationOperation call, MethodBinding? binding) =>
        binding is { OperationId: "update.set", ResultRuleId: "mutation.captured-set", EvaluationRecipeId: "capture.after-inputs",
            ParameterRoles: [_, _, { Role: ArgumentRole.RuntimeValue }] } && call.Arguments is [.., { Parameter.Ordinal: 2 } raw] &&
        call.Arguments.Single(argument => argument.Parameter!.Ordinal == 1).Value is IInvocationOperation column && RetainedColumn(column)
            ? raw : null;

    private static bool IsRawComparison(IInvocationOperation call, MethodBinding? binding, KnownMethodMatcher matcher) =>
        binding is { ResultRuleId: "condition.three-valued", EvaluationRecipeId: "capture.after-inputs",
            ParameterRoles: [{ Role: ArgumentRole.SqlChild }, { Role: ArgumentRole.RuntimeValue }] } &&
        call.TargetMethod.ContainingType.Name == nameof(FieldOperations) &&
        call.TargetMethod.Name is nameof(FieldOperations.Eq) or nameof(FieldOperations.Ne) or nameof(FieldOperations.Gt) or
            nameof(FieldOperations.Ge) or nameof(FieldOperations.Lt) or nameof(FieldOperations.Le) &&
        binding.SemanticRecipeId == $"Korda.Orm.FieldOperations.{call.TargetMethod.Name}" && binding.ReplayRecipeId == binding.SemanticRecipeId &&
        call.Arguments.Single(argument => argument.Parameter!.Ordinal == 0).Value is IInvocationOperation field &&
        (matcher.Match(field.TargetMethod).Binding?.OperationId is "atom.a02.literal" or "atom.a02.zero" or "atom.a02.one" or "atom.a02.two" ||
         RetainedColumn(field));

    internal static bool RetainedColumn(IInvocationOperation field) =>
        field.Instance is ILocalReferenceOperation && field.TargetMethod.ContainingAssembly.Identity.GetDisplayName() == typeof(Table).Assembly.FullName &&
        field.TargetMethod.OriginalDefinition.GetDocumentationCommentId() ==
            "M:Korda.Orm.Table.Column``1(System.String,Korda.Orm.SqlType{``0})" &&
        field.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value.ConstantValue is { HasValue: true, Value: string };

    private static SqlTypeDescriptor? CaptureDescriptor(ScalarValueType? scalar, SqlTypeDescriptor captured)
    {
        if (scalar is null) return null;
        if (captured == scalar.Descriptor) return scalar.Descriptor;
        if (captured == scalar.InferredDescriptor) return scalar.InferredDescriptor;
        if (scalar.Descriptor.Id.Value is "time" or "timestamp" or "timestamptz" && captured.Facets.Precision is int digits)
        {
            var temporal = SqlTypeInspection.SetPrecision(scalar.Descriptor, digits);
            return temporal == captured ? temporal : null;
        }
        if (scalar.Carrier == SpecialType.System_Decimal && captured.Facets.Precision is int precision)
        {
            var number = captured.Facets.Scale is int scale ? SqlTypeInspection.SetPrecisionScale(scalar.Descriptor, precision, scale) :
                SqlTypeInspection.SetPrecision(scalar.Descriptor, precision);
            return number == captured ? number : null;
        }
        if (scalar.Carrier != SpecialType.System_String || captured.Facets.Length is not { } width) return null;
        var text = captured.Nullability == SqlNullability.Nullable ? SqlTypes.NullableText.Descriptor : SqlTypes.Text.Descriptor;
        var bounded = SqlTypeInspection.SetLength(text, width);
        return bounded == captured ? bounded : null;
    }

    internal static StructuralInputQuery? Prove(IInvocationOperation root, ImmutableArray<IInvocationOperation> values, KnownMethodMatcher matcher,
        SemanticModel model, QuerySite site, CancellationToken token, out ScalarProblem? problem, RowPlan? mapping = null, ScopedMultisetQuery? multiset = null,
        ScopedNestedQuery? nested = null)
    {
        problem = new(root, "ORMPC004", "The routine requires independently reached, ordered SQL value captures and a closed declaration.");
        var planner = new ScalarExpressionPlanner(model, site, matcher, token) { RetainsCaptureTypeAtSource = true };
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var ids = new RelationId.AllocationScope();
        var reader = new StructuralSqlOperand(matcher, recipes)
        {
            ReadProjectedColumns = mapping is not null || multiset is not null || nested is not null || StructuralSqlOperand.IsReturningCommand(root),
            RoutineRelationScope = ids
        };
        var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
        var ordered = values.OrderBy(v => AssignmentValue(v, matcher.Match(v.TargetMethod).Binding)?.Value.Syntax.SpanStart ??
            v.Syntax.SpanStart).ToImmutableArray();
        try
        {
            int end = -1;
            foreach (var call in ordered)
            {
                var method = matcher.Match(call.TargetMethod).Binding;
                bool comparison = IsRawComparison(call, method, matcher);
                var assignment = AssignmentValue(call, method);
                var span = assignment?.Value.Syntax.Span ?? call.Syntax.Span;
                if (method is null || !IsInput(call, matcher) || span.Start < end ||
                    assignment is null && !comparison && call.Arguments.Any(a => method.ParameterRoles[a.Parameter!.Ordinal].Role is not
                        (ArgumentRole.RuntimeValue or ArgumentRole.SqlTypeReference)))
                {
                    problem = new(call, "ORMPC004", "The routine value requires a scalar value and its exact SQL descriptor.");
                    return null;
                }
                end = span.End;
                IArgumentOperation raw;
                SqlTypeDescriptor? descriptor;
                var inputType = comparison ? StructuralInputType.RoutineComparison : StructuralInputType.RoutineValue;
                int fieldOrdinal = assignment is null ? 0 : 1;
                if ((comparison || assignment is not null) && call.Arguments.Single(a => a.Parameter!.Ordinal == fieldOrdinal).Value is IInvocationOperation column && RetainedColumn(column))
                {
                    raw = assignment ?? call.Arguments.Single(a => a.Parameter!.Ordinal == 1);
                    var scalar = ScalarValueType.Find(raw.Parameter!.Type);
                    var witness = column.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value;
                    descriptor = scalar is null ? null : ScalarExpressionPlanner.UsesFixedDescriptor(model, witness, scalar.Member)
                        ? scalar.Descriptor : scalar.Member == nameof(SqlTypes.Text) && ScalarExpressionPlanner.UsesFixedDescriptor(model, witness, nameof(SqlTypes.NullableText))
                            ? SqlTypes.NullableText.Descriptor : null;
                    inputType = assignment is null ? StructuralInputType.RoutineColumnComparison : StructuralInputType.UpdateAssignment;
                }
                else
                {
                    int prior = planner.Captures.Count;
                    var built = planner.Build(call);
                    if (built is null || planner.Captures.Count != prior + 1 ||
                        comparison && (built.Operands is not [var left] || left.Binding.OperationId is not
                            ("atom.a02.literal" or "atom.a02.zero" or "atom.a02.one" or "atom.a02.two")))
                    {
                        problem = planner.Problem ?? new(call, "ORMPC004", "The SQL value requires one typed snapshot.");
                        return null;
                    }
                    var capture = planner.Captures[^1];
                    raw = call.Arguments.Single(a => a.Parameter!.Ordinal == capture.ParameterOrdinal);
                    var scalar = ScalarValueType.Find(raw.Parameter!.Type) ?? DocumentScalar.Find(raw.Parameter.Type);
                    // Compare portable descriptor identity, then use the ordinary compiler-host SQL type.
                    descriptor = CaptureDescriptor(scalar, capture.Descriptor);
                }
                if (descriptor is null)
                {
                    problem = new(call, "ORMPC004", "The comparison or value needs a known SQL type with the original snapshot policy.");
                    return null;
                }
                var parameter = SqlSemanticBuilder.Parameter(new SlotId(slots.Count + 1L), descriptor);
                reader.AddRoutineValue(call, StructuralArrayModel.RecoverField(new SqlFieldOperand(parameter, ParameterValues.Empty, descriptor),
                    descriptor, call), comparison, assignment is not null);
                slots.Add(new(slots.Count, raw, descriptor, inputType));
            }
            IStatementPart? body = nested?.Read(reader, matcher, recipes) ?? multiset?.Read(reader, matcher, recipes)
                ?? (reader.Read(root, root.Type!) as IStatementPart);
            if (body is not ({ StatementNode: QueryNode } or ReturningMutation<object>) || !reader.ReadAllRoutineValues ||
                multiset is null && nested is null && mapping is null && !reader.IncludesStructuralQuery)
            {
                problem = new(root, "ORMPC004", "The closed routine must consume each typed SQL value at its source position.");
                return null;
            }
            if (reader.IncludesArrayLambda && !slots.All(slot => slot.Argument.Value is IParameterReferenceOperation
                { Parameter: { RefKind: RefKind.None, ContainingSymbol: IMethodSymbol { MethodKind: MethodKind.Ordinary } } }) ||
                ids.Used != 0 && (ordered.Length != 1 || !StructuralQueryCompiler.WithinJoinTemplate(ordered[0], matcher)) ||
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
            if (body.StatementNode is QueryNode query) QueryValidator.Validate(query);
            else DmlValidator.Validate(((ReturningMutation<object>)body).Node, [], "Returning");
            problem = null;
            return new(root, ordered[0], matcher.Match(ordered[0].TargetMethod).Binding!, [], slots.ToImmutable(), body, recipes.ToImmutable())
                {
                    RoutineValues = ordered,
                    RelationCount = ids.Used,
                    RelationsBeforeRoutineValue = reader.RelationsBeforeRoutineValue,
                    ReceiverOperations = reader.ReceiverOperations.ToImmutable(),
                    SurroundingTables = [.. reader.TableReads],
                    DtoResultType = nested?.Mapping.ResultTypeName ?? multiset?.Mapping.ResultTypeName ?? mapping?.TypeName,
                    NestedMapping = nested?.Mapping ?? multiset?.Mapping
                };
        }
        catch (StructuralSqlOperand.Unproved error) { problem = error.Problem; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException) { problem = new(root, "ORMPC008", error.Message); }
        return null;
    }
}
