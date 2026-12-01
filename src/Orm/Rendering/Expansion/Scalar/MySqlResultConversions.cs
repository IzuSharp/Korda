using System.Collections.Immutable;

namespace Korda.Orm;

internal static class MySqlResultConversions
{
    // MySQL-family bit operators produce unsigned BIGINT. The writer casts the
    // signed Int32 results to SIGNED, whose wire width can still be BIGINT.
    private static bool Signed(FunctionId function) => function is FunctionId.BitAnd or FunctionId.BitCount or
        FunctionId.BitGet or FunctionId.BitNand or FunctionId.BitNor or FunctionId.BitNot or FunctionId.BitOr or
        FunctionId.BitSet or FunctionId.BitXNor or FunctionId.BitXor or FunctionId.Shl or FunctionId.Shr;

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
            if (column.ConversionId is not null || typeId is not ("int16" or "int32" or "float32" or "uuid" or "timestamptz") &&
                !(family == DatabaseFamily.MariaDb && typeId == "int64")) continue;
            visited?.Clear();
            bool requiresConversion = root is SetNode set ? ProjectionOrigins.Output(set, i, Carries) : Carries(items[i].Expression);
            if (!requiresConversion) continue;
            physical ??= shape.Columns.ToBuilder();
            physical[i] = column with { ConversionId = typeId switch
            {
                "int64" => "mariadb.signed.int64",
                "float32" => "values.float32.exact",
                "uuid" => "values.uuid.canonical",
                "timestamptz" => "clock.utc-datetime",
                _ => SqlSemanticBuilder.CheckedIntegerConversion(column.Type)
            } };
        }
        if (physical is null) return shape;
        var columns = physical.MoveToImmutable();
        return new(columns, UpdateRowMembers(shape.Members, columns, 0));

        bool Carries(SqlNode node)
        {
            node = SqlSemanticBuilder.Unalias(node);
            switch (node)
            {
                // Direct result parameters and literals may use a wider signed protocol type.
                case ParameterNode { Type.Id.Value: var parameterType }
                    when typeId == parameterType && typeId is "int16" or "int32" or "int64":
                case LiteralNode { Value: TypedLiteral.IntegerValue, Type.Id.Value: var literalType }
                    when typeId == literalType && typeId is "int16" or "int32":
                case FunctionNode bit when typeId == "int32" && Signed(bit.Function):
                case JsonConstructionNode { Operation: FunctionId.JsonValue, Returning: var target }
                    when typeId == "float32" && target == SqlTypes.NullableFloat32.Descriptor:
                case LiteralNode { Value: TypedLiteral.InstantValue or TypedLiteral.TimestampValue { Value.Kind: DateTimeKind.Utc } }
                    when typeId == "timestamptz":
                case FunctionNode { Function: FunctionId.CurrentInstant or FunctionId.CurrentOffsetDateTime or FunctionId.OffsetDateTime }
                    when typeId == "timestamptz":
                case CastNode { ValuesParameterType: true, ResultType.Id.Value: var id } when id == typeId && id is "float32" or "uuid" or "timestamptz":
                    return true;
                case NullabilityNode lift:
                    return Carries(lift.Value);
                case ScalarSubqueryNode scalar:
                    return ProjectionOrigins.Output(scalar.Query, 0, Carries);
                case CaseNode choice:
                    return choice.Branches.Any(b => Carries(b.Result)) || choice.Else is { } fallback && Carries(fallback);
                case FunctionNode { Function: FunctionId.Coalesce } coalesce:
                    return coalesce.Arguments.Any(Carries);
                case FunctionNode { Function: FunctionId.NullIf } nullIf:
                    return Carries(nullIf.Arguments[0]);
                case ColumnNode column:
                    if (root is SelectNode { From: TableNode table } && table.Relation == column.Relation) return false;
                    visited ??= new(ReferenceEqualityComparer.Instance);
                    if (!visited.Add(column)) return false;
                    origins ??= Collect(root);
                    return origins.Column(column.Relation, column.Name.Segments[^1], visited, Carries);
                default:
                    return false;
            }
        }
    }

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
