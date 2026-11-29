using System.Collections.Immutable;

namespace Korda.Orm;

// Adapted from the jOOQ 3.21.10 Rollup/Cube/GroupingSets renderers.
// The active dialect writer retains control of expression rendering and bind occurrences.
internal static class GroupingRenderer
{
    internal static void WriteClause(ImmutableArray<SqlNode> keys, ISqlWriter writer, bool distinct = false)
    {
        if (distinct && writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw Unsupported(writer.Profile, "GroupByDistinct");
        foreach (var key in keys.OfType<GroupingNode>())
            Validate(key, keys.Length, writer.Profile);
        writer.Write(distinct ? "GROUP BY DISTINCT " : "GROUP BY ");
        for (int i = 0; i < keys.Length; i++)
        {
            if (i != 0) writer.Write(", ");
            if (keys[i] is GroupingNode group)
                WriteGroup(group, writer);
            else
                writer.Visit(keys[i], 0);
        }
    }

    internal static void WriteIndicator(FunctionNode function, ISqlWriter writer)
    {
        if (function.Function != FunctionId.Grouping || function.Arguments.Length != 1)
            throw new KordaOrmException("KORM-QUERY-001", "Grouping", "GROUPING requires one key.");
        if (writer.Profile.Family is not (DatabaseFamily.PostgreSql or DatabaseFamily.MySql))
            throw Unsupported(writer.Profile, "Grouping");
        writer.Write("GROUPING(");
        writer.Visit(function.Arguments[0], 0);
        writer.Write(")");
    }

    private static void Validate(GroupingNode group, int count, SqlProfile profile)
    {
        if (profile.Family == DatabaseFamily.PostgreSql) return;
        // WITH ROLLUP applies to the entire list on MySQL and MariaDB. A nested
        // or partial rollup must never be changed into a grand total of extra keys.
        if (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb &&
            group.Grouping == GroupingKind.Rollup && count == 1 && group.Sets.All(set => set.Length == 1))
            return;
        throw Unsupported(profile, group.Grouping.ToString());
    }

    private static KordaOrmException Unsupported(SqlProfile profile, string operation) =>
        new("KORM-DIALECT-001", operation, "The grouping form has no equivalent in this profile.") { Profile = profile };

    private static void WriteGroup(GroupingNode group, ISqlWriter writer)
    {
        if (group.Grouping == GroupingKind.Empty)
        {
            writer.Write("()");
            return;
        }
        bool postfix = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        if (!postfix)
            writer.Write(group.Grouping switch
            {
                GroupingKind.Rollup => "ROLLUP(",
                GroupingKind.Cube => "CUBE(",
                GroupingKind.GroupingSets => "GROUPING SETS (",
                _ => throw Unsupported(writer.Profile, "Grouping")
            });

        for (int i = 0; i < group.Sets.Length; ++i)
        {
            if (i != 0) writer.Write(", ");
            var set = group.Sets[i];
            bool wrap = group.Grouping == GroupingKind.GroupingSets || set.Length != 1;
            if (wrap) writer.Write("(");
            for (int j = 0; j < set.Length; ++j)
            {
                if (j != 0) writer.Write(", ");
                writer.Visit(set[j], 0);
            }
            if (wrap) writer.Write(")");
        }
        writer.Write(postfix ? " WITH ROLLUP" : ")");
    }
}
