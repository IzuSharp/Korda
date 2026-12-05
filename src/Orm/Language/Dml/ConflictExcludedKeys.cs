using System.Collections.Immutable;

namespace Korda.Orm;

internal static partial class DmlValidator
{
    private static InsertNode ResolveExcludedKeys(InsertNode insert, ConflictNode conflict, SqlProfile profile)
    {
        var result = ImmutableArray.CreateBuilder<AssignmentNode>();
        foreach (var entry in conflict.Assignments)
        {
            AssignmentNode? selected = entry;
            while (selected is not null && !selected.OmittedKeys.IsEmpty)
            {
                var name = DmlColumnNames.Key(selected.Target.Name.Segments[0], profile.Family);
                if (!selected.OmittedKeys.Any(key => DmlColumnNames.Key(key, profile.Family) == name))
                {
                    selected = selected with { OmittedKeys = [], Previous = null };
                    break;
                }
                selected = selected.Previous;
            }
            if (selected is not null) result.Add(selected);
        }
        if (result.Count == 0)
            throw Invalid("OnConflict", "A conflict update requires at least one writable assignment.");
        return insert with { Conflict = conflict with { Assignments = result.ToImmutable() } };
    }

    // The common validation pass collects only affected INSERTs, including a DML CTE.
    // Reuse the original graph and its references when there is no pending key policy.
    private sealed class ResolvedConflicts(Dictionary<SqlNode, SqlNode> replacements) : SqlTreeRewriter
    {
        protected override SqlNode RewriteNode(SqlNode node) => Children(replacements.GetValueOrDefault(node, node));
    }
}
