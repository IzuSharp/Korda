using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal enum StructuralInputType { ArrayType, ElementType, Int32, Text, Json, Jsonb, Xml, DeclaredType, FieldType, Temporal }

internal sealed record StructuralInputSlot(int Ordinal, IArgumentOperation Argument, SqlTypeDescriptor Descriptor, StructuralInputType TypeSource, int? ElementIndex = null)
{
    // An omitted optional marker has no slot. A present marker uses ordinary
    // SqlTypes.Text, whose capture and replay field both carry non-null string.
    internal ITypeSymbol? ConvertedCarrier { get; init; }
    internal ITypeSymbol Carrier => ConvertedCarrier ?? (TypeSource == StructuralInputType.Text ? Argument.Parameter!.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated) :
        ElementIndex is null ? Argument.Parameter!.Type : Argument.Parameter!.Type switch
    {
        IArrayTypeSymbol array => array.ElementType,
        INamedTypeSymbol { TypeArguments: [var item] } => item,
        _ => throw new InvalidOperationException("A finite array input requires one element type.")
    });
}

internal sealed record StructuralInputQuery(IInvocationOperation Root, IInvocationOperation Call, MethodBinding Method,
    ImmutableArray<IArgumentOperation> Arguments, ImmutableArray<StructuralInputSlot> Slots, Query<object> Query, ImmutableArray<string> Recipes)
{
    internal int RelationCount { get; init; }
    internal ImmutableDictionary<TextSpan, string> ReceiverOperations { get; init; } = ImmutableDictionary<TextSpan, string>.Empty;
    internal static bool IsRaw(ArgumentRole role) => role is ArgumentRole.RuntimeValue or ArgumentRole.RuntimeValueList;

    internal static IArgumentOperation? ValueDeclaration(IInvocationOperation call, MethodBinding method) =>
        call.TargetMethod.OriginalDefinition.Parameters.Any(p => p.Type is ITypeParameterSymbol &&
            method.ParameterRoles[p.Ordinal].Role == ArgumentRole.RuntimeValue)
            ? call.Arguments.Single(a => method.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.SqlTypeReference)
            : null;

    internal IArgumentOperation? Declaration => Method.ResultRuleId switch
    {
        "array.captured" or "comparison.captured" => Arguments.Single(a => a.Parameter!.Ordinal == 0),
        "document.table-input" or "document.captured-change" or "document.captured-constructor" => ValueDeclaration(Call, Method),
        _ => null
    };
}
