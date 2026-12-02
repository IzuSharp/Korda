using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Korda.Orm.Generation.Compatibility;
using Korda.Orm.Generation.Diagnostics;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Generation.Analysis;

using Compilation = global::Microsoft.CodeAnalysis.Compilation;

internal sealed record RowAnalysis(RowPlan? Plan, Diagnostic? Error);

internal static class RowPlanBuilder
{
    private static readonly SymbolDisplayFormat NullableName = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    internal static RowAnalysis Build(INamedTypeSymbol row, Compilation compilation, Location location) =>
        Build(row, compilation, location, ImmutableHashSet.Create<INamedTypeSymbol>(SymbolEqualityComparer.Default));

    private static RowAnalysis Build(INamedTypeSymbol row, Compilation compilation, Location location,
        ImmutableHashSet<INamedTypeSymbol> ancestors)
    {
        if (ancestors.Count > 32 || ancestors.Contains(row))
            return Fail(OrmGeneratorDiagnostics.Conversion, location, $"Nested mapping for '{row}' is cyclic or exceeds depth 32.");
        ancestors = ancestors.Add(row);
        var execution = compilation.SourceModule.ReferencedAssemblySymbols.Append(compilation.Assembly)
            .FirstOrDefault(a => a.Identity.Name == "Korda.Orm.Execution");
        if (execution is null || row.IsAbstract || row.IsStatic || row.IsFileLocal || row.IsAnonymousType ||
            row.TypeKind is not (TypeKind.Struct or TypeKind.Class) || !PortableTypeIdentity.Closed(row) ||
            !compilation.IsSymbolAccessibleWithin(row, compilation.Assembly))
            return Fail(OrmGeneratorDiagnostics.UnsupportedType, location, $"Cannot generate a static mapping for '{row}'.");

        var dbColumn = execution.GetTypeByMetadataName("Korda.Orm.Execution.DbColumnAttribute");
        var dbIgnore = execution.GetTypeByMetadataName("Korda.Orm.Execution.DbIgnoreAttribute");
        var dbCtor = execution.GetTypeByMetadataName("Korda.Orm.Execution.DbConstructorAttribute");
        var dbNested = execution.GetTypeByMetadataName("Korda.Orm.Execution.DbNestedAttribute");
        var declarations = new Stack<INamedTypeSymbol>();
        for (var type = row; type is not null && type.SpecialType != SpecialType.System_Object; type = type.BaseType)
            declarations.Push(type);
        var selected = new List<ISymbol>();
        var required = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var type in declarations)
        {
            foreach (var member in type.GetMembers().OrderBy(m => m.Name, StringComparer.Ordinal))
            {
                if (member.IsStatic)
                    continue;
                if (member is IPropertySymbol { OverriddenProperty: { } previous })
                {
                    selected.RemoveAll(existing => SymbolEqualityComparer.Default.Equals(existing, previous));
                    required.Remove(previous);
                }
                if (IsRequired(member))
                    required.Add(member);
                var column = Attribute(member, dbColumn);
                if (Attribute(member, dbIgnore) is not null)
                {
                    if (column is not null)
                        return MemberError(member, location, $"'{member}' declares both DbIgnore and DbColumn.");
                    continue;
                }
                bool property = member is IPropertySymbol { IsIndexer: false, DeclaredAccessibility: Accessibility.Public, GetMethod: { } getter }
                    && compilation.IsSymbolAccessibleWithin(getter, compilation.Assembly);
                if (!property && !(member is IFieldSymbol && column is not null))
                    continue;
                if (!compilation.IsSymbolAccessibleWithin(member, compilation.Assembly))
                    return MemberError(member, location, $"Mapped member '{member}' is inaccessible.");
                selected.Add(member);
            }
        }

