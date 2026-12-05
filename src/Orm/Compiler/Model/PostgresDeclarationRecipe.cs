using Korda.Orm.Compiler.Metadata;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

// The SQL identity is independent of the snapshot callback evaluated by the original receiver.
internal sealed record PostgresDeclarationRecipe(string Member, string OperationId, string AvailabilityId,
    string CodecId, ScalarValueType ValueType)
{
    internal string ReceiverKind => RegisteredNetwork ? "Registered" + Member : ExtensionName is null ? Member : "Qualified" + Member;
    internal bool RegisteredNetwork { get; init; }
    internal static IEnumerable<ReceiverOperation> RegisteredNetworks => Closed
        .Where(recipe => recipe.Member is nameof(AdvancedTypeCatalog.Cidr) or nameof(AdvancedTypeCatalog.Inet))
        .Select(recipe => new ReceiverOperation("Registered" + recipe.Member, recipe.OperationId, "default"));
    internal static IEnumerable<ReceiverOperation> QualifiedExtensions => Closed
        .Where(recipe => recipe.Member is nameof(AdvancedTypeCatalog.Citext) or nameof(AdvancedTypeCatalog.Hstore) or nameof(AdvancedTypeCatalog.Ltree))
        .Select(recipe => new ReceiverOperation("Qualified" + recipe.Member, recipe.OperationId, "default"));
    internal SqlName? RangeName { get; init; }
    internal PostgresDriverRange? DriverRange { get; init; }
    internal SqlName? NetworkName { get; init; }
    internal SqlName? ExtensionName { get; init; }
    internal SqlName? DomainName { get; init; }
    internal SqlName? EnumName { get; init; }
    internal bool UsesPortableCarrier { get; init; }
    internal static readonly ReceiverOperation TextEnum = new("TextEnum", "pg-type.enum", "default");
    internal static PostgresDeclarationRecipe LabelEnum(SqlName name, SqlNullability nullable)
    {
        var type = SqlTypes.Text.Descriptor with { Id = SqlSemanticBuilder.QualifiedTypeId("pg.enum", name), Nullability = nullable };
        return new(TextEnum.ReceiverKind, TextEnum.OperationId, TextEnum.AvailabilityId, "postgresql.enum.text-labels.v1",
            new(SpecialType.System_String, "string", TextEnum.ReceiverKind, type)) { EnumName = name, UsesPortableCarrier = true };
    }

    internal static readonly ReceiverOperation ReferenceDomain = new("ReferenceDomain", "pg-type.domain", "default");
    internal bool IsReferenceDomain => Member == ReferenceDomain.ReceiverKind;
    internal static readonly ReceiverOperation RegisteredEnum = new("Enum", "pg-type.enum", "registered.enum.labels");
    internal static readonly ReceiverOperation RegisteredDomain = new("Domain", "pg-type.domain", "registered.domain.base");

    internal static PostgresDeclarationRecipe? Domain(SqlName name, ScalarValueType? store)
    {
        if (store?.Descriptor.Id.Value is not ("int8" or "uint8" or "int16" or "uint16" or "int32" or "uint32" or "int64" or
            "decimal-integer" or "boolean" or "float32" or "float64" or "decimal" or "text" or "binary" or "uuid" or
            "date" or "time" or "timetz" or "timestamp" or "timestamptz" or "interval-day-second")) return null;
        SqlTypeId id;
        try { id = SqlSemanticBuilder.QualifiedTypeId("pg.domain", name); }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-001") { return null; }
        var descriptor = SqlTypeDescriptor.FromMetadata(id, store.Descriptor.ClrIdentity, store.Descriptor.Nullability, store.Descriptor.Facets);
        return new(RegisteredDomain.ReceiverKind, RegisteredDomain.OperationId, RegisteredDomain.AvailabilityId,
            "domain.base", store with { Descriptor = descriptor }) { DomainName = name };
    }

    internal static PostgresDeclarationRecipe? Portable(SqlName name, ITypeSymbol carrier, Microsoft.CodeAnalysis.Compilation compilation, bool domain, SqlNullability nullability)
    {
        var named = carrier as INamedTypeSymbol;
        bool lifted = named?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        bool referenceDomain = domain && carrier is INamedTypeSymbol { TypeKind: TypeKind.Class, SpecialType: SpecialType.None, IsAbstract: false };
        if (referenceDomain ? carrier.NullableAnnotation == NullableAnnotation.Annotated != (nullability == SqlNullability.Nullable) :
            lifted != (nullability == SqlNullability.Nullable)) return null;
        var nominal = lifted ? named!.TypeArguments[0] : carrier;
        if (nominal is not INamedTypeSymbol { IsFileLocal: false, IsRefLikeType: false } type ||
            (domain ? (!referenceDomain && type.TypeKind is not (TypeKind.Struct or TypeKind.Enum)) || type.SpecialType != SpecialType.None || type.IsGenericType :
                type.TypeKind != TypeKind.Enum) || !compilation.IsSymbolAccessibleWithin(type, compilation.Assembly)) return null;
        for (var owner = type.ContainingType; owner is not null; owner = owner.ContainingType)
            if (owner.IsGenericType || owner.IsFileLocal) return null;
        SqlTypeId id;
        try { id = SqlSemanticBuilder.QualifiedTypeId(domain ? "pg.domain" : "pg.enum", name); }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-001") { return null; }
        var descriptor = SqlTypeDescriptor.FromMetadata(id, ClrIdentityBuilder.FromSymbol(carrier, compilation), nullability, new())
            with { HasMetadataEnumCarrier = !domain };
        var scalar = new ScalarValueType(SpecialType.None, carrier.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            domain ? "Domain" : "Enum", descriptor);
        var route = referenceDomain ? ReferenceDomain : domain ? RegisteredDomain : RegisteredEnum;
        return new(route.ReceiverKind, route.OperationId, route.AvailabilityId, domain ? "domain.base" : "enum.labels", scalar)
            { DomainName = domain ? name : null, EnumName = domain ? null : name, UsesPortableCarrier = true };
    }

    internal PostgresDeclarationRecipe QualifiedExtension(SqlName name, SqlNullability nullability)
    {
        string wire = name.Segments[1];
        var type = ValueType.Descriptor with { Id = SqlSemanticBuilder.QualifiedTypeId("pg." + wire, name), Nullability = nullability };
        return this with { CodecId = "postgresql.qualified." + wire + ".v1", AvailabilityId = "default", ExtensionName = name,
            UsesPortableCarrier = true, ValueType = ValueType with { Descriptor = type } };
    }

    internal PostgresDeclarationRecipe? NetworkCarrier(SqlName name, ITypeSymbol carrier, SqlNullability nullable,
        Microsoft.CodeAnalysis.Compilation compilation)
    {
        bool lifted = carrier is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        var bare = lifted ? ((INamedTypeSymbol)carrier).TypeArguments[0] : carrier;
        if (lifted != (nullable == SqlNullability.Nullable) || bare is not INamedTypeSymbol
            { TypeKind: TypeKind.Struct, SpecialType: SpecialType.None, IsGenericType: false, IsRefLikeType: false, IsFileLocal: false } type ||
            !compilation.IsSymbolAccessibleWithin(type, compilation.Assembly)) return null;
        for (var owner = type.ContainingType; owner is not null; owner = owner.ContainingType)
            if (owner.IsGenericType || owner.IsFileLocal) return null;
        var descriptor = SqlTypeDescriptor.FromMetadata(ValueType.Descriptor.Id, ClrIdentityBuilder.FromSymbol(carrier, compilation), nullable, new());
        return this with { AvailabilityId = "default", CodecId = "postgresql." + name.Segments[1] + ".registered-carrier.v1",
            NetworkName = name, RegisteredNetwork = true, UsesPortableCarrier = true, ValueType = new(SpecialType.None,
            carrier.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), Member, descriptor) };
    }

    internal PostgresDeclarationRecipe? OptionalNetwork(SqlName name, ITypeSymbol carrier, Microsoft.CodeAnalysis.Compilation compilation)
    {
        var nullable = Member switch
        {
            nameof(AdvancedTypeCatalog.Inet) => AdvancedTypeCatalog.Inet.Type.AsNullable().Descriptor,
            nameof(AdvancedTypeCatalog.Cidr) => AdvancedTypeCatalog.Cidr.Type.AsNullable().Descriptor,
            _ => null
        };
        if (nullable is null || ClrIdentityBuilder.FromSymbol(carrier, compilation) != nullable.ClrIdentity) return null;
        return this with { NetworkName = name, UsesPortableCarrier = true,
            ValueType = ValueType with { Descriptor = nullable, Keyword = ValueType.Keyword + "?" } };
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

    internal static readonly SqlType<SqlRange<int>?> NullableInt4Range = SqlTypes.Nullable(AdvancedTypeCatalog.Int4Range.Type);
    internal static readonly SqlType<SqlRange<long>?> NullableInt8Range = SqlTypes.Nullable(AdvancedTypeCatalog.Int8Range.Type);

    internal static SqlTypeDescriptor? NullableResult(string member) => member switch
    {
        nameof(AdvancedTypeCatalog.Citext) => SqlTypes.NullableReference(PostgresExtensionTypes.Citext.Type).Descriptor,
        nameof(AdvancedTypeCatalog.Ltree) => SqlTypes.NullableReference(PostgresExtensionTypes.Ltree.Type).Descriptor,
        nameof(AdvancedTypeCatalog.Hstore) => SqlTypes.NullableReference(PostgresExtensionTypes.Hstore.Type).Descriptor,
        nameof(AdvancedTypeCatalog.Inet) => PostgresNetworkTypes.NullableInet.Descriptor,
        nameof(AdvancedTypeCatalog.Cidr) => PostgresNetworkTypes.NullableCidr.Descriptor,
        nameof(AdvancedTypeCatalog.Int4Range) => NullableInt4Range.Descriptor,
        nameof(AdvancedTypeCatalog.Int8Range) => NullableInt8Range.Descriptor,
        _ => null
    };

    // A nullable value carrier has a different CLR identity. Nullable reference results
    // keep the runtime type used in typeof even when their SQL descriptor is nullable.
    private static readonly ScalarValueType[] ClosedResults = Closed.SelectMany(recipe =>
    {
        var required = recipe.ValueType;
        if (NullableResult(recipe.Member) is not { } nullable) return new[] { required };
        var keyword = nullable.ClrIdentity == required.Descriptor.ClrIdentity ? required.Keyword : required.Keyword + "?";
        return [required, required with { Descriptor = nullable, Keyword = keyword }];
    }).ToArray();

    internal static ScalarValueType? Result(SqlTypeDescriptor descriptor) =>
        Array.Find(ClosedResults, result => result.Descriptor == descriptor);

    internal static ScalarValueType? Result(ITypeSymbol row, Microsoft.CodeAnalysis.Compilation compilation)
    {
        var catalog = compilation.GetTypeByMetadataName("Korda.Orm.AdvancedTypeCatalog");
        if (catalog?.ContainingAssembly.Name != "Korda.Orm.AdvancedTypes") return null;
        if (row is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [var inner] } &&
            Result(inner, compilation) is { } required && NullableResult(required.Member) is { } lifted)
            return required with { Keyword = required.Keyword + "?", Descriptor = lifted };
        return Array.Find(Closed, recipe => catalog.GetMembers(recipe.Member) is [IPropertySymbol
            { Type: INamedTypeSymbol { TypeArguments: [var carrier] } }] && SymbolEqualityComparer.Default.Equals(carrier, row))?.ValueType;
    }
}
