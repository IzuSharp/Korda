using System.Collections.Immutable;

namespace Korda.Orm;

internal static partial class DmlValidator
{
    // Structural policy for the pinned single-target profiles. Dialect writers retain spelling and layout.
    internal static void ValidateProfile(SqlNode statement, SqlProfile profile)
    {
        Visit(statement, root: true, topLevelDefinition: false);

        void Visit(SqlNode node, bool root, bool topLevelDefinition)
        {
            if (node is CteDefinitionNode { Body: DmlNode } definition &&
                (profile.Family != DatabaseFamily.PostgreSql || !topLevelDefinition || definition.Recursive ||
                 definition.Materialization != CteMaterialization.Default))
                throw Unsupported(profile, "KORM-DIALECT-001", "DmlCteTopLevel");

            if (node is InsertNode or UpdateNode or DeleteNode)
                CheckProfile((DmlNode)node, profile);
            foreach (var child in Children(node))
                Visit(child, root: false, topLevelDefinition: root && child is CteDefinitionNode);
        }
    }

    private static void CheckProfile(DmlNode node, SqlProfile profile)
    {
        var family = profile.Family;
        bool duplicateKey = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        if (!Ctes(node).IsEmpty && (family == DatabaseFamily.MariaDb || family == DatabaseFamily.MySql && node is InsertNode))
            throw Unsupported(profile, "KORM-DIALECT-001", "MutationWith");

        if (Returning(node) is { } returning)
        {
            bool unsupported = family == DatabaseFamily.MySql || family == DatabaseFamily.MariaDb &&
                (node is UpdateNode || node is DeleteNode { Using.IsEmpty: false });
            if (unsupported)
                throw Unsupported(profile, "KORM-DIALECT-005", node.Kind + "Returning");
            if (family == DatabaseFamily.Sqlite)
                foreach (var item in returning.Items)
                    foreach (var expression in Descendants(item.Expression))
                    {
                        if (expression is ColumnNode column && column.Relation != returning.Target)
                            throw Unsupported(profile, "KORM-DIALECT-005", "NonTargetRelation");
                        if (expression is AggregateCallNode or WindowCallNode or OverNode ||
                            expression is NamedFunctionNode { Category: FunctionCategory.Aggregate or FunctionCategory.Window } ||
                            expression is FunctionNode { Function: FunctionId.Count or FunctionId.Avg or FunctionId.Sum or FunctionId.Min or FunctionId.Max })
                            throw Unsupported(profile, "KORM-DIALECT-005", "AggregateOrWindowReturning");
                    }
        }

        if (node is DeleteNode { Using.IsEmpty: false } && family == DatabaseFamily.Sqlite)
            throw Unsupported(profile, "KORM-DIALECT-001", "DeleteUsing");
        if (node is UpdateNode update && duplicateKey)
            CheckOldRowReferences(update.Assignments, profile);
        if (node is InsertNode { Conflict: { } conflict } insert)
            CheckConflictProfile(insert, conflict, profile);
    }

    private static void CheckConflictProfile(InsertNode insert, ConflictNode conflict, SqlProfile profile)
    {
        var target = conflict.Target;
        if (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            if (target.Kind != ConflictTargetKind.AnyUniqueKey || conflict.Action != ConflictAction.DoUpdate ||
                target.Predicate is not null || conflict.UpdateWhere is not null)
                throw Unsupported(profile, "KORM-DIALECT-004", "AnyUniqueKeyUpdate");
            if (profile.Family == DatabaseFamily.MySql && insert.Source is not ValuesSource &&
                conflict.Assignments.Any(a => Descendants(a.Value).Any(n => n is ExcludedNode)))
                throw Unsupported(profile, "KORM-DIALECT-004", "ExcludedRequiresValues");
            CheckOldRowReferences(conflict.Assignments, profile);
            return;
        }

        if (target.Kind == ConflictTargetKind.Constraint && profile.Family == DatabaseFamily.Sqlite ||
            target.Kind == ConflictTargetKind.AnyUniqueKey && conflict.Action == ConflictAction.DoUpdate)
            throw Unsupported(profile, "KORM-DIALECT-004", "ConflictTarget");
        if (target.Kind == ConflictTargetKind.Columns && !insert.Target.Keys.IsEmpty)
        {
            var names = target.Columns.Select(column => column.Name.Segments[0]).ToHashSet(StringComparer.Ordinal);
            if (!insert.Target.Keys.Any(key => names.SetEquals(key.Columns) && (!key.IsPartial || target.Predicate is not null)))
                throw Unsupported(profile, "KORM-DIALECT-004", "ConflictKey");
        }
    }

    private static void CheckOldRowReferences(ImmutableArray<AssignmentNode> assignments, SqlProfile profile)
    {
        var written = assignments.Select(a => a.Target.Name.Segments[0]).ToHashSet(StringComparer.Ordinal);
        foreach (var assignment in assignments)
        {
            var own = assignment.Target;
            foreach (var read in Descendants(assignment.Value).OfType<ColumnNode>())
                if (read.Relation == own.Relation && read.Name.Segments[0] != own.Name.Segments[0] &&
                    written.Contains(read.Name.Segments[0]))
                    throw Unsupported(profile, "KORM-DIALECT-007", "OldRowAssignments");
        }
    }

    private static KordaOrmException Unsupported(SqlProfile profile, string code, string feature) =>
        new(code, feature, $"{feature} is unavailable for {profile.Family}.") { Profile = profile };

    private static IEnumerable<SqlNode> Descendants(SqlNode root)
    {
        yield return root;
        foreach (var child in Children(root))
            foreach (var descendant in Descendants(child))
                yield return descendant;
    }

    internal static IEnumerable<SqlNode> Children(SqlNode node)
    {
        if (node is not (InsertNode or UpdateNode or DeleteNode))
        {
            foreach (var child in QueryExpressions.Children(node))
                yield return child;
            yield break;
        }
        var mutation = (DmlNode)node;
        foreach (var cte in Ctes(mutation))
            yield return cte;
        switch (mutation)
        {
            case InsertNode insert:
                if (insert.Source is ValuesSource values)
                    foreach (var row in values.Rows)
                        foreach (var expression in row)
                            yield return expression;
                if (insert.Source is QuerySource query)
                    yield return query.Query;
                if (insert.Conflict is { } conflict)
                {
                    if (conflict.Target.Predicate is { } index)
                        yield return index;
                    foreach (var assignment in conflict.Assignments)
                        yield return assignment.Value;
                    if (conflict.UpdateWhere is { } predicate)
                        yield return predicate;
                }
                break;
            case UpdateNode update:
                foreach (var assignment in update.Assignments)
                    yield return assignment.Value;
                foreach (var from in update.From)
                    yield return from;
                if (update.Where is { } updateWhere)
                    yield return updateWhere;
                break;
            case DeleteNode delete:
                foreach (var source in delete.Using)
                    yield return source;
                if (delete.Where is { } deleteWhere)
                    yield return deleteWhere;
                break;
        }
        if (Returning(mutation) is { } result)
            foreach (var item in result.Items)
                yield return item.Expression;
    }
}
