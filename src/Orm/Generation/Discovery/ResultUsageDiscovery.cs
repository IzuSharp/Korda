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
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Generation.Discovery;

internal sealed record ResultDemand(RowPlan? Plan, string? BuiltInRegistrar, Diagnostic? Error, string? RequestedIdentity = null);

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

    internal static ResultDemand? Usage(GeneratorSyntaxContext context, CancellationToken cancellation)
    {
        var model = context.SemanticModel;
        if (context.Node is GenericNameSyntax name)
        {
            if (model.GetSymbolInfo(name, cancellation).Symbol is INamedTypeSymbol row && IsBuiltInRow(row)
                && PortableTypeIdentity.Closed(row))
                return Demand(row, model.Compilation, name.GetLocation(), false);
            return null;
        }

        if (model.GetOperation(context.Node, cancellation) is not IInvocationOperation invocation)
            return null;
        if (ResultType(invocation.TargetMethod) is not INamedTypeSymbol result ||
            !PortableTypeIdentity.Closed(result) || IsScalar(result)) return null;
        return Demand(result, model.Compilation, invocation.Syntax.GetLocation(), true);
    }

    internal static ITypeSymbol? ResultType(IMethodSymbol called)
    {
        if (called.TypeArguments.Length != 1) return null;
        var target = called.ReducedFrom ?? called;
        var owner = target.ContainingType;
        string method = target.Name;
        bool mapped = (owner.ContainingAssembly.Name, owner.ToDisplayString()) switch
        {
            ("Korda.Orm.Language", "Korda.Orm.Sql") => method == "Project",
            ("Korda.Orm.Execution", "Korda.Orm.Execution.RawExecutionExtensions") => RawMethods.Contains(method),
            ("Korda.Orm.Execution", "Korda.Orm.Execution.ResultReader") => GridMethods.Contains(method),
            ("Korda.Orm.Execution", "Korda.Orm.Execution.QueryExecutionExtensions") =>
                target.Parameters.Length > 0 && target.Parameters[0].Type is INamedTypeSymbol receiver &&
                receiver.OriginalDefinition.ToDisplayString() is ("Korda.Orm.Query<T>" or "Korda.Orm.BoundCommand<T>" or "Korda.Orm.RenderedTemplate<T>") &&
                !target.Parameters.Any(p => p.Type is INamedTypeSymbol type &&
                    type.OriginalDefinition.ToDisplayString() == "Korda.Orm.Execution.CompiledMapping<T>"),
            _ => false
        };
        return mapped ? called.TypeArguments[0] : null;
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
            : new(analysis.Plan, null, analysis.Error, requested);
    }

    internal static bool IsBuiltInRow(INamedTypeSymbol row) => row.Name == "Row" && row.Arity is >= 1 and <= 22
        && row.ContainingType is null && row.ContainingNamespace.ToDisplayString() == "Korda.Orm"
        && row.ContainingAssembly.Name == "Korda.Orm.Contracts";

    internal static bool IsScalar(INamedTypeSymbol type)
    {
        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && type.TypeArguments[0] is INamedTypeSymbol value)
            return IsScalar(value);
        return type.SpecialType is SpecialType.System_Boolean or SpecialType.System_Int16 or SpecialType.System_Int32
            or SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Single or SpecialType.System_Double
            or SpecialType.System_Decimal or SpecialType.System_String or SpecialType.System_DateTime
            || type.ToDisplayString() is "System.Guid" or "System.DateOnly" or "System.TimeOnly" or "System.DateTimeOffset"
            || (type.Name == "DynamicRecord" && type.ContainingAssembly.Name == "Korda.Orm.Contracts");
    }
}
