using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record ConditionalProjection(IConditionalOperation Source, ScalarExpressionPlan WhenTrue,
    ScalarExpressionPlan WhenFalse, int SelectorStep);

internal sealed record CollectorSelector(IInvocationOperation Value, MethodBinding Binding, ScalarValueType Carrier,
    SqlTypeDescriptor Descriptor);
internal sealed record FiniteRowCollector(int Count, ImmutableArray<CollectorSelector> Selectors);

internal sealed record RawOperandCapture(int ParameterOrdinal, int CaptureOrdinal);

internal sealed record DeclaredPredicate(SqlProfile Profile, string Text)
{
    internal string Factory => Profile.Family switch
    {
        DatabaseFamily.PostgreSql => "global::Korda.Orm.PostgreSqlProfile.Create()",
        DatabaseFamily.Sqlite => "global::Korda.Orm.SqliteProfile.Create(" + Profile.Settings["max_parameters"] + ")",
        DatabaseFamily.MySql => "global::Korda.Orm.MySqlProfile.Create(" + Profile.Settings["lower_case_table_names"] + ")",
        DatabaseFamily.MariaDb => "global::Korda.Orm.MariaDbProfile.Create(" + Profile.Settings["lower_case_table_names"] + ")",
        _ => throw new InvalidOperationException("Unknown declared fragment profile.")
    };
}

internal sealed record ScalarConversion(ScalarValueType Source, string TargetMember, string? RawMember = null, bool FieldWitness = false)
{
    internal static bool IsOperation(string? id) => id is "atom.a03.cast" or "atom.a03.coerce" or "atom.a03.tryCast" or
        "model.a03.field.nullable" or "model.a03.field.nullablereference";
}

internal sealed record ScalarCaseStage(SqlTypeDescriptor? Value, SqlTypeDescriptor? Result, string? DeclaredMember)
{
    internal static bool Matches(string? id) => id is "atom.a07.case.deferred" or "atom.a07.case.operand" or
        "atom.a07.choose.deferred" or "atom.a07.choose.operand" or "atom.a07.decode.deferred" or "atom.a07.value.start" or
        "atom.a07.when" or "atom.a07.when.first" or "atom.a07.when.searched" or "atom.a07.when.simple" or "atom.a07.when.start" or
        "atom.a07.else.searched" or "atom.a07.else.simple" or "atom.a07.end.searched" or "atom.a07.end.simple";
}

internal static class ConditionalFieldRecipe
{
    internal static bool Raw(MethodBinding binding) => binding.ResultRuleId is "scalar.conditional-values" or "scalar.required-value";

    internal static bool Matches(MethodBinding binding) => Raw(binding) || binding.ResultRuleId is "scalar.field-list" or "scalar.required-fallback" or "scalar.decode-fields" or "scalar.decode-tail" or "scalar.choose-fields";

    internal static INamedTypeSymbol? ArrayElement(MethodBinding binding, ITypeSymbol type) =>
        binding.ResultRuleId is "scalar.field-list" or "scalar.choose-fields" && type is IArrayTypeSymbol { Rank: 1, ElementType: INamedTypeSymbol { Name: "Field", Arity: 1 } field }
            ? field : null;
}

internal sealed record ScalarConditional(string ResultMember, string RawMember)
{
    internal static bool Matches(string? id) => id is "atom.a07.if" or "atom.a07.iif" or "atom.a07.nvl2" or
        "atom.a07.nvl" or "atom.a07.ifNull" or "atom.a07.isNull" or "atom.a07.nullIf";
    internal static bool HasTest(string? id) => id is "atom.a07.if" or "atom.a07.iif" or "atom.a07.nvl2";
}

internal sealed record ScalarPattern(char? Escape, string? RawTypeMember)
{
    internal static bool Matches(MethodBinding binding) => binding.OperationId == "atom.a06.escape.field" ||
        binding.OperationId?.StartsWith("model.a06.patternmodel.", StringComparison.Ordinal) == true ||
        binding.OperationId?.StartsWith("atom.a06.", StringComparison.Ordinal) == true &&
        binding.ReplayRecipeId is { } recipe && (recipe.StartsWith("Korda.Orm.PatternPredicates.", StringComparison.Ordinal) ||
            recipe.StartsWith("Korda.Orm.TextFields.", StringComparison.Ordinal));
}

internal sealed record ScalarFieldModel(ScalarValueType Receiver)
{
    internal static bool Matches(MethodBinding binding) =>
        binding.OperationId?.StartsWith("model.a07.casemodel.", StringComparison.Ordinal) == true ||
        binding.OperationId?.StartsWith("model.a07.nullfunctionmodel.", StringComparison.Ordinal) == true;
}

internal sealed record ScalarCastModel(ScalarValueType Receiver, string TargetMember, ScalarValueType? Replacement = null);

internal sealed record RecordPredicateField(ScalarValueType Type, string? ConversionId);
internal sealed record RecordPredicate(ImmutableArray<RecordPredicateField> Fields);

internal sealed record RetainedRecordSource(ILocalReferenceOperation Handle, ImmutableArray<IField> Columns)
{
    internal ImmutableArray<int> KeyPositions { get; init; }
}

