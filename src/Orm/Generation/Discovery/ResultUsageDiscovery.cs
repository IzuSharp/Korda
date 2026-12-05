using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Korda.Orm.Generation.Analysis;
using Korda.Orm.Generation.Compatibility;
using Korda.Orm.Generation.Diagnostics;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Generation.Discovery;

using Compilation = global::Microsoft.CodeAnalysis.Compilation;

internal sealed record ResultDemand(RowPlan? Plan, string? BuiltInRegistrar, Diagnostic? Error, string? RequestedIdentity = null, string? ExternalProducer = null);

internal static class ResultUsageDiscovery
{
    private static readonly HashSet<string> RawMethods = new(StringComparer.Ordinal)
    {
        "Query", "QueryAsync", "Stream", "StreamAsync", "QueryFirst", "QueryFirstOrDefault", "QuerySingle",
        "QuerySingleOrDefault", "QueryFirstAsync", "QueryFirstOrDefaultAsync", "QuerySingleAsync", "QuerySingleOrDefaultAsync"
    };
    private static readonly HashSet<string> GridMethods = new(StringComparer.Ordinal)
    {
        "Read", "ReadAsync", "ReadFirst", "ReadFirstOrDefault", "ReadSingle", "ReadSingleOrDefault",
        "ReadFirstAsync", "ReadFirstOrDefaultAsync", "ReadSingleAsync", "ReadSingleOrDefaultAsync", "Stream", "StreamAsync"
    };

    private static readonly HashSet<string> QueryMethods = new(StringComparer.Ordinal)
    {
        "ToList", "ToListAsync", "First", "FirstAsync", "FirstOrDefault", "FirstOrDefaultAsync",
        "Single", "SingleAsync", "SingleOrDefault", "SingleOrDefaultAsync", "StreamAsync"
    };

    internal static ImmutableArray<ResultDemand> Usage(GeneratorSyntaxContext context, CancellationToken cancellation)
    {
        var model = context.SemanticModel;
        if (context.Node is GenericNameSyntax name)
        {
            if (model.GetSymbolInfo(name, cancellation).Symbol is INamedTypeSymbol row && IsBuiltInRow(row)
                && PortableTypeIdentity.Closed(row))
                return [Demand(row, model.Compilation, name.GetLocation(), false)];
            return [];
        }
        if (model.GetOperation(context.Node, cancellation) is not IInvocationOperation invocation) return [];
        return ResultTypes(invocation).Select(type => TerminalMappingAnalyzer.Analyze(type, model.Compilation, invocation.Syntax.GetLocation()))
            .Where(demand => demand is not null).Select(demand => demand!).ToImmutableArray();
    }

