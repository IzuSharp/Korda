using System.Collections.Immutable;

namespace Korda.Orm;

// jOOQ 3.21.10 ArrayTable.emulateArray and ArrayOfValues render a finite bag with UNION ALL.
internal static class FiniteUnnest
{
    internal static bool Matches(TableFunctionNode table) =>
        !table.Lateral && table.Operation == TableFunctionKind.Unnest &&
        table.Arguments is [FunctionNode { Function: FunctionId.Array } array] &&
        array.Arguments.All(IsIndependent);

    private static bool IsIndependent(SqlNode value) =>
        value is not (QueryNode or ColumnNode) &&
        !QueryExpressions.IsAggregate(value) && !QueryExpressions.IsWindow(value) &&
        QueryExpressions.Children(value).All(IsIndependent);

    internal static DerivedTableNode Lower(TableFunctionNode table)
    {
        var values = ((FunctionNode)table.Arguments[0]).Arguments;
        var column = table.Columns[0];
        var rows = new QueryNode[Math.Max(1, values.Length)];
        for (int i = 0; i < rows.Length; i++)
        {
            var value = values.IsEmpty ? new LiteralNode(new TypedLiteral.NullValue(), column.Type) : values[i];
            var cast = Sql.ValuesCell(value, column);
            var cells = ImmutableArray.CreateBuilder<ProjectionItem>(table.Columns.Length);
            cells.Add(new(cast, column.Alias, column.Type));
            if (table.WithOrdinality)
            {
                var ordinal = table.Columns[1];
                var position = new LiteralNode(new TypedLiteral.IntegerValue(i + 1L), ordinal.Type);
                cells.Add(new(Sql.ValuesCell(position, ordinal), ordinal.Alias, ordinal.Type));
            }
            rows[i] = ExpansionSelect.From(null, cells.MoveToImmutable(), values.IsEmpty ? SqlSemanticBuilder.Truth(false) : null);
        }
        return new(Sql.UnionValueRows(rows), table.Relation, table.Alias) { Columns = ResultShape.Flat(table.Columns) };
    }
}
