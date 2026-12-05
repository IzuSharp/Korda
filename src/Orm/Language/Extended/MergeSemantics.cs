using System.Collections.Immutable;

namespace Korda.Orm;

internal static partial class SqlSemanticBuilder
{
    internal static MergeInsert MergeInsertRow(ImmutableArray<ColumnNode> columns, ImmutableArray<SqlNode> values,
        ImmutableArray<SqlTypeDescriptor> types, ColumnNode? identity, OverridingIdentity mode)
    {
        DmlValidator.RequireRow(columns, types, "MergeInsert");
        if (values.Length != columns.Length)
            throw DmlValidator.Invalid("MergeInsert", "The value expressions must match the declared columns.");
        if (mode != OverridingIdentity.Default && (identity is null || !columns.Any(c =>
            c.Relation == identity.Relation && c.Name.Segments[0] == identity.Name.Segments[0])))
            throw DmlValidator.Invalid("MergeIdentity", "The overridden identity must be in the supplied target list.");
        return new(columns, values, false, mode);
    }

    internal static MergeNode AppendMergeClause(MergeNode merge, MergeClause clause)
    {
        if (merge.Clauses.Any(previous => previous.Match == clause.Match && previous.Condition is null))
            throw DmlValidator.Invalid("Merge", "A preceding unconditional clause already handles this match kind.");
        CheckMergeAction(merge.Target, clause);
        return merge with { Clauses = merge.Clauses.Add(clause) };
    }

    internal static void CheckMergeAction(TableNode target, MergeClause clause)
    {
        switch (clause)
        {
            case { Action: MergeDoNothing }:
            case { Match: MergeMatchKind.Matched or MergeMatchKind.NotMatchedBySource, Action: MergeDelete }:
                return;
            case { Match: MergeMatchKind.Matched or MergeMatchKind.NotMatchedBySource,
                Action: MergeUpdate { Assignments.IsEmpty: false } update }:
                DmlValidator.Assignments(target, update.Assignments, "MergeUpdate");
                return;
            case { Match: MergeMatchKind.NotMatchedByTarget, Action: MergeInsert insert }:
                if (insert.DefaultValues && insert.Columns.IsEmpty && insert.Values.IsEmpty &&
                    insert.Override == OverridingIdentity.Default)
                    return;
                if (!insert.DefaultValues && !insert.Columns.IsEmpty && insert.Columns.Length == insert.Values.Length)
                {
                    var used = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var column in insert.Columns)
                        if (column.Relation != target.Relation || !used.Add(column.Name.Segments[0]))
                            throw DmlValidator.Invalid("MergeInsert", "Expected unique columns from the target.");
                    return;
                }
                break;
        }
        throw DmlValidator.Invalid("Merge", "This match kind does not accept the selected action and payload.");
    }

    // MergeImpl.deleteWhere at jOOQ 3.21.10 inserts the independent delete predicate before the update.
    internal static MergeNode MergeDeleteWhere(MergeNode merge, SqlNode predicate)
    {
        if (merge.Clauses.IsEmpty || merge.Clauses[^1] is not { Action: MergeUpdate } update)
            throw DmlValidator.Invalid("DeleteWhere", "The previous clause must be a matched or by-source UPDATE.");
        return merge with { Clauses = merge.Clauses.Insert(merge.Clauses.Length - 1, new(update.Match, predicate, new MergeDelete())) };
    }
}

