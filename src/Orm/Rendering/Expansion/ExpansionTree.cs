namespace Korda.Orm;

// These private emitter nodes have already had their semantic operands lowered.
internal class ExpansionTree : SqlTreeRewriter
{
    protected override SqlNode Unknown(SqlNode node) => node switch
    {
        SqliteStatisticPart or ProductFold or ProductCollection or MariaProductResult
            or ProductGroupNumber or ProductRowFactor or SqliteProductKey => node,
        _ => base.Unknown(node)
    };
}
