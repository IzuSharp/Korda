using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal enum StructuralInputType { ArrayType, ElementType, Int32, Text, Binary, Json, Jsonb, Xml, DeclaredType, FieldType, QueryColumn, Temporal, QuantifiedArray, RoutineValue, RoutineComparison, RoutineColumnComparison, Numeric, ReceiverType, NullableText, Characters, Conditional, StagedUpper, ListElement }

internal sealed record StructuralInputSlot(int Ordinal, IArgumentOperation Argument, SqlTypeDescriptor Descriptor, StructuralInputType TypeSource, int? ElementIndex = null)
{
    internal IArgumentOperation? DocumentValue { get; init; }
    internal int? RecordColumn { get; init; }
    internal string? PairMember { get; init; }
    internal ITypeSymbol? ConvertedCarrier { get; init; }

    internal ITypeSymbol Carrier => ConvertedCarrier ?? TypeSource switch
    {
        // A present optional marker uses a non-null SQL text capture.
        StructuralInputType.Text => Argument.Parameter!.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated),
        _ when ElementIndex is null => Argument.Parameter!.Type,
        _ when Argument.Parameter!.Type is IArrayTypeSymbol array => array.ElementType,
        _ when Argument.Parameter!.Type is INamedTypeSymbol { TypeArguments: [var item] } => item,
        _ => throw new InvalidOperationException("A finite array input requires one element type.")
    };
}

internal sealed record RecordNavigationCell(ILocalReferenceOperation Record, int Column, string TypeMember);

internal sealed record SubqueryRecordLower(IInvocationOperation Call, MethodBinding Binding);

internal sealed record SamplingInputPair(IInvocationOperation Size, MethodBinding SizeMethod);

internal sealed record StructuralInputQuery(IInvocationOperation Root, IInvocationOperation Call, MethodBinding Method,
    ImmutableArray<IArgumentOperation> Arguments, ImmutableArray<StructuralInputSlot> Slots, IStatementPart Query, ImmutableArray<string> Recipes)
{
    internal ILocalReferenceOperation? RetainedValuesTable { get; init; }
    internal ImmutableArray<int> RetainedValueOrdinals { get; init; } = [];
    internal ImmutableArray<RecordNavigationCell> NavigationCells { get; init; }
    internal string? DtoResultType { get; init; }
    internal PostgresDeclarationRecipe? ProjectedDeclaration { get; init; }
    internal DtoProjection? NestedMapping { get; init; }
    internal ImmutableArray<IInvocationOperation> RoutineValues { get; init; } = [];
    internal ListParameterShape? MembershipList { get; init; }
    internal SamplingInputPair? SamplingPair { get; init; }
    internal SubqueryRecordLower? RecordLower { get; init; }
    internal string? ClosedComparisonType { get; init; }
    internal int RelationCount { get; init; }
    internal int RelationsBeforeRoutineValue { get; init; }
    internal ImmutableArray<ILocalReferenceOperation> SurroundingTables { get; init; } = [];
    internal ImmutableDictionary<TextSpan, string> ReceiverOperations { get; init; } = ImmutableDictionary<TextSpan, string>.Empty;
    internal static bool IsRaw(ArgumentRole role) => role is ArgumentRole.RuntimeValue or ArgumentRole.RuntimeValueList;

    internal static IArgumentOperation? ValueDeclaration(IInvocationOperation call, MethodBinding method) =>
        call.TargetMethod.OriginalDefinition.Parameters.Any(p => p.Type is ITypeParameterSymbol &&
            method.ParameterRoles[p.Ordinal].Role == ArgumentRole.RuntimeValue)
            ? call.Arguments.Single(a => method.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.SqlTypeReference)
            : null;

    internal IArgumentOperation? Declaration => Method.ResultRuleId switch
    {
        "subquery.captured-comparison" when Call.TargetMethod.IsExtensionMethod => Arguments.Single(a => a.Parameter!.Ordinal == 0),
        "relation.array-values" or "array.captured" or "comparison.captured" or "comparison.captured-array" => Arguments.Single(a => a.Parameter!.Ordinal == 0),
        "document.table-input" or "document.captured-change" or "document.captured-constructor" => ValueDeclaration(Call, Method),
        _ => null
    };
}
