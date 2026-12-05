using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralQueryCompiler
{
    // An inspection of a closed predicate yields a real Field<T>. Its raw comparison
    // operand uses the same snapshot and replay operation as the other raw comparisons.
    internal static MethodBinding? InputBinding(IInvocationOperation call, KnownMethodMatcher matcher)
    {
        var binding = matcher.Match(call.TargetMethod).Binding;
        if (binding is { ResultRuleId: "document.nullable-value", ParameterRoles: [{ Role: ArgumentRole.SqlChild }, { Role: ArgumentRole.SqlChild }] } &&
            call.TargetMethod.Name is nameof(Sql.JsonValue) or nameof(Sql.JsonbValue) &&
            !IsRetainedDocumentPath(call) &&
            !call.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value.DescendantsAndSelf().OfType<IInvocationOperation>().Any(path =>
                matcher.Match(path.TargetMethod).Binding is { OperationId: "atom.a02.value", EvaluationRecipeId: "capture.after-inputs" }) &&
            call.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value is IInvocationOperation value &&
            value.Arguments is [var raw] && DocumentScalar.Find(raw.Parameter!.Type) is not null &&
            matcher.Match(value.TargetMethod).Binding is { OperationId: "atom.a02.value", EvaluationRecipeId: "capture.after-inputs",
                ReplayRecipeId: "Korda.Orm.Compilation.CompiledSqlValues.FromCaptured" })
            return binding with { ResultRuleId = "document.captured-query" };
        if (binding is not { ResultRuleId: "condition.three-valued", EvaluationRecipeId: "capture.after-inputs",
                ParameterRoles: [{ Role: ArgumentRole.SqlChild }, { Role: ArgumentRole.RuntimeValue }] } ||
            call.TargetMethod.ContainingType.Name != nameof(FieldOperations) ||
            call.TargetMethod.Name is not (nameof(FieldOperations.Eq) or nameof(FieldOperations.Ne) or nameof(FieldOperations.Gt) or
                nameof(FieldOperations.Ge) or nameof(FieldOperations.Lt) or nameof(FieldOperations.Le)))
            return binding;
        var subject = call.Arguments.Single(argument => argument.Parameter!.Ordinal == 0);
        bool inspectsPredicate = subject.Value.DescendantsAndSelf().OfType<IInvocationOperation>().Any(operand =>
            operand.TargetMethod.ContainingType.Name == nameof(PredicateModel) &&
            matcher.Match(operand.TargetMethod).Binding?.ResultRuleId == "comparison.closed");
        return inspectsPredicate ? binding with { ResultRuleId = "comparison.captured" } : binding;
    }

    // The selector is a field of a retained physical table. Its containing SELECT
    // recovers that relation, while the ordinary value input owns the document snapshot.
    private static bool IsRetainedDocumentPath(IInvocationOperation call) =>
        Unwrap(call.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value) is IInvocationOperation path &&
        RoutineValueInputs.RetainedColumn(path);

    internal static bool IsStructural(IInvocationOperation source, MethodBinding binding, KnownMethodMatcher matcher,
        out ImmutableArray<IInvocationOperation> capturedCalls)
    {
        bool structuralField = source.Descendants().OfType<IPropertyReferenceOperation>().Any(p =>
            p.Property.GetMethod is { } getter && matcher.Match(getter).Binding?.ResultRuleId is "declared.closed-fragment" or "relation.named-columns" or "model.collection" or "mutation.delta-table" or "composite.record-origin");
        bool retainedAggregate = false, facetedDocumentResult = false;
        bool? retainsWindowTable = null;
        bool capturedWindow = false, operatorModel = false, joinInspection = false;
        bool valueInputs = binding.ResultRuleId == "mutation.returning-model" && StructuralSqlOperand.IsReturningCommand(source);
        ImmutableArray<IInvocationOperation>.Builder? values = null;
        foreach (var call in source.DescendantsAndSelf().OfType<IInvocationOperation>())
        {
            var nested = InputBinding(call, matcher);
            var rule = nested?.ResultRuleId;
            if (nested?.OperationId == "arithmetic.unaryPlus" && call.Arguments is [{ Value: IInvocationOperation operand }] &&
                matcher.Match(operand.TargetMethod).Binding?.OperationId == "atom.a02.value") continue;
            if (nested?.OperationId is { } operation && (operation.StartsWith("join.model-", StringComparison.Ordinal) ||
                operation.StartsWith("join.kind-metadata", StringComparison.Ordinal) ||
                operation.StartsWith("join.inverse-key", StringComparison.Ordinal) &&
                (binding.OperationId != "select.projection" || !IsProvenInverseKeyLiteral(call, matcher))))
                joinInspection = true;
            if (nested?.OperationId is "row.quantified" or "atom.a05.exists" or "atom.a05.notExists" &&
                call.Descendants().OfType<ILocalReferenceOperation>()
                .Any(read => read.Type?.ToDisplayString() == "Korda.Orm.Table"))
                structuralField = true;
            if (rule is "query.select-model" or "query.table-coercion" ||
                nested?.ReplayRecipeId == "Korda.Orm.SelectListOperations.GetDistinctOn") structuralField = true;
            if (binding.ResultRuleId == "metadata.cte-select" && rule is "metadata.cte-prefix" or "metadata.cte-list")
                structuralField = true;
            if (rule is "metadata.scope-field" or "metadata.star-projection" &&
                !InsideMetadataLiteral(call, matcher))
                structuralField = true;

            if (binding.OperationId == "select.having" && nested?.SemanticRecipeId == "Korda.Orm.Sql.Cte")
                valueInputs = true;
            if (binding.OperationId == "select.from" && nested is not null &&
                AggregateFieldRecipes.Function(nested) is not null &&
                source.Arguments.Any(arg => arg.Parameter?.Ordinal == 1 && Unwrap(arg.Value) is ILocalReferenceOperation))
                retainedAggregate = true;
            if (rule == "atom.typed-field" || nested?.OperationId == "model.e07.getAggregateFields") structuralField = true;
            if (binding.ResultRuleId != "projection.dto" && rule == "field.alias" &&
                call.Arguments.Any(a => a.Parameter is { Ordinal: 1, Type.SpecialType: SpecialType.System_String } &&
                !a.Value.ConstantValue.HasValue)) structuralField = true;
            if (rule == "advanced.range-membership" && call.Arguments.Any(argument =>
                Unwrap(argument.Value) is IInvocationOperation { Instance: ILocalReferenceOperation { Type: { } owner },
                    TargetMethod.Name: nameof(Table.Column) } && owner.ToDisplayString() == typeof(Table).FullName))
                structuralField = true;
            if (rule == "operator.closed") operatorModel = true;
            // The Int32 scalar recipe validates its column operand at the original call site.
            // A query over a retained table still takes the structural FROM path.
            if (rule == "numeric.cubrid-column" && !IntegerFieldRecipe.TryGet(nested!, out _)) structuralField = true;
            if (nested?.OperationId is "document.json-value" or "document.jsonb-value" &&
                call.Arguments.Any(arg => arg.Parameter?.Ordinal == 0 && Unwrap(arg.Value) is IInvocationOperation
                { Instance: ILocalReferenceOperation { Type: { } owner }, TargetMethod.Name: nameof(Table.Column) } column &&
                owner.ToDisplayString() == typeof(Table).FullName &&
                column.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Contracts")) structuralField = true;
            if (nested?.OperationId == "document.returning" &&
                call.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value is IInvocationOperation facet &&
                matcher.Match(facet.TargetMethod).Binding is { ResultRuleId: "metadata.type-inspection" } &&
                facet.Arguments.Where(a => a.Parameter!.Ordinal > 0).All(a => a.Value.ConstantValue is { HasValue: true, Value: int }))
                facetedDocumentResult = true;
            if (nested?.OperationId == "document.returning" &&
                !call.Arguments.Any(a => a.Parameter?.Ordinal == 0 && Unwrap(a.Value) is IInvocationOperation receiver &&
                    matcher.Match(receiver.TargetMethod).Binding is { ResultRuleId: "document.nullable-value",
                        ParameterRoles: [_, { Role: ArgumentRole.RuntimeValue }] }) ||
                rule is "routine.closed" or "array.closed-lambda" or "aggregate.filter" or "document.closed-constructor" or "document.closed-query" or "document.closed-access" or
                "document.closed-change" or "document.closed-outcome" or "advanced.closed-json" or "advanced.array-membership" or "advanced.array-position" || nested?.OperationId == "query.qualify" ||
                DocumentScalar.OptionalDefault(nested?.OperationId) && call.Arguments.Any(a =>
                    a.Parameter?.Ordinal == 1 && a.Value.ConstantValue is not { HasValue: true, Value: null }))
                valueInputs = true;
            if (nested?.OperationId == "atom.a02.value" && (WithinJoinTemplate(call, matcher) || WithinFilterBindings(call, matcher)))
                valueInputs = true;
            if (nested?.OperationId == "atom.a05.in.fields" ||
                nested is { OperationId: "array.construct", ParameterRoles: [_, { Role: ArgumentRole.SqlChildList }] })
                valueInputs = true;
            if (binding.ResultRuleId == "cte.closed-select" && nested?.SemanticRecipeId == "Korda.Orm.Sql.Cte")
                valueInputs = true;
            if (rule == "window.closed" && nested?.ReplayRecipeId is "Korda.Orm.WindowBound.Preceding" or "Korda.Orm.WindowBound.Following" &&
                call.Arguments is [{ Parameter.Type: INamedTypeSymbol { Name: "Field" } }]) valueInputs = true;
            if (nested?.OperationId?.StartsWith("model.e10.", StringComparison.Ordinal) == true) structuralField = true;
            if (rule == "window.captured")
            {
                retainsWindowTable ??= source.Descendants().OfType<ILocalReferenceOperation>().Any(local =>
                    local.Type?.ToDisplayString() == typeof(Table).FullName);
                if (retainsWindowTable.Value) (values ??= ImmutableArray.CreateBuilder<IInvocationOperation>()).Add(call);
                else capturedWindow = true;
            }
            if (!StructuralSqlOperand.IsLiteralReplacement(call, nested, matcher) && rule is "relation.record-column" or "relation.record-values" or "relation.array-values" or "reference.records" or "subquery.record-comparison" or "aggregate.captured-separator" or "subquery.captured-comparison" or "relation.captured-series" or "relation.captured-sample" or "relation.captured-seed" or "comparison.fixed-records" or "conditional.captured" or "text.captured" or "comparison.fixed-values" or "comparison.fixed-tokens" or "comparison.staged-upper" or "aggregate.captured-percentile" or "document.table-input" or "comparison.captured" or "comparison.captured-array" or "temporal.captured" or "array.captured-value" or "advanced.array-position" or "array.captured" or "atom.erased-value" or "atom.frozen-value" or "atom.converted-value" or "atom.replaced-value" or "atom.replaced-converted" or "document.captured-access" or "document.captured-change" or "document.captured-query" or "document.captured-constructor" or "xml.captured-text" or "xml.captured-value" or "sequence.captured-size") (values ??= ImmutableArray.CreateBuilder<IInvocationOperation>()).Add(call);
            if (nested?.ReplayRecipeId == "Korda.Orm.Sql.Sequence" && call.Parent is IPropertyReferenceOperation { Property.GetMethod: { } getter } &&
                matcher.Match(getter).Binding?.ResultRuleId == "sequence.closed") structuralField = true;
            if (rule is "document.lexical" or "enum.closed-index" && !IsScalarInput(call, matcher)) structuralField = true;
            if (rule is "declared.closed-fragment" or "relation.record-column" or "relation.record-values" or "relation.array-field" or "relation.array-values" or "relation.named-columns" or "atom.converted-literal" or "atom.erased-literal" or "atom.erased-value" or "atom.frozen-value" or "atom.converted-value" or "atom.replaced-value" or "atom.replaced-converted" or "mutation.returning-model" or "mutation.delta-table" or "conditional.closed-model" or "query.grouping" or "cte.recursive-body" or "cte.mutation-body" or "cte.row-body" or "cte.query-model" or "subquery.record-comparison" or "aggregate.deferred-mode" or "aggregate.filter" or "query.operand-witness" or "relation.function-output" or "aggregate.captured-separator" or "aggregate.separator-parameter" or "subquery.captured-comparison" or "subquery.field-metadata" or "subquery.scalar-field" or "subquery.closed-comparison" or "operator.closed" or "model.collection" or "numeric.closed-model" or "text.closed-model" or "literal.closed-binary" or "relation.sample-operand" or "relation.captured-series" or "relation.captured-sample" or "relation.captured-seed" or "relation.physical-locator" or "routine.closed" or "routine.arguments" or "document.table" or "temporal.captured" or "temporal.closed-unit" or "temporal.closed-model" or "temporal.closed-clock" or "array.closed" or "array.closed-lambda" or "advanced.closed-json" or "advanced.array-membership" or "advanced.array-position" or "document.closed-constructor" or "document.closed-access" or "document.closed-change" or "document.closed-query" or "comparison.closed" or "xml.closed" or "aggregate.percentile" or "aggregate.percentile-parameter" or "aggregate.captured-percentile" or "aggregate.closed-order" or "aggregate.row-count" or "aggregate.table-count" or "aggregate.closed-model" or "aggregate.stored-value" or "aggregate.boolean-value" or "aggregate.text-value" or "composite.closed" or "composite.closed-path" or "sequence.closed" or "sequence.captured-size" or "sequence.closed-options") structuralField = true;
        }
        capturedCalls = values?.ToImmutable() ?? [];
        if (values is null ? valueInputs : values.All(call => matcher.Match(call.TargetMethod).Binding?.ResultRuleId == "document.nullable-value"))
        {
            // The single-input document recipe consumes the document's own Sql.Value.
            // A computed ON EMPTY or ON ERROR expression can have more value calls in the same region.
            var rawValues = source.Descendants().OfType<IInvocationOperation>().Where(call =>
                RoutineValueInputs.IsInput(call, matcher)).ToImmutableArray();
            if (values is null || rawValues.Length > values.Count) capturedCalls = rawValues;
        }
        // A closed RETURNING descriptor can carry precision, scale or length. The structural reader
        // proves the exact descriptor and reuses it for both the shared renderer and replay.
        if (facetedDocumentResult && capturedCalls.IsEmpty) structuralField = true;
        if (capturedWindow) return false;
        if (binding.ResultRuleId == "projection.dynamic-record" && source.TargetMethod.Name == nameof(Sql.SelectDynamic))
            return true;
        if (joinInspection && binding.OperationId is "select.from" or "select.projection" or "select.where") return true;
        if (binding.ResultRuleId is "query.select-model" or "query.table-coercion" or "query.grouping" or "aggregate.deferred-mode" or "aggregate.filter" or "query.operand-witness" or "aggregate.captured-separator" or "aggregate.separator-parameter" or "document.table" or "window.closed" or "array.closed" or "array.closed-lambda" or "advanced.closed-json" or "advanced.array-membership" or "advanced.array-position" or "document.closed-constructor" or "document.closed-access" or "document.closed-change" or "document.closed-query" or "comparison.closed" or "xml.closed" or "aggregate.percentile" or "aggregate.percentile-parameter" or "aggregate.captured-percentile" or "aggregate.closed-order" or "aggregate.row-count" or "aggregate.table-count" or "aggregate.closed-model" or "aggregate.stored-value" or "aggregate.boolean-value" or "aggregate.text-value" or "composite.closed" or "composite.closed-path" or "sequence.closed" or "sequence.captured-size" or "sequence.closed-options" ||
            (operatorModel || retainedAggregate) && binding.OperationId == "select.from" || structuralField && binding.OperationId is "select.projection" or "select.where")
            return true;
        if (structuralField && binding.ResultRuleId == "metadata.cte-select") return true;
        if (binding.OperationId == "select.where" && source.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value is IInvocationOperation from &&
            matcher.Match(from.TargetMethod).Binding?.OperationId == "select.from" &&
            from.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 1) is { } table && Unwrap(table.Value) is ILocalReferenceOperation local &&
            local.Type?.ToDisplayString() == typeof(Table).FullName && Prove(source, matcher, out _) is not null)
            return true;
        if (binding.OperationId == "select.projection" && source.Arguments is [var projection] &&
            Unwrap(projection.Value) is IInvocationOperation window &&
            (matcher.Match(window.TargetMethod).Binding?.ResultRuleId == "window.closed" ||
             matcher.Match(window.TargetMethod).Binding?.OperationId == "atom.a02.literal" &&
             window.Descendants().OfType<IInvocationOperation>().Any(call => matcher.Match(call.TargetMethod).Binding?.ResultRuleId == "window.closed")))
            return true;
        if (binding.ResultRuleId == "cte.mutation-body" && StructuralSqlOperand.IsReturningCommand(source)) return true;
        if (binding.ResultRuleId is "declared.closed-fragment" or "metadata.star-projection" or "mutation.returning-model" or "cte.row-body" or "cte.query-model" or "relation.closed-join" or "query.closed-filter" or "query.closed-lock" or "relation.closed-source") return true;
        if ((binding.OperationId is "query.order" or "select.from" || binding.ReplayRecipeId == "Korda.Orm.QueryOperations.LimitLiteral") &&
            source.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value
            is IInvocationOperation before && matcher.Match(before.TargetMethod).Binding is { } prior && IsStructural(before, prior, matcher, out _))
            return true;
        return binding.OperationId == "select.from" && source.Arguments.Any(arg =>
            arg.Parameter?.Ordinal == 1 && Unwrap(arg.Value) switch
            {
                ILocalReferenceOperation local when StructuralSqlOperand.IsRetainedRelation(local, matcher) => true,
                ILocalReferenceOperation { Type: INamedTypeSymbol { Name: "DataChangeDeltaTable", ContainingAssembly.Name: "Korda.Orm.Language" } } => true,
                IInvocationOperation table when matcher.Match(table.TargetMethod).Binding?.ReplayRecipeId is "Korda.Orm.AggregateModel.GetCountTable" or "Korda.Orm.Sql.NamedTable" => true,
                IInvocationOperation relation => matcher.Match(relation.TargetMethod).Binding?.ResultRuleId is "declared.closed-fragment" or "relation.record-values" or "relation.named-columns" or "relation.array-field" or "relation.array-values" or "mutation.delta-table" or "relation.captured-series" or "relation.captured-sample" or "relation.captured-seed" or "relation.physical-locator" or "relation.closed-join" or "relation.closed-source" or "document.table",
                IPropertyReferenceOperation item when StructuralSqlOperand.IsRowsFromItem(item, matcher) => true,
                IPropertyReferenceOperation { Property.GetMethod: { } getter } => matcher.Match(getter).Binding?.ResultRuleId is "composite.record-origin" or "relation.closed-join" or "relation.closed-source" or "document.table",
                _ => false
            });
    }

    internal static bool WithinJoinTemplate(IInvocationOperation value, KnownMethodMatcher matcher)
    {
        for (var parent = value.Parent; parent is not null; parent = parent.Parent)
            if (parent is IArgumentOperation { Parameter.Type: IArrayTypeSymbol array, Parent: IInvocationOperation join } &&
                array.ElementType.ToDisplayString() == typeof(SqlTemplatePart).FullName &&
                matcher.Match(join.TargetMethod).Binding?.ResultRuleId == "relation.closed-join")
                return true;
        return false;
    }

    private static bool IsProvenInverseKeyLiteral(IOperation operation, KnownMethodMatcher matcher)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
            if (parent is IArgumentOperation { Parameter.Ordinal: 0, Parent: IInvocationOperation literal } argument &&
                matcher.Match(literal.TargetMethod).Binding?.OperationId == "atom.a02.literal")
                return NameInspectionLiteral.Read(argument.Value, matcher, out _) is not null;
        return false;
    }

    private static bool WithinFilterBindings(IInvocationOperation value, KnownMethodMatcher matcher)
    {
        for (var parent = value.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is not IArgumentOperation { Parameter: { } parameter, Parent: IInvocationOperation filter } ||
                filter.TargetMethod.ContainingType.Name != nameof(SelectFilters) ||
                matcher.Match(filter.TargetMethod).Binding is not { ResultRuleId: "query.closed-filter" }) continue;
            return parameter.Type.ToDisplayString() == typeof(IField).FullName ||
                parameter.Type is IArrayTypeSymbol array && array.ElementType.ToDisplayString() == typeof(IField).FullName;
        }
        return false;
    }

    private static bool InsideMetadataLiteral(IOperation operation, KnownMethodMatcher matcher)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
            if (parent is IInvocationOperation call && matcher.Match(call.TargetMethod).Binding?.OperationId == "atom.a02.literal")
                return true;
        return false;
    }

    private static bool IsScalarInput(IOperation operation, KnownMethodMatcher matcher)
    {
        for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
            if (parent is IArgumentOperation { Parameter.Ordinal: 0, Parent: IInvocationOperation call } &&
                matcher.Match(call.TargetMethod).Binding is { } value &&
                (value.OperationId == "atom.a02.value" && value.ParameterRoles.Any(role => role.ParameterOrdinal == 0 && role.Role == ArgumentRole.RuntimeValue) ||
                 value is { OperationId: "atom.a02.literal", ResultRuleId: "literal.xml-nullable" }))
                return true;
        return false;
    }

    private static IOperation Unwrap(IOperation value) =>
        value is IConversionOperation { OperatorMethod: null, Conversion.IsReference: true } cast ? cast.Operand : value;

    internal static StructuralQuery? Prove(IOperation source, KnownMethodMatcher matcher, out ScalarProblem? problem)
    {
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var ids = new RelationId.AllocationScope();
        var reader = new StructuralSqlOperand(matcher, recipes) { ReadProjectedColumns = StructuralSqlOperand.IsReturningCommand(source) };
        try
        {
            if (reader.Read(source, source.Type!) is IStatementPart statement &&
                statement is Query<object> or ReturningMutation<object> && reader.IncludesStructuralQuery)
            {
                if (statement is Query<object> query) QueryValidator.Validate(query.Node);
                problem = null;
                return new(source, statement, recipes.ToImmutable(), ids.Used, [.. reader.TableReads]) { ReceiverOperations = reader.ReceiverOperations.ToImmutable() };
            }
            problem = new(source, "ORMPC004", "The joined query requires closed relations and predicates.");
        }
        catch (StructuralSqlOperand.Unproved failure) { problem = failure.Problem; }
        catch (Exception error) when (error is ArgumentException or KordaOrmException)
        {
            problem = new(source, "ORMPC008", error.Message);
        }
        return null;
    }
}
