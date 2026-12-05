using System.Collections.Immutable;

namespace Korda.Orm;

internal static class MySqlResultConversions
{
    // These expressions return signed LONG or LONGLONG on the wire for a logical Int32.
    // This includes the explicitly signed bit operators and the emulated WIDTH_BUCKET.
    private static bool Signed(FunctionId function) => function is FunctionId.BitAnd or FunctionId.BitCount or
        FunctionId.BitGet or FunctionId.BitNand or FunctionId.BitNor or FunctionId.BitNot or FunctionId.BitOr or
        FunctionId.Ascii or FunctionId.Sign or FunctionId.CharLength or FunctionId.BitLength or FunctionId.OctetLength or
        FunctionId.Position or FunctionId.BinaryLength or FunctionId.BinaryBitLength or FunctionId.BinaryOctetLength or
        FunctionId.BinaryPosition or FunctionId.VendorUncompressedLength or FunctionId.WidthBucket or FunctionId.BitSet or
        FunctionId.Epoch or FunctionId.Hour or FunctionId.Minute or FunctionId.Second or FunctionId.Year or FunctionId.Month or FunctionId.Day or
        FunctionId.DayOfWeek or FunctionId.IsoDayOfWeek or FunctionId.DayOfYear or FunctionId.Week or
        FunctionId.Quarter or FunctionId.Century or FunctionId.Millennium or FunctionId.Decade or
        FunctionId.Extract or FunctionId.DateDiff or FunctionId.LocalDateDiff or FunctionId.TimestampDiff or FunctionId.LocalDateTimeDiff or
        FunctionId.BitXNor or FunctionId.BitXor or FunctionId.Shl or FunctionId.Shr;

