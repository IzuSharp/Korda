namespace Korda.Orm;

internal static class QuantifiedPatterns
{
    internal static SqlNode LowerArray(PredicateNode pattern, SqlProfile profile)
    {
        var array = pattern.Arguments[1];
        SqlSemanticBuilder.RequireDuplicable(array, "pattern.quantified.array-repeat", profile);
        var names = new ExpansionNames(pattern);
        var alias = names.Take("__korda_patterns_array");
        var output = new ResultColumn(0, "unnest", SqlTypes.NullableText.Descriptor);
        var table = SqlSemanticBuilder.TableFunction(null, TableFunctionKind.Unnest, [array], [output],
            false, null, false, alias, RelationId.Allocate(), "relation.unnest");
        var candidate = new ColumnNode(table.Relation, new([output.Alias]), output.Type);
        var query = ExpansionSelect.From(table, [new(candidate, output.Alias, output.Type)]);
        var folded = Lower(pattern with { Arguments = [pattern.Arguments[0], query] }, profile);
        // A NULL array yields UNKNOWN. UNNEST alone would turn it into an empty relation.
        return new CaseNode(CaseKind.Searched, null, [new(new NullTestNode(array, false), new TruthNode(null))],
            folded, SqlTypes.NullableBoolean.Descriptor, null);
    }

    internal static ScalarSubqueryNode Lower(PredicateNode pattern, SqlProfile profile)
    {
        var query = (QueryNode)pattern.Arguments[1];
        var name = new ExpansionNames(pattern);
        var column = SqlSemanticBuilder.QueryOutputs(query).Single();
        SqlSemanticBuilder.RequireDuplicable(pattern.Arguments[0], "pattern.quantified.left-repeat", profile);
        SelectNode source;
        SqlNode candidate;
        if (profile.Family == DatabaseFamily.MariaDb && QuantifiedComparisons.OuterReferences(query).Count != 0)
        {
            // MariaDB cannot bind outer references through a materialized derived table.
            var simple = QuantifiedComparisons.CorrelatedSource(query, profile);
            source = simple with { OrderBy = [] };
            candidate = simple.Projection[0].Expression;
        }
        else
        {
            var rhs = ExpansionSelect.Derived(query, name.Take("__korda_patterns"));
            source = ExpansionSelect.From(rhs, []);
            candidate = ExpansionSelect.Column(rhs.Relation, column);
        }
        var test = pattern with { Arguments = [pattern.Arguments[0], candidate], Quantifier = PatternQuantifier.One };
        var zero = ExpansionSelect.Number(0);
        var unknown = ExpansionSelect.Number(1);
        var two = ExpansionSelect.Number(2);
        // SQL simple CASE evaluates one predicate per input row. Order FALSE < UNKNOWN < TRUE
        // so MAX/ANY and MIN/ALL propagate UNKNOWN only when no decisive row exists.
        var score = new CaseNode(CaseKind.Simple, test, [new(new TruthNode(true), two), new(new TruthNode(false), zero)],
            unknown, ExpansionSelect.Int, null);
        bool any = pattern.Quantifier == PatternQuantifier.Any;
        var minMax = new FunctionNode(any ? FunctionId.Max : FunctionId.Min, [score], SqlTypes.NullableInt32.Descriptor, null, false);
        var result = new CaseNode(CaseKind.Simple, minMax,
            [new(two, new TruthNode(true)), new(zero, new TruthNode(false)), new(unknown, new TruthNode(null))],
            new TruthNode(!any), ExpansionSelect.Bool, null);
        return new(source with { Projection = [new(result, name.Take("__korda_match"), ExpansionSelect.Bool)] },
            ExpansionSelect.Bool, null);
    }
}
