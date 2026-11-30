using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Korda.Orm.Generation.Compatibility;
using Korda.Orm.Generation.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Generation.Raw;

internal sealed record CaptureMember(string Owner, string Name, string Alias, string ClrType, string TypeName, string Descriptor);
internal sealed record RawShapePlan(string Shape, string Binding, string Witness, ImmutableArray<CaptureMember> Members);
internal sealed record Candidate(RawShapePlan? Plan, Diagnostic? Error);

internal static class RawBindingPipeline
{
    internal static void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var calls = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => node is InvocationExpressionSyntax call && IsCandidate(call.Expression), Discover)
            .Where(static c => c != null).Select(static (c, _) => c!);
        context.RegisterSourceOutput(calls.Where(static c => c.Error != null), static (output, c) => output.ReportDiagnostic(c.Error!));
        var plans = calls.Where(static c => c.Plan != null).Select(static (c, _) => c.Plan!).Collect();
        var producer = context.CompilationProvider.Select(static (compilation, _) => compilation.Assembly.Identity.GetDisplayName());
        context.RegisterSourceOutput(plans.Combine(producer), static (output, input) =>
        {
            if (input.Left.Length != 0)
                output.AddSource("KordaOrm.RawBindings.g.cs", SourceText.From(RawBinderWriter.Emit(input.Left, input.Right), Encoding.UTF8));
        });
    }

    private static bool IsCandidate(ExpressionSyntax expression)
    {
        var name = expression switch
        {
            MemberAccessExpressionSyntax member => member.Name,
            MemberBindingExpressionSyntax conditional => conditional.Name,
            SimpleNameSyntax simple => simple,
            _ => null
        };
        return name?.Identifier.ValueText is "Command" or "Procedure" or "Add" or "AddRaw" or
            "Execute" or "ExecuteAsync" or "ExecuteScalar" or "ExecuteScalarAsync" or
            "Stream" or "StreamAsync" or "Query" or "QueryAsync" or "QueryMultiple" or "QueryMultipleAsync" or
            "QueryFirst" or "QueryFirstAsync" or "QueryFirstOrDefault" or "QueryFirstOrDefaultAsync" or
            "QuerySingle" or "QuerySingleAsync" or "QuerySingleOrDefault" or "QuerySingleOrDefaultAsync";
    }

    private static Candidate? Discover(GeneratorSyntaxContext context, CancellationToken token)
    {
        if (context.SemanticModel.GetOperation(context.Node, token) is not IInvocationOperation call) return null;
        var target = call.TargetMethod;
        var compilation = context.SemanticModel.Compilation;
        if (target.ContainingAssembly.Name != "Korda.Orm.Execution" || target.ContainingType.Name is not ("RawExecutionExtensions" or "BatchBuilder")
            || target.ContainingType.ContainingNamespace.ToDisplayString() != "Korda.Orm.Execution") return null;
        var arg = call.Arguments.FirstOrDefault(a => a.Parameter?.Name == "parameters" && a.ArgumentKind != ArgumentKind.DefaultValue);
        if (arg == null) return null;
        var value = arg.Value;
        while (value is IConversionOperation { IsImplicit: true, Type.SpecialType: SpecialType.System_Object } conversion) value = conversion.Operand;
        if (value.ConstantValue is { HasValue: true, Value: null } || SymbolEqualityComparer.Default.Equals(value.Type, target.ContainingAssembly.GetTypeByMetadataName("Korda.Orm.Execution.RawParameters"))) return null;
        Candidate Invalid() => new(null, Diagnostic.Create(OrmGeneratorDiagnostics.RawShape, arg.Syntax.GetLocation(),
            "Expected a closed accessible Raw parameter shape. Use RawParameters for explicitly typed values."));
        if (value.Type is not INamedTypeSymbol type || type.SpecialType == SpecialType.System_Object ||
            !PortableTypeIdentity.Closed(type) || !type.IsAnonymousType && !compilation.IsSymbolAccessibleWithin(type, compilation.Assembly))
            return Invalid();

        var members = ImmutableArray.CreateBuilder<CaptureMember>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var overridden = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        for (var current = type; current != null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var member in current.GetMembers().OfType<IPropertySymbol>())
            {
                if (overridden.Contains(member) || !type.IsAnonymousType && member.IsImplicitlyDeclared) continue;
                for (var parent = member.OverriddenProperty; parent != null; parent = parent.OverriddenProperty)
                    overridden.Add(parent);
                bool Attribute(AttributeData a, string name) => a.AttributeClass?.ContainingAssembly.Name == "Korda.Orm.Execution"
                    && a.AttributeClass.ToDisplayString() == "Korda.Orm.Execution." + name;
                if (member.GetAttributes().Any(a => Attribute(a, "DbIgnoreAttribute"))) continue;
                if (member.IsStatic || member.IsIndexer || member.GetMethod == null ||
                    !compilation.IsSymbolAccessibleWithin(member.GetMethod, compilation.Assembly)) return Invalid();
                var attribute = member.GetAttributes().FirstOrDefault(a => Attribute(a, "DbColumnAttribute"));
                var alias = attribute?.ConstructorArguments.FirstOrDefault().Value as string ?? member.Name;
                var descriptor = Descriptor(member.Type, compilation.GetSpecialType(SpecialType.System_DateTime).ContainingAssembly);
                if (descriptor == null || !Identifier(alias) || !names.Add(alias) || attribute?.NamedArguments.Length > 0) return Invalid();
                members.Add(new(type.IsAnonymousType ? "" : PortableTypeIdentity.FromSymbol(current), member.Name, alias,
                    PortableTypeIdentity.FromSymbol(member.Type), member.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), descriptor));
            }
            if (type.IsAnonymousType) break;
        }
        if (members.Count == 0 || members.Select(m => m.Name).Distinct(StringComparer.Ordinal).Count() != members.Count) return Invalid();
        var ordered = type.IsAnonymousType ? members.ToImmutable() : members.OrderBy(m => m.Name, StringComparer.Ordinal).ToImmutableArray();
        var shape = RawBinderWriter.Shape(type, ordered);
        string witness = type.IsAnonymousType ? "new { " + string.Join(", ", ordered.Select(m => "@" + m.Name + " = default(" + m.TypeName + ")!")) + " }"
            : "default(" + type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ")!";
        return new(new(shape, RawBinderWriter.Identity(shape, ordered), witness, ordered), null);
    }

    private static bool Identifier(string name) => name.Length != 0 && (Letter(name[0]) || name[0] == '_')
        && name.All(c => Letter(c) || c is >= '0' and <= '9' || c == '_');
    private static bool Letter(char c) => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z';

    private static string? Descriptor(ITypeSymbol symbol, IAssemblySymbol framework)
    {
        if (symbol is IArrayTypeSymbol { IsSZArray: true, ElementType.SpecialType: SpecialType.System_Byte }) return "NullableBinary";
        if (symbol is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
            return Descriptor(nullable.TypeArguments[0], framework) is { } value ? "Nullable" + value : null;
        return symbol.SpecialType switch
        {
            SpecialType.System_String => "NullableText", SpecialType.System_Boolean => "Boolean",
            SpecialType.System_Int16 => "Int16", SpecialType.System_Int32 => "Int32", SpecialType.System_Int64 => "Int64",
            SpecialType.System_UInt64 => "UInt64", SpecialType.System_Decimal => "Decimal",
            SpecialType.System_Single => "Float32", SpecialType.System_Double => "Float64",
            SpecialType.System_DateTime => "Timestamp",
            _ => SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, framework) ? symbol.ToDisplayString() switch
            {
                "System.DateOnly" => "Date", "System.TimeOnly" => "Time", "System.DateTimeOffset" => "TimestampTz",
                "System.Guid" => "Uuid", _ => null
            } : null
        };
    }
}
