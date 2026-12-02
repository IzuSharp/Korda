using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class PostgresDeclarationFactory
{
    internal static PostgresDeclarationRecipe? Resolve(IOperation? source, KnownMethodMatcher matcher,
        Microsoft.CodeAnalysis.Compilation compilation, out ImmutableArray<MethodBinding> proof)
    {
        proof = [];
        if (PostgresDeclarationRecipe.FromReceiver(source, compilation) is { } known) return known;
        if (source is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } factory) return null;
        if (factory.ResultRuleId == "postgres.named-domain") return DeclaredDomain(call, matcher, factory, out proof);
        if (factory is not { OperationId: "pg-type.declaration", ResultRuleId: "postgres.closed-declaration" }) return null;
        var args = call.Arguments.ToDictionary(argument => argument.Parameter!.Name, argument => argument.Value);
        if (args["codecId"].ConstantValue is not { HasValue: true, Value: string codec } ||
            args["nullability"].ConstantValue is not { HasValue: true, Value: int nullability } ||
            nullability is not ((int)SqlNullability.NonNull or (int)SqlNullability.Nullable) ||
            NameInspectionLiteral.TryReadName(args["name"], matcher, out var names, out _) is not { Segments.Length: 2 } name) return null;
        if (call.TargetMethod.Name == nameof(Sql.PostgresType) && codec == "postgresql.enum.text-labels.v1" &&
            args["family"].ConstantValue is { HasValue: true, Value: (int)PostgresTypeFamily.Enum } &&
            args["facets"].ConstantValue is { HasValue: true, Value: null } &&
            call.TargetMethod.TypeArguments is [{ SpecialType: SpecialType.System_String } label] &&
            (label.NullableAnnotation == NullableAnnotation.Annotated) == (nullability == (int)SqlNullability.Nullable))
        {
            proof = names.Add(factory);
            return PostgresDeclarationRecipe.LabelEnum(name, (SqlNullability)nullability);
        }
        if (call.TargetMethod.Name == nameof(Sql.PostgresType) && codec == "enum.labels" &&
            args["family"].ConstantValue is { HasValue: true, Value: (int)PostgresTypeFamily.Enum } &&
            args["facets"].ConstantValue is { HasValue: true, Value: null })
        {
            proof = names.Add(factory);
            return PostgresDeclarationRecipe.Portable(name, call.TargetMethod.TypeArguments[0], compilation, domain: false, (SqlNullability)nullability);
        }
        if (call.TargetMethod.Name == nameof(Sql.PostgresType) && codec == "domain.base" &&
            args["family"].ConstantValue is { HasValue: true, Value: (int)PostgresTypeFamily.Domain } &&
            args["facets"].ConstantValue is { HasValue: true, Value: null })
        {
            proof = names.Add(factory);
            var store = ScalarValueType.Find(call.TargetMethod.TypeArguments[0]);
            if (store is null) return PostgresDeclarationRecipe.Portable(name, call.TargetMethod.TypeArguments[0], compilation, domain: true, (SqlNullability)nullability);
            var descriptor = nullability == (int)SqlNullability.Nullable ? store.InferredDescriptor : store.Descriptor;
            if ((int)descriptor.Nullability != nullability) return null;
            // PostgresType uses empty facets when the caller omits them, even for a TIME store with precision six.
            return PostgresDeclarationRecipe.Domain(name, store with { Descriptor = descriptor with { Facets = new() } });
        }
        if (call.TargetMethod.Name == nameof(Sql.PostgresType) && args["family"].ConstantValue is { HasValue: true, Value: int declaredFamily } &&
            (PostgresTypeFamily)declaredFamily is PostgresTypeFamily.Citext or PostgresTypeFamily.Ltree or PostgresTypeFamily.Hstore &&
            args["facets"].ConstantValue is { HasValue: true, Value: null })
        {
            var extension = PostgresDeclarationRecipe.Closed.Single(item => item.Member == ((PostgresTypeFamily)declaredFamily).ToString());
            string wire = name.Segments[1];
            if (wire == extension.AvailabilityId.Split('.')[1] && codec == "postgresql.qualified." + wire + ".v1")
            {
                var declaredCatalog = compilation.GetTypeByMetadataName("Korda.Orm.AdvancedTypeCatalog");
                if (declaredCatalog?.ContainingAssembly.Name != "Korda.Orm.AdvancedTypes" ||
                    declaredCatalog.GetMembers(extension.Member) is not [IPropertySymbol { Type: INamedTypeSymbol { TypeArguments: [var declaredCarrier] } }] ||
                    !SymbolEqualityComparer.Default.Equals(declaredCarrier, call.TargetMethod.TypeArguments[0])) return null;
                proof = names.Add(factory);
                return extension.QualifiedExtension(name, (SqlNullability)nullability);
            }
        }
        if (call.TargetMethod.Name == nameof(Sql.PostgresRange) && call.TargetMethod.TypeArguments is [var driverCarrier, var elementCarrier])
        {
            var rangeMethods = names.ToBuilder();
            var element = TypeInspectionLiteral.Descriptor(args["element"], matcher, rangeMethods, out _);
            bool registered = codec == PostgresDriverRange.RegisteredCodec;
            var range = registered ? PostgresDriverRange.BySubtype.FirstOrDefault(item => item.Element == element) :
                PostgresDriverRange.All.FirstOrDefault(item => name.Segments[0] == "pg_catalog" && name.Segments[1] == item.Wire &&
                    item.Element == element && codec == "pg." + item.Wire);
            if (range is not null)
            {
                if (registered && name.Segments[0] == "pg_catalog" && name.Segments[1] == range.Wire) return null;
                rangeMethods.Add(factory);
                proof = rangeMethods.ToImmutable();
                return range.Bind(name, (SqlNullability)nullability, driverCarrier, elementCarrier, compilation, registered);
            }
        }
        if (call.TargetMethod.Name == nameof(Sql.PostgresType) && args["family"].ConstantValue is { HasValue: true, Value: int network } &&
            (PostgresTypeFamily)network is PostgresTypeFamily.Inet or PostgresTypeFamily.Cidr &&
            args["facets"].ConstantValue is { HasValue: true, Value: null })
        {
            var networkType = PostgresDeclarationRecipe.Closed.Single(item => item.Member == ((PostgresTypeFamily)network).ToString());
            if (!name.Segments.SequenceEqual(networkType.AvailabilityId.Split('.'), StringComparer.Ordinal)) return null;
            if (codec == "postgresql." + name.Segments[1] + ".registered-carrier.v1")
            {
                proof = names.Add(factory);
                return networkType.NetworkCarrier(name, call.TargetMethod.TypeArguments[0], (SqlNullability)nullability, compilation);
            }
            if (codec == networkType.CodecId && nullability == (int)SqlNullability.Nullable)
            {
                proof = names.Add(factory);
                return networkType.OptionalNetwork(name, call.TargetMethod.TypeArguments[0], compilation);
            }
        }
        if (nullability == (int)SqlNullability.Nullable) return null;
        var recipe = PostgresDeclarationRecipe.Closed.FirstOrDefault(item => item.CodecId == codec &&
            name.Segments.SequenceEqual(item.AvailabilityId.Split('.'), StringComparer.Ordinal));
        var catalog = compilation.GetTypeByMetadataName("Korda.Orm.AdvancedTypeCatalog");
        if (recipe is null || catalog?.ContainingAssembly.Name != "Korda.Orm.AdvancedTypes" ||
            catalog.GetMembers(recipe.Member) is not [IPropertySymbol { Type: INamedTypeSymbol { TypeArguments: [var carrier] } }] ||
            !SymbolEqualityComparer.Default.Equals(carrier, call.TargetMethod.TypeArguments[0])) return null;
        var methods = names.ToBuilder();
        if (call.TargetMethod.Name == nameof(Sql.PostgresRange))
        {
            var expected = recipe.Member switch
            {
                nameof(AdvancedTypeCatalog.Int4Range) => SqlTypes.Int32.Descriptor,
                nameof(AdvancedTypeCatalog.Int8Range) => SqlTypes.Int64.Descriptor,
                _ => null
            };
            if (expected is null || TypeInspectionLiteral.Descriptor(args["element"], matcher, methods, out _) != expected) return null;
        }
        else if (call.TargetMethod.Name != nameof(Sql.PostgresType) || args["family"].ConstantValue is not { HasValue: true, Value: int family } ||
            args["facets"].ConstantValue is not { HasValue: true, Value: null } ||
            !Enum.TryParse<PostgresTypeFamily>(recipe.Member, out var expectedFamily) || family != (int)expectedFamily) return null;
        // The generated call still evaluates the original receiver and freezes through its own descriptor.
        // The host only needs the SQL identity and never invokes an application's snapshot delegate.
        methods.Add(factory);
        proof = methods.ToImmutable();
        return recipe;
    }

    internal static ScalarValueType? PortableProjection(IOperation field, ITypeSymbol row, KnownMethodMatcher matcher,
        Microsoft.CodeAnalysis.Compilation compilation) =>
        field is IInvocationOperation call &&
        matcher.Match(call.TargetMethod).Binding is { ReceiverRole: ReceiverRole.Descriptor, ResultRuleId: "declaration.descriptor" } &&
        call.Type is INamedTypeSymbol { TypeArguments: [var projected] } && SymbolEqualityComparer.Default.Equals(projected, row) &&
        Resolve(call.Instance, matcher, compilation, out _) is { UsesPortableCarrier: true } declaration ? declaration.ValueType : null;

    private static PostgresDeclarationRecipe? DeclaredDomain(IInvocationOperation call, KnownMethodMatcher matcher,
        MethodBinding factory, out ImmutableArray<MethodBinding> proof)
    {
        proof = [];
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        if (args is not [{ Value: IInvocationOperation domain }, { Value.ConstantValue: { HasValue: true, Value: "domain.base" } }] ||
            matcher.Match(domain.TargetMethod).Binding is not { OperationId: "metadata.dsl.domain" } declaration) return null;
        var fields = domain.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        if (fields is not [var identifier, var store] ||
            NameInspectionLiteral.TryReadName(identifier.Value, matcher, out var names, out _) is not { Segments.Length: 2 } name) return null;
        var bindings = names.ToBuilder();
        var scalar = ScalarValueType.Find(call.TargetMethod.TypeArguments[0]);
        if (scalar is null || TypeInspectionLiteral.Descriptor(store.Value, matcher, bindings, out _) is not { } descriptor) return null;
        var expected = descriptor.Nullability == SqlNullability.Nullable ? scalar.InferredDescriptor : scalar.Descriptor;
        if (descriptor != expected with { Facets = descriptor.Facets }) return null;
        bindings.Add(declaration);
        bindings.Add(factory);
        proof = bindings.ToImmutable();
        return PostgresDeclarationRecipe.Domain(name, scalar with { Descriptor = descriptor });
    }
}