internal sealed record RetainedTableBag(ILocalReferenceOperation Source, Query<DynamicRecord> Query, string? Alias, ImmutableArray<MethodBinding> AliasBindings);

internal sealed record MultisetAlias(string Segment, ImmutableArray<MethodBinding> Bindings);

internal sealed record ConditionMap(ScalarValueType ValueType, ImmutableArray<IOperation> Entries);

// Operands follow parameter order. The evaluation groups retain source order independently.
internal sealed record ScalarExpressionPlan(MethodBinding Binding, IInvocationOperation Invocation,
    object? ConstantValue, int? CaptureOrdinal, ImmutableArray<ScalarExpressionPlan> Operands, ImmutableArray<RawOperandCapture> RawOperands)
{
    internal bool ExplicitNullableReference { get; init; }
    internal AtomTypeWitness? AtomWitness { get; init; }
    internal (string Name, SqlTypeDescriptor Type)? NamedParameter { get; init; }
    internal Korda.Orm.Compiler.Analysis.ParameterInspectionLiteral? ParameterInspection { get; init; }
    internal SqlDatePart? DatePart { get; init; }
    internal SqlTypeDescriptor? ConditionalResult { get; init; }

    internal ImmutableArray<MethodBinding> ConstantBindings { get; init; } = [];
    internal IEnumerable<string> SelectedMetadataOperations()
    {
        if (!Binding.ReceiverOperations.IsEmpty && Binding.OperationId is { } selected) yield return selected;
        if (ConstantValue is DocumentOption { ReceiverOperation: { } documentOperation }) yield return documentOperation;
        foreach (var proof in ConstantBindings)
            if (!proof.ReceiverOperations.IsEmpty && proof.OperationId is { } id) yield return id;
        foreach (var operand in Operands)
            foreach (var id in operand.SelectedMetadataOperations()) yield return id;
    }
    internal PostgresDeclarationRecipe? Declaration { get; init; }
    internal PostgresDeclarationRecipe? RangePredicate { get; init; }
    internal PostgresDeclarationRecipe? ProjectionDeclaration => IsQuery && !Operands.IsEmpty ? Operands[0].ProjectionDeclaration : Declaration;
    internal FiniteRowCollector? Collector { get; init; }
    internal MethodBinding? ReceiverProperty { get; init; }
    internal MethodBinding? TableRecordRow { get; init; }
    internal MethodBinding? RecordRowProperty { get; init; }
    internal ImmutableArray<string?> RecordConversions { get; init; }

    internal static bool IsQueryLayer(string? operation) => operation is "query.order" or "query.seek" or "query.limit" or "query.offset" or "query.fetch-percent" or "query.fetch-ties" or
        "set.union" or "set.unionall" or "set.except" or "set.exceptall" or "set.intersect" or "set.intersectall";

    internal bool IsQuery => ConstantValue is Korda.Orm.Compiler.Analysis.ScopedTableRowQuery || IsQueryLayer(Binding.OperationId) || Binding.OperationId is "select.projection" or "select.distinct-projection" or "select.where" or "model.n01.multisetsource.read-query";

    internal void RequireDeclarations(SqlProfile profile)
    {
        Declaration?.RequireProfile(profile);
        if (RangePredicate is not null)
        {
            var row = profile.Rules?.DescribeCapabilities(profile).Require(Binding.OperationId!, Binding.AvailabilityId!);
            if (row?.State is not (SqlCapabilityState.Native or SqlCapabilityState.Emulated))
                throw new KordaOrmException("KORM-DIALECT-001", Binding.OperationId!, "The profile cannot use PostgreSQL range membership.") { Profile = profile };
        }
        foreach (var operand in Operands) operand.RequireDeclarations(profile);
    }

    internal IEnumerable<string> ReplayRecipes()
    {
        foreach (var operand in Operands)
            foreach (var recipe in operand.ReplayRecipes())
                yield return recipe;
        if (AtomWitness is { } witness)
            foreach (var binding in witness.Bindings) yield return binding.ReplayRecipeId!;
        if (ParameterInspection is { } inspection)
            foreach (var binding in inspection.Bindings) yield return binding.ReplayRecipeId!;
        foreach (var constant in ConstantBindings) yield return constant.ReplayRecipeId!;
        if (ConstantValue is RetainedTableBag bag)
            foreach (var method in bag.AliasBindings) yield return method.ReplayRecipeId!;
        if (ConstantValue is MultisetAlias alias)
            foreach (var method in alias.Bindings) yield return method.ReplayRecipeId!;
        if (Collector is { } collector)
            foreach (var selector in collector.Selectors) yield return selector.Binding.ReplayRecipeId!;
        if (ReceiverProperty is { } property) yield return property.ReplayRecipeId!;
        yield return Binding.ReplayRecipeId!;
        if (TableRecordRow is { } tableRow) yield return tableRow.ReplayRecipeId!;
        if (RecordRowProperty is { } recordProperty) yield return recordProperty.ReplayRecipeId!;
    }
}
