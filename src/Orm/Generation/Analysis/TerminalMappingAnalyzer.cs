using Korda.Orm.Generation.Compatibility;
using Korda.Orm.Generation.Diagnostics;
using Korda.Orm.Generation.Discovery;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Generation.Analysis;

using Compilation = global::Microsoft.CodeAnalysis.Compilation;

internal static class TerminalMappingAnalyzer
{
    internal static ResultDemand? Analyze(ITypeSymbol type, Compilation compilation, Location location)
    {
        if (type.TypeKind == TypeKind.Dynamic)
            return new(null, null, Diagnostic.Create(OrmGeneratorDiagnostics.RuntimeType, location,
                "Use DynamicRecord for dynamic columns or specify a statically known result DTO."));
        if (!PortableTypeIdentity.Closed(type)) return null;
        // Execution supplies ScalarCompiledMapping<T> for enums and nullable enums. The
        // provider still validates the named SQL type and selects its registered codec.
        if (type.TypeKind == TypeKind.Enum || type is INamedTypeSymbol nullable &&
            nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && nullable.TypeArguments[0].TypeKind == TypeKind.Enum) return null;
        if (type is INamedTypeSymbol row)
            return ResultUsageDiscovery.IsScalar(row) ? null : ResultUsageDiscovery.Demand(row, compilation, location, true);
        if (type is IArrayTypeSymbol { IsSZArray: true, ElementType.SpecialType: SpecialType.System_Byte })
            return null;
        return new(null, null, Diagnostic.Create(OrmGeneratorDiagnostics.Unmapped, location,
            "The requested result requires an explicit static mapping."));
    }
}