        var plans = ImmutableArray.CreateBuilder<MemberPlan>();
        var names = new Dictionary<string, ISymbol>(StringComparer.Ordinal);
        var aliases = new Dictionary<string, ISymbol>(StringComparer.Ordinal);
        foreach (var member in selected)
        {
            var column = Attribute(member, dbColumn);
            var alias = column?.ConstructorArguments.FirstOrDefault().Value as string ?? member.Name;
            if (names.TryGetValue(member.Name, out var other) || aliases.TryGetValue(alias, out other))
                return new(null, Diagnostic.Create(OrmGeneratorDiagnostics.Alias, Source(member, location),
                    [Source(other, location)], null, $"'{member}' conflicts with '{other}' in row '{row}'."));
            names.Add(member.Name, member);
            aliases.Add(alias, member);
            var type = MemberType(member);
            if (!PortableTypeIdentity.Closed(type) || type.SpecialType == SpecialType.System_Object)
                return Fail(OrmGeneratorDiagnostics.Conversion, Source(member, location), $"'{member}' requires a supported static member plan.");
            var conversion = column?.NamedArguments.FirstOrDefault(pair => pair.Key == "ConversionId").Value.Value as string;
            plans.Add(new(member.Name, alias, type.ToDisplayString(NullableName),
                type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), PortableTypeIdentity.FromSymbol(type),
                PortableTypeIdentity.FromSymbol(member.ContainingType), AllowsNull(type), conversion));
        }
        if (plans.Count == 0)
            return Fail(OrmGeneratorDiagnostics.UnsupportedType, location, $"Row '{row}' has no mapped members.");

        var constructors = row.InstanceConstructors.Where(c =>
            !c.IsStatic && compilation.IsSymbolAccessibleWithin(c, compilation.Assembly) &&
            !(row.IsRecord && c.Parameters.Length == 1 && SymbolEqualityComparer.Default.Equals(c.Parameters[0].Type, row))).ToArray();
        var marked = constructors.Where(c => Attribute(c, dbCtor) is not null).ToArray();
        var valid = (marked.Length == 0 ? constructors : marked)
            .Select(c => (Method: c, Plan: TryConstructor(c, selected, required, compilation)))
            .Where(pair => pair.Plan is not null).ToList();
        if (marked.Length == 0 && valid.Any(pair => !pair.Method.Parameters.IsEmpty))
            valid.RemoveAll(pair => pair.Method.Parameters.IsEmpty);
        if (marked.Length > 1 || valid.Count != 1)
        {
            var signatures = string.Join(", ", (marked.Length == 0 ? constructors : marked).Select(c => c.ToDisplayString()));
            return Fail(OrmGeneratorDiagnostics.Constructor, location,
                $"'{row}' requires one accessible constructor and assignments for required members. Candidates: {signatures}.");
        }

        var constructor = valid[0].Method;
        var ctorPlan = valid[0].Plan!;
        var dbRow = execution.GetTypeByMetadataName("Korda.Orm.Execution.DbRowAttribute");
        for (int i = 0; i < selected.Count; i++)
        {
            var member = selected[i];
            var annotation = Attribute(member, dbNested);
            int parameter = ctorPlan.Parameters.IndexOf(i);
            var parameterAnnotation = parameter < 0 ? null : Attribute(constructor.Parameters[parameter], dbNested);
            int? Kind(AttributeData? a) => a?.ConstructorArguments.FirstOrDefault().Value as int?;
            var type = MemberType(member);
            if (annotation == null && parameterAnnotation == null)
            {
                if (type is INamedTypeSymbol named && (Wrapper(named, compilation, "Korda.Orm.NestedRow`1")
                    || Wrapper(named, compilation, "System.Collections.Immutable.ImmutableArray`1") || Attribute(named, dbRow) != null))
                    return Fail(OrmGeneratorDiagnostics.Conversion, Source(member, location), $"Nested member '{member}' requires DbNested.");
                continue;
            }
            var kind = Kind(annotation ?? parameterAnnotation);
            if (annotation != null && parameterAnnotation != null && Kind(annotation) != Kind(parameterAnnotation)
                || kind is not (1 or 2 or 3) || plans[i].ConversionId != null)
                return Fail(OrmGeneratorDiagnostics.Conversion, Source(member, location), $"Invalid nested mapping kind for '{member}'.");
            if (kind != 1)
            {
                string wrapper = kind == 2 ? "Korda.Orm.NestedRow`1" : "System.Collections.Immutable.ImmutableArray`1";
                if (type is not INamedTypeSymbol wrapped || !Wrapper(wrapped, compilation, wrapper))
                    return Fail(OrmGeneratorDiagnostics.Conversion, Source(member, location), $"'{member}' requires '{wrapper}'.");
                type = wrapped.TypeArguments[0];
            }
            RowPlan? child = null;
            bool positional = false;
            bool variableRecord = kind is 1 or 3 && type is INamedTypeSymbol { Name: "DynamicRecord", ContainingAssembly.Name: "Korda.Orm.Contracts" } record &&
                Wrapper(record, compilation, "Korda.Orm.DynamicRecord");
            if (type is INamedTypeSymbol childDto && Attribute(childDto, dbRow) != null)
            {
                var analyzed = Build(childDto, compilation, Source(member, location), ancestors);
                if (analyzed.Error != null) return analyzed;
                child = analyzed.Plan;
            }
            else if (type is INamedTypeSymbol builtin && Discovery.ResultUsageDiscovery.IsBuiltInRow(builtin))
            {
                var builtinPlan = Discovery.ResultUsageDiscovery.Demand(builtin, compilation, location, false).Plan;
                if (builtinPlan is null)
                    return Fail(OrmGeneratorDiagnostics.Conversion, Source(member, location), $"'{builtin}' requires a closed positional mapping.");
                // The enclosing DTO declares the nullability of its closed row arguments.
                child = builtinPlan with
                {
                    TypeName = builtin.ToDisplayString(NullableName),
                    Members = [.. builtinPlan.Members.Select((cell, ordinal) => cell with
                    {
                        TypeName = builtin.TypeArguments[ordinal].ToDisplayString(NullableName),
                        Nullable = AllowsNull(builtin.TypeArguments[ordinal])
                    })]
                };
                positional = true;
            }
            else if (!variableRecord && !NestedScalar(type))
                return Fail(OrmGeneratorDiagnostics.Conversion, Source(member, location), $"'{type}' requires a known nested element plan.");
            plans[i] = plans[i] with { Nested = new(kind switch { 1 => "RequiredRow", 2 => "OptionalRow", _ => "Collection" },
                type.ToDisplayString(NullableName), PortableTypeIdentity.FromSymbol(type), type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), child, positional, variableRecord) };
        }
        var typeName = row.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var metadataName = PortableTypeIdentity.ClosedMetadataName(row);
        return new(new(typeName, metadataName, PortableTypeIdentity.FromSymbol(row), plans.ToImmutable(), valid[0].Plan!), null);
    }

    private static bool Wrapper(INamedTypeSymbol type, Compilation compilation, string name) =>
        SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, compilation.GetTypeByMetadataName(name));

    private static bool NestedScalar(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
            return array.IsSZArray && array.ElementType.SpecialType == SpecialType.System_Byte;
        if (type is not INamedTypeSymbol named) return false;
        if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T) return NestedScalar(named.TypeArguments[0]);
        return Discovery.ResultUsageDiscovery.IsScalar(named) && named.Name != "DynamicRecord"
            || named.ContainingAssembly.Name == "Korda.Orm.Contracts" && named.ToDisplayString() is ("Korda.Orm.JsonText" or "Korda.Orm.JsonbText");
    }

    private static ConstructorPlan? TryConstructor(IMethodSymbol ctor, List<ISymbol> members,
        HashSet<ISymbol> required, Compilation compilation)
    {
        bool setsRequired = ctor.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() ==
            "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute");
        if (!setsRequired && required.Any(member => !members.Contains(member, SymbolEqualityComparer.Default)))
            return null;
        var arguments = ImmutableArray.CreateBuilder<int>();
        foreach (var parameter in ctor.Parameters)
        {
            if (parameter.RefKind != RefKind.None)
                return null;
            var matching = members.Select((member, index) => (member, index))
                .Where(pair => string.Equals(pair.member.Name, parameter.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
            var exact = matching.Where(pair => pair.member.Name == parameter.Name).ToArray();
            if (exact.Length != 0)
                matching = exact;
            if (matching.Length != 1 || arguments.Contains(matching[0].index) ||
                !SymbolEqualityComparer.IncludeNullability.Equals(parameter.Type, MemberType(matching[0].member)))
                return null;
            arguments.Add(matching[0].index);
        }
        var assignments = ImmutableArray.CreateBuilder<int>();
        for (int index = 0; index < members.Count; index++)
        {
            var member = members[index];
            if (arguments.Contains(index) && (setsRequired || !IsRequired(member)))
                continue;
            bool writable = member switch
            {
                IPropertySymbol { SetMethod: { } setter } => compilation.IsSymbolAccessibleWithin(setter, compilation.Assembly),
                IFieldSymbol field => !field.IsReadOnly && !field.IsConst,
                _ => false
            };
            if (!writable)
                return null;
            assignments.Add(index);
        }
        return new(arguments.ToImmutable(), assignments.ToImmutable());
    }

    internal static AttributeData? Attribute(ISymbol member, INamedTypeSymbol? attribute) =>
        attribute is null ? null : member.GetAttributes().FirstOrDefault(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attribute));

    private static bool AllowsNull(ITypeSymbol type) => type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
        (type.IsReferenceType && type.NullableAnnotation != NullableAnnotation.NotAnnotated);
    private static bool IsRequired(ISymbol member) => member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true };
    private static ITypeSymbol MemberType(ISymbol member) => member is IPropertySymbol prop ? prop.Type : ((IFieldSymbol)member).Type;
    private static Location Source(ISymbol symbol, Location fallback) => symbol.Locations.FirstOrDefault(l => l.IsInSource) ?? fallback;
    private static RowAnalysis MemberError(ISymbol member, Location location, string message) =>
        Fail(OrmGeneratorDiagnostics.Alias, Source(member, location), message);
    private static RowAnalysis Fail(DiagnosticDescriptor descriptor, Location location, string message) =>
        new(null, Diagnostic.Create(descriptor, location, message));
}
