using System.Collections.Immutable;

namespace Korda.Orm;

internal enum AggregateId
{
    Aggregate, AggregateDistinct, AnyValue, ApproxCountDistinct, ApproxCountLargeDistinct,
    ApproxPercentileCont, ApproxPercentileDisc, ArrayAgg, ArrayAggDistinct, Avg, AvgDistinct, BinaryListAgg,
    BinaryListAggDistinct, BitAndAgg, BitNandAgg, BitNorAgg, BitOrAgg, BitXNorAgg, BitXorAgg, BoolAnd, BoolOr,
    Corr, Count, CountDistinct, CountLarge, CountLargeDistinct, CovarPop, CovarSamp, CumeDist, DenseRank,
    Every, GroupConcat, GroupConcatDistinct, JsonArrayAgg, JsonArrayAggDistinct, JsonObjectAgg, JsonbArrayAgg,
    JsonbArrayAggDistinct, JsonbObjectAgg, ListAgg, ListAggDistinct, Max, MaxBy, MaxDistinct, Median, Min,
    MinBy, MinDistinct, Mode, MultisetAgg, MultisetAggDistinct, PercentRank, PercentileCont, PercentileDisc,
    Product, ProductDistinct, Rank, RegrAvgX, RegrAvgY, RegrCount, RegrIntercept, RegrR2, RegrSXX, RegrSXY,
    RegrSYY, RegrSlope, StddevPop, StddevSamp, StringAgg, StringAggDistinct, Sum, SumDistinct, VarPop,
    VarSamp, Xmlagg
}

internal enum SqlVolatility { Immutable, StablePerStatement, Volatile, Unknown }
internal enum FunctionCategory { Scalar, Aggregate, Window, Table }
/// <summary>The SQL treatment of NULL inputs in a value window function.</summary>
public enum NullTreatment
{
    /// <summary>Omit the modifier.</summary>
    Default,
    /// <summary>Include NULL inputs.</summary>
    RespectNulls,
    /// <summary>Skip NULL inputs.</summary>
    IgnoreNulls
}
/// <summary>The end from which NTH_VALUE counts rows.</summary>
public enum WindowValueOrigin
{
    /// <summary>Omit the modifier.</summary>
    Default,
    /// <summary>Count from the beginning.</summary>
    First,
    /// <summary>Count from the end.</summary>
    Last
}
/// <summary>The comparison quantifier of a SQL set.</summary>
public enum Quantifier
{
    /// <summary>At least one input must match.</summary>
    Any,
    /// <summary>Every input must match.</summary>
    All
}
internal enum GroupingKind { Empty, Rollup, Cube, GroupingSets }
internal enum SeekDirection { Before, After }
internal enum ComparisonSource { Query, Array }
internal enum PatternQuantifier { One, Any, All }
internal enum PredicateOperation
{
    Xor, IsDocument, IsJson, BinaryLike, BinaryNotLike, Like, NotLike, Similar, Overlaps,
    RowIsDistinctFrom, RowIsNotDistinctFrom, LikeIgnoreCase, Regex, Contains, StartsWith, EndsWith,
    ContainsIgnoreCase, StartsWithIgnoreCase, EndsWithIgnoreCase, EqualIgnoreCase, BetweenSymmetric, NotSimilar, InFields
}
internal enum RelationJoinConstraint { On, Using, Key }
internal enum TableFunctionKind { Named, GenerateSeries, Unnest, JsonEach, JsonTree, RowsFrom }
internal enum DocumentNullPolicy { Default, Null, Absent }
internal enum DocumentOnOutcome { Default, Null, Error, EmptyArray, EmptyObject, Value }
internal enum JsonWrapper { Default, Without, Conditional, Unconditional }
internal enum XmlConstruction { Document, Content, Element, Attributes, Forest, Pi, Serialize, SerializeDocument, SerializeContent, Query, Exists }
internal enum XmlPassing { Default, ByValue, ByReference }
internal enum SequenceAction { Current, Next }

