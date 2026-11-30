using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Korda.Orm.Generation.Compatibility;
using Korda.Orm.Generation.Diagnostics;
using Korda.Orm.Generation.Emission;
using Korda.Orm.Generation.Model;
using Korda.Orm.Schema;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Korda.Orm.Generation.Analysis;

internal static class SchemaMappingContextBuilder
{
    private static readonly SymbolDisplayFormat NullableType = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions |
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    // Binding declarations runs no user code. Match source or metadata definitions in the
    // actual target so two projects declaring the same generated name retain distinct identities.
    internal static (SchemaMappingContext? Context, Diagnostic? Error) Bind(SchemaSnapshot snapshot,
        ImmutableArray<GeneratedSource> declarations, Microsoft.CodeAnalysis.Compilation compilation, Location location, CancellationToken cancellation)
    {
        var parseOptions = compilation.SyntaxTrees.FirstOrDefault()?.Options as CSharpParseOptions;
        var trees = declarations.Select(src => CSharpSyntaxTree.ParseText(src.Text, parseOptions,
            src.HintName, cancellationToken: cancellation)).ToArray();
        var target = compilation.AddSyntaxTrees(trees);
        var plan = SchemaPlanBuilder.Build(snapshot);
        var sqlType = target.GetTypeByMetadataName("Korda.Orm.SqlType`1");
        foreach (var tree in trees)
        {
            var model = target.GetSemanticModel(tree);
            foreach (var call in tree.GetRoot(cancellation).DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (call.Expression is not GenericNameSyntax { Identifier.ValueText: "Refine" } refine) continue;
                var carrier = model.GetTypeInfo(refine.TypeArgumentList.Arguments[0], cancellation).Type;
                var value = call.ArgumentList.Arguments[0].Expression;
                var member = model.GetSymbolInfo(value, cancellation).Symbol;
                var declared = member switch
                {
                    IFieldSymbol { IsStatic: true } f => f.Type as INamedTypeSymbol,
                    IPropertySymbol { IsStatic: true, GetMethod: { } getter } p
                        when target.IsSymbolAccessibleWithin(getter, target.Assembly) => p.Type as INamedTypeSymbol,
                    _ => null
                };
                if (sqlType is null || declared is null || carrier is null || carrier.TypeKind == TypeKind.Error ||
                    !SymbolEqualityComparer.Default.Equals(sqlType, declared.OriginalDefinition) ||
                    !SymbolEqualityComparer.Default.Equals(carrier, declared.TypeArguments[0]))
                    return (null, Diagnostic.Create(OrmGeneratorDiagnostics.Conversion, location,
                        "Expected an accessible static SqlType with the declared CLR carrier: " + value));
                bool nullable = call.ArgumentList.Arguments[2].Expression.IsKind(SyntaxKind.TrueLiteralExpression);
                var arg = declared.TypeArguments[0];
                bool allowsNull = arg.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
                    (arg.IsReferenceType && arg.NullableAnnotation != NullableAnnotation.NotAnnotated);
                if (nullable && !allowsNull)
                    return (null, Diagnostic.Create(OrmGeneratorDiagnostics.Nullability, location,
                        "A nullable column requires an explicitly nullable static binding: " + value));
            }
        }
        if (!snapshot.Generation.GenerateMappings) return (null, null);
        var rowPlans = ImmutableArray.CreateBuilder<RowPlan>();
        foreach (var table in plan.Tables)
        {
            cancellation.ThrowIfCancellationRequested();
            string metadataName = plan.Namespace.Replace("@", "") + ".Rows." + table.Name.TrimStart('@');
            var type = target.Assembly.GetTypeByMetadataName(metadataName);
            if (type is null)
                return (null, Diagnostic.Create(OrmGeneratorDiagnostics.Alias, location, "Schema row is ambiguous: " + metadataName));
            string rowIdentity = PortableTypeIdentity.FromSymbol(type);
            var members = ImmutableArray.CreateBuilder<MemberPlan>();
            var columns = table.Columns.OrderBy(c => c.Name.TrimStart('@'), StringComparer.Ordinal).ToArray();
            foreach (var column in columns)
            {
                string name = column.Name.TrimStart('@');
                var property = type.GetMembers(name).OfType<IPropertySymbol>().Single();
                if (!PortableTypeIdentity.Closed(property.Type))
                    return (null, Diagnostic.Create(OrmGeneratorDiagnostics.Conversion, location,
                        "Unresolved row carrier for " + column.Column.Id.Value));
                var cs = property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                var annotation = property.Type.ToDisplayString(NullableType);
                members.Add(new(name, column.Column.Name, annotation, cs, PortableTypeIdentity.FromSymbol(property.Type),
                    rowIdentity, column.Column.Nullable, column.Codec));
            }
            var byId = columns.Select((column, index) => (column, index)).ToDictionary(p => p.column.Column.Id, p => p.index);
            var constructor = new ConstructorPlan(table.Columns.Select(c => byId[c.Column.Id]).ToImmutableArray(), []);
            rowPlans.Add(new(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), metadataName, rowIdentity,
                members.ToImmutable(), constructor));
        }
        return (new(SchemaSnapshotCodec.Fingerprint(snapshot), rowPlans.ToImmutable()), null);
    }
}
