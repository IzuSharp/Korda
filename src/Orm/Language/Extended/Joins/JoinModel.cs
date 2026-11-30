using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Reads and rebuilds the structural operands of a joined table.</summary>
public static class JoinModel
{
    /// <summary>Gets the left table and its own captured parameters.</summary>
    public static TableLike GetTable1(this JoinedTable table) => MutationModel.ModelSource(table.Group.Left, table.Captured);
    /// <summary>Gets the right table and its own captured parameters.</summary>
    public static TableLike GetTable2(this JoinedTable table) => MutationModel.ModelSource(table.Group.Join.Right, table.Captured);
    /// <summary>Replaces the left table, retaining the original join predicate and options.</summary>
    public static JoinedTable WithTable1(this JoinedTable table, TableLike left) =>
        Replace(table, table.Group with { Left = left.Node }, left.Captured);
    /// <summary>Replaces the right table, retaining the original join predicate and options.</summary>
    public static JoinedTable WithTable2(this JoinedTable table, TableLike right) =>
        Replace(table, table.Group with { Join = table.Group.Join with { Right = right.Node } }, right.Captured);
    /// <summary>Gets the requested physical join algorithm.</summary>
    public static JoinHint? GetHint(this JoinedTable table) => table.Group.Join.Hint;
    /// <summary>Changes or clears the requested physical join algorithm.</summary>
    public static JoinedTable WithHint(this JoinedTable table, JoinHint? hint)
    {
        ValidateHint(hint);
        return Replace(table, table.Group with { Join = table.Group.Join with { Hint = hint } });
    }

    /// <summary>Gets the join predicate or the resolved declared-key predicate.</summary>
    public static Condition? GetOn(this JoinedTable table)
    {
        var expression = table.Group.Join.On ?? table.Group.Join.Constraint?.Predicate;
        return expression is null ? null : new(expression, ModelCaptures.From(table.Captured, [expression]));
    }

    /// <summary>Replaces the qualification with a new ON condition.</summary>
    public static JoinedTable WithOn(this JoinedTable table, Condition predicate)
    {
        if (!table.Group.Join.JoinKind.Qualified())
            throw new KordaOrmException("KORM-QUERY-002", "Join.On", "Only a qualified join accepts this predicate.");
        var join = table.Group.Join with { On = predicate.Node, Constraint = null };
        return Replace(table, table.Group with { Join = join }, predicate.Captured);
    }

    /// <summary>Gets the ordered columns named by the USING clause.</summary>
    public static ImmutableArray<SqlFieldOperand> GetUsing(this JoinedTable table) =>
        [.. (table.Group.Join.Constraint?.Using ?? []).Select(c => new SqlFieldOperand(c, table.Captured))];

    /// <summary>Replaces the qualification with an ordered list of corresponding USING columns.</summary>
    public static JoinedTable WithUsing(this JoinedTable table, IEnumerable<JoinColumnPair> columns)
    {
        var qualified = table.GetTable1().Join(table.GetTable2(), table.Group.Join.JoinKind).Using(columns);
        var revised = table.Group.Join with { On = null, Constraint = qualified.Group.Join.Constraint };
        return Replace(table, table.Group with { Join = revised });
    }

    /// <summary>Gets the expressions partitioning the left operand of a right or full outer join.</summary>
    public static ImmutableArray<SqlFieldOperand> GetPartitionBy1(this JoinedTable table) =>
        [.. table.Group.Join.LeftPartition.Select(n => new SqlFieldOperand(n, table.Captured))];
    /// <summary>Gets the expressions partitioning the right operand of a left or full outer join.</summary>
    public static ImmutableArray<SqlFieldOperand> GetPartitionBy2(this JoinedTable table) =>
        [.. table.Group.Join.RightPartition.Select(n => new SqlFieldOperand(n, table.Captured))];
    /// <summary>Changes the partition expressions on the left operand.</summary>
    public static JoinedTable WithPartitionBy1(this JoinedTable table, IEnumerable<IField> fields) => Partition(table, fields, true);
    /// <summary>Changes the partition expressions on the right operand.</summary>
    public static JoinedTable WithPartitionBy2(this JoinedTable table, IEnumerable<IField> fields) => Partition(table, fields, false);

    private static JoinedTable Partition(JoinedTable table, IEnumerable<IField> fields, bool left)
    {
        if (table.OmittedJoinCondition) return table;
        var join = table.Group.Join;
        bool allowed = join.JoinKind is JoinKind.Full or JoinKind.NaturalFull ||
            (left ? join.JoinKind is JoinKind.Right or JoinKind.NaturalRight : join.JoinKind is JoinKind.Left or JoinKind.NaturalLeft);
        if (!allowed) throw new KordaOrmException("KORM-QUERY-002", "Join.PartitionBy", "The chosen outer join cannot partition that operand.");
        var nodes = ImmutableArray.CreateBuilder<SqlNode>();
        var captured = ParameterValues.Empty;
        foreach (var field in fields)
        {
            var part = QueryProjection.Payload(field);
            nodes.Add(part.Node);
            captured = ParameterValues.MergeCaptured(captured, part.Captured);
        }
        join = left ? join with { LeftPartition = nodes.ToImmutable() } : join with { RightPartition = nodes.ToImmutable() };
        return Replace(table, table.Group with { Join = join }, captured);
    }

    internal static void ValidateHint(JoinHint? hint)
    {
        if (hint is { } value && !Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(hint));
    }

    private static JoinedTable Replace(JoinedTable table, JoinedRelationNode group, ParameterValues? fresh = null)
    {
        var old = ModelCaptures.From(table.Captured, [group]);
        return new(group, fresh is null ? old : ParameterValues.MergeCaptured(old, fresh));
    }
}
