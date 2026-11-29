namespace Korda.Orm;

internal static class MergeRenderer
{
    // PostgreSQL 18 MERGE grammar. Delegate every identifier, nested expression and binding occurrence to the active writer.
    internal static void Write(MergeNode merge, ISqlWriter writer)
    {
        DmlValidator.RequireMergeProfile(writer.Profile, merge.Ctes);
        DmlValidator.Validate(merge, [], "Merge");
        CteClauseWriter.Write(merge.Ctes, writer);
        writer.Write("MERGE INTO ");
        writer.Visit(merge.Target, 0);
        writer.Write(" USING ");
        writer.Visit(merge.Source, 0);
        writer.Write(" ON ");
        writer.Visit(merge.On, 0);
        foreach (var clause in merge.Clauses)
        {
            writer.Write(clause.Match switch
            {
                MergeMatchKind.Matched => " WHEN MATCHED",
                MergeMatchKind.NotMatchedByTarget => " WHEN NOT MATCHED BY TARGET",
                MergeMatchKind.NotMatchedBySource => " WHEN NOT MATCHED BY SOURCE",
                _ => throw DmlValidator.Invalid("Merge", "Unknown match kind.")
            });
            if (clause.Condition is { } predicate)
            {
                writer.Write(" AND ");
                writer.Visit(predicate, 0);
            }
            writer.Write(" THEN ");
            switch (clause.Action)
            {
                case MergeDelete:
                    writer.Write("DELETE");
                    break;
                case MergeDoNothing:
                    writer.Write("DO NOTHING");
                    break;
                case MergeUpdate update:
                    writer.Write("UPDATE SET ");
                    Separated(update.Assignments, assignment =>
                    {
                        writer.Write(writer.Identifier(assignment.Target.Name));
                        writer.Write(" = ");
                        writer.Visit(assignment.Value, 0);
                    });
                    break;
                case MergeInsert { DefaultValues: true }:
                    writer.Write("INSERT DEFAULT VALUES");
                    break;
                case MergeInsert insert:
                    writer.Write("INSERT (");
                    Separated(insert.Columns, column => writer.Write(writer.Identifier(column.Name)));
                    writer.Write(")");
                    writer.Write(insert.Override switch
                    {
                        OverridingIdentity.SystemValue => " OVERRIDING SYSTEM VALUE",
                        OverridingIdentity.UserValue => " OVERRIDING USER VALUE",
                        _ => ""
                    });
                    writer.Write(" VALUES (");
                    Separated(insert.Values, value => writer.Visit(value, 0));
                    writer.Write(")");
                    break;
                default:
                    throw DmlValidator.Invalid("Merge", "Unknown action.");
            }
        }
        if (merge.Returning is { } result)
        {
            writer.Write(" RETURNING ");
            writer.Visit(result, 0);
        }

        void Separated<T>(IReadOnlyList<T> items, Action<T> write)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (i > 0) writer.Write(", ");
                write(items[i]);
            }
        }
    }
}