    internal static ResultShape Apply(SqlNode root, ImmutableArray<ProjectionItem> items, ResultShape shape, DatabaseFamily family)
    {
        ImmutableArray<ResultColumn>.Builder? physical = null;
        ProjectionOrigins? origins = null;
        HashSet<SqlNode>? visited = null;
        string typeId;
        for (int i = 0; i < shape.Columns.Length; ++i)
        {
            var column = shape.Columns[i];
            typeId = column.Type.Id.Value;
            if (column.ConversionId is not null) continue;
            if (family == DatabaseFamily.MySql && typeId == "int64" && root is not SetNode &&
                WindowFunction(items[i].Expression)?.Function is FunctionId.RowNumber or FunctionId.Rank or FunctionId.DenseRank or FunctionId.Ntile)
            {
                physical ??= shape.Columns.ToBuilder();
                physical[i] = column with { ConversionId = "mysql.window-rank.int64" };
                continue;
            }
            if (
                typeId is not ("int16" or "int32" or "uint64" or "float32" or "uuid" or "timestamptz") &&
                !(family == DatabaseFamily.MariaDb && typeId is "int64" or "interval-day-second") &&
                !(family == DatabaseFamily.MySql && typeId == "json")) continue;
            visited?.Clear();
            bool requiresConversion = root is SetNode set ? ProjectionOrigins.Output(set, i, Carries) : Carries(items[i].Expression);
            if (!requiresConversion) continue;
            physical ??= shape.Columns.ToBuilder();
            physical[i] = column with
            {
                ConversionId = typeId switch
                {
                    "json" => "mysql.json-query.text",
                    "int64" => "mariadb.signed.int64",
                    "interval-day-second" => "mariadb.literal.interval-micros",
                    "uint64" => "mysql.expression.uint64",
                    "uuid" => "values.uuid.canonical",
                    "timestamptz" => "clock.utc-datetime",
                    "float32" => "values.float32.exact",
                    _ => SqlSemanticBuilder.CheckedIntegerConversion(column.Type)
                }
            };
        }
        if (physical is null) return shape;
        var columns = physical.MoveToImmutable();
        return new(columns, UpdateRowMembers(shape.Members, columns, 0));

        bool Carries(SqlNode node)
        {
            node = SqlSemanticBuilder.Unalias(node);
            if (typeId == "json" && MySqlJsonPacket.TextualJson(node)) return true;
            if (typeId is "int16" or "int32" && WindowFunction(node) is { Arguments: [var first], Function:
                    FunctionId.FirstValue or FunctionId.LastValue or FunctionId.NthValue or FunctionId.Lead or FunctionId.Lag })
                return family == DatabaseFamily.MySql || Carries(first);
            if (typeId is "int16" or "int32" && node is OverNode { Function: var aggregate })
            {
                // MySQL widens native integer columns in window extrema. MariaDB keeps their
                // widths but reports a wider signed value for literals and bound arguments.
                var operand = aggregate switch
                {
                    AggregateCallNode { Operation: AggregateId.Min or AggregateId.Max, Arguments: [var arg] } => arg,
                    FunctionNode { Function: FunctionId.Min or FunctionId.Max, Arguments: [var arg] } => arg,
                    _ => null
                };
                if (operand is not null) return family == DatabaseFamily.MySql || Carries(operand);
            }
            switch (node)
            {
                case JsonConstructionNode { Operation: FunctionId.JsonValue or FunctionId.JsonQuery, Returning: { } instantType }
                    when typeId == "timestamptz" && MySqlJsonConstructedResult.UtcPrecision(instantType).HasValue:
                case FunctionNode { Function: FunctionId.Microsecond } when family == DatabaseFamily.MySql && typeId == "int32":
                case JsonConstructionNode { Operation: FunctionId.JsonValue or FunctionId.JsonQuery, Returning: { } result }
                    when typeId == "uuid" && MySqlJsonUuid.Accepts(result):
                case FunctionNode { Function: FunctionId.Uuid } when family == DatabaseFamily.MySql && typeId == "uuid":
                    return true;
                // Direct result parameters and literals may use a wider signed protocol type.
                case ParameterNode { Type.Id.Value: var parameterType }
                    when typeId == parameterType && typeId is "int16" or "int32" or "int64" or "uint64":
                case ParameterNode input when typeId == "uuid" &&
                    (input.Type == SqlTypes.Uuid.Descriptor || input.Type == SqlTypes.NullableUuid.Descriptor):
                case ParameterNode floating when typeId == "float32" &&
                    (floating.Type == SqlTypes.Float32.Descriptor || floating.Type == SqlTypes.NullableFloat32.Descriptor):
                case ParameterNode instant when typeId == "timestamptz" &&
                    (instant.Type == SqlTypes.TimestampTz.Descriptor || instant.Type == SqlTypes.NullableTimestampTz.Descriptor):
                case LiteralNode { Value: TypedLiteral.IntegerValue, Type.Id.Value: "int64" } when typeId == "int64":
                case FunctionNode { Function: FunctionId.BinToUuid } when typeId == "uuid":
                case LiteralNode { Type.Id.Value: "uuid", Value: TypedLiteral.GuidValue } when typeId == "uuid" && family == DatabaseFamily.MySql:
                case LiteralNode { Type.Id.Value: "interval-day-second", Value: TypedLiteral.IntervalValue or TypedLiteral.NullValue }
                    when typeId == "interval-day-second" && family == DatabaseFamily.MariaDb:
                case LiteralNode { Type.Id.Value: "float32", Value: TypedLiteral.FloatValue or TypedLiteral.NullValue } when typeId == "float32":
                case LiteralNode { Type.Id.Value: "uint64", Value: TypedLiteral.UnsignedValue or TypedLiteral.NullValue } when typeId == "uint64":
                case LiteralNode { Value: TypedLiteral.IntegerValue, Type.Id.Value: var literalType }
                    when typeId == literalType && typeId is "int16" or "int32":
                case FunctionNode { Function: FunctionId.Extract } when typeId == "int16":
                // MariaDB widens the CASE used for a filtered integer extremum.
                case AggregateCallNode { Operation: AggregateId.Min or AggregateId.Max,
                    Arguments: [CaseNode { CaseKind: CaseKind.Searched, Operand: null, Branches.Length: 1, Else: null }],
                    ResultType.Id.Value: var extremumType }
                    when family == DatabaseFamily.MariaDb && typeId == extremumType && typeId is "int16" or "int32":
                // These aggregate writers explicitly CAST signed, widening narrow integral results on the wire.
                case AggregateCallNode { Operation: AggregateId.Mode or AggregateId.MinBy or AggregateId.MaxBy or
                    AggregateId.BitAndAgg or AggregateId.BitNandAgg or AggregateId.BitNorAgg or AggregateId.BitOrAgg or
                    AggregateId.BitXNorAgg or AggregateId.BitXorAgg, ResultType.Id.Value: var resultType }
                    when typeId == resultType && typeId is "int16" or "int32":
                // Both FIELD(...) and its single-operand CASE return a signed LONGLONG position on MySQL.
                case FunctionNode { Function: FunctionId.FieldPosition } when family == DatabaseFamily.MySql && typeId == "int32":
                // MySQL GROUPING(key) returns a signed LONGLONG mask for a single Int32 key indicator.
                case FunctionNode { Function: FunctionId.Grouping } when family == DatabaseFamily.MySql && typeId == "int32":
                case FunctionNode bit when typeId == "int32" && Signed(bit.Function):
                case JsonConstructionNode { Operation: FunctionId.JsonArrayLength } when typeId == "int32" && family == DatabaseFamily.MySql:
                // MariaDB reports a signed LONG or LONGLONG according to the promoted expression's value range.
                case FunctionNode { Function: FunctionId.Extract or FunctionId.ExtractLarge } when typeId == "int64":
                case ArithmeticNode { ResultType.Id.Value: "int64" } when typeId == "int64":
                case CastNode { ValuesParameterType: false, ResultType.Id.Value: var targetId, Value: LiteralNode { Value: TypedLiteral.NullValue } }
                    when targetId == typeId && typeId is "int16" or "int32" or "int64":
                case CastNode { ValuesParameterType: false, ResultType.Id.Value: "int64",
                    Value: LiteralNode { Value: TypedLiteral.IntegerValue } } when typeId == "int64":
                case JsonConstructionNode { Operation: FunctionId.JsonValue or FunctionId.JsonQuery, Returning: var target }
                    when typeId == target?.Id.Value && (target == SqlTypes.NullableFloat32.Descriptor || target == SqlTypes.Float32.Descriptor ||
                        target == SqlTypes.NullableInt16.Descriptor || target == SqlTypes.Int16.Descriptor ||
                        target == SqlTypes.NullableInt32.Descriptor || target == SqlTypes.Int32.Descriptor):
                case LiteralNode { Value: TypedLiteral.InstantValue or TypedLiteral.TimestampValue { Value.Kind: DateTimeKind.Utc } }
                    when typeId == "timestamptz":
                case FunctionNode { Function: FunctionId.Instant, Arguments: [ParameterNode] } when typeId == "timestamptz":
                case FunctionNode { Function: FunctionId.CurrentInstant or FunctionId.CurrentOffsetDateTime or FunctionId.OffsetDateTime }
                    when typeId == "timestamptz":
                case CastNode { ValuesParameterType: true, ResultType.Id.Value: var id } when id == typeId && id is "float32" or "uuid" or "timestamptz":
                    return true;
                case NullabilityNode lift:
                    return Carries(lift.Value);
                case ScalarSubqueryNode scalar:
                    return ProjectionOrigins.Output(scalar.Query, 0, Carries);
                // MySQL can widen a signed INT CASE to BIGINT when the query materializes
                // its output (including SELECT DISTINCT). Both widths use the checked reader.
                case CaseNode { ResultType.Id.Value: "int32" } when family == DatabaseFamily.MySql && typeId == "int32":
                    return true;
                case CaseNode choice:
                    return choice.Branches.Any(b => Carries(b.Result)) || choice.Else is { } fallback && Carries(fallback);
                case FunctionNode { Function: FunctionId.Greatest or FunctionId.Least } extremum when typeId is "int16" or "int32" or "int64":
                    return extremum.Arguments.Any(arg => Carries(arg) || arg is LiteralNode { Value: TypedLiteral.NullValue });
                case FunctionNode { Function: FunctionId.Decode } decode
                    when typeId == "int16" || family == DatabaseFamily.MySql && typeId == "int32":
                    // DECODE writes a CASE. Only branch results and the final fallback determine its reader.
                    for (int i = 2; i < decode.Arguments.Length - 1; i += 2)
                        if (Carries(decode.Arguments[i])) return true;
                    return Carries(decode.Arguments[^1]);
                case FunctionNode { Function: FunctionId.Coalesce } coalesce:
                    return coalesce.Arguments.Any(Carries);
                case FunctionNode { Function: FunctionId.NullIf } nullIf:
                    return Carries(nullIf.Arguments[0]);
                case ColumnNode column:
                    if (root is SelectNode { From: TableNode table } && table.Relation == column.Relation) return false;
                    visited ??= new(ReferenceEqualityComparer.Instance);
                    if (!visited.Add(column)) return false;
                    origins ??= Collect(root);
                    return origins.Column(column.Relation, column.Name.Segments[^1], visited, Carries,
                        (function, ordinal) => function.Operation == TableFunctionKind.GenerateSeries &&
                            (ordinal == 0 && typeId == "int32" || ordinal == 1 && function.WithOrdinality && typeId == "int64"));
                default:
                    return false;
            }
        }
    }

