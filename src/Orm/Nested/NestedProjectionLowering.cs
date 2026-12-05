using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

// Only result-boundary projections are flattened. A row inside a JSON cell is still one JSON cell.
internal sealed class NestedProjectionLowering(SqlProfile profile, ImmutableArray<ProjectionItem> items)
{
    private readonly HashSet<string> reserved = items.Select(i => i.Alias).ToHashSet(StringComparer.Ordinal);
    private readonly ImmutableArray<ProjectionItem>.Builder output = ImmutableArray.CreateBuilder<ProjectionItem>();
    private readonly ImmutableArray<ResultColumn>.Builder columns = ImmutableArray.CreateBuilder<ResultColumn>();
    private int nodeIndex;

    internal (ImmutableArray<ProjectionItem> Items, ResultShape Shape) BuildShape()
    {
        var members = ImmutableArray.CreateBuilder<ResultMember>(items.Length);
        foreach (var item in items)
            members.Add(Expand(item, false, 0, item.Alias, null));
        return (output.ToImmutable(), new(columns.ToImmutable(), members.MoveToImmutable()));
    }

    internal static bool ContainsNested(ImmutableArray<ProjectionItem> items) =>
        items.Any(item => SqlSemanticBuilder.Unalias(item.Expression) is NestedRowNode or NestedOptionalRowNode or
            NestedMultisetNode or AggregateCallNode {Operation: AggregateId.MultisetAgg or AggregateId.MultisetAggDistinct});

    private ResultMember Expand(ProjectionItem item, bool nullable, int groupStart, string alias, int? parent)
    {
        var expression = SqlSemanticBuilder.Unalias(item.Expression);
        int start = columns.Count;
        ResultMemberKind kind;
        NestedShapeDescriptor? shape;
        switch (expression)
        {
            case NestedRowNode row:
                kind = ResultMemberKind.RequiredRow;
                shape = ExpandRow(row.Items, row.Shape, null, nullable);
                break;
            case NestedOptionalRowNode optional:
                kind = ResultMemberKind.OptionalRow;
                shape = ExpandRow(optional.Items, optional.Shape, Presence(optional), nullable);
                break;
            case NestedMultisetNode collection:
                kind = ResultMemberKind.Collection;
                shape = collection.Shape;
                NestedValidator.ValidateCellEncoding(shape, profile);
                Add(expression, parent.HasValue ? alias : PhysicalAlias(nodeIndex++, 0), PayloadType(item.Type), nullable, "nested.payload.utf8");
                break;
            case AggregateCallNode {Operation: AggregateId.MultisetAgg or AggregateId.MultisetAggDistinct} aggregate:
                kind = ResultMemberKind.Collection;
                shape = SqlSemanticBuilder.RequireCollectionShape(aggregate);
                NestedValidator.ValidateCellEncoding(shape, profile);
                Add(expression, parent.HasValue ? alias : PhysicalAlias(nodeIndex++, 0), PayloadType(item.Type), nullable, "nested.payload.utf8");
                break;
            default:
                kind = ResultMemberKind.Scalar;
                shape = null;
                Add(expression, alias, item.Type, nullable, SqlSemanticBuilder.EffectiveConversion(expression));
                break;
        }
        return new(item.Alias, start - groupStart, columns.Count - start, kind, item.Type, shape);
    }

