using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Generation.Compatibility;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class RowMappingProof
{
    internal static bool Matches(IMethodSymbol method) => method is { Name: nameof(ExtendedRowOperations.Mapping),
        ContainingType.Name: nameof(ExtendedRowOperations), ContainingAssembly.Name: "Korda.Orm.Language",
        Parameters: [_, { Type: INamedTypeSymbol { Name: "SqlRowMapping", Arity: 2 } }] };

    internal static bool Positional(IMethodSymbol method) => method is { Name: nameof(Sql.RowField),
        ContainingType.Name: nameof(Sql), ContainingAssembly.Name: "Korda.Orm.Language",
        Parameters: [{ Type: INamedTypeSymbol { Name: "RowExpression", IsGenericType: true } }] };

    internal static bool RuntimeDegree(IMethodSymbol method) => method is { Name: nameof(Sql.RowField),
        ContainingType.Name: nameof(Sql), ContainingAssembly.Name: "Korda.Orm.Language",
        Parameters: [{ Type.Name: nameof(RowExpressionN) }] };

    internal static string? Identity(IInvocationOperation call, out string reason)
    {
        reason = "ORMPC004";
        if (call.Arguments.Single(a => a.Parameter?.Ordinal == 1).Value is not IObjectCreationOperation
            { Constructor.ContainingType: { Name: "SqlRowMapping", ContainingAssembly.Name: "Korda.Orm.Language" },
              Arguments: [var input], Initializer: null }) return null;
        var target = call.TargetMethod.TypeArguments[^1];
        string expected = PortableTypeIdentity.FromSymbol(target);
        if (input.Value.ConstantValue is { HasValue: true, Value: string literal })
        {
            if (literal == expected) return literal;
            reason = "ORMPC014";
            return null;
        }
        if (input.Value is IPropertyReferenceOperation { Property: { Name: nameof(ClrTypeIdentity.CanonicalName),
                ContainingType: { Name: nameof(ClrTypeIdentity), ContainingAssembly.Name: "Korda.Orm.Contracts" } },
            Instance: IInvocationOperation { TargetMethod: { Name: nameof(ClrTypeIdentity.FromRuntime), IsStatic: true,
                ContainingType: { Name: nameof(ClrTypeIdentity), ContainingAssembly.Name: "Korda.Orm.Contracts" } },
                Arguments: [{ Value: ITypeOfOperation typeOf }] } })
        {
            if (SymbolEqualityComparer.Default.Equals(typeOf.TypeOperand, target)) return expected;
            reason = "ORMPC014";
        }
        return null;
    }

    internal static bool Prove(IInvocationOperation call, NestedMemberPlan nested, KnownMethodMatcher matcher, out string reason)
    {
        reason = "ORMPC014";
        bool variable = RuntimeDegree(call.TargetMethod);
        if (Positional(call.TargetMethod) || variable)
        {
            if (call.Type is not INamedTypeSymbol { TypeArguments: [var carrier] } ||
                PortableTypeIdentity.FromSymbol(carrier) != nested.ElementIdentity) return false;
        }
        else if (Identity(call, out reason) != nested.ElementIdentity) return false;
        reason = "ORMPC004";
        if (nested.Kind != "RequiredRow" || (variable ? !nested.VariableRecord : nested.Row is null) ||
            call.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value is not IInvocationOperation row ||
            matcher.Match(row.TargetMethod).Binding?.OperationId != "row.constructor" || row.TargetMethod.Name != nameof(Sql.Row))
            return false;
        ImmutableArray<IOperation> cells;
        if (row.TargetMethod.Parameters is [{ Type: var sequence }] && FixedRowComparison.FieldSequence(sequence) is not null)
        {
            if (FixedRowComparison.SequenceElements(row.Arguments.Single().Value) is not { } elements) return false;
            cells = elements;
        }
        else cells = [.. row.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value)];
        if (cells.IsEmpty || !variable && cells.Length != nested.Row!.Members.Length) { reason = "ORMPC014"; return false; }
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < cells.Length; i++)
        {
            if (FixedRowComparison.UnwrapField(cells[i]) is not IInvocationOperation field ||
                field.Type is not INamedTypeSymbol { Name: "Field", TypeArguments: [var type] }) return false;
            string alias = FormattableString.Invariant($"Value{i + 1}");
            if (matcher.Match(field.TargetMethod).Binding?.OperationId == "metadata.a01.field.as")
            {
                if (field.Arguments.Single(a => a.Parameter?.Ordinal == 1).Value.ConstantValue is not { HasValue: true, Value: string name })
                    return false;
                alias = name;
            }
            if (!names.Add(alias)) { reason = "ORMPC014"; return false; }
            if (variable) continue;
            var members = nested.Row!.Members;
            var member = nested.Positional ? members[i] : members.SingleOrDefault(m => m.Alias == alias);
            if (member is null || member.Nested is not null || member.ConversionId is not null ||
                member.ClrIdentity != PortableTypeIdentity.FromSymbol(type)) { reason = "ORMPC014"; return false; }
        }
        return true;
    }
}
