using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Korda.Orm.Compilation;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Projects the nested row described by a statically mapped projection.</summary>
    public static Field<T> RowAsField<T>(Projection<T> row, string? mappingId = null, NestedBudget? budget = null)
    {
        var node = SqlSemanticBuilder.NestedRow(QueryProjection.Items(row), Mapping<T>(mappingId), budget);
        var type = SqlTypes.Define<T>(new(new("nested.row"), typeof(T),
            Nullable.GetUnderlyingType(typeof(T)) is null ? SqlNullability.NonNull : SqlNullability.Nullable, new()));
        return new(type, node, row.Captured);
    }

    /// <summary>Collects one nested result per input row, preserving duplicates and any explicit order.</summary>
    public static Field<ImmutableArray<T>> Multiset<T>(Query<T> query, string? mappingId = null, NestedBudget? budget = null) =>
        Collection(query, mappingId, budget, ordered: false);

    /// <summary>Collects nested results in the query's explicit SQL sort order.</summary>
    public static Field<ImmutableArray<T>> Collect<T>(Query<T> query, string? mappingId = null, NestedBudget? budget = null) =>
        Collection(query, mappingId, budget, ordered: true);

    /// <summary>Aggregates positional rows with their declared static element mapping.</summary>
    public static Field<ImmutableArray<T>> MultisetAgg<T>(Projection<T> row, string? mappingId = null, NestedBudget? budget = null) =>
        CollectionAggregate(row, mappingId, budget, false);

    /// <summary>Aggregates distinct positional rows with their declared static element mapping.</summary>
    public static Field<ImmutableArray<T>> MultisetAggDistinct<T>(Projection<T> row, string? mappingId = null, NestedBudget? budget = null) =>
        CollectionAggregate(row, mappingId, budget, true);

    private static string Mapping<T>(string? declared) => declared ?? ClrTypeIdentity.FromRuntime(typeof(T)).CanonicalName;

    private static SqlType<ImmutableArray<T>> CollectionType<T>() =>
        SqlTypes.Define<ImmutableArray<T>>(new(new("nested.collection"), typeof(ImmutableArray<T>), SqlNullability.NonNull, new()));

    private static Field<ImmutableArray<T>> Collection<T>(Query<T> query, string? mappingId, NestedBudget? budget, bool ordered)
    {
        var node = SqlSemanticBuilder.NestedCollection(query.Node, Mapping<T>(mappingId), budget, ordered);
        return new(CollectionType<T>(), node, query.Captured);
    }

    private static Field<ImmutableArray<T>> CollectionAggregate<T>(Projection<T> projection, string? mappingId, NestedBudget? budget, bool distinct)
    {
        var type = CollectionType<T>();
        var node = SqlSemanticBuilder.CollectionAggregate(QueryProjection.Items(projection), Mapping<T>(mappingId), budget, type.Descriptor, distinct);
        return new(type, node, projection.Captured);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static AggregateCallNode CollectionAggregate(ImmutableArray<ProjectionItem> items, string mapping,
        NestedBudget? budget, SqlTypeDescriptor type, bool distinct)
    {
        var shape = CollectionShape(items, mapping, budget);
        return AggregateCall(distinct ? AggregateId.MultisetAggDistinct : AggregateId.MultisetAgg,
            [.. items.Select(item => item.Expression)], distinct, null, [], type, null) with { CollectionShape = shape };
    }

    private static readonly NestedBudget DefaultNestedBudget = new(1_048_576, 10_000, 32);

    // jOOQ 3.21.10 Multiset, MultisetAgg and RowAsField, commit 3c58109e7ab69772de75e640852935ee7e284177.
    internal static NestedRowNode NestedRow(ImmutableArray<ProjectionItem> items, string mappingId, NestedBudget? budget) =>
        new(items, CollectionShape(items, mappingId, budget));

    internal static NestedMultisetNode NestedCollection(QueryNode source, string mappingId, NestedBudget? budget, bool ordered)
    {
        var sort = source switch
        {
            SelectNode select => ResolvePositions(select).OrderBy,
            SetNode set => set.OrderBy,
            _ => throw new KordaOrmException("KORM-NESTED-004", "Multiset", "Unsupported nested query shape.")
        };
        if (ordered && sort.IsEmpty)
            throw new KordaOrmException("KORM-NESTED-004", "Collect", "An ordered collection requires a nonempty explicit ORDER BY.");
        return new(source, sort, ordered, CollectionShape(QueryOutputs(source), mappingId, budget));
    }

    internal static NestedShapeDescriptor CollectionShape(ImmutableArray<ProjectionItem> items, string mappingId, NestedBudget? requested)
    {
        var columns = ImmutableArray.CreateBuilder<ResultColumn>();
        var members = ImmutableArray.CreateBuilder<ResultMember>();
        foreach (var item in items)
        {
            (ResultMemberKind kind, NestedShapeDescriptor? nested) = Unalias(item.Expression) switch
            {
                NestedRowNode n => (ResultMemberKind.RequiredRow, n.Shape),
                NestedOptionalRowNode n => (ResultMemberKind.OptionalRow, n.Shape),
                NestedMultisetNode n => (ResultMemberKind.Collection, n.Shape),
                AggregateCallNode n when n.Operation is AggregateId.MultisetAgg or AggregateId.MultisetAggDistinct =>
                    (ResultMemberKind.Collection, RequireCollectionShape(n)),
                _ => (ResultMemberKind.Scalar, null)
            };
            var first = columns.Count;
            if (kind is ResultMemberKind.RequiredRow or ResultMemberKind.OptionalRow)
                foreach (var c in nested!.RowColumns) columns.Add(c with { Ordinal = columns.Count, Alias = $"n{first}_{c.Ordinal}" });
            else columns.Add(new(first, item.Alias, item.Type, EffectiveConversion(item.Expression)));
            members.Add(new(item.Alias, first, columns.Count - first, kind, item.Type, nested));
        }
        var row = new ResultShape(columns.ToImmutable(), members.ToImmutable());
        if (string.IsNullOrWhiteSpace(mappingId) || row.Members.IsEmpty)
            throw new KordaOrmException("KORM-NESTED-001", "Nested.Mapping", "A typed nested shape needs a mapping identity and logical members.");
        var json = ImmutableArray.CreateBuilder<NestedJsonMember>(row.Members.Length);
        foreach (var member in row.Members)
        {
            if (member.Kind != ResultMemberKind.Scalar && member.Nested is null)
                throw new KordaOrmException("KORM-NESTED-001", "Nested.Shape", "A nested result member requires its element layout.");
            string? conversion = member.Kind == ResultMemberKind.Scalar ? row.Columns[member.FirstOrdinal].ConversionId : null;
            json.Add(new(json.Count, member.Name, member.Kind, member.LogicalType, member.Nested, conversion));
        }
        var budget = requested ?? DefaultNestedBudget;
        using var stream = new MemoryStream();
        using (var data = new BinaryWriter(stream, new UTF8Encoding(false, true), leaveOpen: true))
        {
            data.Write(mappingId); data.Write(budget.MaxBytes); data.Write(budget.MaxItems); data.Write(budget.MaxDepth);
            data.Write(row.Columns.Length);
            foreach (var col in row.Columns)
            {
                data.Write(col.Alias); WriteType(data, col.Type); data.Write(col.ConversionId ?? "");
            }
            data.Write(row.Members.Length);
            foreach (var member in row.Members)
            {
                data.Write(member.Name); data.Write(member.FirstOrdinal); data.Write(member.Width); data.Write((int)member.Kind);
                WriteType(data, member.LogicalType); data.Write(member.Nested?.Id ?? "");
            }
        }
        var id = "nested." + Convert.ToHexStringLower(SHA256.HashData(stream.GetBuffer().AsSpan(0, (int)stream.Length)));
        return new(id, row.Columns, row.Members, json.MoveToImmutable(), NestedPresencePolicy.Required, budget, mappingId);
    }

    internal static NestedShapeDescriptor RequireCollectionShape(AggregateCallNode call)
    {
        if (call.Operation is not (AggregateId.MultisetAgg or AggregateId.MultisetAggDistinct) || call.CollectionShape is not { } shape ||
            shape.JsonMembers.Length != call.Arguments.Length || shape.JsonMembers.Where((m,i) => m.CellIndex != i ||
            !ValidCell(m, call.Arguments[i])).Any())
            throw new KordaOrmException("KORM-NESTED-001", "MultisetAgg", "The aggregate requires the exact positional element shape.");
        return shape;

        static bool ValidCell(NestedJsonMember member, SqlNode cell)
        {
            if (member.Kind == ResultMemberKind.Scalar)
                return member.LogicalType == RelationalFieldType(cell) && member.ConversionId == EffectiveConversion(cell);
            if (member.Nested == null || member.ConversionId != null) return false;
            return (member.Kind, cell) switch
            {
                (ResultMemberKind.RequiredRow, NestedRowNode n) => n.Shape.Id == member.Nested.Id,
                (ResultMemberKind.OptionalRow, NestedOptionalRowNode n) => n.Shape.Id == member.Nested.Id,
                (ResultMemberKind.Collection, NestedMultisetNode n) => n.Shape.Id == member.Nested.Id,
                (ResultMemberKind.Collection, AggregateCallNode n) => RequireCollectionShape(n).Id == member.Nested.Id,
                (_, ColumnNode n) => n.Type == member.LogicalType,
                _ => false
            };
        }
    }

    private static void WriteType(BinaryWriter data, SqlTypeDescriptor type)
    {
        data.Write(type.Id.Value); data.Write(type.ClrIdentity.CanonicalName); data.Write((int)type.Nullability);
        data.Write(type.Facets.Length ?? -1); data.Write(type.Facets.Precision ?? -1); data.Write(type.Facets.Scale ?? -1);
        data.Write(type.Facets.Domain ?? ""); data.Write(type.Facets.ElementType?.Value ?? "");
    }
}