    private static bool IsNullableStructCarrier(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable &&
        nullable.TypeArguments[0] is INamedTypeSymbol { TypeKind: TypeKind.Struct, SpecialType: SpecialType.None };

    internal static ImmutableArray<ITypeSymbol> ResultTypes(IInvocationOperation invocation)
    {
        var called = invocation.TargetMethod;
        var target = called.ReducedFrom ?? called;
        var owner = target.ContainingType;
        string method = target.Name;
        if (owner.ContainingAssembly.Name == "Korda.Orm.Language" && owner.ToDisplayString() == "Korda.Orm.Sql")
            return method == "Project" && called.Arity == 1 ? called.TypeArguments : [];
        if (owner.ContainingAssembly.Name != "Korda.Orm.Execution" || owner.ContainingType is not null ||
            owner.ContainingNamespace.ToDisplayString() != "Korda.Orm.Execution") return [];
        if (owner.MetadataName == "CompiledQuery`2")
            return (QueryMethods.Contains(method) || method == "AsCommand") && !IsNullableStructCarrier(owner.TypeArguments[1])
                ? [owner.TypeArguments[1]] : [];
        if (owner.Name == "RawExecutionExtensions" &&
            method is "QueryMultiple" or "QueryMultipleAsync" && called.Arity is 2 or 3)
            return called.TypeArguments;
        if (called.Arity != 1) return [];

        bool isQueryExtension = target.Parameters.Length > 0 && target.Parameters[0].Type is INamedTypeSymbol receiver &&
            receiver.ContainingAssembly.Name == "Korda.Orm.Contracts" && receiver.ContainingType is null &&
            receiver.ContainingNamespace.ToDisplayString() == "Korda.Orm" &&
            receiver.MetadataName is "Query`1" or "BoundCommand`1" or "ReturningMutation`1";
        // Sql.Project<T> independently demands a DTO mapping. A typed query returning
        // Nullable<T> can instead be a single declared SQL field with a provider codec.
        if (owner.Name == "QueryExecutionExtensions" && isQueryExtension && IsNullableStructCarrier(called.TypeArguments[0]))
            return [];
        bool mapped = owner.MetadataName switch
        {
            "RawExecutionExtensions" => RawMethods.Contains(method),
            "ResultReader" => GridMethods.Contains(method),
            "QueryExecutionExtensions" => isQueryExtension && QueryMethods.Contains(method),
            "ExecutionCommandExtensions" => isQueryExtension && method == "AsCommand",
            _ => false
        };
        // The optional AsCommand mapping defaults to null, which requests the default slot.
        bool explicitMapping = invocation.Arguments.Any(a => a.ArgumentKind != ArgumentKind.DefaultValue &&
            a.Parameter?.Type is INamedTypeSymbol parameter && parameter.MetadataName == "CompiledMapping`1" &&
            SymbolEqualityComparer.Default.Equals(parameter.ContainingAssembly, owner.ContainingAssembly) &&
            !(a.Value.ConstantValue.HasValue && a.Value.ConstantValue.Value is null));
        return mapped && !explicitMapping ? called.TypeArguments : [];
    }

    internal static ImmutableArray<ResultDemand> Hints(Compilation compilation, CancellationToken cancellation)
    {
        var execution = compilation.SourceModule.ReferencedAssemblySymbols.FirstOrDefault(a => a.Name == "Korda.Orm.Execution");
        var hint = execution?.GetTypeByMetadataName("Korda.Orm.Execution.DbCompileRowAttribute");
        if (hint is null) return [];
        var demands = ImmutableArray.CreateBuilder<ResultDemand>();
        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            cancellation.ThrowIfCancellationRequested();
            if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, hint))
                continue;
            var location = attribute.ApplicationSyntaxReference?.GetSyntax(cancellation).GetLocation() ?? Location.None;
            if (attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is INamedTypeSymbol row && PortableTypeIdentity.Closed(row))
                demands.Add(Demand(row, compilation, location, false));
            else
                demands.Add(new(null, null, Diagnostic.Create(OrmGeneratorDiagnostics.UnsupportedType, location,
                    "DbCompileRow requires a supported closed type.")));
        }
        return demands.ToImmutable();
    }

    internal static ResultDemand Demand(INamedTypeSymbol row, Compilation compilation, Location location, bool terminal)
    {
        // Binding in the requesting file can see file-local names that the generated registrar cannot.
        if (PortableTypeIdentity.ContainsFileLocalType(row))
            return new(null, null, Diagnostic.Create(OrmGeneratorDiagnostics.UnsupportedType, location,
                "The generated mapping cannot reference a file-local type: " + row), PortableTypeIdentity.FromSymbol(row));
        if (PortableTypeIdentity.Closed(row) && location.SourceTree is { } tree)
        {
            var syntax = SyntaxFactory.ParseTypeName(row.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
            var rebound = compilation.GetSemanticModel(tree).GetSpeculativeTypeInfo(location.SourceSpan.Start, syntax,
                SpeculativeBindingOption.BindAsTypeOrNamespace).Type;
            if (!SymbolEqualityComparer.Default.Equals(row, rebound))
                return new(null, null, Diagnostic.Create(OrmGeneratorDiagnostics.UnsupportedType, location,
                    "The generated mapping cannot name the result type unambiguously: " + row), PortableTypeIdentity.FromSymbol(row));
        }
        if (IsBuiltInRow(row) && PortableTypeIdentity.Closed(row))
        {
            var members = ImmutableArray.CreateBuilder<MemberPlan>();
            string clr = PortableTypeIdentity.FromSymbol(row);
            foreach (var arg in row.TypeArguments)
            {
                var name = "Value" + (members.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                var cs = arg.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                members.Add(new(name, name, cs, cs, PortableTypeIdentity.FromSymbol(arg), clr,
                    arg.IsReferenceType || arg.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T, null));
            }
            var plan = new RowPlan(row.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                clr, clr, members.ToImmutable(), new([.. Enumerable.Range(0, row.Arity)], []));
            var args = string.Join(", ", row.TypeArguments.Select(a => a.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)));
            return new(plan, "global::Korda.Orm.Execution.RowMappings<" + args + ">", null);
        }
        var analysis = RowPlanBuilder.Build(row, compilation, location);
        string? requested = PortableTypeIdentity.Closed(row) ? PortableTypeIdentity.FromSymbol(row) : null;
        return terminal && analysis.Error is { } error
            ? new(null, null, Diagnostic.Create(OrmGeneratorDiagnostics.Unmapped, location, error.GetMessage()), requested)
            : new(analysis.Plan, null, analysis.Error, requested,
                SymbolEqualityComparer.Default.Equals(row.ContainingAssembly, compilation.Assembly)
                    ? null : compilation.Assembly.Identity.GetDisplayName());
    }

    internal static bool IsBuiltInRow(INamedTypeSymbol row) => row.Name == "Row" && row.Arity is >= 1 and <= 22
        && row.ContainingType is null && row.ContainingNamespace.ToDisplayString() == "Korda.Orm"
        && row.ContainingAssembly.Name == "Korda.Orm.Contracts";

    private static bool Platform(INamedTypeSymbol type, string metadataName)
    {
        var assembly = type.ContainingAssembly;
        var identity = assembly.Identity;
        return SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, assembly.GetTypeByMetadataName(metadataName)) &&
            PlatformAssemblyIdentityCatalog.Contains(identity.Name, identity.Version.ToString(4), identity.CultureName ?? "",
                string.Concat(identity.PublicKeyToken.Select(value => value.ToString("x2", System.Globalization.CultureInfo.InvariantCulture))), metadataName);
    }

    internal static bool IsSqlArray(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
            type = nullable.TypeArguments[0];
        if (type is not INamedTypeSymbol { MetadataName: "SqlArray`1", Arity: 1 } array ||
            array.ContainingAssembly.Name != "Korda.Orm.Contracts" ||
            !SymbolEqualityComparer.Default.Equals(array.OriginalDefinition, array.ContainingAssembly.GetTypeByMetadataName("Korda.Orm.SqlArray`1")))
            return false;
        var element = array.TypeArguments[0];
        if (element is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullableElement)
            element = nullableElement.TypeArguments[0];
        return element.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_String;
    }

    internal static bool IsScalar(INamedTypeSymbol type)
    {
        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && type.TypeArguments[0] is INamedTypeSymbol value)
            return IsScalar(value);
        return type.SpecialType is SpecialType.System_Boolean or SpecialType.System_SByte or SpecialType.System_Byte
            or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32
            or SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Single or SpecialType.System_Double
            or SpecialType.System_Decimal or SpecialType.System_String or SpecialType.System_DateTime
            || type.ToDisplayString() is "System.Guid" or "System.DateOnly" or "System.TimeOnly" or "System.TimeSpan" or "System.DateTimeOffset"
            || IsSqlArray(type)
            || (type.ToDisplayString() == "System.Numerics.BigInteger" && type.ContainingAssembly.Name == "System.Runtime.Numerics")
            || (type.MetadataName == "NpgsqlRange`1" && type.ContainingNamespace.ToDisplayString() == "NpgsqlTypes" &&
                type.ContainingAssembly.Name == "Npgsql" && type.TypeArguments[0].ToDisplayString() is
                    "int" or "long" or "decimal" or "System.DateOnly" or "System.DateTime" or "System.DateTimeOffset")
            || (type.Name is "IPNetwork" && Platform(type, "System.Net.IPNetwork"))
            || (type.Name == "ImmutableDictionary" && type.TypeArguments.Length == 2 &&
                type.TypeArguments[0].SpecialType == SpecialType.System_String && type.TypeArguments[1].SpecialType == SpecialType.System_String
                && Platform(type, "System.Collections.Immutable.ImmutableDictionary`2"))
            || (type.Name == "SqlRange" && type.TypeArguments.Length == 1 &&
                type.TypeArguments[0].SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64
                && type.ContainingAssembly.Name == "Korda.Orm.AdvancedTypes" &&
                SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, type.ContainingAssembly.GetTypeByMetadataName("Korda.Orm.SqlRange`1")))
            || (type.Arity == 0 && type.Name == "SqlXml" && type.ContainingAssembly.Name == "Korda.Orm.Language" &&
                SymbolEqualityComparer.Default.Equals(type, type.ContainingAssembly.GetTypeByMetadataName("Korda.Orm.SqlXml")))
            || (type.Name is "DynamicRecord" or "SqlTupleId" or "SqlOffsetTime" or "SqlInet" or "JsonText" or "JsonbText" && type.Arity == 0 && type.ContainingType is null &&
                type.ContainingNamespace.ToDisplayString() == "Korda.Orm" && type.ContainingAssembly.Name == "Korda.Orm.Contracts");
    }
}
