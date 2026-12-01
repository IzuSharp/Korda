using System.Numerics;
using System.Collections.Immutable;

namespace Korda.Orm;

internal abstract record SqlNode(NodeKind Kind);
internal abstract record QueryNode(NodeKind Kind) : SqlNode(Kind)
{
    internal FixedSelectText? SelectOption { get; init; }
}
internal abstract record DmlNode(NodeKind Kind) : SqlNode(Kind);

internal sealed record ParameterNode(SlotId Slot, SqlTypeDescriptor Type) : SqlNode(NodeKind.Parameter)
{
    internal string? DeclaredName { get; init; }
    internal string? ConversionId { get; init; }
    internal ParameterValueConstraint Constraint { get; init; }

    // The declared name is diagnostic metadata. Runtime and precompiled references
    // compare by logical slot, SQL descriptor, binding constraint and result codec.
    public bool Equals(ParameterNode? other) =>
        other is not null && Slot == other.Slot && Type == other.Type && Constraint == other.Constraint && ConversionId == other.ConversionId;

    public override int GetHashCode() => HashCode.Combine(Slot, Type, Constraint, ConversionId);
}
internal sealed record LiteralNode(TypedLiteral Value, SqlTypeDescriptor Type) : SqlNode(NodeKind.Literal)
{
    internal bool IsOmittedField { get; init; }
}
internal sealed record AliasNode(SqlNode Expression, string Alias) : SqlNode(NodeKind.Alias);
internal sealed record NoTableNode() : SqlNode(NodeKind.NoTable)
{
    internal static readonly NoTableNode Value = new();
}
internal sealed record TableNode(RelationId Relation, SqlName Name, string? Alias,
    ImmutableArray<TableKeyDefinition> Keys) : SqlNode(NodeKind.Table)
{
    internal bool? SqliteRowIdTable { get; init; }
    internal bool PostgresHeap { get; init; }
    internal string? DeclaredComment { get; init; }
    internal ImmutableArray<ColumnNode> DeclaredColumns { get; init => field = Frozen.Copy(value); } = [];
    internal RelationId? DeclarationRelation { get; init; }
    internal ImmutableArray<TableIndexHint> IndexHints { get; init => field = Frozen.Copy(value); } = [];
    internal bool InsertImageIsFinal { get; init; }
    internal bool UpdateImageIsFinal { get; init; }
    public ImmutableArray<TableKeyDefinition> Keys { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Keys);
}

internal abstract record TypedLiteral
{
    private TypedLiteral() { }
    internal sealed record NullValue : TypedLiteral;
    internal sealed record BooleanValue(bool Value) : TypedLiteral;
    internal sealed record IntegerValue(long Value) : TypedLiteral;
    internal sealed record UnsignedValue(ulong Value) : TypedLiteral;
    internal sealed record BigIntegerValue(BigInteger Value) : TypedLiteral;
    internal sealed record FloatValue(float Value) : TypedLiteral;
    internal sealed record DoubleValue(double Value) : TypedLiteral;
    internal sealed record DecimalValue(decimal Value) : TypedLiteral;
    internal sealed record TextValue(string Value) : TypedLiteral;
    internal sealed record DateValue(DateOnly Value) : TypedLiteral;
    internal sealed record TimeValue(TimeOnly Value) : TypedLiteral;
    internal sealed record TimestampValue(DateTime Value) : TypedLiteral;
    internal sealed record InstantValue(DateTimeOffset Value) : TypedLiteral;
    internal sealed record OffsetTimeValue(SqlOffsetTime Value) : TypedLiteral;
    internal sealed record TupleIdValue(SqlTupleId Value) : TypedLiteral;
    internal sealed record IntervalValue(TimeSpan Value) : TypedLiteral;
    internal sealed record GuidValue(Guid Value) : TypedLiteral;
    internal sealed record BytesValue(ImmutableArray<byte> Value) : TypedLiteral
    {
        /// <summary>The value represented by this handle.</summary>
        public ImmutableArray<byte> Value { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Value);
    }
}

internal sealed record TruthNode(bool? Value) : SqlNode(NodeKind.Truth);
internal sealed record CompareNode(ComparisonKind Comparison, SqlNode Left, SqlNode Right) : SqlNode(NodeKind.Compare);
internal sealed record JunctionNode(BooleanKind Operation, SqlNode Left, SqlNode Right) : SqlNode(NodeKind.Junction);
internal sealed record NotNode(SqlNode Expression) : SqlNode(NodeKind.Not);
internal sealed record NullTestNode(SqlNode Expression, bool Negated) : SqlNode(NodeKind.NullTest);
internal sealed record InNode(SqlNode Value, SlotId ListSlot, SqlTypeDescriptor ElementType, bool Negated) : SqlNode(NodeKind.In);
internal sealed record InSubqueryNode(SqlNode Value, QueryNode Query, bool Negated) : SqlNode(NodeKind.InSubquery);
