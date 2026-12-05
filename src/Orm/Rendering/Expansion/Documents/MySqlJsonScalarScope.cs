using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonScalarScope
{
    // Fallback references must keep their original qualifier inside the generated scalar SELECT.
    internal static bool IsColumnExpression(SqlNode? value)
    {
        if (value is ColumnNode) return true;
        if (value is CaseNode { CaseKind: CaseKind.Searched, Operand: null, ConversionId: null } searched)
            return (searched.ResultType.Id.Value == "text" || searched.ResultType == Sql.NullableJsonType.Descriptor) &&
                searched.Branches.Length != 0 &&
                searched.Branches.All(arm => Predicate(arm.Test) && Operand(arm.Result)) &&
                (searched.Else is null || Operand(searched.Else));
        if (value is ScalarSubqueryNode { ResultType.Id.Value: "text", ConversionId: null, Query: SelectNode select })
            return select is { From: TableNode, Projection: [{ Expression: ColumnNode }], Where: not null,
                Joins.IsEmpty: true, GroupBy.IsEmpty: true, Having: null, Windows.IsEmpty: true, Qualify: null,
                OrderBy.IsEmpty: true, Offset: null, Ctes.IsEmpty: true, LockClause: null, Seek: null, Hint: null,
                LimitPercent: false, LimitWithTies: false, Distinct.Kind: SelectDistinctKind.All } &&
                Predicate(select.Where) && RelationalValidator.ProvesAtMostOne(select, requireNonNullKeyValues: true);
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

    private static bool Operand(SqlNode value) => value is ColumnNode or ParameterNode or LiteralNode;

    private static bool Predicate(SqlNode value) => value switch
    {
        CompareNode compare => Operand(compare.Left) && Operand(compare.Right),
        JunctionNode junction => Predicate(junction.Left) && Predicate(junction.Right),
        _ => false
    };

    internal static string Prefix(JsonConstructionNode node, ISqlWriter writer, Func<KordaOrmException> unsupported, JsonConstructionNode? constructed = null)
    {
        HashSet<string>? qualifiers = null;
        if (node.Arguments.Length != 0 && node.Arguments[0] is ColumnNode input && writer is RenderContext context &&
            context.Scope.UnqualifiedTarget != input.Relation)
            (qualifiers ??= new(StringComparer.OrdinalIgnoreCase)).Add(context.Scope.Relation(input.Relation).Segments[0]);
        if (constructed is not null) Visit(constructed);
        if (node.Arguments.Length == 2 && node.Arguments[1] is ColumnNode path)
            Visit(path);
        if (IsColumnExpression(node.OnEmpty.DefaultValue)) Visit(node.OnEmpty.DefaultValue!);
        if (IsColumnExpression(node.OnError.DefaultValue)) Visit(node.OnError.DefaultValue!);
        if (qualifiers is null) return "";

        string prefix = "";
        for (int i = 0; qualifiers.Contains(prefix + "j") || qualifiers.Contains(prefix + "f") ||
             qualifiers.Contains(prefix + "s") || qualifiers.Contains(prefix + "k") || qualifiers.Contains(prefix + "status") ||
             qualifiers.Contains(prefix + "k_document_input") || qualifiers.Contains(prefix + "bytequarters") || qualifiers.Contains(prefix + "byteoffsets") || qualifiers.Contains(prefix + "byteedges"); i++)
            prefix = "q" + i.ToString(CultureInfo.InvariantCulture);
        return prefix;

        void Visit(SqlNode value, ScopeFrame? scope = null)
        {
            if (value is ColumnNode column)
            {
                if (column.ConversionId is not null || writer is not RenderContext context)
                    throw unsupported();
                scope ??= context.Scope;
                if (scope.UnqualifiedTarget == column.Relation) throw unsupported();
                (qualifiers ??= new(StringComparer.OrdinalIgnoreCase)).Add(scope.Relation(column.Relation).Segments[0]);
                return;
            }
            if (value is SelectNode select)
            {
                if (writer is not RenderContext context) throw unsupported();
                scope = ScopeFrame.Enter(select, scope ?? context.Scope, writer.Profile);
            }
            foreach (var child in QueryExpressions.Children(value)) Visit(child, scope);
        }
    }
}
