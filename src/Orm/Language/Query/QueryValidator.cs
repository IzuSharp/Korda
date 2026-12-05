using System.Collections.Immutable;

namespace Korda.Orm;

// Independent lexical validation based on jOOQ AbstractContext, ScopeStack and
// SelectQueryImpl (3c58109e7ab69772de75e640852935ee7e284177). Each invocation
// owns its scope; no parent links or active render state are attached to nodes.
internal static partial class QueryValidator
{
    internal static void Validate(QueryNode node) => Validate(node, [], [], "Query");

    internal static void Validate(QueryNode node, ImmutableHashSet<RelationId> outer,
        ImmutableHashSet<CteId> visibleCtes, string path)
    {
        if (node is TableProjectionNode projection)
        {
            var sources = ValidateSourceBindings(projection.Source, outer, visibleCtes, path + ".From");
            if (projection.Predicate is { } predicate)
            {
                ValidateExpression(predicate, outer.Union(sources.Select(s => s.Relation)), visibleCtes, path + ".Where");
                CheckContext(predicate, path + ".Where", aggregate: false, window: false);
            }
            return;
        }
        if (node is SqlFragmentQueryNode declared)
        {
            ValidateExpression(declared.Fragment, outer, visibleCtes, path + ".DeclaredQuery");
            return;
        }
        if (node is SetNode set)
        {
            var ctes = ValidateCtes(set.Ctes, visibleCtes, path);
            Validate(set.Left, outer, ctes, path + ".Left");
            Validate(set.Right, outer, ctes, path + ".Right");
            // Compound sort keys refer to the compound projection, not a relation in this scope.
            SqlSemanticBuilder.OrderBy(set, set.OrderBy);
            return;
        }
        var select = (SelectNode)node;
        var definitions = ValidateCtes(select.Ctes, visibleCtes, path);
        if (select.Projection.IsEmpty)
            throw Failure("KORM-QUERY-002", path + ".Projection", "SELECT requires at least one result.");
        if (select.From is null && !select.Joins.IsEmpty)
            throw Failure("KORM-QUERY-001", path + ".From", "A join requires a left relation.");
        var bindings = select.From is null ? ImmutableArray<(RelationId Relation, string Alias)>.Empty :
            ValidateSourceBindings(select.From, outer, definitions, path + ".From");
        for (int i = 0; i < select.Joins.Length; i++)
            bindings = ValidateJoin(bindings, select.Joins[i], outer, definitions, $"{path}.Joins[{i}]");
        var local = bindings.Select(b => b.Relation).ToImmutableHashSet();
        var visible = outer.Union(local);
        var projectedAliases = new HashSet<string>(StringComparer.Ordinal);
        var outputs = select.Projection.Select(p => p.Expression).Concat(select.OrderBy.Select(o => o.Expression))
            .Concat(select.Having is null ? [] : [select.Having]).ToArray();
        bool grouped = !select.GroupBy.IsEmpty || select.Having is not null || outputs.Any(QueryExpressions.ContainsAggregate);

        for (int i = 0; i < select.Projection.Length; ++i)
        {
            var item = select.Projection[i];
            if (!projectedAliases.Add(SqlName.Segment(item.Alias)))
                throw Failure("KORM-SCOPE-002", path + ".Projection", "Duplicate projection alias.");
            Check(item.Expression, $"Projection[{i}]", aggregate: true, window: true, groupKeys: grouped);
        }
        if (select.Where is { } where) Check(where, "Where", false, false);
        foreach (var key in select.GroupBy) Check(key, "GroupBy", false, false);
        if (select.Having is { } having) Check(having, "Having", true, false, grouped);
        foreach (var definition in select.Windows) Check(definition, "Window", true, false, grouped);
        if (select.Qualify is { } qualify) Check(qualify, "Qualify", true, true, grouped);
        foreach (var key in select.Distinct.Keys) Check(key, "DistinctOn", true, true, grouped);
        foreach (var key in select.OrderBy) Check(key.Expression, "OrderBy", true, true, grouped);
        if (select.Seek is { } seek)
        {
            if (seek.Keys.Length != select.OrderBy.Length)
                throw Failure("KORM-QUERY-002", path + ".Seek", "The cursor must contain one value for every sort key.");
            Check(seek, "Seek", false, false);
        }
        ValidateWindows(select, path);

        if (select.LockClause is { } clause)
        {
            SqlSemanticBuilder.ValidateLockTargets(select, clause);
            if (select.From is not TableNode || select.Joins.Any(j => j.Right is not TableNode ||
                    j.JoinKind is not (JoinKind.Inner or JoinKind.Cross)) || select.Distinct.Kind != SelectDistinctKind.All ||
                grouped || !select.Windows.IsEmpty || select.Qualify is not null || outputs.Any(QueryExpressions.ContainsWindow))
                throw Failure("KORM-DIALECT-001", path + ".LockShape", "This SELECT shape cannot be locked.");
        }

        void Check(SqlNode expression, string clause, bool aggregate, bool window, bool groupKeys = false)
        {
            var at = path + "." + clause;
            var onlyTable = select.Joins.IsEmpty && outer.IsEmpty ? select.From as TableNode : null;
            ValidateExpression(expression, visible, definitions, at, unqualifiedRowIdTable: onlyTable);
            CheckContext(expression, at, aggregate, window);
            if (groupKeys) CheckGroup(expression, select.GroupBy, local, at);
        }
    }

