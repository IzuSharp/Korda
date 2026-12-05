using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Model;

// The compiler knows these provider-independent scalar capture contracts without loading application types.
internal sealed record ScalarValueType(SpecialType Carrier, string Keyword, string Member, SqlTypeDescriptor Descriptor)
{
    internal static readonly ScalarValueType UInt64 = new(SpecialType.System_UInt64, "ulong", nameof(SqlTypes.UInt64), SqlTypes.UInt64.Descriptor);
    internal static readonly ScalarValueType TupleId = new(SpecialType.None, "global::Korda.Orm.SqlTupleId", nameof(SqlTypes.TupleId), SqlTypes.TupleId.Descriptor);
    internal static readonly ScalarValueType Xml = new(SpecialType.None, "global::Korda.Orm.SqlXml", nameof(SqlXml.Type), SqlXml.Type.Descriptor);

    internal static readonly ScalarValueType NullableXml = new(SpecialType.None, "global::Korda.Orm.SqlXml?", nameof(SqlTypes.NullableReference), SqlTypes.NullableReference(SqlXml.Type).Descriptor);

    internal static ScalarValueType? DocumentAtom(ITypeSymbol type) => DocumentScalar.Find(type) ??
        (type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "global::Korda.Orm.SqlXml" &&
            type.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlXml).Assembly.FullName ? NullableXml : null);

    private static readonly ScalarValueType Binary = new(SpecialType.System_Array, "byte[]", nameof(SqlTypes.Binary), SqlTypes.Binary.Descriptor);
    private static readonly ScalarValueType[] Types =
    [
        Binary,
        TupleId,
        new(SpecialType.None, "global::Korda.Orm.SqlTupleId?", nameof(SqlTypes.NullableTupleId), SqlTypes.NullableTupleId.Descriptor),
        new(SpecialType.System_SByte, "sbyte", nameof(SqlTypes.Int8), SqlTypes.Int8.Descriptor),
        new(SpecialType.System_SByte, "sbyte?", nameof(SqlTypes.NullableInt8), SqlTypes.NullableInt8.Descriptor),
        new(SpecialType.System_Byte, "byte", nameof(SqlTypes.UInt8), SqlTypes.UInt8.Descriptor),
        new(SpecialType.System_Byte, "byte?", nameof(SqlTypes.NullableUInt8), SqlTypes.NullableUInt8.Descriptor),
        new(SpecialType.System_Int16, "short", nameof(SqlTypes.Int16), SqlTypes.Int16.Descriptor),
        new(SpecialType.System_Int16, "short?", nameof(SqlTypes.NullableInt16), SqlTypes.NullableInt16.Descriptor),
        new(SpecialType.System_UInt16, "ushort", nameof(SqlTypes.UInt16), SqlTypes.UInt16.Descriptor),
        new(SpecialType.System_UInt16, "ushort?", nameof(SqlTypes.NullableUInt16), SqlTypes.NullableUInt16.Descriptor),
        new(SpecialType.System_UInt32, "uint", nameof(SqlTypes.UInt32), SqlTypes.UInt32.Descriptor),
        new(SpecialType.System_UInt32, "uint?", nameof(SqlTypes.NullableUInt32), SqlTypes.NullableUInt32.Descriptor),
        new(SpecialType.System_UInt64, "ulong", nameof(SqlTypes.UInt64), SqlTypes.UInt64.Descriptor),
        new(SpecialType.System_UInt64, "ulong?", nameof(SqlTypes.NullableUInt64), SqlTypes.NullableUInt64.Descriptor),
        new(SpecialType.None, "global::System.Numerics.BigInteger", nameof(SqlTypes.DecimalInteger), SqlTypes.DecimalInteger.Descriptor),
        new(SpecialType.None, "global::System.Numerics.BigInteger?", nameof(SqlTypes.NullableDecimalInteger), SqlTypes.NullableDecimalInteger.Descriptor),
        new(SpecialType.System_Int32, "int", nameof(SqlTypes.Int32), SqlTypes.Int32.Descriptor),
        new(SpecialType.System_Int32, "int?", nameof(SqlTypes.NullableInt32), SqlTypes.NullableInt32.Descriptor),
        new(SpecialType.System_Int64, "long", nameof(SqlTypes.Int64), SqlTypes.Int64.Descriptor),
        new(SpecialType.System_Int64, "long?", nameof(SqlTypes.NullableInt64), SqlTypes.NullableInt64.Descriptor),
        new(SpecialType.System_Boolean, "bool?", nameof(SqlTypes.NullableBoolean), SqlTypes.NullableBoolean.Descriptor),
        new(SpecialType.System_Boolean, "bool", nameof(SqlTypes.Boolean), SqlTypes.Boolean.Descriptor),
        new(SpecialType.System_String, "string", nameof(SqlTypes.Text), SqlTypes.Text.Descriptor),
        new(SpecialType.System_Single, "float", nameof(SqlTypes.Float32), SqlTypes.Float32.Descriptor),
        new(SpecialType.System_Single, "float?", nameof(SqlTypes.NullableFloat32), SqlTypes.NullableFloat32.Descriptor),
        new(SpecialType.System_Double, "double", nameof(SqlTypes.Float64), SqlTypes.Float64.Descriptor),
        new(SpecialType.System_Double, "double?", nameof(SqlTypes.NullableFloat64), SqlTypes.NullableFloat64.Descriptor),
        new(SpecialType.None, "global::System.DateOnly", nameof(SqlTypes.Date), SqlTypes.Date.Descriptor),
        new(SpecialType.None, "global::System.DateOnly?", nameof(SqlTypes.NullableDate), SqlTypes.NullableDate.Descriptor),
        new(SpecialType.None, "global::System.TimeOnly", nameof(SqlTypes.Time), SqlTypes.Time.Descriptor),
        new(SpecialType.None, "global::System.TimeOnly?", nameof(SqlTypes.NullableTime), SqlTypes.NullableTime.Descriptor),
        new(SpecialType.System_DateTime, "global::System.DateTime", nameof(SqlTypes.Timestamp), SqlTypes.Timestamp.Descriptor),
        new(SpecialType.System_DateTime, "global::System.DateTime?", nameof(SqlTypes.NullableTimestamp), SqlTypes.NullableTimestamp.Descriptor),
        new(SpecialType.None, "global::System.DateTimeOffset", nameof(SqlTypes.TimestampTz), SqlTypes.TimestampTz.Descriptor),
        new(SpecialType.None, "global::System.DateTimeOffset?", nameof(SqlTypes.NullableTimestampTz), SqlTypes.NullableTimestampTz.Descriptor),
        new(SpecialType.None, "global::System.Guid", nameof(SqlTypes.Uuid), SqlTypes.Uuid.Descriptor),
        new(SpecialType.None, "global::System.Guid?", nameof(SqlTypes.NullableUuid), SqlTypes.NullableUuid.Descriptor),
        new(SpecialType.None, "global::Korda.Orm.SqlOffsetTime", nameof(SqlTypes.OffsetTime), SqlTypes.OffsetTime.Descriptor),
        new(SpecialType.None, "global::Korda.Orm.SqlOffsetTime?", nameof(SqlTypes.NullableOffsetTime), SqlTypes.NullableOffsetTime.Descriptor),
        new(SpecialType.None, "global::System.TimeSpan", nameof(SqlTypes.DayToSecond), SqlTypes.DayToSecond.Descriptor),
        new(SpecialType.None, "global::System.TimeSpan?", nameof(SqlTypes.NullableDayToSecond), SqlTypes.NullableDayToSecond.Descriptor),
        new(SpecialType.System_Decimal, "decimal", nameof(SqlTypes.Decimal), SqlTypes.Decimal.Descriptor),
        new(SpecialType.System_Decimal, "decimal?", nameof(SqlTypes.NullableDecimal), SqlTypes.NullableDecimal.Descriptor)
    ];

    internal SqlTypeDescriptor InferredDescriptor => Carrier switch
    {
        SpecialType.System_String => SqlTypes.NullableText.Descriptor,
        SpecialType.System_Array => SqlTypes.NullableBinary.Descriptor,
        _ => Descriptor
    };

    internal string DescriptorMember(SqlTypeDescriptor descriptor) => descriptor == SqlTypes.NullableText.Descriptor ? nameof(SqlTypes.NullableText) :
        descriptor == SqlTypes.NullableBinary.Descriptor ? nameof(SqlTypes.NullableBinary) : Member;

    internal static bool IsBinary(ITypeSymbol type) =>
        type is IArrayTypeSymbol { IsSZArray: true, ElementType.SpecialType: SpecialType.System_Byte };

    internal static bool UsesInferredReference(MethodBinding binding, IMethodSymbol method) =>
        binding.OperationId is "atom.a02.value" or "atom.a02.literal" &&
        method is { Parameters.Length: 1, TypeArguments: [var carrier] } &&
        (carrier.SpecialType == SpecialType.System_String || IsBinary(carrier));

    internal static bool UsesInferredText(MethodBinding binding, IMethodSymbol method) =>
        method.TypeArguments is [{ SpecialType: SpecialType.System_String }] && UsesInferredReference(binding, method);

    internal static bool IsNamedCarrier(ITypeSymbol type, SqlTypeDescriptor descriptor)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [var value] })
            type = value;
        if (descriptor.Id == AdvancedTypeCatalog.Inet.Type.Descriptor.Id || descriptor.Id == AdvancedTypeCatalog.Cidr.Type.Descriptor.Id)
        {
            // A registered application carrier has Roslyn-only metadata. The emitter also compares
            // the complete assembly-qualified CLR identity of the bound terminal before rewriting.
            if (descriptor.RuntimeClrType is null && type is INamedTypeSymbol
                { TypeKind: TypeKind.Struct, SpecialType: SpecialType.None, IsGenericType: false, IsRefLikeType: false }) return true;
            return descriptor.Id == AdvancedTypeCatalog.Inet.Type.Descriptor.Id
                ? type.Name == nameof(SqlInet) && type.ContainingAssembly.Name == "Korda.Orm.Contracts"
                : type.ToDisplayString() == "System.Net.IPNetwork";
        }
        if (descriptor.Id.Value.StartsWith("pg.range|", StringComparison.Ordinal)) return PostgresDriverRange.IsDriverCarrier(type);
        if (descriptor.Id.Value.StartsWith("pg.citext|", StringComparison.Ordinal) || descriptor.Id.Value.StartsWith("pg.ltree|", StringComparison.Ordinal))
            return type.SpecialType == SpecialType.System_String;
        if (descriptor.Id.Value.StartsWith("pg.hstore|", StringComparison.Ordinal))
            return type is INamedTypeSymbol { Name: "ImmutableDictionary", TypeArguments: [{ SpecialType: SpecialType.System_String }, { SpecialType: SpecialType.System_String }] }
                && type.ContainingAssembly.Name == "System.Collections.Immutable";
        return (type.TypeKind == TypeKind.Enum || type.SpecialType == SpecialType.System_String) && descriptor.Id.Value.StartsWith("pg.enum|", StringComparison.Ordinal) ||
            type is INamedTypeSymbol { TypeKind: TypeKind.Struct or TypeKind.Enum or TypeKind.Class } && descriptor.Id.Value.StartsWith("pg.domain|", StringComparison.Ordinal);
    }

    internal static string CaptureKeyword(CaptureSlot slot) => ArrayCaptureCarrier.Keyword(slot.Descriptor) is not null || IsNamedCarrier(slot.ValueType, slot.Descriptor)
        ? slot.ValueType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat
            .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier))
        : Of(slot.Descriptor).SourceKeyword(slot.ValueType);

    internal static ScalarValueType? Find(ITypeSymbol type)
    {
        if (IsBinary(type)) return Binary;
        if (type.SpecialType == SpecialType.System_Array) return null;
        var nullable = type as INamedTypeSymbol;
        bool lifted = nullable?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        var carrier = lifted ? nullable!.TypeArguments[0] : type;
        if (carrier.SpecialType == SpecialType.None)
        {
            if (carrier.Name == nameof(SqlTupleId) &&
                carrier.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "global::Korda.Orm.SqlTupleId" &&
                carrier.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlTupleId).Assembly.FullName)
                return Of(lifted ? SqlTypes.NullableTupleId.Descriptor : SqlTypes.TupleId.Descriptor);
            if (carrier.Name == nameof(SqlOffsetTime) &&
                carrier.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "global::Korda.Orm.SqlOffsetTime" &&
                carrier.ContainingAssembly.Identity.GetDisplayName() == typeof(SqlOffsetTime).Assembly.FullName)
                return Of(lifted ? SqlTypes.NullableOffsetTime.Descriptor : SqlTypes.OffsetTime.Descriptor);
            string? platform = carrier.Name switch
            {
                "BigInteger" => "System.Numerics.BigInteger",
                "DateOnly" => "System.DateOnly",
                "TimeOnly" => "System.TimeOnly",
                "TimeSpan" => "System.TimeSpan",
                "DateTimeOffset" => "System.DateTimeOffset",
                "Guid" => "System.Guid",
                _ => null
            };
            if (platform is null || !ScalarLiteralConstant.PlatformType(carrier, platform)) return null;
            string keyword = "global::" + platform + (lifted ? "?" : "");
            return Array.Find(Types, entry => entry.Keyword == keyword);
        }
        return Array.Find(Types, entry => entry.Carrier == carrier.SpecialType &&
            (entry.Descriptor.Nullability == SqlNullability.Nullable) == lifted);
    }

    internal string SourceKeyword(ITypeSymbol type) =>
        type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated && !Keyword.EndsWith('?') ? Keyword + "?" : Keyword;
    internal ITypeSymbol Symbol(Microsoft.CodeAnalysis.Compilation compilation)
    {
        ITypeSymbol carrier = Carrier == SpecialType.None
            ? compilation.GetTypeByMetadataName("System.Numerics.BigInteger")! : compilation.GetSpecialType(Carrier);
        return carrier.IsValueType && Descriptor.Nullability == SqlNullability.Nullable
            ? compilation.GetSpecialType(SpecialType.System_Nullable_T).Construct(carrier) : carrier;
    }

    internal static ScalarValueType Of(SqlTypeDescriptor descriptor) =>
        (descriptor == SqlTypes.UInt64.Descriptor ? UInt64 : null) ??
        Array.Find(PostgresDeclarationRecipe.Closed, recipe => recipe.ValueType.Descriptor == descriptor)?.ValueType ??
        (descriptor.Id.Value == "xml" && descriptor.ClrIdentity == SqlXml.Type.Descriptor.ClrIdentity ? Xml : null) ??
        Array.Find(DocumentScalar.Carriers, entry => entry.Descriptor == descriptor) ??
        Array.Find(Types, entry => entry.Descriptor.ClrIdentity == descriptor.ClrIdentity) ??
        throw new InvalidOperationException("Unsupported portable scalar capture type.");
}
