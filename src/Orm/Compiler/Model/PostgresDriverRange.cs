using Korda.Orm.Compiler.Metadata;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Model;

internal sealed record PostgresDriverRange(string Wire, string ElementMember, SqlTypeDescriptor Element)
{
    internal static readonly PostgresDriverRange[] All =
    [
        new("daterange", nameof(SqlTypes.Date), SqlTypes.Date.Descriptor),
        new("numrange", nameof(SqlTypes.Decimal), SqlTypes.Decimal.Descriptor),
        new("tsrange", nameof(SqlTypes.Timestamp), SqlTypes.Timestamp.Descriptor),
        new("tstzrange", nameof(SqlTypes.TimestampTz), SqlTypes.TimestampTz.Descriptor)
    ];

    internal ReceiverOperation Route => new(Wire, "pg-type.range", "pg_catalog." + Wire);

    internal static string? Keyword(SqlTypeDescriptor descriptor)
    {
        if (!descriptor.Id.Value.StartsWith("pg.range|", StringComparison.Ordinal)) return null;
        foreach (var range in All)
        {
            if (descriptor.Facets.ElementType != range.Element.Id || descriptor.Id !=
                SqlSemanticBuilder.QualifiedTypeId("pg.range", Sql.Name("pg_catalog", range.Wire))) continue;
            string element = ScalarValueType.Of(range.Element).Keyword;
            return $"global::NpgsqlTypes.NpgsqlRange<{element}>" + (descriptor.Nullability == SqlNullability.Nullable ? "?" : "");
        }
        return null;
    }

    internal static bool IsDriverCarrier(ITypeSymbol type) =>
        type is INamedTypeSymbol { MetadataName: "NpgsqlRange`1", TypeKind: TypeKind.Struct } &&
        type.ContainingNamespace.ToDisplayString() == "NpgsqlTypes" && type.ContainingAssembly.Name == "Npgsql";

    internal PostgresDeclarationRecipe? Bind(SqlName name, SqlNullability nullable, ITypeSymbol carrier,
        ITypeSymbol element, Microsoft.CodeAnalysis.Compilation compilation)
    {
        bool lifted = carrier is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        var bare = lifted ? ((INamedTypeSymbol)carrier).TypeArguments[0] : carrier;
        if (lifted != (nullable == SqlNullability.Nullable) || !IsDriverCarrier(bare) ||
            bare is not INamedTypeSymbol { TypeArguments: [var bound] } || !SymbolEqualityComparer.Default.Equals(bound, element) ||
            ClrIdentityBuilder.FromSymbol(element, compilation) != Element.ClrIdentity ||
            !SymbolEqualityComparer.Default.Equals(bare.OriginalDefinition, compilation.GetTypeByMetadataName("NpgsqlTypes.NpgsqlRange`1"))) return null;
        var descriptor = SqlTypeDescriptor.FromMetadata(SqlSemanticBuilder.QualifiedTypeId("pg.range", name),
            ClrIdentityBuilder.FromSymbol(carrier, compilation), nullable, new(ElementType: Element.Id));
        var value = new ScalarValueType(SpecialType.None, carrier.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), Wire, descriptor);
        return new(Wire, Route.OperationId, Route.AvailabilityId, "pg." + Wire, value) { DriverRange = this, UsesPortableCarrier = true };
    }
}
