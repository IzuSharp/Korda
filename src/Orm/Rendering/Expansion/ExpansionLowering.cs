namespace Korda.Orm;

// The normal renderer calls these two stages around IDialectRules.Lower. The
// after stage handles only material introduced by the dialect; neither stage
// obtains provider services or invokes dialect lowering recursively.
internal static class ExpansionLowering
{
    internal static SqlNode BeforeDialect(SqlNode root, SqlProfile profile, DialectCapabilitySet capabilities,
        Action<string>? report = null)
    {
        Validate(profile, capabilities);
        root = JsonAggregateResult.Apply(root, profile, capabilities, report);
        StoredAggregateInputs.Validate(root, profile);
        var withChanges = DataChangeDeltaLowering.Apply(root, profile, report);
        var paged = new SeekPass(profile, capabilities, report).Visit(withChanges);
        var selected = new Before(profile, capabilities, paged, report).Visit(paged);
        var fetched = new FetchPass(profile, capabilities, report).Visit(selected);
        var joined = new JoinPass(profile, capabilities, report).Visit(fetched);
        return new AggregatePass(profile, capabilities, ExpansionPhase.BeforeDialect, report).Visit(joined);
    }

    internal static SqlNode AfterDialect(SqlNode root, SqlProfile profile, DialectCapabilitySet capabilities,
        Action<string>? report = null)
    {
        Validate(profile, capabilities);
        return new AggregatePass(profile, capabilities, ExpansionPhase.AfterDialect, report).Visit(root);
    }

    // After the dialect has fixed the physical result, the FILTER recipe may add
    // single-arm CASE expressions and COUNT's structural one. Retained source
    // subtrees have already passed the earlier Nested and dialect stages.
    internal static void ValidateAfterFilter(AggregateCallNode source, AggregateCallNode result, SqlProfile profile)
    {
        if (ReferenceEquals(source, result)) return;
        if (result.Operation != source.Operation || result.Filter is not null || source.Filter is null ||
            result.Arguments.Length != Math.Max(1, source.Arguments.Length) || result.WithinGroup != source.WithinGroup)
            throw ExpansionSelect.Unsupported(profile, "aggregate.filter.after-closure");

        for (int i = 0; i < result.Arguments.Length; i++)
        {
            var argument = result.Arguments[i];
            var original = source.Arguments.IsEmpty ? null : source.Arguments[i];
            if (ReferenceEquals(argument, original)) continue;
            if (argument is not CaseNode { CaseKind: CaseKind.Searched, Operand: null, Else: null, Branches: [var branch] } ||
                !ReferenceEquals(branch.Test, source.Filter) ||
                (original is null ? branch.Result is not LiteralNode { Value: TypedLiteral.IntegerValue { Value: 1 } } :
                 !ReferenceEquals(branch.Result, original)))
                throw ExpansionSelect.Unsupported(profile, "aggregate.filter.after-closure");
        }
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

    internal static bool Emulated(DialectCapabilitySet capabilities, string operation, string availability,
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

    private abstract class TracedPass(Action<string>? report) : ExpansionTree
    {
        // A checked rule may defer an unsupported shape to a later implementation.
        // Only a successful replacement contributes diagnostic metadata.
        protected T Applied<T>(SqlNode before, T after, string rule) where T : SqlNode
        {
            if (!ReferenceEquals(before, after)) report?.Invoke(rule);
            return after;
        }
    }

    // Place the seek predicate above grouped, windowed or duplicate-eliminating queries;
    // the original inner query then proceeds through its ordinary phase ordering.
    private sealed class SeekPass(SqlProfile profile, DialectCapabilitySet capabilities, Action<string>? report) : TracedPass(report)
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            var current = Children(node);
            if (current is SelectNode { Seek: not null } select &&
                Emulated(capabilities, "query.seek", "default", "seek.lexicographic", ExpansionPhase.BeforeDialect))
                return Applied(select, SeekLowering.Lower(select, profile), "seek.lexicographic");
            return current;
        }
    }

