namespace Korda.Orm;

// The normal renderer calls these two stages around IDialectRules.Lower. The
// after stage handles only material introduced by the dialect; neither stage
// obtains provider services or invokes dialect lowering recursively.
internal static class ExpansionLowering
{
    internal static SqlNode BeforeDialect(SqlNode root, SqlProfile profile, DialectCapabilitySet capabilities)
    {
        Validate(profile, capabilities);
        StoredAggregateInputs.Validate(root, profile);
        var withChanges = DataChangeDeltaLowering.Apply(root, profile);
        var paged = new SeekPass(profile, capabilities).Visit(withChanges);
        var selected = new Before(profile, capabilities, paged).Visit(paged);
        var fetched = new FetchPass(profile, capabilities).Visit(selected);
        var joined = new JoinPass(profile, capabilities).Visit(fetched);
        return new AggregatePass(profile, capabilities, ExpansionPhase.BeforeDialect).Visit(joined);
    }

    internal static SqlNode AfterDialect(SqlNode root, SqlProfile profile, DialectCapabilitySet capabilities)
    {
        Validate(profile, capabilities);
        return new AggregatePass(profile, capabilities, ExpansionPhase.AfterDialect).Visit(root);
    }

    private static void Validate(SqlProfile profile, DialectCapabilitySet capabilities)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(capabilities);
        if (capabilities.ProfileMetadata != profile || capabilities.RulesVersion != ExpansionCatalog.RulesVersion ||
            capabilities.CatalogHash != ExpansionCatalog.Hash)
            throw ExpansionSelect.Unsupported(profile, "profile.catalog-identity");
        var expected = ExpansionCatalog.ForProfile(profile);
        var received = capabilities.Entries;
        if (expected.Length != received.Length)
            throw ExpansionSelect.Unsupported(profile, "profile.capability-entries");
        for (int i = 0; i < expected.Length; i++)
        {
            var a = expected[i];
            var b = received[i];
            if (ReferenceEquals(a, b)) continue;
            if (a.OperationId != b.OperationId || a.AvailabilityId != b.AvailabilityId || a.State != b.State ||
                a.Phase != b.Phase || a.LoweringRuleId != b.LoweringRuleId || a.ReasonId != b.ReasonId ||
                a.Transport != b.Transport || !a.ValidatorIds.SequenceEqual(b.ValidatorIds) ||
                !a.RequiredCodecIds.SequenceEqual(b.RequiredCodecIds))
                throw ExpansionSelect.Unsupported(profile, "profile.capability-entries");
        }
    }

    private static bool Emulated(DialectCapabilitySet capabilities, string operation, string availability,
        string rule, ExpansionPhase phase)
    {
        var entry = capabilities.Require(operation, availability);
        if (entry.State == SqlCapabilityState.Native) return false;
        if (entry.State == SqlCapabilityState.Unsupported)
            throw ExpansionSelect.Unsupported(capabilities.ProfileMetadata, entry.ReasonId!);
        if (entry.State == SqlCapabilityState.Emulated && entry.LoweringRuleId == rule && entry.Phase == phase)
            return true;
        throw ExpansionSelect.Unsupported(capabilities.ProfileMetadata, operation + ".unimplemented-or-invalid-rule");
    }

    // Place the seek predicate above grouped, windowed or duplicate-eliminating queries;
    // the original inner query then proceeds through its ordinary phase ordering.
    private sealed class SeekPass(SqlProfile profile, DialectCapabilitySet capabilities) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            var current = Children(node);
            if (current is SelectNode { Seek: not null } select &&
                Emulated(capabilities, "query.seek", "default", "seek.lexicographic", ExpansionPhase.BeforeDialect))
                return SeekLowering.Lower(select, profile);
            return current;
        }
    }

    private sealed class Before(SqlProfile profile, DialectCapabilitySet capabilities, SqlNode root) : ExpansionTree
    {
        private ExpansionNames? names;
        protected override SqlNode RewriteNode(SqlNode node)
        {
            var result = Children(node);
            if (result is FunctionNode function)
            {
                var operation = function.Function switch
                {
                    FunctionId.ArrayMap => "array.map",
                    FunctionId.ArrayFilter => "array.filter",
                    FunctionId.ArrayAllMatch => "array.all-match",
                    FunctionId.ArrayAnyMatch => "array.any-match",
                    FunctionId.ArrayNoneMatch => "array.none-match",
                    _ => null
                };
                if (operation is not null && Emulated(capabilities, operation, "default", "array.ordered-unnest", ExpansionPhase.BeforeDialect))
                    return ArrayLambdaLowering.Lower(function, names ??= new ExpansionNames(root), profile);
            }
            if (result is QuantifiedComparisonNode { Source: ComparisonSource.Query } quantifier &&
                quantifier.Comparison is not (ComparisonKind.IsDistinctFrom or ComparisonKind.IsNotDistinctFrom) &&
                Emulated(capabilities, quantifier.Left is RowValueNode ? "row.quantified" : "comparison.quantified", "subquery", "quantifier.indicators", ExpansionPhase.BeforeDialect))
                return QuantifiedComparisons.Lower(quantifier, profile);
            if (result is not SelectNode select) return result;

            if (profile.Family is (DatabaseFamily.MySql or DatabaseFamily.MariaDb) &&
                select.Projection.Any(p => p.Expression is AggregateCallNode { Operation: AggregateId.MultisetAggDistinct }) &&
                Emulated(capabilities, "nested.multiset-agg-distinct", "typed-input", "nested.distinct-input", ExpansionPhase.BeforeDialect))
                select = MultisetDistinctLowering.Apply(select, profile, names ??= new ExpansionNames(root));
            select = WindowExpansion.Resolve(select, profile);
            if (select.Qualify is not null && Emulated(capabilities, "query.qualify", "default", "qualify.window-filter", ExpansionPhase.BeforeDialect))
                select = RankedSelections.Qualify(select, profile);
            if (select.Distinct.Kind == SelectDistinctKind.On)
            {
                Emulated(capabilities, "query.distinct-on", "default", "distinct-on.row-number", ExpansionPhase.BeforeDialect);
                select = RankedSelections.DistinctOn(select, profile);
            }
            return select;
        }
    }

    private sealed class FetchPass(SqlProfile profile, DialectCapabilitySet capabilities) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            var current = Children(node);
            bool percent = current is SelectNode { LimitPercent: true } or SetNode { LimitPercent: true };
            bool ties = current is SelectNode { LimitWithTies: true } or SetNode { LimitWithTies: true };
            if (!percent && !ties) return current;
            Emulated(capabilities, percent ? "query.fetch-percent" : "query.fetch-ties", "default", "fetch.window-boundary", ExpansionPhase.BeforeDialect);
            return FetchPageLowering.Apply((QueryNode)current, profile);
        }
    }

    private sealed class JoinPass(SqlProfile profile, DialectCapabilitySet capabilities) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            var current = Children(node);
            current = GroupedMembership.PrepareFilters(current, profile);
            if (current is DmlNode mutation && GroupedMembership.Contains(mutation) &&
                Emulated(capabilities, "join.membership", "default", "join.correlated-exists", ExpansionPhase.BeforeDialect))
                return GroupedMembership.Prepare(mutation, profile);
            if (current is SelectNode select && (GroupedMembership.Contains(select.From) ||
                    select.Joins.Any(j => GroupedMembership.IsMembership(j) || GroupedMembership.Contains(j.Right)))
                && Emulated(capabilities, "join.membership", "default", "join.correlated-exists", ExpansionPhase.BeforeDialect))
                return MembershipJoins.Lower(select, profile);
            return current;
        }
    }

    private sealed class AggregatePass(SqlProfile profile, DialectCapabilitySet capabilities, ExpansionPhase phase) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            // Dialect lowerings may produce an ordinary NULL-ignoring aggregate
            // with FILTER. Its replacement has no FILTER and emits no Nested,
            // relation, or dialect-specific nodes. No revisit is necessary.
            var current = Children(node);
            if (current is AggregateCallNode { Filter: not null } aggregate &&
                Emulated(capabilities, "aggregate.filter", phase == ExpansionPhase.BeforeDialect ? "null-ignoring" : "dialect-emitted", "aggregate.filter.case", phase))
                return AggregateFilterLowering.LowerFilter(aggregate, profile);
            return current;
        }
    }
}

internal sealed class WindowExpansion(WindowResolver resolver, bool inline) : ExpansionTree
{
    internal static SelectNode Resolve(SelectNode select, SqlProfile profile)
    {
        var resolver = new WindowResolver(select.Windows);
        var expansion = new WindowExpansion(resolver, profile.Family == DatabaseFamily.MariaDb);
        var windows = profile.Family == DatabaseFamily.MariaDb ? [] : resolver.Ordered;
        if (!select.Windows.SequenceEqual(windows))
            select = select with { Windows = windows };
        return (SelectNode)expansion.Children(select);
    }

    protected override SqlNode RewriteNode(SqlNode node) => node switch
    {
        QueryNode or CteDefinitionNode => node,
        OverNode { WindowName: {} name } over when inline =>
            over with { Function = Visit(over.Function), WindowName = null, InlineWindow = resolver.Resolve(name) },
        WindowCallNode { WindowName: {} name } call when inline =>
            (WindowCallNode)Children(call with { WindowName = null, InlineWindow = resolver.Resolve(name) }),
        WindowNode window => Children(resolver.Resolve(window)),
        _ => Children(node)
    };
}
