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
        if (source is not IInvocationOperation call ||
            matcher.Match(call.TargetMethod).Binding is not { OperationId: "pg-type.declaration", ResultRuleId: "postgres.closed-declaration" } factory)
            return null;
        var args = call.Arguments.ToDictionary(argument => argument.Parameter!.Name, argument => argument.Value);
        if (args["codecId"].ConstantValue is not { HasValue: true, Value: string codec } ||
            args["nullability"].ConstantValue is not { HasValue: true, Value: (int)SqlNullability.NonNull } ||
            NameInspectionLiteral.TryReadName(args["name"], matcher, out var names, out _) is not { Segments.Length: 2 } name) return null;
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
}
