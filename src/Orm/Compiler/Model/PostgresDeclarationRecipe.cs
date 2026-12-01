using Korda.Orm.Compiler.Metadata;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

// The SQL identity is independent of the snapshot callback evaluated by the original receiver.
internal sealed record PostgresDeclarationRecipe(string Member, string OperationId, string AvailabilityId,
    string CodecId, ScalarValueType ValueType)
{
    internal SqlName? DomainName { get; init; }
    internal SqlName? EnumName { get; init; }
    internal static readonly ReceiverOperation RegisteredEnum = new("Enum", "pg-type.enum", "registered.enum.labels");
    internal static readonly ReceiverOperation RegisteredDomain = new("Domain", "pg-type.domain", "registered.domain.base");

    internal static PostgresDeclarationRecipe? Domain(SqlName name, ScalarValueType? store)
    {
        if (store?.Member is not (nameof(SqlTypes.Boolean) or nameof(SqlTypes.Int16) or nameof(SqlTypes.Int32) or nameof(SqlTypes.Int64) or
            nameof(SqlTypes.Float32) or nameof(SqlTypes.Float64) or nameof(SqlTypes.Decimal) or nameof(SqlTypes.Text) or nameof(SqlTypes.Binary) or
            nameof(SqlTypes.Uuid) or nameof(SqlTypes.Date) or nameof(SqlTypes.Time) or nameof(SqlTypes.Timestamp) or nameof(SqlTypes.TimestampTz) or
            nameof(SqlTypes.DayToSecond) or nameof(SqlTypes.NullableInt32) or nameof(SqlTypes.NullableInt64))) return null;
        SqlTypeId id;
        try { id = SqlSemanticBuilder.QualifiedTypeId("pg.domain", name); }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-001") { return null; }
        var descriptor = SqlTypeDescriptor.FromMetadata(id, store.Descriptor.ClrIdentity, store.Descriptor.Nullability, store.Descriptor.Facets);
        return new(RegisteredDomain.ReceiverKind, RegisteredDomain.OperationId, RegisteredDomain.AvailabilityId,
            "domain.base", store with { Descriptor = descriptor }) { DomainName = name };
    }

    internal static PostgresDeclarationRecipe? Enum(SqlName name, ITypeSymbol carrier, Microsoft.CodeAnalysis.Compilation compilation)
    {
        if (carrier is not INamedTypeSymbol { TypeKind: TypeKind.Enum, IsFileLocal: false } type ||
            !compilation.IsSymbolAccessibleWithin(type, compilation.Assembly)) return null;
        for (var owner = type.ContainingType; owner is not null; owner = owner.ContainingType)
            if (owner.IsGenericType || owner.IsFileLocal) return null;
        SqlTypeId id;
        try { id = SqlSemanticBuilder.QualifiedTypeId("pg.enum", name); }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-001") { return null; }
        var descriptor = SqlTypeDescriptor.FromMetadata(id, ClrIdentityBuilder.FromSymbol(type, compilation), SqlNullability.NonNull, new());
        var enumType = new ScalarValueType(SpecialType.None, type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), "Enum", descriptor);
        return new(RegisteredEnum.ReceiverKind, RegisteredEnum.OperationId, RegisteredEnum.AvailabilityId, "enum.labels", enumType) { EnumName = name };
    }

    internal static readonly PostgresDeclarationRecipe[] Closed =
    [
        Known(nameof(AdvancedTypeCatalog.Cidr), "cidr", AdvancedTypeCatalog.Cidr, "global::System.Net.IPNetwork"),
        Known(nameof(AdvancedTypeCatalog.Citext), "citext", AdvancedTypeCatalog.Citext, "string"),
        Known(nameof(AdvancedTypeCatalog.Hstore), "hstore", AdvancedTypeCatalog.Hstore, "global::System.Collections.Immutable.ImmutableDictionary<string,string?>"),
        Known(nameof(AdvancedTypeCatalog.Inet), "inet", AdvancedTypeCatalog.Inet, "global::Korda.Orm.SqlInet"),
        Known(nameof(AdvancedTypeCatalog.Int4Range), "range", AdvancedTypeCatalog.Int4Range, "global::Korda.Orm.SqlRange<int>"),
        Known(nameof(AdvancedTypeCatalog.Int8Range), "range", AdvancedTypeCatalog.Int8Range, "global::Korda.Orm.SqlRange<long>"),
        Known(nameof(AdvancedTypeCatalog.Ltree), "ltree", AdvancedTypeCatalog.Ltree, "string")
    ];

    private static PostgresDeclarationRecipe Known<T>(string member, string family, PostgresTypeDeclaration<T> declaration, string keyword) =>
        new(member, "pg-type." + family, string.Join('.', declaration.Name.Segments), declaration.CodecId,
            new(SpecialType.None, keyword, member, declaration.Type.Descriptor));

    internal void RequireProfile(SqlProfile profile)
    {
        var capabilities = profile.Rules?.DescribeCapabilities(profile) ??
            throw new KordaOrmException("KORM-DIALECT-001", OperationId, "A declared PostgreSQL value requires installed dialect rules.") { Profile = profile };
        var row = capabilities.Require(OperationId, profile.Family == DatabaseFamily.PostgreSql ? AvailabilityId : "default");
        if (row.State is not (SqlCapabilityState.Native or SqlCapabilityState.Emulated) || !row.RequiredCodecIds.Contains(CodecId))
            throw new KordaOrmException("KORM-DIALECT-001", row.ReasonId ?? OperationId, $"The profile cannot use declared codec {CodecId}.") { Profile = profile };
    }

    internal static PostgresDeclarationRecipe? FromReceiver(IOperation? receiver, Microsoft.CodeAnalysis.Compilation compilation) =>
        receiver is IPropertyReferenceOperation { Instance: null, Property.IsStatic: true } member &&
        member.Property.ContainingAssembly.Name == "Korda.Orm.AdvancedTypes" &&
        SymbolEqualityComparer.Default.Equals(member.Property.ContainingType, compilation.GetTypeByMetadataName("Korda.Orm.AdvancedTypeCatalog"))
            ? Array.Find(Closed, recipe => recipe.Member == member.Property.Name) : null;

    internal static ScalarValueType? Result(ITypeSymbol row, Microsoft.CodeAnalysis.Compilation compilation)
    {
        var catalog = compilation.GetTypeByMetadataName("Korda.Orm.AdvancedTypeCatalog");
        if (catalog?.ContainingAssembly.Name != "Korda.Orm.AdvancedTypes") return null;
        return Array.Find(Closed, recipe => catalog.GetMembers(recipe.Member) is [IPropertySymbol
            { Type: INamedTypeSymbol { TypeArguments: [var carrier] } }] && SymbolEqualityComparer.Default.Equals(carrier, row))?.ValueType;
    }
}
