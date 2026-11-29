namespace Korda.Orm;

public static partial class MergeOperations
{
    /// <summary>Uses a single-row, zero-input SQL query as the MERGE source.</summary>
    public static MergeSource UsingDual(this MergeTarget target)
    {
        var alias = target.Target.Node.Alias ?? target.Target.Node.Name.Segments[^1];
        var dual = Sql.Select(Sql.Literal(1, SqlTypes.Int32)).AsTable(alias == "__korda_dual" ? "__korda_dual1" : "__korda_dual");
        return target.Using(dual);
    }

    /// <summary>Uses a conjunction of predicates in the supplied order.</summary>
    public static MergeBuilder On(this MergeSource source, params Condition[] predicates)
    {
        ArgumentNullException.ThrowIfNull(predicates);
        if (predicates.Length == 0) throw DmlValidator.Invalid("MergeOn", "One or more match conditions are required.");
        return source.On(predicates.Aggregate((left, right) => left.And(right)));
    }

    /// <summary>Extends the match predicate before adding actions.</summary>
    public static MergeBuilder And(this MergeBuilder command, Condition predicate) =>
        JoinOn(command, predicate, BooleanKind.And);

    /// <summary>Extends the match predicate with a disjunction before adding actions.</summary>
    public static MergeBuilder Or(this MergeBuilder command, Condition predicate) =>
        JoinOn(command, predicate, BooleanKind.Or);

    /// <summary>Extends the match predicate with a negated conjunct.</summary>
    public static MergeBuilder AndNot(this MergeBuilder command, Condition predicate) => command.And(predicate.Not());

    /// <summary>Extends the match predicate with a negated disjunct.</summary>
    public static MergeBuilder OrNot(this MergeBuilder command, Condition predicate) => command.Or(predicate.Not());

    /// <summary>Adds a correlated EXISTS test to the current conjunction.</summary>
    public static MergeBuilder AndExists<T>(this MergeBuilder command, Query<T> query) => command.And(Sql.Exists(query));

    /// <summary>Adds a correlated NOT EXISTS test to the current conjunction.</summary>
    public static MergeBuilder AndNotExists<T>(this MergeBuilder command, Query<T> query) => command.AndNot(Sql.Exists(query));

    /// <summary>Adds a correlated EXISTS test to the current disjunction.</summary>
    public static MergeBuilder OrExists<T>(this MergeBuilder command, Query<T> query) => command.Or(Sql.Exists(query));

    /// <summary>Adds a correlated NOT EXISTS test to the current disjunction.</summary>
    public static MergeBuilder OrNotExists<T>(this MergeBuilder command, Query<T> query) => command.OrNot(Sql.Exists(query));

    /// <summary>Replaces the most recent clause predicate, preserving every other clause.</summary>
    public static MergeBuilder Where(this MergeBuilder command, Condition predicate)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(predicate);
        if (command.Merge.Clauses.IsEmpty) throw DmlValidator.Invalid("MergeWhere", "Expected an action.");
        var clauses = command.Merge.Clauses;
        var last = clauses[^1] with { Condition = predicate.Node };
        return new(command.Merge with { Clauses = clauses.SetItem(clauses.Length - 1, last) },
            ParameterValues.MergeCaptured(command.Captured, predicate.Captured));
    }

    private static MergeBuilder JoinOn(MergeBuilder command, Condition predicate, BooleanKind kind)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(predicate);
        if (!command.Merge.Clauses.IsEmpty) throw DmlValidator.Invalid("MergeOn", "The match must be defined before its actions.");
        var on = SqlSemanticBuilder.CombineTruth(kind, command.Merge.On, predicate.Node);
        return new(command.Merge with { On = on }, ParameterValues.MergeCaptured(command.Captured, predicate.Captured));
    }

    /// <summary>Uses a typed SQL boolean expression for the On predicate.</summary>
    public static MergeBuilder On(this MergeSource command, Field<bool> predicate) =>
        command.On(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the Or predicate.</summary>
    public static MergeBuilder Or(this MergeBuilder command, Field<bool> predicate) =>
        command.Or(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the And predicate.</summary>
    public static MergeBuilder And(this MergeBuilder command, Field<bool> predicate) =>
        command.And(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the OrNot predicate.</summary>
    public static MergeBuilder OrNot(this MergeBuilder command, Field<bool> predicate) =>
        command.OrNot(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the AndNot predicate.</summary>
    public static MergeBuilder AndNot(this MergeBuilder command, Field<bool> predicate) =>
        command.AndNot(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the WhenMatched predicate.</summary>
    public static MergeExistingRow WhenMatched(this MergeBuilder command, Field<bool> predicate) =>
        command.WhenMatched(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the WhenNotMatchedByTarget predicate.</summary>
    public static MergeNewRow WhenNotMatchedByTarget(this MergeBuilder command, Field<bool> predicate) =>
        command.WhenNotMatchedByTarget(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the WhenNotMatchedBySource predicate.</summary>
    public static MergeExistingRow WhenNotMatchedBySource(this MergeBuilder command, Field<bool> predicate) =>
        command.WhenNotMatchedBySource(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the Where predicate.</summary>
    public static MergeBuilder Where(this MergeBuilder command, Field<bool> predicate) =>
        command.Where(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the DeleteWhere predicate.</summary>
    public static MergeBuilder DeleteWhere(this MergeBuilder command, Field<bool> predicate) =>
        command.DeleteWhere(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the On predicate.</summary>
    public static MergeBuilder On(this MergeSource command, Field<bool?> predicate) =>
        command.On(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the Or predicate.</summary>
    public static MergeBuilder Or(this MergeBuilder command, Field<bool?> predicate) =>
        command.Or(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the And predicate.</summary>
    public static MergeBuilder And(this MergeBuilder command, Field<bool?> predicate) =>
        command.And(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the OrNot predicate.</summary>
    public static MergeBuilder OrNot(this MergeBuilder command, Field<bool?> predicate) =>
        command.OrNot(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the AndNot predicate.</summary>
    public static MergeBuilder AndNot(this MergeBuilder command, Field<bool?> predicate) =>
        command.AndNot(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the WhenMatched predicate.</summary>
    public static MergeExistingRow WhenMatched(this MergeBuilder command, Field<bool?> predicate) =>
        command.WhenMatched(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the WhenNotMatchedByTarget predicate.</summary>
    public static MergeNewRow WhenNotMatchedByTarget(this MergeBuilder command, Field<bool?> predicate) =>
        command.WhenNotMatchedByTarget(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the WhenNotMatchedBySource predicate.</summary>
    public static MergeExistingRow WhenNotMatchedBySource(this MergeBuilder command, Field<bool?> predicate) =>
        command.WhenNotMatchedBySource(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the Where predicate.</summary>
    public static MergeBuilder Where(this MergeBuilder command, Field<bool?> predicate) =>
        command.Where(BooleanCondition(predicate));

    /// <summary>Uses a typed SQL boolean expression for the DeleteWhere predicate.</summary>
    public static MergeBuilder DeleteWhere(this MergeBuilder command, Field<bool?> predicate) =>
        command.DeleteWhere(BooleanCondition(predicate));

    private static Condition BooleanCondition<T>(Field<T> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        if (predicate.TypeDescriptor.Id.Value != "boolean")
            throw DmlValidator.Invalid("MergeCondition", "The predicate must have the SQL boolean type.");
        return new(predicate.Node, predicate.Captured);
    }
}
