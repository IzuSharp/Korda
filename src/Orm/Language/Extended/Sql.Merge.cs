using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Begins a single-target SQL MERGE. Supply a source and join predicate before choosing actions.</summary>
    public static MergeTarget MergeInto(Table target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new(target);
    }
}

/// <summary>The target of a MERGE awaiting its USING relation.</summary>
public sealed class MergeTarget
{
    internal Table Target { get; }
    internal MergeTarget(Table target) => Target = target;

    /// <summary>Uses a physical or explicitly aliased derived source relation.</summary>
    public MergeSource Using(TableLike source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new(Target, source);
    }
}

/// <summary>The two relations of a MERGE awaiting its join predicate.</summary>
public sealed class MergeSource
{
    private readonly Table target;
    private readonly TableLike source;
    private readonly WithClause? prefix;
    internal MergeSource(Table target, TableLike source, WithClause? prefix = null) =>
        (this.target, this.source, this.prefix) = (target, source, prefix);

    /// <summary>Specifies which candidate source and target rows match.</summary>
    public MergeBuilder On(Condition predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var node = SqlSemanticBuilder.Merge(prefix?.Definitions ?? [], target.Node, source.Node, predicate.Node, [], null);
        var captured = ParameterValues.MergeCaptured(source.Captured, predicate.Captured);
        return new(node, prefix is null ? captured : ParameterValues.MergeCaptured(prefix.Captured, captured));
    }
}

/// <summary>An immutable, ordered MERGE statement. At least one action is required for execution.</summary>
public class MergeBuilder : Mutation
{
    internal MergeNode Merge => (MergeNode)Node;
    internal MergeBuilder(MergeNode node, ParameterValues captured) : base(node, captured) { }
}

/// <summary>A candidate MERGE action for a matched or source-absent target row.</summary>
public sealed class MergeExistingRow
{
    internal MergeBuilder Command { get; }
    internal MergeMatchKind Match { get; }
    internal Condition? Predicate { get; }
    internal MergeExistingRow(MergeBuilder command, MergeMatchKind match, Condition? predicate) =>
        (Command, Match, Predicate) = (command, match, predicate);
}

/// <summary>A candidate MERGE action for a source row without a matching target.</summary>
public sealed class MergeNewRow
{
    internal MergeBuilder Command { get; }
    internal Condition? Predicate { get; }
    internal ColumnNode? Identity { get; }
    internal OverridingIdentity Override { get; }

    internal MergeNewRow(MergeBuilder command, Condition? predicate, ColumnNode? identity = null,
        OverridingIdentity identityOverride = OverridingIdentity.Default) =>
        (Command, Predicate, Identity, Override) = (command, predicate, identity, identityOverride);
}

/// <summary>Typed or runtime-degree columns awaiting one MERGE INSERT row.</summary>
public abstract class MergeInsertValues
{
    internal MergeNewRow Row { get; }
    internal ImmutableArray<IField> Fields { get; }
    internal ImmutableArray<ColumnNode> Targets { get; }
    internal MergeInsertValues(MergeNewRow row, params IField[] columns)
    {
        ArgumentNullException.ThrowIfNull(row);
        Row = row;
        Targets = DmlValidator.Columns(row.Command.Merge.Target, columns, "MergeInsert");
        if (Targets.IsEmpty) throw DmlValidator.Invalid("MergeInsert", "Declare insert columns or choose default values.");
        Fields = ImmutableArray.CreateRange(columns);
    }

    internal Field<T> Capture<T>(int ordinal, T input) => Sql.Value(input, ((Field<T>)Fields[ordinal]).Type);
}

/// <summary>An explicit runtime-degree MERGE INSERT column list.</summary>
public sealed class MergeInsertValuesN : MergeInsertValues
{
    internal MergeInsertValuesN(MergeNewRow row, IField[] columns) : base(row, columns) { }
}