    internal static ImmutableHashSet<CteId> ValidateCtes(ImmutableArray<CteDefinitionNode> definitions,
        ImmutableHashSet<CteId> visibleCtes, string path)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var local = new HashSet<CteId>();
        var visible = visibleCtes;
        for (int i = 0; i < definitions.Length; i++)
        {
            var cte = definitions[i];
            var at = $"{path}.Ctes[{i}]";
            if (!names.Add(SqlName.Segment(cte.Name)) || !local.Add(cte.Id))
                throw Failure("KORM-SCOPE-002", at, "A common table expression is declared twice.");
            if (cte.Recursive && cte.Body is SetNode { Operation: SetOperationKind.UnionAll } recursive)
            {
                // The self binding is introduced after the anchor, in the recursive member only.
                var setCtes = ValidateCtes(recursive.Ctes, visible, at);
                Validate(recursive.Left, [], setCtes, at + ".Anchor");
                Validate(recursive.Right, [], setCtes.Add(cte.Id), at + ".Recursive");
                SqlSemanticBuilder.OrderBy(recursive, recursive.OrderBy);
            }
            else if (cte.Recursive)
                throw Failure("KORM-QUERY-002", at, "A recursive CTE requires an anchor UNION ALL recursive member.");
            else if (cte.Body is QueryNode query)
                Validate(query, [], visible, at);
            else if (cte.Body is DmlNode mutation)
            {
                bool validated = false;
                ValidateReturningCte(mutation, visible, at, ref validated);
                if (!validated) throw Failure("KORM-MODEL-001", at, "The returning mutation validator is unavailable.");
            }
            else throw Failure("KORM-QUERY-002", at, "Invalid common table expression body.");
            visible = visible.Add(cte.Id);
        }
        return visible;
    }

    static partial void ValidateReturningCte(DmlNode node, ImmutableHashSet<CteId> visibleCtes, string path, ref bool validated);
    static partial void ValidateWindows(SelectNode select, string path);

    internal static ImmutableArray<(RelationId Relation, string Alias)> ValidateSourceBindings(SqlNode source,
        ImmutableHashSet<RelationId> outer, ImmutableHashSet<CteId> ctes, string path)
    {
        if (source is not JoinedRelationNode group) return [ValidateSource(source, outer, ctes, path)];
        var left = ValidateSourceBindings(group.Left, outer, ctes, path + ".Left");
        var result = ValidateJoin(left, group.Join, outer, ctes, path + ".Join");
        if (group.Filter is { } predicate)
        {
            ValidateExpression(predicate, outer.Union(result.Select(i => i.Relation)), ctes, path + ".Where");
            CheckContext(predicate, path + ".Where", aggregate: false, window: false);
        }
        return result;
    }

    private static ImmutableArray<(RelationId Relation, string Alias)> ValidateJoin(
        ImmutableArray<(RelationId Relation, string Alias)> left, JoinNode join,
        ImmutableHashSet<RelationId> outer, ImmutableHashSet<CteId> ctes, string path)
    {
        var prefix = outer.Union(left.Select(binding => binding.Relation));
        bool lateral = join.JoinKind is JoinKind.LateralInner or JoinKind.LateralLeft ||
            join.Right is RelationDecorationNode { Lateral: true } or TableFunctionNode { Lateral: true };
        var right = ValidateSourceBindings(join.Right, lateral ? prefix : outer, ctes, path + ".Right");
        var aliases = left.Select(binding => binding.Alias).ToHashSet(StringComparer.Ordinal);
        var ids = left.Select(binding => binding.Relation).ToHashSet();
        foreach (var binding in right)
            if (!ids.Add(binding.Relation) || !aliases.Add(SqlName.Segment(binding.Alias)))
                throw Failure("KORM-SCOPE-002", path + ".Right", "A relation alias is already bound in this scope.");
        foreach (var field in join.LeftPartition)
            ValidateExpression(field, left.Select(b => b.Relation).ToImmutableHashSet(), ctes, path + ".PartitionBy1");
        foreach (var field in join.RightPartition)
            ValidateExpression(field, right.Select(b => b.Relation).ToImmutableHashSet(), ctes, path + ".PartitionBy2");
        var visible = outer.Union(ids);
        if (join.On is { } on) Check(on, ".On");
        if (join.Constraint is { } constraint)
        {
            foreach (var column in constraint.Using) ValidateExpression(column, visible, ctes, path + ".Using");
            foreach (var key in constraint.Keys)
            {
                ValidateExpression(key.Target, visible, ctes, path + ".Key");
                ValidateExpression(key.Value, visible, ctes, path + ".Key");
            }
            if (constraint.Predicate is { } condition) Check(condition, ".Constraint");
        }
        return join.JoinKind is JoinKind.LeftSemi or JoinKind.LeftAnti ? left : left.AddRange(right);

        void Check(SqlNode predicate, string clause)
        {
            ValidateExpression(predicate, visible, ctes, path + clause);
            CheckContext(predicate, path + clause, aggregate: false, window: false);
        }
    }

    internal static (RelationId Relation, string Alias) ValidateSource(SqlNode source, ImmutableHashSet<RelationId> outer,
        ImmutableHashSet<CteId> visibleCtes, string path)
    {
        switch (source)
        {
            case TableNode table: return (table.Relation, table.Alias ?? table.Name.Segments[^1]);
            case DataChangeDeltaNode delta:
                DmlValidator.Validate(delta.Mutation, visibleCtes, path + ".Mutation");
                return (delta.Relation, delta.Alias);
            case CteReferenceNode cte:
                if (!visibleCtes.Contains(cte.Cte)) throw Failure("KORM-SCOPE-001", path, "The referenced CTE is outside its lexical scope.");
                return (cte.Relation, cte.Alias);
            case DerivedTableNode derived:
                Validate(derived.Query, outer, visibleCtes, path + ".Query");
                return (derived.Relation, derived.Alias);
            case RelationDecorationNode decorated:
                ValidateSourceBindings(decorated.Source, outer, visibleCtes, path + ".Source");
                if (decorated.Sample is { } sample)
                {
                    ValidateExpression(sample.Size, outer, visibleCtes, path + ".Size");
                    if (sample.Seed is not null) ValidateExpression(sample.Seed, outer, visibleCtes, path + ".Seed");
                }
                return (decorated.Relation, decorated.Alias);
            default:
                foreach (var child in QueryExpressions.Children(source)) ValidateExpression(child, outer, visibleCtes, path);
                return source switch
                {
                    SqlFragmentTableNode n => (n.Relation, n.Alias),
                    TableFunctionNode n => (n.Relation, n.Alias),
                    JsonTableNode n => (n.Relation, n.Alias),
                    XmlTableNode n => (n.Relation, n.Alias),
                    _ => throw Failure("KORM-QUERY-002", path, "This expression cannot supply a relation.")
                };
        }
    }

    internal static void ValidateExpression(SqlNode expression, ImmutableHashSet<RelationId> visibleRelations,
        ImmutableHashSet<CteId> visibleCtes, string path, RelationId? excludedTarget = null, bool allowRootDefault = false,
        SqlTypeDescriptor? domainBaseType = null, TableNode? unqualifiedRowIdTable = null)
    {
        Visit(expression, path, ImmutableDictionary<SqlVariableId, SqlTypeDescriptor>.Empty);

        void Visit(SqlNode node, string location, ImmutableDictionary<SqlVariableId, SqlTypeDescriptor> variables)
        {
            switch (node)
            {
                case DomainValueNode value:
                    if (domainBaseType is null || value.Type != domainBaseType)
                        throw Failure("KORM-SCOPE-001", location, "VALUE requires the matching declared domain base type in a domain CHECK.");
                    return;
                case DefaultNode when allowRootDefault && ReferenceEquals(node, expression):
                    return;
                case DefaultNode:
                    throw Failure("KORM-QUERY-001", location, "DEFAULT must be the complete value of a mutation column.");
                case PhysicalLocatorNode { Locator: PhysicalLocatorKind.SqliteUnqualified } locator:
                    if (unqualifiedRowIdTable is null || unqualifiedRowIdTable.Relation != locator.Table.Relation)
                        throw Failure("KORM-SCOPE-001", location, "The unqualified SQLite rowid requires exactly one proven physical table in scope.");
                    PhysicalRowLocators.RequireSqlite(unqualifiedRowIdTable, "_rowid_");
                    return;
                case QualifiedAsteriskNode star when !visibleRelations.Contains(star.Relation):
                    throw Failure("KORM-SCOPE-001", location, "A qualified asterisk refers to an unbound relation.");
                case ColumnNode column when !visibleRelations.Contains(column.Relation):
                    throw Failure("KORM-SCOPE-001", location, "A column refers to an unbound relation.");
                case ExcludedNode excluded when excluded.Target != excludedTarget:
                    throw Failure("KORM-SCOPE-001", location, "The excluded row is outside its conflict action.");
                case SqlVariableNode variable:
                    if (!variables.TryGetValue(variable.Id, out var declaration) || declaration != variable.Type)
                        throw Failure("KORM-SCOPE-001", location, "A SQL variable is outside its declaring lambda.");
                    return;
                case SQLLambdaNode lambda:
                    foreach (var parameter in lambda.Parameters)
                    {
                        if (variables.ContainsKey(parameter.Id))
                            throw Failure("KORM-SCOPE-002", location, "A SQL variable identity is already in use.");
                        variables = variables.Add(parameter.Id, parameter.Type);
                    }
                    Visit(lambda.Body, location + ".Body", variables);
                    return;
                case NestedMultisetNode collection:
                    var sort = collection.Query switch { SelectNode n => SqlSemanticBuilder.ResolvePositions(n).OrderBy, SetNode n => n.OrderBy, _ => [] };
                    if (sort.Length != collection.Order.Length || !sort.Zip(collection.Order).All(pair =>
                            pair.First.Direction == pair.Second.Direction && pair.First.Nulls == pair.Second.Nulls &&
                            QueryExpressions.Equivalent(pair.First.Expression, pair.Second.Expression)))
                        throw Failure("KORM-NESTED-004", location, "The collection sort must belong to its source query.");
                    Validate(collection.Query, visibleRelations, visibleCtes, location + ".Collection");
                    return;
                case QueryNode query:
                    Validate(query, visibleRelations, visibleCtes, location + ".Query");
                    return;
            }
            int index = 0;
            foreach (var child in QueryExpressions.Children(node))
                Visit(child, $"{location}[{index++}]", variables);
        }
    }

    private static void CheckContext(SqlNode expression, string path, bool aggregate, bool window)
    {
        if (expression is QueryNode or NestedMultisetNode) return;
        if (expression is FunctionNode { Function: FunctionId.Grouping } && !aggregate)
            throw Failure("KORM-QUERY-001", path, "GROUPING is restricted to grouped output clauses.");
        if (QueryExpressions.IsWindow(expression))
        {
            if (!window) throw Failure("KORM-QUERY-001", path, "A window function is illegal in this clause.");
            var children = QueryExpressions.Children(expression).GetEnumerator();
            using (children)
            {
                if (children.MoveNext())
                    foreach (var arg in QueryExpressions.Children(children.Current)) CheckContext(arg, path, aggregate, false);
                while (children.MoveNext()) CheckContext(children.Current, path, aggregate, false);
            }
            return;
        }
        if (QueryExpressions.IsAggregate(expression))
        {
            if (!aggregate) throw Failure("KORM-QUERY-001", path, "An aggregate is illegal in this clause.");
            aggregate = false;
            window = false;
        }
        foreach (var child in QueryExpressions.Children(expression)) CheckContext(child, path, aggregate, window);
    }

    private static void CheckGroup(SqlNode expression, ImmutableArray<SqlNode> keys, ImmutableHashSet<RelationId> local, string path)
    {
        if (expression is QueryNode or NestedMultisetNode || IsKey(expression)) return;
        if (expression is FunctionNode { Function: FunctionId.Grouping } mask)
        {
            if (mask.Arguments.Length != 1 || !IsKey(mask.Arguments[0]))
                throw Failure("KORM-QUERY-001", path, "GROUPING requires a grouping expression in the current query.");
            return;
        }

        bool IsKey(SqlNode value) => keys.Any(key => key is GroupingNode grouping
            ? grouping.Sets.Any(set => set.Any(item => QueryExpressions.Equivalent(item, value)))
            : QueryExpressions.Equivalent(key, value));
        if (QueryExpressions.IsAggregate(expression)) return;
        if (expression is ColumnNode column && local.Contains(column.Relation))
            throw Failure("KORM-QUERY-001", path, "A local column is neither grouped nor aggregated.");
        if (QueryExpressions.IsWindow(expression))
        {
            var children = QueryExpressions.Children(expression).ToArray();
            foreach (var arg in QueryExpressions.Children(children[0])) CheckGroup(arg, keys, local, path);
            foreach (var child in children.Skip(1)) CheckGroup(child, keys, local, path);
            return;
        }
        foreach (var child in QueryExpressions.Children(expression)) CheckGroup(child, keys, local, path);
    }

    private static KordaOrmException Failure(string code, string path, string message) =>
        new(code, "ValidateQuery", message) { ExpressionPath = path };
}
