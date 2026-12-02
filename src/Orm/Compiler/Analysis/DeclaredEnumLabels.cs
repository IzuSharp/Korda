using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    // Source-defined enum types are symbols in the caller's compilation. A private ordinal
    // links the ordinary lookup result to the exact underlying CLR constant without loading that assembly.
    private enum LabelOrdinal { }
    private sealed record EnumConstant(ITypeSymbol Type, object Value);
    private sealed record DeclaredLabels(SqlEnumLabels<LabelOrdinal> Labels, ImmutableArray<EnumConstant> Values);
    private sealed record DeclaredLabel(SqlEnumLabel<LabelOrdinal> Label, EnumConstant Constant);

    private static object EnumLabelMember(IOperation input, MethodBinding binding, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings)
    {
        object? result;
        if (input is IInvocationOperation { TargetMethod.Name: nameof(Sql.EnumLabels), TargetMethod.TypeArguments: [var carrier] } create)
        {
            var args = create.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
            var name = IsNull(args[0]) ? null : Name(args[0], matcher, bindings) ?? throw new UnprovenOperand();
            var schema = IsNull(args[1]) ? null : Declaration(args[1], matcher, bindings) as SqlSchema ?? throw new UnprovenOperand();
            if (carrier.TypeKind != TypeKind.Enum || args[2].Type is not IArrayTypeSymbol { ElementType: { } element }) throw new UnprovenOperand();
            var values = ImmutableArray.CreateBuilder<EnumConstant>();
            var entries = new List<(LabelOrdinal Value, string Literal)>();
            foreach (var source in Elements(args[2], element.ToDisplayString()))
            {
                var item = source is IConversionOperation { IsImplicit: true, OperatorMethod: null } convert ? convert.Operand : source;
                if (item is not ITupleOperation { Elements: [var value, var literal] } ||
                    !SymbolEqualityComparer.Default.Equals(carrier, value.Type) ||
                    value.ConstantValue is not { HasValue: true, Value: not null } constant)
                    throw new UnprovenOperand();
                entries.Add(((LabelOrdinal)values.Count, IsNull(literal) ? null! : Text(literal)));
                values.Add(new(carrier, constant.Value));
            }
            result = new DeclaredLabels(Sql.EnumLabels(name, schema, [.. entries]), values.ToImmutable());
        }
        else if (input is IInvocationOperation { TargetMethod.Name: nameof(SqlEnumLabels<LabelOrdinal>.LookupLiteral),
            Instance: { } lookup, Arguments: [var key] } && Declaration(lookup, matcher, bindings) is DeclaredLabels map)
        {
            var label = map.Labels.LookupLiteral(IsNull(key.Value) ? null : Text(key.Value));
            result = label is null ? null : new DeclaredLabel(label, map.Values[(int)label.Value]);
        }
        else
        {
            var receiver = (input as IInvocationOperation)?.Instance ?? (input as IPropertyReferenceOperation)?.Instance;
            if (receiver is null || Declaration(receiver, matcher, bindings) is not DeclaredLabel label) throw new UnprovenOperand();
            var method = (input as IInvocationOperation)?.TargetMethod ?? (input as IPropertyReferenceOperation)?.Property.GetMethod;
            result = method?.Name switch
            {
                "get_Value" => label.Constant,
                "get_Literal" => label.Label.Literal,
                nameof(SqlEnumLabel<LabelOrdinal>.GetName) => label.Label.GetName(),
                nameof(SqlEnumLabel<LabelOrdinal>.GetSchema) => label.Label.GetSchema(),
                nameof(SqlEnumLabel<LabelOrdinal>.GetCatalog) => label.Label.GetCatalog(),
                _ => throw new UnprovenOperand()
            };
        }
        bindings.Add(binding);
        return result ?? MissingMetadataMember.Value;

        static bool IsNull(IOperation value) => value.ConstantValue is { HasValue: true, Value: null };
    }

    private static bool? EnumLabelComparison(IBinaryOperation compare, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (compare.OperatorMethod is not null || compare.OperatorKind is not (BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals) ||
            compare.LeftOperand.Type?.TypeKind != TypeKind.Enum ||
            !SymbolEqualityComparer.Default.Equals(compare.LeftOperand.Type, compare.RightOperand.Type)) return null;
        var left = Constant(compare.LeftOperand);
        var right = Constant(compare.RightOperand);
        if (left is null || right is null || !SymbolEqualityComparer.Default.Equals(left.Type, right.Type)) return null;
        return Equals(left.Value, right.Value) == (compare.OperatorKind == BinaryOperatorKind.Equals);

        EnumConstant? Constant(IOperation value) => value.ConstantValue is { HasValue: true, Value: not null } known
            ? new(value.Type!, known.Value) : Declaration(value, matcher, bindings) as EnumConstant;
    }
}