internal sealed record AggregateCallNode(AggregateId Operation, ImmutableArray<SqlNode> Arguments,
    bool Distinct, SqlNode? Filter, ImmutableArray<SortNode> WithinGroup,
    SqlTypeDescriptor ResultType, string? ConversionId) : SqlNode(NodeKind.AggregateCall)
{
    internal NestedShapeDescriptor? CollectionShape
    {
        get;
        init
        {
            if (value is not null && Operation is not (AggregateId.MultisetAgg or AggregateId.MultisetAggDistinct))
                throw new KordaOrmException("KORM-NESTED-001", "Aggregate", "Only a multiset aggregate carries an element shape.");
            field = value;
        }
    }
    internal DocumentNullPolicy DocumentNulls { get; init; }
    internal SqlTypeDescriptor? Returning { get; init; }
    public ImmutableArray<SqlNode> Arguments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Arguments);
    public ImmutableArray<SortNode> WithinGroup { get; init => field = Frozen.Copy(value); } = Frozen.Copy(WithinGroup);
}
internal sealed record WindowCallNode(SqlNode Function, string? WindowName, WindowNode? InlineWindow,
    NullTreatment NullTreatment, WindowValueOrigin Origin, SqlNode? Offset, SqlNode? Default,
    SqlTypeDescriptor ResultType, string? ConversionId) : SqlNode(NodeKind.WindowCall)
{
    internal NamedWindowNode? DeclaredWindow { get; init; }
}
internal sealed record NamedFunctionNode(SqlName Name, FunctionCategory Category,
    ImmutableArray<SqlTypeDescriptor> ParameterTypes, SqlTypeDescriptor ResultType,
    ImmutableArray<SqlNode> Arguments, SqlVolatility Volatility, string CapabilityId)
    : SqlNode(NodeKind.NamedFunction)
{
    // DISTINCT applies to a declared aggregate call as a whole, including multi-column input.
    internal bool Distinct { get; init; }
    public ImmutableArray<SqlTypeDescriptor> ParameterTypes { get; init => field = Frozen.Copy(value); } = Frozen.Copy(ParameterTypes);
    public ImmutableArray<SqlNode> Arguments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Arguments);
}
internal sealed record TableRoutineDeclaration(SqlName Name, ImmutableArray<SqlTypeDescriptor> ParameterTypes,
    ImmutableArray<ResultColumn> Columns, SqlVolatility Volatility, string CapabilityId);

internal sealed record TableFunctionNode(SqlName? Name, TableFunctionKind Operation,
    ImmutableArray<SqlNode> Arguments, ImmutableArray<ResultColumn> Columns,
    bool WithOrdinality, string? OrdinalityColumn, bool Lateral, string Alias,
    RelationId Relation, string CapabilityId) : SqlNode(NodeKind.TableFunction)
{
    public ImmutableArray<SqlNode> Arguments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Arguments);
    internal TableRoutineDeclaration? Routine { get; init; }
    /// <summary>The ordered columns of this declaration.</summary>
    public ImmutableArray<ResultColumn> Columns { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Columns);
}
internal sealed record QuantifiedComparisonNode(ComparisonKind Comparison, SqlNode Left,
    Quantifier Quantifier, ComparisonSource Source, SqlNode Right, int Degree,
    ImmutableArray<SqlTypeDescriptor> ComparisonTypes) : SqlNode(NodeKind.QuantifiedComparison)
{
    public ImmutableArray<SqlTypeDescriptor> ComparisonTypes { get; init => field = Frozen.Copy(value); } = Frozen.Copy(ComparisonTypes);
}
internal sealed record PredicateNode(PredicateOperation Operation, ImmutableArray<SqlNode> Arguments,
    PatternQuantifier Quantifier, char? Escape) : SqlNode(NodeKind.Predicate)
{
    public ImmutableArray<SqlNode> Arguments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Arguments);
}
internal sealed record GroupingNode(GroupingKind Grouping, ImmutableArray<ImmutableArray<SqlNode>> Sets)
    : SqlNode(NodeKind.Grouping)
{
    public ImmutableArray<ImmutableArray<SqlNode>> Sets { get; init => field = Frozen.CopyRows(value); } = Frozen.CopyRows(Sets);
}
internal sealed record SeekNode(ImmutableArray<SortNode> Order, SeekDirection Direction,
    ImmutableArray<SqlNode> Keys, bool Inclusive) : SqlNode(NodeKind.Seek)
{
    public ImmutableArray<SortNode> Order { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Order);
    public ImmutableArray<SqlNode> Keys { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Keys);
}
internal sealed record JoinConstraintNode(RelationJoinConstraint Constraint, SqlNode? Predicate,
    ImmutableArray<ColumnNode> Using, ImmutableArray<AssignmentNode> Keys)
{
    public ImmutableArray<ColumnNode> Using { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Using);
    public ImmutableArray<AssignmentNode> Keys { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Keys);
}
internal sealed record SampleNode(SampleMethod? Method, SqlNode Size, SampleSizeType? Unit, SqlNode? Seed);
internal sealed record RelationDecorationNode(SqlNode Source, ResultShape Shape,
    bool Lateral, SampleNode? Sample, bool WithOrdinality, string? OrdinalityColumn,
    RelationId Relation, string Alias, ImmutableArray<SqlName> Hints) : SqlNode(NodeKind.RelationDecoration)
{
    internal bool Only { get; init; }
    public ImmutableArray<SqlName> Hints { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Hints);
}
internal readonly record struct SqlVariableId(int Value);
internal sealed record SqlVariable(SqlVariableId Id, string Name, SqlTypeDescriptor Type);
internal sealed record SqlVariableNode(SqlVariableId Id, SqlTypeDescriptor Type) : SqlNode(NodeKind.SqlVariable)
{
    internal string? DeclaredName { get; init; }
}
internal sealed record SQLLambdaNode(ImmutableArray<SqlVariable> Parameters, SqlNode Body,
    ImmutableArray<SlotId> CapturedSlots, SqlTypeDescriptor ResultType) : SqlNode(NodeKind.SQLLambda)
{
    public ImmutableArray<SqlVariable> Parameters { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Parameters);
    public ImmutableArray<SlotId> CapturedSlots { get; init => field = Frozen.Copy(value); } = Frozen.Copy(CapturedSlots);
}

