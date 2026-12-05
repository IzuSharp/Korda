using System.Collections.Immutable;

namespace Korda.Orm;

internal static partial class DmlValidator
{
    // Structural policy for the pinned single-target profiles. Dialect writers retain spelling and layout.
    internal static SqlNode ValidateProfile(SqlNode statement, SqlProfile profile)
    {
        Dictionary<SqlNode, SqlNode>? physical = null;
        Visit(statement, root: true, topLevelDefinition: false);
        return physical is null ? statement : new ResolvedConflicts(physical).Visit(statement);

        void Visit(SqlNode node, bool root, bool topLevelDefinition)
        {
            if (node is CteDefinitionNode { Body: DmlNode } definition &&
                (profile.Family != DatabaseFamily.PostgreSql || !topLevelDefinition || definition.Recursive ||
                 definition.Materialization != CteMaterialization.Default))
                throw Unsupported(profile, "KORM-DIALECT-001", "DmlCteTopLevel", "Cte.Body");

            if (node is InsertNode { Conflict: { } conflict } insert && conflict.Assignments.Any(a => !a.OmittedKeys.IsEmpty))
            {
                var resolved = ResolveExcludedKeys(insert, conflict, profile);
                physical ??= new(ReferenceEqualityComparer.Instance);
                physical[insert] = resolved;
                node = resolved;
            }
            if (node is InsertNode or UpdateNode or DeleteNode)
                CheckProfile((DmlNode)node, profile);
            foreach (var child in Children(node))
                Visit(child, root: false, topLevelDefinition: root && child is CteDefinitionNode);
        }
    }

    private static void CheckProfile(DmlNode node, SqlProfile profile)
    {
        if (node is UpdateNode or DeleteNode) MutationTail.ValidateProfile(node, profile);
        if (node is DeleteNode { Using.IsEmpty: false, Returning: { } output } limited && MutationTail.KeySelection(limited, profile))
        {
            foreach (var item in output.Items)
            {
                // The bounded deletion moves USING inside the key selector. Recheck the result
                // with just the target and its own subqueries; lexical CTEs were validated at finalization.
                var ctes = Descendants(item.Expression).OfType<CteReferenceNode>().Select(cte => cte.Cte).ToImmutableHashSet();
                try { QueryValidator.ValidateExpression(item.Expression, [limited.Target.Relation], ctes, "Delete.Returning"); }
                catch (KordaOrmException error) when (error.Code == "KORM-SCOPE-001")
                {
                    throw Unsupported(profile, "KORM-DIALECT-005", "DeleteLimitSourceReturning", "Delete.Returning");
                }
            }
        }
        var family = profile.Family;
        bool duplicateKey = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        if (!Ctes(node).IsEmpty && (family == DatabaseFamily.MariaDb || family == DatabaseFamily.MySql && node is InsertNode))
            throw Unsupported(profile, "KORM-DIALECT-001", "MutationWith", "With");

        if (Returning(node) is { } returning)
        {
            bool unsupported = family == DatabaseFamily.MySql || family == DatabaseFamily.MariaDb &&
                (node is UpdateNode || node is DeleteNode { Using.IsEmpty: false });
            if (unsupported)
                throw Unsupported(profile, "KORM-DIALECT-005", node.Kind + "Returning", "Returning");
            if (family is DatabaseFamily.Sqlite or DatabaseFamily.MariaDb)
                foreach (var item in returning.Items)
                {
                    if (QueryExpressions.ContainsAggregate(item.Expression) || QueryExpressions.ContainsWindow(item.Expression))
                        throw Unsupported(profile, "KORM-DIALECT-005", "AggregateOrWindowReturning", "Returning");
                    if (family == DatabaseFamily.Sqlite && Descendants(item.Expression, enterQueries: false).Any(expression =>
                        expression is ColumnNode column && column.Relation != returning.Target))
                        throw Unsupported(profile, "KORM-DIALECT-005", "NonTargetRelation", "Returning");
                }
        }

        if (node is DeleteNode { Using.IsEmpty: false } && family == DatabaseFamily.Sqlite)
            throw Unsupported(profile, "KORM-DIALECT-001", "DeleteUsing", "Delete.Using");
        if (node is InsertNode { Columns.Length: > 1 } values)
            DistinctTargets(values.Columns.Select(column => DmlColumnNames.Key(column.Name.Segments[0], family)), "InsertInto",
                PostgreSqlDmlNames.For(profile, "Insert.Columns"));
        if (node is UpdateNode update && duplicateKey)
            CheckOldRowReferences(ScalarAssignments(update.Assignments, profile), profile, "Set");
        if (node is UpdateNode { Assignments: not [AssignmentNode] } namedUpdate && !duplicateKey)
            DistinctTargets(namedUpdate.Assignments.SelectMany(AssignedColumns)
                .Select(column => DmlColumnNames.Key(column.Name.Segments[0], family)), "Set",
                PostgreSqlDmlNames.For(profile, "Update.Assignments"));
        if (node is InsertNode { Conflict: { } conflict } insert)
            CheckConflictProfile(insert, conflict, profile);
    }

