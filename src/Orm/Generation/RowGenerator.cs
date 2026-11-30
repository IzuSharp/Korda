using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Korda.Orm.Generation.Compatibility;
using Korda.Orm.Generation.Discovery;
using Korda.Orm.Generation.Emission;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Generation;

/// <summary>Generates static ORM mappings and roots the registrars required by the consumer.</summary>
[Generator(LanguageNames.CSharp)]
public sealed partial class RowGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var registrations = context.CompilationProvider.Select(
            static (compilation, cancellation) => ReferencedMappingResolver.Resolve(compilation, cancellation));
        var explicitRows = context.SyntaxProvider.ForAttributeWithMetadataName("Korda.Orm.Execution.DbRowAttribute",
            static (node, _) => node is TypeDeclarationSyntax,
            static (ctx, _) => ctx.Attributes.Any(a => a.AttributeClass?.ContainingAssembly.Name == "Korda.Orm.Execution")
                ? ResultUsageDiscovery.Demand((INamedTypeSymbol)ctx.TargetSymbol, ctx.SemanticModel.Compilation,
                    ctx.TargetNode.GetLocation(), false) : null)
            .Where(static item => item is not null).Select(static (item, _) => item!);
        var usage = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax or GenericNameSyntax { Identifier.ValueText: "Row" },
            ResultUsageDiscovery.Usage)
            .SelectMany(static (items, _) => items);
        var hints = context.CompilationProvider.Select(ResultUsageDiscovery.Hints)
            .Combine(context.CompilationProvider.Select(GenericRowDemandGraph.Resolve))
            .Select(static (input, _) => input.Left.AddRange(input.Right));
        var demands = explicitRows.Collect().Combine(usage.Collect()).Combine(hints)
            .Select(static (all, _) => all.Left.Left.AddRange(all.Left.Right).AddRange(all.Right));

        context.RegisterSourceOutput(registrations, static (output, resolved) =>
        {
            foreach (var error in resolved.Errors) output.ReportDiagnostic(error);
        });
        var bindings = demands.Combine(registrations);
        context.RegisterSourceOutput(bindings, static (output, input) =>
        {
            foreach (var demand in input.Left)
                if (demand.Error is not null && (demand.RequestedIdentity is null ||
                    !input.Right.Rows.Contains(demand.RequestedIdentity)))
                    output.ReportDiagnostic(demand.Error);
        });
        var rows = bindings.SelectMany(static (input, _) => input.Left
            .Where(d => d.Plan is { } plan && !input.Right.Rows.Contains(plan.ClrIdentity))
            .GroupBy(d => d.Plan!.ClrIdentity, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(group => new RowOutput(group.First().Plan!, group.First().BuiltInRegistrar, group.First().ExternalProducer)).ToImmutableArray())
            .WithComparer(RowOutputComparer.Instance).WithTrackingName("KordaRowOutput");
        context.RegisterSourceOutput(rows, static (output, row) =>
        {
            var plan = row.Plan;
            string name = MappingIdentity.HashName(plan.MetadataName);
            string source = row.BuiltInRegistrar is null ? RowFactoryWriter.Emit(plan, row.ExternalProducer)
                : $"[assembly: global::Korda.Orm.Execution.CompiledRow(typeof({plan.TypeName}), typeof({row.BuiltInRegistrar}), \"{MappingIdentity.Compute(plan)}\")]\n";
            output.AddSource("Row_" + name + ".g.cs", SourceText.From(source, Encoding.UTF8));
        });
        var localRoots = rows.Select(static (row, _) => row.BuiltInRegistrar ??
            "global::Korda.Orm.Generated." + RowFactoryWriter.RegistrarName(row.Plan, row.ExternalProducer)).Collect();
        context.RegisterSourceOutput(registrations.Combine(localRoots), static (output, sources) =>
        {
            var all = sources.Left.Registrars.Concat(sources.Right).Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal).ToImmutableArray();
            if (!all.IsEmpty)
                output.AddSource("KordaOrm.Registration.g.cs", RegistrationWriter.Emit(all));
        });
        SchemaInputPipeline.Initialize(context);
        InitializeRaw(context);
    }

    private sealed record RowOutput(RowPlan Plan, string? BuiltInRegistrar, string? ExternalProducer);

    private sealed class RowOutputComparer : IEqualityComparer<RowOutput>
    {
        internal static RowOutputComparer Instance { get; } = new();
        public bool Equals(RowOutput? a, RowOutput? b) => ReferenceEquals(a, b) || (a is not null && b is not null
            && a.BuiltInRegistrar == b.BuiltInRegistrar && a.ExternalProducer == b.ExternalProducer && a.Plan.TypeName == b.Plan.TypeName
            && a.Plan.MetadataName == b.Plan.MetadataName && a.Plan.ClrIdentity == b.Plan.ClrIdentity
            && a.Plan.Members.SequenceEqual(b.Plan.Members) && a.Plan.Constructor.Parameters.SequenceEqual(b.Plan.Constructor.Parameters)
            && a.Plan.Constructor.Assignments.SequenceEqual(b.Plan.Constructor.Assignments));
        public int GetHashCode(RowOutput row) => StringComparer.Ordinal.GetHashCode(row.Plan.ClrIdentity);
    }

    static partial void InitializeRaw(IncrementalGeneratorInitializationContext context);
}
