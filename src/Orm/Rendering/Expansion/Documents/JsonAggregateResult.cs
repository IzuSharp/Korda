namespace Korda.Orm;

// jOOQ JSONArrayAgg and JSONObjectAgg apply their declared result to the completed aggregate.
// A window must remain attached to the aggregate inside the result conversion.
internal sealed class JsonAggregateResult(DialectCapabilitySet capabilities, Action<string>? report) : ExpansionTree
{
    internal static SqlNode Apply(SqlNode root, SqlProfile profile, DialectCapabilitySet capabilities, Action<string>? report) =>
        profile.Family == DatabaseFamily.PostgreSql ? root : new JsonAggregateResult(capabilities, report).Visit(root);

    protected override SqlNode RewriteNode(SqlNode node)
    {
        var result = Children(node);
        if (result is OverNode { Function: CastNode { Value: AggregateCallNode inner } conversion } over &&
            node is OverNode { Function: AggregateCallNode { Returning: not null } })
            return conversion with { Value = over with { Function = inner, ResultType = inner.ResultType } };
        if (result is WindowCallNode { Function: CastNode { Value: AggregateCallNode windowed } cast } window &&
            node is WindowCallNode { Function: AggregateCallNode { Returning: not null } })
            return cast with { Value = window with { Function = windowed, ResultType = windowed.ResultType } };
        if (result is not AggregateCallNode { Operation: AggregateId.JsonArrayAgg or AggregateId.JsonObjectAgg,
                Returning: { } type } aggregate || !JsonConstructorResult.Supports(type))
            return result;
        const string rule = "json.aggregate.returning";
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", "aggregate-document", rule, ExpansionPhase.BeforeDialect))
            return result;
        var value = aggregate with { Returning = null, ResultType = Sql.NullableJsonType.Descriptor };
        report?.Invoke(rule);
        return type.Id == SqlTypes.Text.Descriptor.Id ? new CastNode(value, type, null) : value;
    }
}