    private static void CheckConflictProfile(InsertNode insert, ConflictNode conflict, SqlProfile profile)
    {
        var target = conflict.Target;
        if (profile.Family is DatabaseFamily.Sqlite or DatabaseFamily.PostgreSql && conflict.Assignments.Length > 1)
            DistinctTargets(conflict.Assignments.Select(a => DmlColumnNames.Key(a.Target.Name.Segments[0], profile.Family)),
                "OnConflict", PostgreSqlDmlNames.For(profile, "Insert.Conflict.Assignments"));
        if (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            if (target.Kind != ConflictTargetKind.AnyUniqueKey || conflict.Action != ConflictAction.DoUpdate ||
                target.Predicate is not null || conflict.UpdateWhere is not null)
                throw Unsupported(profile, "KORM-DIALECT-004", "AnyUniqueKeyUpdate", "Insert.Conflict");
            if (profile.Family == DatabaseFamily.MySql && insert.Source is not ValuesSource &&
                conflict.Assignments.Any(a => Descendants(a.Value).Any(n => n is ExcludedNode)))
                throw Unsupported(profile, "KORM-DIALECT-004", "ExcludedRequiresValues", "Insert.Conflict.Assignments");
            CheckOldRowReferences(conflict.Assignments, profile, "OnConflict");
            return;
        }

        if (target.Kind == ConflictTargetKind.Constraint && profile.Family == DatabaseFamily.Sqlite ||
            target.Kind == ConflictTargetKind.AnyUniqueKey && conflict.Action == ConflictAction.DoUpdate)
            throw Unsupported(profile, "KORM-DIALECT-004", "ConflictTarget", "Insert.Conflict.Target");
        if (target.Kind == ConflictTargetKind.Columns)
        {
            string Key(string name) => DmlColumnNames.Key(name, profile.Family);
            var names = DistinctTargets(target.Columns.Select(column => Key(column.Name.Segments[0])), "OnConflict",
                PostgreSqlDmlNames.For(profile, "Insert.Conflict.Target"));
            if (insert.Target.Keys.IsEmpty) return;
            KordaOrmException? unresolved = null;
            foreach (var key in insert.Target.Keys)
            {
                if (key.Columns.Length != names.Count || key.IsPartial && target.Predicate is null) continue;
                try
                {
                    if (names.SetEquals(key.Columns.Select(Key))) return;
                }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-003" && error.Operation == "IdentifierLength")
                {
                    // A later, independently matching unique key can admit this target.
                    unresolved = error;
                }
            }
            throw unresolved ?? Unsupported(profile, "KORM-DIALECT-004", "ConflictKey", "Insert.Conflict.Target");
        }
    }

