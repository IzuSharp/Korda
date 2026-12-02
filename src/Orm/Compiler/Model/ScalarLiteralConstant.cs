using System.Globalization;
using System.Numerics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal static class ScalarLiteralConstant
{
    internal static Optional<object?> Read(IOperation input, int maxBytes, out bool exceedsLimit)
    {
        exceedsLimit = false;
        while (input is IConversionOperation { OperatorMethod: null, Conversion.IsIdentity: true } identity)
            input = identity.Operand;
        if (input.ConstantValue.HasValue) return input.ConstantValue;
        if (input is IConversionOperation { OperatorMethod: null, Type: INamedTypeSymbol target } conversion &&
            target.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
            (conversion.Operand.ConstantValue is { HasValue: true, Value: null } ||
             SymbolEqualityComparer.Default.Equals(conversion.Operand.Type, target.TypeArguments[0])))
            return Read(conversion.Operand, maxBytes, out exceedsLimit);

        if (input is IArrayCreationOperation
            {
                Type: IArrayTypeSymbol { IsSZArray: true, ElementType.SpecialType: SpecialType.System_Byte },
                DimensionSizes: [{ ConstantValue: { HasValue: true, Value: int length } }]
            } array)
        {
            if (length < 0) return default;
            if (length > maxBytes)
            {
                exceedsLimit = true;
                return default;
            }
            if (array.Initializer is null) return new Optional<object?>(new byte[length]);
            var elements = array.Initializer.ElementValues;
            if (elements.Length != length) return default;
            var bytes = new byte[length];
            for (int i = 0; i < bytes.Length; i++)
            {
                if (elements[i].ConstantValue is not { HasValue: true, Value: byte element }) return default;
                bytes[i] = element;
            }
            return new Optional<object?>(bytes);
        }

        if (!PlatformType(input.Type, "System.Numerics.BigInteger")) return TemporalLiteralConstant.Read(input, maxBytes, out exceedsLimit);
        if (input is IObjectCreationOperation { Constructor.Parameters: [var parameter], Arguments: [var arg] } &&
            arg.Value.ConstantValue is { HasValue: true, Value: { } constant })
            return (parameter.Type.SpecialType, constant) switch
            {
                (SpecialType.System_Int32, int i) => new Optional<object?>(new BigInteger(i)),
                (SpecialType.System_UInt32, uint i) => new Optional<object?>(new BigInteger(i)),
                (SpecialType.System_Int64, long i) => new Optional<object?>(new BigInteger(i)),
                (SpecialType.System_UInt64, ulong i) => new Optional<object?>(new BigInteger(i)),
                _ => default
            };

        if (input is not IInvocationOperation { TargetMethod: { IsStatic: true, Name: "Parse", Parameters: [var text, var style, var provider] } method } call ||
            !SymbolEqualityComparer.Default.Equals(method.ContainingType, input.Type) ||
            text.Type.SpecialType != SpecialType.System_String || !PlatformType(style.Type, "System.Globalization.NumberStyles") ||
            !PlatformType(provider.Type, "System.IFormatProvider")) return default;
        var digits = call.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value.ConstantValue;
        var flags = call.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value.ConstantValue;
        var culture = call.Arguments.Single(a => a.Parameter!.Ordinal == 2).Value;
        if (culture is IConversionOperation { IsImplicit: true, OperatorMethod: null, Conversion.IsReference: true } cast)
            culture = cast.Operand;
        if (digits.Value is not string amount || flags.Value is not (int)NumberStyles.AllowLeadingSign ||
            culture is not IPropertyReferenceOperation { Instance: null, Property: { IsStatic: true, Name: "InvariantCulture" } property } ||
            !PlatformType(property.ContainingType, "System.Globalization.CultureInfo")) return default;
        if (amount.Length > maxBytes)
        {
            exceedsLimit = true;
            return default;
        }
        int start = amount.StartsWith('+') || amount.StartsWith('-') ? 1 : 0;
        if (start == amount.Length || amount.AsSpan(start).IndexOfAnyExceptInRange('0', '9') >= 0) return default;
        return new Optional<object?>(BigInteger.Parse(amount, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
    }

    internal static bool PlatformType(ITypeSymbol? type, string name)
    {
        if (type is not INamedTypeSymbol { Arity: 0, ContainingType: null } named ||
            named.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) != "global::" + name) return false;
        var assembly = named.ContainingAssembly.Identity;
        return PlatformAssemblyIdentityCatalog.Contains(assembly.Name, assembly.Version.ToString(4), assembly.CultureName ?? "",
            Convert.ToHexStringLower(assembly.PublicKeyToken.AsSpan()), name);
    }
}
