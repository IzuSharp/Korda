using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private readonly record struct DeclaredEnumConstant(object Bits);

    private bool TryReadEnumIndex(IOperation input, out object? result)
    {
        result = null;
        if (input is IConversionOperation { OperatorMethod: null, Operand: { Type: INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType } operand } cast &&
            cast.Type?.SpecialType == enumType.EnumUnderlyingType!.SpecialType &&
            operand is IPropertyReferenceOperation { Instance: IInvocationOperation origin } && IsEnumLookup(origin))
        {
            if (Read(operand, enumType) is not DeclaredEnumConstant value) throw UnknownLabels(input);
            result = value.Bits;
            return true;
        }
        if (input is IPropertyReferenceOperation { Instance: IInvocationOperation lookup, Property: var property } &&
            property.ContainingType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && IsEnumLookup(lookup))
        {
            var selected = Read(lookup, lookup.Type!);
            result = property.Name switch
            {
                "HasValue" => selected is not null,
                "Value" => selected ?? throw new Unproved(input, "ORMPC008", "The enum index is outside its declared labels."),
                _ => throw UnknownLabels(input)
            };
            return true;
        }
        if (input is not IInvocationOperation call || !IsEnumLookup(call)) return false;
        var symbol = call.TargetMethod;
        var args = call.Arguments.OrderBy(argument => argument.Parameter!.Ordinal).ToArray();
        if (symbol.TypeArguments is not [INamedTypeSymbol { TypeKind: TypeKind.Enum } type] || args.Length != 2 ||
            args[1].Value.ConstantValue is not { HasValue: true, Value: int index }) throw UnknownLabels(call);
        IOperation labels = args[0].Value;
        if (labels is IConversionOperation { OperatorMethod: null } conversion) labels = conversion.Operand;
        var members = labels switch
        {
            IArrayCreationOperation { Initializer: { } initializer } => initializer.ElementValues,
            ICollectionExpressionOperation literal => literal.Elements,
            _ => throw UnknownLabels(labels)
        };
        var values = new DeclaredEnumConstant[members.Length];
        for (int i = 0; i < members.Length; i++)
        {
            if (!SymbolEqualityComparer.Default.Equals(members[i].Type, type) ||
                members[i].ConstantValue is not { HasValue: true, Value: { } bits }) throw UnknownLabels(members[i]);
            values[i] = new(bits);
        }
        result = Sql.DeclaredEnumAt(values, index);
        IncludesStructuralQuery = true;
        recipes.Add("Korda.Orm.Sql.EnumType");
        return true;
    }

    private bool IsEnumLookup(IInvocationOperation call) =>
        matcher.Match(call.TargetMethod).Binding is { ResultRuleId: "enum.closed-index", OperationId: "enum.index" };

    private static Unproved UnknownLabels(IOperation at) =>
        new(at, "ORMPC004", "Enum lookup requires an explicit finite list of exact enum constants and a known index.");
}