    // Row-valued SELECT must be evaluated once per target row. Never duplicate a general
    // query across output columns: volatile expressions, cardinality and locks are observable.
    internal static IEnumerable<AssignmentNode> ScalarAssignments(IEnumerable<UpdateAssignment> assignments, SqlProfile profile)
    {
        foreach (var assignment in assignments)
        {
            if (assignment is AssignmentNode scalar)
            {
                yield return scalar;
                continue;
            }
            var row = (RowAssignmentNode)assignment;
            var columns = AssignedColumns(row).ToArray();
            if (row.Value is RowValueNode values)
                for (int i = 0; i < columns.Length; i++)
                    yield return new(columns[i], values.Items[i]);
            else if (columns.Length == 1)
                yield return new(columns[0], row.Value);
            else if (row.Value is SelectNode { From: null, Where: null, Having: null, Qualify: null,
                Joins.IsEmpty: true, GroupBy.IsEmpty: true, Windows.IsEmpty: true, OrderBy.IsEmpty: true,
                Limit: null, Offset: null, Ctes.IsEmpty: true, Seek: null, LockClause: null,
                Distinct.Kind: SelectDistinctKind.All } select &&
                select.Projection.All(item => item.Expression is ParameterNode or LiteralNode))
            {
                for (int i = 0; i < columns.Length; i++)
                    yield return new(columns[i], select.Projection[i].Expression);
            }
            else throw Unsupported(profile, "KORM-DIALECT-001", "UpdateRowQuerySingleEvaluation", "Update.Assignments");
        }
    }

    private static HashSet<string> DistinctTargets(IEnumerable<string> names, string operation,
        IEqualityComparer<string>? comparer = null)
    {
        var seen = new HashSet<string>(comparer ?? StringComparer.Ordinal);
        if (comparer is PostgreSqlDmlNames postgres && postgres.HasCertainDuplicate(names))
            throw Duplicate();
        foreach (var name in names)
            if (!seen.Add(name)) throw Duplicate();
        return seen;

        KordaOrmException Duplicate() => Invalid(operation, "Target column occurs more than once.");
    }

    private static void CheckOldRowReferences(IEnumerable<AssignmentNode> assignments, SqlProfile profile, string operation)
    {
        var writes = assignments.ToArray();
        if (writes.Length < 2) return;
        var targets = writes.Select(a => DmlColumnNames.Key(a.Target.Name.Segments[0], profile.Family)).ToArray();
        var written = DistinctTargets(targets, operation);
        for (int i = 0; i < writes.Length; i++)
        {
            var own = writes[i].Target;
            Check(writes[i].Value, $"Assignments[{i}].Value");
            void Check(SqlNode node, string path)
            {
                if (node is ColumnNode read && read.Relation == own.Relation)
                {
                    var name = DmlColumnNames.Key(read.Name.Segments[0], profile.Family);
                    if (name != targets[i] && written.Contains(name))
                        throw new KordaOrmException("KORM-DIALECT-007", "OldRowAssignments",
                            $"Assignment to '{own.Name.Segments[0]}' reads another assigned column '{read.Name.Segments[0]}' under non-simultaneous update semantics.")
                            { Profile = profile, ExpressionPath = path };
                }
                int childIndex = 0;
                foreach (var child in Children(node)) Check(child, $"{path}[{childIndex++}]");
            }
        }
    }

    internal static KordaOrmException Unsupported(SqlProfile profile, string code, string feature, string path) =>
        new(code, feature, code switch
        {
            "KORM-DIALECT-004" => $"Conflict policy '{feature}' cannot preserve its declared target on '{profile.Family}'.",
            "KORM-DIALECT-005" => $"RETURNING form '{feature}' is not supported by profile '{profile.Family}'.",
            _ => $"Feature '{feature}' is not supported by profile '{profile.Family}'."
        }) { Profile = profile, ExpressionPath = path };

    private static IEnumerable<SqlNode> Descendants(SqlNode root, bool enterQueries = true)
    {
        yield return root;
        if (!enterQueries && root is QueryNode) yield break;
        foreach (var child in Children(root))
            foreach (var descendant in Descendants(child, enterQueries))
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
                foreach (var term in update.OrderBy) yield return term.Expression;
                if (update.Limit is { } updateLimit) yield return updateLimit;
                break;
            case DeleteNode delete:
                foreach (var source in delete.Using)
                    yield return source;
                if (delete.Where is { } deleteWhere)
                    yield return deleteWhere;
                foreach (var term in delete.OrderBy) yield return term.Expression;
                if (delete.Limit is { } deleteLimit) yield return deleteLimit;
                break;
        }
        if (Returning(mutation) is { } result)
            foreach (var item in result.Items)
                yield return item.Expression;
    }
}