    private NestedShapeDescriptor ExpandRow(ImmutableArray<ProjectionItem> children, NestedShapeDescriptor declared,
        CastNode? presence, bool nullable)
    {
        int index = nodeIndex++, start = columns.Count;
        if (presence is not null)
        {
            // MariaDB exposes the signed 0/1 CASE as LONG even under CAST AS SIGNED.
            string? conversion = profile.Family == DatabaseFamily.MariaDb ? "mariadb.signed.int64" : null;
            Add(presence with { ConversionId = conversion }, PhysicalAlias(index, null), presence.ResultType, nullable, conversion);
        }
        var members = ImmutableArray.CreateBuilder<ResultMember>(children.Length);
        var json = ImmutableArray.CreateBuilder<NestedJsonMember>(children.Length);
        for (int i = 0; i < children.Length; i++)
        {
            var child = children[i];
            var nested = SqlSemanticBuilder.Unalias(child.Expression) is NestedRowNode or NestedOptionalRowNode;
            var alias = nested ? child.Alias : PhysicalAlias(index, i);
            var member = Expand(child, nullable || presence is not null, start, alias, index);
            members.Add(member);
            json.Add(declared.JsonMembers[i] with { Nested = member.Nested });
        }
        var physical = ImmutableArray.CreateBuilder<ResultColumn>(columns.Count - start);
        for (int i = start; i < columns.Count; i++)
            physical.Add(columns[i] with { Ordinal = i - start });
        return declared with { RowColumns = physical.MoveToImmutable(), RowMembers = members.MoveToImmutable(),
            JsonMembers = json.MoveToImmutable() };
    }

    private SqlTypeDescriptor PayloadType(SqlTypeDescriptor collectionType)
    {
        var id = new SqlTypeId(profile.Family switch
        {
            DatabaseFamily.PostgreSql => "pg.jsonb",
            DatabaseFamily.MySql => "json",
            DatabaseFamily.Sqlite or DatabaseFamily.MariaDb => "text",
            _ => throw new ArgumentOutOfRangeException(nameof(profile))
        });
        return collectionType.RuntimeClrType is null
            ? SqlTypeDescriptor.FromMetadata(id, ClrTypeIdentity.FromRuntime(typeof(ReadOnlyMemory<byte>)), SqlNullability.NonNull, new())
            : new(id, typeof(ReadOnlyMemory<byte>), SqlNullability.NonNull, new());
    }

    private void Add(SqlNode expression, string alias, SqlTypeDescriptor type, bool nullable, string? conversion)
    {
        var physical = nullable ? type with { Nullability = SqlNullability.Nullable } : type;
        if (conversion == "nested.payload.utf8")
            expression = new NullabilityNode(expression, physical, conversion);
        columns.Add(new(columns.Count, alias, physical, conversion));
        output.Add(new(expression, alias, physical));
    }

    private string PhysicalAlias(int index, int? cell)
    {
        string suffix = cell is null ? "p" : "c" + cell.Value.ToString(CultureInfo.InvariantCulture);
        string alias = "__korda_n" + index.ToString(CultureInfo.InvariantCulture) + "_" + suffix;
        if (!reserved.Add(alias))
            throw new KordaOrmException("KORM-SCOPE-002", "Nested.Projection", "A generated nested alias collides with a projection alias.")
                { ColumnAlias = alias };
        return alias;
    }

    private static CastNode Presence(NestedOptionalRowNode optional)
    {
        if (optional.Shape.RowColumns is not [{ Type: var type, ConversionId: null }, ..] || type != SqlTypes.Int64.Descriptor)
            throw new KordaOrmException("KORM-NESTED-001", "Nested.Optional",
                $"Nested row '{optional.Shape.MappingId}' requires a non-null Int64 presence column.")
                { ExpressionPath = optional.Shape.MappingId };
        SqlNode absent = optional.Shape.Presence switch
        {
            NestedPresencePolicy.Key when optional.PresenceKey is not null => new NullTestNode(optional.PresenceKey, false),
            NestedPresencePolicy.AllNull when optional.PresenceKey is null =>
                SqlSemanticBuilder.FlattenRequiredCells(optional.Items).Select(x => (SqlNode)new NullTestNode(x, false))
                    .Aggregate((left, right) => new JunctionNode(BooleanKind.And, left, right)),
            _ => throw new KordaOrmException("KORM-NESTED-001", "Nested.Optional",
                $"Nested row '{optional.Shape.MappingId}' has no valid presence proof.")
        };
        var zero = new LiteralNode(new TypedLiteral.IntegerValue(0), type);
        var one = new LiteralNode(new TypedLiteral.IntegerValue(1), type);
        return new CastNode(new CaseNode(CaseKind.Searched, null, [new(absent, zero)], one, type, null), type, null);
    }
}
