using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal enum StructuralInputType { ArrayType, ElementType, Int32, Text, Json, Jsonb, DeclaredType }

internal sealed record StructuralInputSlot(int Ordinal, IArgumentOperation Argument, SqlTypeDescriptor Descriptor, StructuralInputType TypeSource, int? ElementIndex = null)
{
    // An omitted optional marker has no slot. A present marker uses ordinary
    // SqlTypes.Text, whose capture and replay field both carry non-null string.
    internal ITypeSymbol Carrier => TypeSource == StructuralInputType.Text ? Argument.Parameter!.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated) :
        ElementIndex is null ? Argument.Parameter!.Type : Argument.Parameter!.Type switch
    {
        IArrayTypeSymbol array => array.ElementType,
        INamedTypeSymbol { TypeArguments: [var item] } => item,
        _ => throw new InvalidOperationException("A finite array input requires one element type.")
    };
}

internal sealed record StructuralInputQuery(IInvocationOperation Root, IInvocationOperation Call, MethodBinding Method,
    ImmutableArray<IArgumentOperation> Arguments, ImmutableArray<StructuralInputSlot> Slots, Query<object> Query, ImmutableArray<string> Recipes)
{
    internal ImmutableDictionary<TextSpan, string> ReceiverOperations { get; init; } = ImmutableDictionary<TextSpan, string>.Empty;
    internal static bool IsRaw(ArgumentRole role) => role is ArgumentRole.RuntimeValue or ArgumentRole.RuntimeValueList;

    internal IArgumentOperation? Declaration => Method.ResultRuleId switch
    {
        "array.captured" => Arguments.Single(a => a.Parameter!.Ordinal == 0),
        "document.captured-change" => Arguments.SingleOrDefault(a => Method.ParameterRoles[a.Parameter!.Ordinal].Role == ArgumentRole.SqlTypeReference),
        _ => null
    };
}