internal static partial class DmlValidator
{
    static partial void ValidateMerge(MergeNode node, ImmutableHashSet<CteId> visibleCtes, string path, ref bool validated)
    {
        var merge = node;
        var ctes = QueryValidator.ValidateCtes(merge.Ctes, visibleCtes, path);
        var source = QueryValidator.ValidateSource(merge.Source, [], ctes, path + ".Using");
        var target = merge.Target;
        if (source.Relation == target.Relation || source.Alias == (target.Alias ?? target.Name.Segments[^1]))
            throw new KordaOrmException("KORM-SCOPE-002", "Merge", "Use distinct source and target relation aliases.")
                { ExpressionPath = path + ".Using" };
        var both = ImmutableHashSet.Create(target.Relation, source.Relation);
        Check(merge.On, both, path + ".On");
        if (merge.Clauses.IsEmpty)
            throw Invalid("Merge", "At least one complete action is required.");
        var closed = new HashSet<MergeMatchKind>();
        for (var i = 0; i < merge.Clauses.Length; i++)
        {
            var clause = merge.Clauses[i];
            var clausePath = $"{path}.When[{i}]";
            if (closed.Contains(clause.Match))
                throw Invalid("Merge", "A MERGE action is unreachable.");
            if (clause.Condition is null) closed.Add(clause.Match);
            SqlSemanticBuilder.CheckMergeAction(target, clause);
            var scope = clause.Match switch
            {
                MergeMatchKind.NotMatchedByTarget => ImmutableHashSet.Create(source.Relation),
                MergeMatchKind.NotMatchedBySource => ImmutableHashSet.Create(target.Relation),
                _ => both
            };
            if (clause.Condition is { } predicate) Check(predicate, scope, clausePath);
            foreach (var value in MergeValues(clause))
                Check(value, scope, clausePath, allowRootDefault: true);
        }

        if (merge.Returning is { } returning)
        {
            bool sourceMayBeAbsent = merge.Clauses.Any(c => c.Match == MergeMatchKind.NotMatchedBySource && c.Action is not MergeDoNothing);
            foreach (var item in returning.Items)
            {
                Check(item.Expression, both, path + ".Returning");
                if (sourceMayBeAbsent && item.Type.Nullability != SqlNullability.Nullable &&
                    Reads(item.Expression, source.Relation))
                    throw Invalid("MergeReturning", "A source absent from a returned image requires an explicitly nullable projection.");
            }
        }
        validated = true;

        void Check(SqlNode expression, ImmutableHashSet<RelationId> scope, string at, bool allowRootDefault = false)
        {
            QueryValidator.ValidateExpression(expression, scope, ctes, at, allowRootDefault: allowRootDefault);
            if (QueryExpressions.ContainsAggregate(expression) || QueryExpressions.ContainsWindow(expression))
                throw new KordaOrmException("KORM-QUERY-001", "Merge", "Aggregate or window is outside a query.") { ExpressionPath = at };
        }
    }

    private static bool Reads(SqlNode expression, RelationId relation) =>
        expression is ColumnNode column && column.Relation == relation || QueryExpressions.Children(expression).Any(child => Reads(child, relation));

    internal static IEnumerable<SqlNode> MergeValues(MergeClause clause) => clause.Action switch
    {
        MergeUpdate update => update.Assignments.Select(a => a.Value),
        MergeInsert insert => insert.Values,
        _ => []
    };

    internal static bool IsPostgreSql18(SqlProfile profile)
    {
        if (profile.Family != DatabaseFamily.PostgreSql || profile.MinimumVersion.Major != 18) return false;
        Version minimum = Normalize(profile.MinimumVersion), maximum = Normalize(profile.MaximumExclusive);
        return minimum < maximum && maximum <= new Version(19, 0, 0, 0);

        static Version Normalize(Version version) =>
            new(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
    }

    internal static void RequireMergeProfile(SqlProfile profile, ImmutableArray<CteDefinitionNode> ctes = default)
    {
        if (!IsPostgreSql18(profile))
            throw Unsupported(profile, "KORM-DIALECT-001", "Merge", "Merge");
        if (!ctes.IsDefaultOrEmpty && ctes.Any(cte => cte.UsesRecursiveKeyword))
            throw Unsupported(profile, "KORM-DIALECT-001", "Merge.Recursive", "Merge.Ctes");
    }
}

internal static partial class QueryExpressions
{
    static partial void MergeChildren(MergeNode node, ref IEnumerable<SqlNode>? children) => children = Enumerate(node);

    private static IEnumerable<SqlNode> Enumerate(MergeNode node)
    {
        foreach (var definition in node.Ctes) yield return definition;
        yield return node.Source;
        yield return node.On;
        foreach (var clause in node.Clauses)
        {
            if (clause.Condition is { } predicate) yield return predicate;
            foreach (var value in DmlValidator.MergeValues(clause)) yield return value;
        }
        if (node.Returning is not null) yield return node.Returning;
    }
}
