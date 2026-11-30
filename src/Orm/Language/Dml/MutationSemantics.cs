using System.Collections.Immutable;

namespace Korda.Orm;

internal static partial class SqlSemanticBuilder
{
    internal static UpdateNode AppendAssignment(UpdateNode update, UpdateAssignment assignment)
    {
        var ordered = update.Assignments.Add(assignment);
        DmlValidator.Assignments(update.Target, ordered, "Set");
        return update with { Assignments = ordered };
    }

    internal static InsertNode InsertConflict(InsertNode insert, ConflictTargetNode target, ConflictAction action,
        ImmutableArray<AssignmentNode> assignments)
    {
        if (insert.Conflict is not null)
            throw DmlValidator.Invalid("OnConflict", "This INSERT already has a conflict clause.");
        if ((action == ConflictAction.DoUpdate) == assignments.IsEmpty)
            throw DmlValidator.Invalid("OnConflict", "A conflict update requires assignments, and DO NOTHING has none.");
        DmlValidator.Assignments(insert.Target, assignments, "OnConflict");
        return insert with { Conflict = new ConflictNode(target, action, assignments, null) };
    }

    internal static DmlNode Returning(DmlNode node, ImmutableArray<ProjectionItem> items)
    {
        var projection = new ReturningProjectionNode(DmlValidator.Target(node).Relation, items);
        return node switch
        {
            InsertNode insert => insert with { Returning = projection },
            UpdateNode update => update with { Returning = projection },
            DeleteNode delete => delete with { Returning = projection },
            MergeNode merge => merge with { Returning = projection },
            _ => throw DmlValidator.Invalid("Returning", "Unexpected mutation type.")
        };
    }
}
