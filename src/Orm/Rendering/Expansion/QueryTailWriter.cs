namespace Korda.Orm;

internal static class QueryTailWriter
{
    internal static SqlNode Constrain(SqlNode value, bool percent = false) => value is ParameterNode input
        ? input with { Constraint = percent ? ParameterValueConstraint.PercentageInt32 :
            input.Type.Id.Value == "int64" ? ParameterValueConstraint.NonNegativeInt64 : ParameterValueConstraint.NonNegativeInt32 }
        : value;

    internal static void Operand(SqlNode value, ISqlWriter writer, bool percent = false)
    {
        if (Constrain(value, percent) is ParameterNode p)
            writer.Write(writer.NextParameter(p.Slot, -1, p.Type, p.Constraint));
        else writer.Visit(value, 0);
    }

    internal static void Write(SqlNode? limit, SqlNode? offset, bool withTies, ISqlWriter writer)
    {
        if (withTies)
        {
            if (writer.Profile.Family is not (DatabaseFamily.PostgreSql or DatabaseFamily.MariaDb))
                throw ExpansionSelect.Unsupported(writer.Profile, "fetch.ties-needs-ranking");
            if (offset is not null)
            {
                writer.Write(" OFFSET ");
                Operand(offset, writer);
                writer.Write(" ROWS");
            }
            writer.Write(" FETCH FIRST ");
            Operand(limit!, writer);
            writer.Write(" ROWS WITH TIES");
            return;
        }
        if (limit is not null)
        {
            writer.Write(" LIMIT ");
            Operand(limit, writer);
        }
        if (offset is null) return;
        if (limit is null && writer.Profile.Family != DatabaseFamily.PostgreSql)
            writer.Write(writer.Profile.Family == DatabaseFamily.Sqlite ? " LIMIT -1" : " LIMIT 18446744073709551615");
        writer.Write(" OFFSET ");
        Operand(offset, writer);
    }
}