internal sealed record DocumentMemberNode(SqlNode Key, SqlNode Value);
internal sealed record DocumentOutcome(DocumentOnOutcome Policy, SqlNode? DefaultValue);
internal sealed record JsonConstructionNode(FunctionId Operation, ImmutableArray<DocumentMemberNode> Members,
    ImmutableArray<SqlNode> Arguments, DocumentNullPolicy NullPolicy, SqlTypeDescriptor ResultType,
    JsonWrapper Wrapper, DocumentOutcome OnEmpty, DocumentOutcome OnError) : SqlNode(NodeKind.JsonConstruction)
{
    internal SqlTypeDescriptor BaseType { get; init; } = ResultType;
    internal SqlTypeDescriptor? Returning { get; init; }
    /// <summary>The logical result members in projection order.</summary>
    public ImmutableArray<DocumentMemberNode> Members { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Members);
    public ImmutableArray<SqlNode> Arguments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Arguments);
}
internal sealed record XmlConstructionNode(XmlConstruction Operation, SqlName? Name,
    ImmutableArray<DocumentMemberNode> Members, ImmutableArray<SqlNode> Arguments,
    XmlPassing Passing, SqlTypeDescriptor ResultType) : SqlNode(NodeKind.XmlConstruction)
{
    /// <summary>The logical result members in projection order.</summary>
    public ImmutableArray<DocumentMemberNode> Members { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Members);
    public ImmutableArray<SqlNode> Arguments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Arguments);
}
internal sealed record DocumentTableColumn(string Name, SqlTypeDescriptor Type,
    string? Path, bool Ordinality, DocumentOutcome OnEmpty, DocumentOutcome OnError);
internal sealed record JsonTableNode(SqlNode Input, string Path,
    ImmutableArray<DocumentTableColumn> Columns, RelationId Relation, string Alias,
    ResultShape Shape) : SqlNode(NodeKind.JsonTable)
{
    /// <summary>The ordered columns of this declaration.</summary>
    public ImmutableArray<DocumentTableColumn> Columns { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Columns);
}
internal sealed record XmlTableNode(SqlNode Input, string Path,
    ImmutableArray<DocumentTableColumn> Columns, XmlPassing Passing, RelationId Relation,
    string Alias, ResultShape Shape) : SqlNode(NodeKind.XmlTable)
{
    /// <summary>The ordered columns of this declaration.</summary>
    public ImmutableArray<DocumentTableColumn> Columns { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Columns);
}
internal sealed record UdtMemberDescriptor(SqlName Name, SqlTypeDescriptor Type, string? ConversionId);
internal sealed record UdtConstructorNode(SqlName Identity, ImmutableArray<UdtMemberDescriptor> Members,
    ImmutableArray<SqlNode> Arguments, SqlTypeDescriptor ResultType, string? ConversionId)
    : SqlNode(NodeKind.UdtConstructor)
{
    /// <summary>The logical result members in projection order.</summary>
    public ImmutableArray<UdtMemberDescriptor> Members { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Members);
    public ImmutableArray<SqlNode> Arguments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Arguments);
}
internal sealed record UdtMemberNode(SqlName Identity, SqlNode Source, ImmutableArray<UdtMemberDescriptor> Path,
    SqlTypeDescriptor ResultType, string? ConversionId) : SqlNode(NodeKind.UdtMember)
{
    public ImmutableArray<UdtMemberDescriptor> Path { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Path);
}
internal sealed record SequenceValueNode(SqlName Sequence, SequenceAction Action,
    SqlTypeDescriptor ResultType, SqlVolatility Volatility) : SqlNode(NodeKind.SequenceValue);
