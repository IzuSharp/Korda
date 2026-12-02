using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonScalarScope
{
    // Case conversion and COALESCE can use qualified input columns inside a lazy SQL default.
    internal static bool IsColumnExpression(SqlNode? value)
    {
        if (value is ColumnNode) return true;
        if (value is not FunctionNode { Distinct: false, ConversionId: null } function ||
            function.ResultType.Id.Value != "text") return false;
        bool hasColumn = false;
        foreach (var argument in function.Arguments)
        {
            if (argument is LiteralNode or ParameterNode) continue;
            if (!IsColumnExpression(argument)) return false;
            hasColumn = true;
        }
        return hasColumn && function.Function switch
        {
            FunctionId.Upper or FunctionId.Lower => function.Arguments.Length == 1,
            FunctionId.Coalesce => function.Arguments.Length >= 2,
            _ => false
        };
    }

    internal static string Prefix(JsonConstructionNode node, ISqlWriter writer, Func<KordaOrmException> unsupported)
    {
        HashSet<string>? qualifiers = null;
        if (node.Arguments.Length != 0 && node.Arguments[0] is ColumnNode input && writer is RenderContext context &&
            context.Scope.UnqualifiedTarget != input.Relation)
            (qualifiers ??= new(StringComparer.OrdinalIgnoreCase)).Add(context.Scope.Relation(input.Relation).Segments[0]);
        Visit(node.OnEmpty.DefaultValue);
        Visit(node.OnError.DefaultValue);
        if (qualifiers is null) return "";

        string prefix = "";
        for (int i = 0; qualifiers.Contains(prefix + "j") || qualifiers.Contains(prefix + "f") ||
             qualifiers.Contains(prefix + "s") || qualifiers.Contains(prefix + "k") || qualifiers.Contains(prefix + "status"); i++)
            prefix = "q" + i.ToString(CultureInfo.InvariantCulture);
        return prefix;

        void Visit(SqlNode? value)
        {
            if (value is ColumnNode column)
            {
                if (column.ConversionId is not null || writer is not RenderContext context ||
                    context.Scope.UnqualifiedTarget == column.Relation)
                    throw unsupported();
                (qualifiers ??= new(StringComparer.OrdinalIgnoreCase)).Add(context.Scope.Relation(column.Relation).Segments[0]);
            }
            else if (value is FunctionNode function && IsColumnExpression(function))
            {
                foreach (var argument in function.Arguments) Visit(argument);
            }
        }
    }
}
