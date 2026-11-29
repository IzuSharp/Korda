namespace Korda.Orm;

internal static class SubqueryWriter
{
    internal static void Scalar(ScalarSubqueryNode node, ISqlWriter writer)
    {
        RelationalValidator.ValidateProfile(node, writer.Profile);
        writer.Write("(");
        writer.Visit(node.Query, 0);
        writer.Write(")");
    }

    internal static void Exists(ExistsNode node, ISqlWriter writer)
    {
        writer.Write("EXISTS (");
        writer.Visit(node.Query, 0);
        writer.Write(")");
    }
}