    private static FunctionNode? WindowFunction(SqlNode node) => SqlSemanticBuilder.Unalias(node) switch
    {
        WindowCallNode { Function: FunctionNode function } => function,
        OverNode { Function: FunctionNode function } => function,
        OverNode { Function: WindowCallNode { Function: FunctionNode function } } => function,
        _ => null
    };

    // Each flattened row repeats its physical column descriptors relative to its own start.
    // JSON collection contents use the JSON decoder and have a separate logical layout.
    private static ImmutableArray<ResultMember> UpdateRowMembers(ImmutableArray<ResultMember> members,
        ImmutableArray<ResultColumn> columns, int firstOrdinal)
    {
        ImmutableArray<ResultMember>.Builder? updated = null;
        for (int i = 0; i < members.Length; i++)
        {
            var member = members[i];
            if (member.Kind is not (ResultMemberKind.RequiredRow or ResultMemberKind.OptionalRow) ||
                member.Nested is not { } nested) continue;
            int start = firstOrdinal + member.FirstOrdinal;
            ImmutableArray<ResultColumn>.Builder? relative = null;
            for (int j = 0; j < member.Width; j++)
            {
                var conversion = columns[start + j].ConversionId;
                if (nested.RowColumns[j].ConversionId == conversion) continue;
                relative ??= nested.RowColumns.ToBuilder();
                relative[j] = relative[j] with { ConversionId = conversion };
            }
            if (relative is null) continue;
            updated ??= members.ToBuilder();
            updated[i] = member with { Nested = nested with
            {
                RowColumns = relative.MoveToImmutable(),
                RowMembers = UpdateRowMembers(nested.RowMembers, columns, start)
            } };
        }
        return updated?.MoveToImmutable() ?? members;
    }

    private static ProjectionOrigins Collect(SqlNode root)
    {
        var origins = new ProjectionOrigins();
        var seen = new HashSet<SqlNode>(ReferenceEqualityComparer.Instance);
        Inspect(root);
        return origins;

        void Inspect(SqlNode node)
        {
            if (!seen.Add(node)) return;
            origins.Observe(node);
            foreach (var child in QueryExpressions.Children(node)) Inspect(child);
        }
    }
}
