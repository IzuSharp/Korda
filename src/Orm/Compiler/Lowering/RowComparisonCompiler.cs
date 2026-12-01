using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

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
        return RowSemantics.Compare(Row(expression.Operands[0]), ParameterValues.Empty, kind,
            Row(expression.Operands[1]), ParameterValues.Empty);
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
