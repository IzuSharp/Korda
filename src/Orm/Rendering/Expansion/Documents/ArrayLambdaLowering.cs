using System.Collections.Immutable;

namespace Korda.Orm;

// Independent PostgreSQL form of jOOQ 3.21.10 Tools.arrayTransform,
// ArrayMap/ArrayFilter and Array{Any,All,None}Match.accept, commit
// 3c58109e7ab69772de75e640852935ee7e284177. Materialize the input expression
// logically once; ordinality belongs to the input, including NULL elements.
internal static class ArrayLambdaLowering
{
    internal static SqlNode Lower(FunctionNode function, ExpansionNames names, SqlProfile profile)
    {
        if (profile.Family != DatabaseFamily.PostgreSql)
            throw ExpansionSelect.Unsupported(profile, "array.sql-type");
        if (function.Arguments is not [var array, SQLLambdaNode { Parameters: [var variable] } lambda] ||
            SqlSemanticBuilder.RelationalFieldType(array) is not { } type)
            throw new KordaOrmException("KORM-MODEL-001", "ArrayLambda", "Expected one typed array and a one-argument SQL lambda.");
        var input = new ProjectionItem(array, names.Take("array_value"), type);
        var source = ExpansionSelect.Derived(ExpansionSelect.From(null, [input]), names.Take("array_input"));
        var value = ExpansionSelect.Column(source.Relation, input);
        var elementName = names.Take("array_element");
        var ordinalName = names.Take("array_ordinal");
        var element = new ResultColumn(0, elementName, variable.Type);
        var ordinal = new ResultColumn(1, ordinalName, SqlTypes.Int64.Descriptor);
        var unnest = SqlSemanticBuilder.TableFunction(null, TableFunctionKind.Unnest, [value], [element, ordinal],
            true, ordinalName, true, names.Take("array_items"), RelationId.Allocate(), "array.unnest-ordinality");
        var cell = SqlSemanticBuilder.Column(unnest.Relation, new([elementName]), variable.Type);
        var order = SqlSemanticBuilder.Column(unnest.Relation, new([ordinalName]), ordinal.Type);
        var body = new Substitute(variable.Id, cell).Visit(lambda.Body);
        var id = function.Function;
        SqlNode result;
        if (id is FunctionId.ArrayMap or FunctionId.ArrayFilter)
        {
            var item = id == FunctionId.ArrayMap ? body : cell;
            var itemType = id == FunctionId.ArrayMap ? lambda.ResultType : variable.Type;
            var projection = new ProjectionItem(item, names.Take("array_result"), itemType);
            var query = ExpansionSelect.From(unnest, [projection], id == FunctionId.ArrayFilter ? body : null)
                with { OrderBy = [new(order, SortDirection.Ascending, NullOrder.Unspecified)] };
            result = SqlSemanticBuilder.Function(FunctionId.Array, [query], function.ResultType, null, false);
        }
        else if (id is FunctionId.ArrayAnyMatch or FunctionId.ArrayAllMatch or FunctionId.ArrayNoneMatch)
        {
            var predicate = id == FunctionId.ArrayAllMatch ? SqlSemanticBuilder.Not(body) : body;
            var one = new ProjectionItem(ExpansionSelect.Number(1), names.Take("matched"), SqlTypes.Int32.Descriptor);
            var exists = SqlSemanticBuilder.Exists(ExpansionSelect.From(unnest, [one], predicate));
            result = id == FunctionId.ArrayAnyMatch ? exists : SqlSemanticBuilder.Not(exists);
        }
        else throw new KordaOrmException("KORM-MODEL-001", "ArrayLambda", "Unknown array transformation.");
        var check = SqlSemanticBuilder.Case(CaseKind.Searched, null,
            [new(SqlSemanticBuilder.NullTest(value, false), SqlSemanticBuilder.Literal(new TypedLiteral.NullValue(), function.ResultType))],
            result, function.ResultType, null);
        var outer = ExpansionSelect.From(source, [new(check, names.Take("array_value_result"), function.ResultType)]);
        return SqlSemanticBuilder.ScalarSubquery(outer, function.ResultType, null);
    }

    private sealed class Substitute(SqlVariableId variable, ColumnNode value) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node) =>
            node is SqlVariableNode v && v.Id == variable ? value : Children(node);
    }
}
