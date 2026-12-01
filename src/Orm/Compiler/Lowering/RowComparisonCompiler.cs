using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class FixedRowComparison
{
    internal static bool IsOperation(string? id) => id is "row.constructor" or "row.compare";

    internal static bool Supports(MethodBinding binding, IMethodSymbol method)
    {
        if (method.TypeArguments.IsEmpty || method.TypeArguments.Any(t => t.SpecialType == SpecialType.None || ScalarValueType.Find(t) is null)) return false;
        if (binding.OperationId == "row.constructor")
            return method.Parameters.Length == method.Arity && method.Parameters.All(p =>
                p.Type is INamedTypeSymbol { MetadataName: "Field`1", ContainingNamespace.Name: "Orm" });
        return method.ContainingType.Name == nameof(RowOperations) &&
            method.Name is "Eq" or "Ne" or "Lt" or "Le" or "Gt" or "Ge" && method.Parameters is [var left, var right] &&
            left.Type is INamedTypeSymbol { Name: "RowExpression" } row && row.Arity == method.Arity &&
            SymbolEqualityComparer.Default.Equals(left.Type, right.Type);
    }
}

internal sealed partial class ScalarFieldCompiler
{
    private Condition RowComparison(ScalarExpressionPlan expression)
    {
        var kind = expression.Invocation.TargetMethod.Name switch
        {
            "Eq" => ComparisonKind.Eq, "Ne" => ComparisonKind.Ne,
            "Lt" => ComparisonKind.Lt, "Le" => ComparisonKind.Le,
            "Gt" => ComparisonKind.Gt, "Ge" => ComparisonKind.Ge,
            _ => throw new InvalidOperationException("Unknown row comparison binding.")
        };
        try
        {
            return RowSemantics.Compare(Row(expression.Operands[0]), ParameterValues.Empty, kind,
                Row(expression.Operands[1]), ParameterValues.Empty);
        }
        catch (KordaOrmException error) when (error.Code is "KORM-QUERY-002" or "KORM-TYPE-001" or "KORM-TYPE-003" or "KORM-TYPE-004")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }

    private RowValueNode Row(ScalarExpressionPlan expression)
    {
        if (expression.Binding.OperationId != "row.constructor")
            throw new InvalidOperationException("A row comparison requires a proved constructor.");
        return RowSemantics.Row([.. expression.Operands.Select(Field)]);

        IField Field(ScalarExpressionPlan child) => child.Invocation.TargetMethod.ReturnType switch
        {
            INamedTypeSymbol { TypeArguments: [{ SpecialType: var carrier }] } => carrier switch
            {
                SpecialType.System_SByte => Leaf(child, SqlTypes.Int8),
                SpecialType.System_Byte => Leaf(child, SqlTypes.UInt8),
                SpecialType.System_Int16 => Leaf(child, SqlTypes.Int16),
                SpecialType.System_UInt16 => Leaf(child, SqlTypes.UInt16),
                SpecialType.System_UInt32 => Leaf(child, SqlTypes.UInt32),
                SpecialType.System_Int32 => Int32(child),
                SpecialType.System_Int64 => Int64(child),
                SpecialType.System_String => Text(child),
                SpecialType.System_Boolean => Leaf(child, SqlTypes.Boolean),
                SpecialType.System_Double => Leaf(child, SqlTypes.Float64),
                SpecialType.System_Decimal => Leaf(child, SqlTypes.Decimal),
                _ => throw new InvalidOperationException("Unknown scalar row component.")
            },
            _ => throw new InvalidOperationException("Expected a typed row field.")
        };
    }
}
