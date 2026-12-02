using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A comparison operation under SQL NULL semantics.</summary>
public enum ComparisonKind
{
    /// <summary>The eq option.</summary>
    Eq,
    /// <summary>The ne option.</summary>
    Ne,
    /// <summary>The lt option.</summary>
    Lt,
    /// <summary>The le option.</summary>
    Le,
    /// <summary>The gt option.</summary>
    Gt,
    /// <summary>The ge option.</summary>
    Ge,
    /// <summary>The is distinct from option.</summary>
    IsDistinctFrom,
    /// <summary>The is not distinct from option.</summary>
    IsNotDistinctFrom,
}
/// <summary>The conjunction joining two SQL conditions.</summary>
public enum BooleanKind
{
    /// <summary>The and option.</summary>
    And,
    /// <summary>The or option.</summary>
    Or,
}
/// <summary>The arithmetic operation applied to the typed operands.</summary>
public enum ArithmeticKind
{
    /// <summary>The add option.</summary>
    Add,
    /// <summary>The subtract option.</summary>
    Subtract,
    /// <summary>The multiply option.</summary>
    Multiply,
    /// <summary>The negate option.</summary>
    Negate,
    /// <summary>The abs option.</summary>
    Abs,
    /// <summary>The integer divide option.</summary>
    IntegerDivide,
    /// <summary>The divide option.</summary>
    Divide,
    /// <summary>The modulo option.</summary>
    Modulo,
}
/// <summary>Whether CASE evaluates a single operand or ordered conditions.</summary>
public enum CaseKind
{
    /// <summary>The searched option.</summary>
    Searched,
    /// <summary>The simple option.</summary>
    Simple,
}
internal enum FunctionId
{
    Count, Sum, Min, Max, Avg, Coalesce, NullIf, Concat, Lower, Upper, Length, RowNumber, Rank, DenseRank,
    Abs, Acos, Acosh, Acot, Acoth, Aggregate, AggregateDistinct, AnyValue, ApproxCountDistinct,
    ApproxCountLargeDistinct, ApproxPercentileCont, ApproxPercentileDisc, Array, ArrayAgg, ArrayAggDistinct,
    ArrayAllMatch, ArrayAnyMatch, ArrayAppend, ArrayConcat, ArrayContains, ArrayFilter, ArrayGet, ArrayMap,
    ArrayNoneMatch, ArrayOverlap, ArrayPrepend, ArrayRemove, ArrayReplace, ArrayReverse, ArrayToString, Ascii,
    Asin, Asinh, Atan, Atan2, Atanh, AvgDistinct, BinToUuid, BinaryBitLength, BinaryConcat, BinaryLength,
    BinaryListAgg, BinaryListAggDistinct, BinaryLtrim, BinaryMd5, BinaryOctetLength, BinaryOverlay,
    BinaryPosition, BinaryRtrim, BinarySubstring, BinaryTrim, BitAnd, BitAndAgg, BitCount, BitGet, BitLength,
    BitNand, BitNandAgg, BitNor, BitNorAgg, BitNot, BitOr, BitOrAgg, BitSet, BitXNor, BitXNorAgg, BitXor,
    BitXorAgg, BoolAnd, BoolOr, Cardinality, Case, Cbrt, Ceil, Century, CharLength, Choose, Chr, ConcatWs,
    Corr, Cos, Cosh, Cot, Coth, CountDistinct, CountLarge, CountLargeDistinct, CovarPop, CovarSamp, CumeDist,
    CurrentCatalog, CurrentDate, CurrentInstant, CurrentLocalDate, CurrentLocalDateTime, CurrentLocalTime,
    CurrentOffsetDateTime, CurrentOffsetTime, CurrentSchema, CurrentTime, CurrentTimestamp, CurrentUser, Date,
    DateAdd, DateDiff, DateSub, Day, DayOfWeek, DayOfYear, Decade, Decode, Deg, Digits, E, Epoch, EpochLarge,
    Every, Exp, Extract, ExtractLarge, FirstValue, Floor, Function, Greatest, GroupConcat,
    GroupConcatDistinct, Hour, If, Ifnull, Iif, Instant, Isnull, IsoDayOfWeek, JsonArray, JsonArrayAgg,
    JsonArrayAggDistinct, JsonArrayLength, JsonEntry, JsonExists, JsonGetAttribute, JsonGetAttributeAsText,
    JsonGetElement, JsonGetElementAsText, JsonInsert, JsonKeyExists, JsonKeys, JsonObject, JsonObjectAgg,
    JsonQuery, JsonRemove, JsonReplace, JsonSet, JsonValue, JsonbArray, JsonbArrayAgg, JsonbArrayAggDistinct,
    JsonbArrayLength, JsonbExists, JsonbGetAttribute, JsonbGetAttributeAsText, JsonbGetElement,
    JsonbGetElementAsText, JsonbInsert, JsonbKeyExists, JsonbKeys, JsonbObject, JsonbObjectAgg, JsonbQuery,
    JsonbRemove, JsonbReplace, JsonbSet, JsonbValue, Lag, Lambda, LastValue, Lead, Least, Left, ListAgg,
    ListAggDistinct, Ln, LocalDate, LocalDateAdd, LocalDateDiff, LocalDateSub, LocalDateTime,
    LocalDateTimeAdd, LocalDateTimeDiff, LocalDateTimeSub, LocalTime, Log, Log10, Lpad, Ltrim, MaxBy,
    MaxDistinct, Md5, Median, Microsecond, Mid, Millennium, Millisecond, MinBy, MinDistinct, Minus, Minute,
    Mode, Month, Neg, NoJsonEntry, Now, NthValue, Ntile, Nvl, Nvl2, OctetLength, OffsetDateTime, OffsetTime,
    Overlay, PercentRank, PercentileCont, PercentileDisc, Pi, Position, Power, Product, ProductDistinct,
    Quarter, Rad, Rand, RatioToReport, RegexpReplaceAll, RegexpReplaceFirst, RegrAvgX, RegrAvgY, RegrCount,
    RegrIntercept, RegrR2, RegrSXX, RegrSXY, RegrSYY, RegrSlope, Repeat, Replace, Reverse, Right, Root, Round,
    Rpad, Rtrim, Second, Shl, Shr, Sign, Sin, Sinh, Space, SplitPart, Sqrt, Square, StddevPop, StddevSamp,
    StringAgg, StringAggDistinct, StringToArray, Substring, SubstringIndex, SumDistinct, Tan, Tanh, Tau, Time,
    Timestamp, TimestampAdd, TimestampDiff, TimestampSub, Timezone, TimezoneHour, TimezoneMinute, ToChar,
    ToDate, ToHex, ToLocalDate, ToLocalDateTime, ToTimestamp, Translate, Trim, Trunc, Uuid, UuidToBin, VarPop,
    VarSamp, Week, When, WidthBucket, Xmlagg, Xmlattributes, Xmlcomment, Xmlconcat, Xmlelement, Xmlexists,
    Xmlforest, XmlparseContent, XmlparseDocument, Xmlpi, Xmlquery, XmlserializeContent, XmlserializeDocument,
    Year, Grouping, ArrayFill, ArrayLength, FieldPosition,

