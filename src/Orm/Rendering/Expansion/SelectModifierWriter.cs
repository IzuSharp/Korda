// Based on the clause positions in jOOQ 3.21.10 SelectQueryImpl.accept0 (Apache-2.0).
namespace Korda.Orm;

internal static class SelectModifierWriter
{
    internal static void RequireMovable(QueryNode query, SqlProfile profile)
    {
        if (query.SelectOption is not null || query is SelectNode { Hint: not null })
            throw ExpansionSelect.Unsupported(profile, "select.fixed-text-through-derived");
    }

    internal static void WriteOption(QueryNode query, ISqlWriter writer, int precedence)
    {
        var option = query.SelectOption!;
        CheckProfile(option, writer.Profile);
        writer.Visit(query with { SelectOption = null }, precedence);
        writer.Write(" ");
        writer.Write(option.Text);
    }

    internal static void WriteHintedBlock(SelectNode select, ISqlWriter writer)
    {
        var hint = select.Hint!;
        CheckProfile(hint, writer.Profile);
        if (select.Qualify is not null || select.Seek is not null || select.LimitPercent)
            throw ExpansionSelect.Unsupported(writer.Profile, "select.hint-needs-lowering");
        writer.Write("SELECT ");
        writer.Write(hint.Text);
        writer.Write(" ");
        if (select.Distinct.Kind == SelectDistinctKind.On)
        {
            if (writer.Profile.Family != DatabaseFamily.PostgreSql)
                throw ExpansionSelect.Unsupported(writer.Profile, "distinct-on.needs-lowering");
            writer.Write("DISTINCT ON (");
            for (int i = 0; i < select.Distinct.Keys.Length; i++)
            {
                if (i > 0) writer.Write(", ");
                writer.Visit(select.Distinct.Keys[i], 0);
            }
            writer.Write(") ");
        }
        else if (select.Distinct.Kind == SelectDistinctKind.Distinct) writer.Write("DISTINCT ");
        for (int i = 0; i < select.Projection.Length; i++)
        {
            if (i > 0) writer.Write(", ");
            var item = select.Projection[i];
            writer.Visit(SqlSemanticBuilder.Unalias(item.Expression), 0);
            writer.Write(" AS ");
            writer.Write(writer.Quote(new([item.Alias])));
        }
        Clause(" FROM ", select.From);
        foreach (var join in select.Joins) JoinClauseWriter.Write(join, writer);
        Clause(" WHERE ", select.Where);
        if (!select.GroupBy.IsEmpty)
        {
            writer.Write(" ");
            GroupingRenderer.WriteClause(select.GroupBy, writer, select.GroupByDistinct);
        }
        Clause(" HAVING ", select.Having);
        WindowSpecificationWriter.WriteDefinitions(select.Windows, writer);
        for (int i = 0; i < select.OrderBy.Length; i++)
        {
            writer.Write(i == 0 ? " ORDER BY " : ", ");
            WindowSpecificationWriter.Sort(select.OrderBy[i], boundedRange: false, writer);
        }
        QueryTailWriter.Write(select.Limit, select.Offset, select.LimitWithTies, writer);
        ExpansionSqlWriter.WriteLock(select, writer);

        void Clause(string keyword, SqlNode? node)
        {
            if (node is null) return;
            writer.Write(keyword);
            writer.Visit(node, 0);
        }
    }

    private static void CheckProfile(FixedSelectText text, SqlProfile profile)
    {
        if (text.Profile != profile) throw ExpansionSelect.Unsupported(profile, "select.fixed-text-profile");
    }
}
