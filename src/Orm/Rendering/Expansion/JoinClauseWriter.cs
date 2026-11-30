using System.Collections.Immutable;

namespace Korda.Orm;

// jOOQ 3.21.10 JoinTable condition placement at 3c58109e7ab69772de75e640852935ee7e284177.
// Emit one complete join using the active writer's bindings for both relations and predicates.
internal static class JoinClauseWriter
{
    internal static void CheckOptions(JoinNode join, SqlProfile profile)
    {
        if (join.Hint is not null) throw ExpansionSelect.Unsupported(profile, "join.requested-algorithm");
        if (!join.LeftPartition.IsEmpty || !join.RightPartition.IsEmpty)
            throw ExpansionSelect.Unsupported(profile, "join.partitioned-outer");
    }

    internal static void WriteGroup(JoinedRelationNode group, ISqlWriter writer)
    {
        if (group.Filter is not null) throw ExpansionSelect.Unsupported(writer.Profile, "table.filter.requires-derived-scope");
        writer.Write("(");
        writer.Visit(group.Left, 0);
        writer.Visit(group.Join, 0);
        writer.Write(")");
    }

    internal static void Write(JoinNode join, ISqlWriter writer)
    {
        var profile = writer.Profile;
        CheckOptions(join, profile);
        bool mysql = profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        bool natural = SqlSemanticBuilder.NaturalJoinKind(join.JoinKind);
        if (join.JoinKind is JoinKind.NaturalFull or JoinKind.Full && mysql)
            throw ExpansionSelect.Unsupported(profile, "join.full");
        if (join.JoinKind == JoinKind.Straight && !mysql)
            throw ExpansionSelect.Unsupported(profile, "join.straight");
        bool unqualified = natural || join.JoinKind == JoinKind.Cross;
        var constraint = join.Constraint;
        if (unqualified && (join.On is not null || constraint is not null) ||
            !unqualified && (join.On is null) == (constraint is null))
            throw new KordaOrmException("KORM-QUERY-002", "Join", "The join kind and qualification disagree.");
        string syntax = join.JoinKind switch
        {
            JoinKind.Inner => " JOIN ", JoinKind.Left => " LEFT JOIN ", JoinKind.Right => " RIGHT JOIN ",
            JoinKind.Full => " FULL JOIN ", JoinKind.Cross => " CROSS JOIN ", JoinKind.Straight => " STRAIGHT_JOIN ",
            JoinKind.NaturalInner => " NATURAL JOIN ", JoinKind.NaturalLeft => " NATURAL LEFT JOIN ",
            JoinKind.NaturalRight => " NATURAL RIGHT JOIN ", JoinKind.NaturalFull => " NATURAL FULL JOIN ",
            JoinKind.LateralInner or JoinKind.LateralLeft => Lateral(),
            _ => throw ExpansionSelect.Unsupported(profile, "join.requires-lowering")
        };
        writer.Write(syntax);
        if (join.JoinKind is JoinKind.LateralInner or JoinKind.LateralLeft && join.Right is SqlFragmentTableNode fragment)
        {
            // LATERAL qualifies a derived SELECT, never a bare physical table name.
            writer.Write("(SELECT ");
            for (int i = 0; i < fragment.Shape.Columns.Length; i++)
            {
                if (i > 0) writer.Write(", ");
                writer.Write(writer.Quote(new([fragment.Alias, fragment.Shape.Columns[i].Alias])));
            }
            writer.Write(" FROM ");
            writer.Visit(fragment, 0);
            writer.Write(") AS " + writer.Quote(new([fragment.Alias])));
        }
        else writer.Visit(join.Right, 0);
        if (unqualified) return;
        if (constraint?.Constraint == RelationJoinConstraint.Using)
        {
            if (constraint.Using.IsEmpty)
                throw new KordaOrmException("KORM-QUERY-002", "Join.Using", "USING requires a common column.");
            writer.Write(" USING (");
            for (int i = 0; i < constraint.Using.Length; i++)
            {
                if (i != 0) writer.Write(", ");
                writer.Write(writer.Quote(new([constraint.Using[i].Name.Segments[^1]])));
            }
            writer.Write(")");
            return;
        }
        var on = join.On ?? constraint?.Predicate ??
            throw new KordaOrmException("KORM-QUERY-002", "Join.On", "An ordered key declaration requires its resolved ON predicate.");
        writer.Write(" ON ");
        writer.Visit(on, 0);

        string Lateral()
        {
            var left = join.JoinKind == JoinKind.LateralLeft;
            // Native table functions receive the left scope implicitly. MySQL disallows
            // an explicit LATERAL prefix for JSON_TABLE, and the PG JSON_TABLE rewrite
            // controls its own derived-table LATERAL token.
            if (join.Right is RelationDecorationNode { Lateral: true } or TableFunctionNode or JsonTableNode or XmlTableNode or TableNode or CteReferenceNode ||
                join.Right is DerivedTableNode or JoinedRelationNode && Independent(join.Right))
                return left ? " LEFT JOIN " : " JOIN ";
            if (join.Right is JoinedRelationNode) throw ExpansionSelect.Unsupported(profile, "join.correlated-transparent-group");
            if (profile.Family is DatabaseFamily.PostgreSql or DatabaseFamily.MySql)
                return left ? " LEFT JOIN LATERAL " : " JOIN LATERAL ";
            throw ExpansionSelect.Unsupported(profile, "join.lateral-derived");
        }
    }

    internal static bool Independent(SqlNode source)
    {
        var references = ImmutableHashSet.CreateBuilder<CteId>();
        bool opaque = false;
        var seen = new HashSet<SqlNode>(ReferenceEqualityComparer.Instance);
        void Gather(SqlNode node)
        {
            if (!seen.Add(node)) return;
            if (node is CteReferenceNode cte) references.Add(cte.Cte);
            if (node is SqlFragmentNode) opaque = true;
            foreach (var child in QueryExpressions.Children(node)) Gather(child);
        }
        Gather(source);
        if (opaque) return false;
        try
        {
            QueryValidator.ValidateSourceBindings(source, [], references.ToImmutable(), "Apply.Right");
            return true;
        }
        catch (KordaOrmException e) when (e.Code == "KORM-SCOPE-001") { return false; }
    }
}