    // Vendor-specific semantics keep distinct discriminants from equally named portable operations.
    VendorAesDecrypt = 1024, VendorAesEncrypt, VendorCompress, VendorDecode, VendorDesDecrypt,
    VendorDesEncrypt, VendorEncode, VendorPassword, VendorSha1, VendorSha2, VendorUncompress,
    VendorUncompressedLength, CubridDecr, CubridIncr,

}
internal sealed record BetweenNode(SqlNode Value, SqlNode Lower, SqlNode Upper,
    bool Negated) : SqlNode(NodeKind.Between);
internal sealed record ArithmeticNode(ArithmeticKind Operation, SqlNode Left,
    SqlNode? Right, SqlTypeDescriptor ResultType, string? ConversionId)
    : SqlNode(NodeKind.Arithmetic);
internal sealed record FunctionNode(FunctionId Function, ImmutableArray<SqlNode> Arguments,
    SqlTypeDescriptor ResultType, string? ConversionId, bool Distinct)
    : SqlNode(NodeKind.Function)
{
    internal bool DecodeHasImplicitElse { get; init; }
    public ImmutableArray<SqlNode> Arguments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Arguments);
}
internal sealed record CastNode(SqlNode Value, SqlTypeDescriptor ResultType,
    string? ConversionId) : SqlNode(NodeKind.Cast)
{
    internal bool ValuesParameterType { get; init; }
    internal bool SerializeJsonResult { get; init; }
}
internal sealed record NullabilityNode(SqlNode Value, SqlTypeDescriptor ResultType,
    string? ConversionId) : SqlNode(NodeKind.Nullability);
internal sealed record CaseBranchNode(SqlNode Test, SqlNode Result);
internal sealed record CaseNode(CaseKind CaseKind, SqlNode? Operand,
    ImmutableArray<CaseBranchNode> Branches, SqlNode? Else,
    SqlTypeDescriptor ResultType, string? ConversionId) : SqlNode(NodeKind.Case)
{
    public ImmutableArray<CaseBranchNode> Branches { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Branches);
}
internal sealed record LikeNode(SqlNode Value, SqlNode Pattern, char Escape,
    bool Negated) : SqlNode(NodeKind.Like);
internal sealed record RowValueNode(ImmutableArray<SqlNode> Items,
    ImmutableArray<SqlTypeDescriptor> Types, ImmutableArray<string?> ConversionIds)
    : SqlNode(NodeKind.RowValue)
{
    internal RowValueNode RequireDegree(int? degree = null)
    {
        if (Items.IsEmpty || Items.Length != Types.Length || Items.Length != ConversionIds.Length
            || (degree.HasValue && degree.Value != Items.Length) || Items.Any(item => item is null)
            || Types.Any(type => type is null))
            throw Diagnostics.Argument("KORM-QUERY-002", nameof(Items), "Row components and descriptors must match the row degree.");
        return this;
    }

    public ImmutableArray<SqlNode> Items { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Items);
    /// <summary>The SQL descriptors in component order.</summary>
    public ImmutableArray<SqlTypeDescriptor> Types { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Types);
    public ImmutableArray<string?> ConversionIds { get; init => field = Frozen.Copy(value); } = Frozen.Copy(ConversionIds);
}
internal sealed record RowCompareNode(ComparisonKind Comparison,
    RowValueNode Left, RowValueNode Right) : SqlNode(NodeKind.RowCompare);
internal sealed record RowNullTestNode(RowValueNode Row, bool Negated)
    : SqlNode(NodeKind.RowNullTest);
internal sealed record RowInNode(RowValueNode Row, QueryNode Query, bool Negated)
    : SqlNode(NodeKind.RowIn);