    private sealed class Before(SqlProfile profile, DialectCapabilitySet capabilities, SqlNode root, Action<string>? report) : TracedPass(report)
    {
        private ExpansionNames? names;
        protected override SqlNode RewriteNode(SqlNode node)
        {
            var result = Children(node);
            if (result is JsonConstructionNode json && JsonConstructorResult.Matches(json) &&
                Emulated(capabilities, "document.returning", "constructed-document", "json.constructor.returning", ExpansionPhase.BeforeDialect))
                return Applied(json, JsonConstructorResult.Lower(json), "json.constructor.returning");
            if (result is TableFunctionNode finite && FiniteUnnest.Matches(finite) &&
                Emulated(capabilities, "relation.unnest", "finite-elements", "relation.unnest.finite-elements", ExpansionPhase.BeforeDialect))
                return Applied(finite, FiniteUnnest.Lower(finite), "relation.unnest.finite-elements");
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
                    return Applied(function, ArrayLambdaLowering.Lower(function, names ??= new ExpansionNames(root), profile), "array.ordered-unnest");
            }
            if (result is QuantifiedComparisonNode { Source: ComparisonSource.Query } quantifier &&
                quantifier.Comparison is not (ComparisonKind.IsDistinctFrom or ComparisonKind.IsNotDistinctFrom) &&
                Emulated(capabilities, quantifier.Left is RowValueNode ? "row.quantified" : "comparison.quantified", "subquery", "quantifier.indicators", ExpansionPhase.BeforeDialect))
                return Applied(quantifier, QuantifiedComparisons.Lower(quantifier, profile), "quantifier.indicators");
            if (result is not SelectNode select) return result;

            if (profile.Family is (DatabaseFamily.MySql or DatabaseFamily.MariaDb) &&
                select.Projection.Any(p => p.Expression is AggregateCallNode { Operation: AggregateId.MultisetAggDistinct }) &&
                Emulated(capabilities, "nested.multiset-agg-distinct", "typed-input", "nested.distinct-input", ExpansionPhase.BeforeDialect))
                select = Applied(select, MultisetDistinctLowering.Apply(select, profile, names ??= new ExpansionNames(root)), "nested.distinct-input");
            select = WindowExpansion.Resolve(select, profile);
            if (select.Qualify is not null && Emulated(capabilities, "query.qualify", "default", "qualify.window-filter", ExpansionPhase.BeforeDialect))
                select = Applied(select, RankedSelections.Qualify(select, profile), "qualify.window-filter");
            if (select.Distinct.Kind == SelectDistinctKind.On)
            {
                bool rewrite = Emulated(capabilities, "query.distinct-on", "default", "distinct-on.row-number", ExpansionPhase.BeforeDialect);
                var resultSelect = RankedSelections.DistinctOn(select, profile);
                select = rewrite ? Applied(select, resultSelect, "distinct-on.row-number") : resultSelect;
            }
            return select;
        }
    }

    private sealed class FetchPass(SqlProfile profile, DialectCapabilitySet capabilities, Action<string>? report) : TracedPass(report)
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            var current = Children(node);
            bool percent = current is SelectNode { LimitPercent: true } or SetNode { LimitPercent: true };
            bool ties = current is SelectNode { LimitWithTies: true } or SetNode { LimitWithTies: true };
            if (!percent && !ties) return current;
            bool rewrite = Emulated(capabilities, percent ? "query.fetch-percent" : "query.fetch-ties", "default", "fetch.window-boundary", ExpansionPhase.BeforeDialect);
            var fetched = FetchPageLowering.Apply((QueryNode)current, profile);
            return rewrite ? Applied(current, fetched, "fetch.window-boundary") : fetched;
        }
    }

    private sealed class JoinPass(SqlProfile profile, DialectCapabilitySet capabilities, Action<string>? report) : TracedPass(report)
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            var current = Children(node);
            current = GroupedMembership.PrepareFilters(current, profile);
            if (current is DmlNode mutation && GroupedMembership.Contains(mutation) &&
                Emulated(capabilities, "join.membership", "default", "join.correlated-exists", ExpansionPhase.BeforeDialect))
                return Applied(mutation, GroupedMembership.Prepare(mutation, profile), "join.correlated-exists");
            if (current is SelectNode select && (GroupedMembership.Contains(select.From) ||
                    select.Joins.Any(j => GroupedMembership.IsMembership(j) || GroupedMembership.Contains(j.Right)))
                && Emulated(capabilities, "join.membership", "default", "join.correlated-exists", ExpansionPhase.BeforeDialect))
                return Applied(select, MembershipJoins.Lower(select, profile), "join.correlated-exists");
            return current;
        }
    }

    private sealed class AggregatePass(SqlProfile profile, DialectCapabilitySet capabilities, ExpansionPhase phase, Action<string>? report) : TracedPass(report)
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            // Dialect lowerings may produce an ordinary NULL-ignoring aggregate
            // with FILTER. Its replacement has no FILTER and emits no Nested,
            // relation, or dialect-specific nodes. No revisit is necessary.
            var current = Children(node);
            if (current is AggregateCallNode { Filter: not null } aggregate)
            {
                var lowered = AggregateFilterLowering.LowerFilter(aggregate, profile, capabilities, phase);
                if (phase == ExpansionPhase.AfterDialect) ValidateAfterFilter(aggregate, lowered, profile);
                return Applied(aggregate, lowered, "aggregate.filter.case");
            }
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
