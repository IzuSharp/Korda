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
        var shape = SqlSemanticBuilder.CollectionShape(row.Shape, Mapping<T>(mappingId), budget);
        var type = SqlTypes.Define<T>(new(new("nested.row"), typeof(T),
            Nullable.GetUnderlyingType(typeof(T)) is null ? SqlNullability.NonNull : SqlNullability.Nullable, new()));
        return new(type, new NestedRowNode(QueryProjection.Items(row), shape), row.Captured);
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
        var shape = SqlSemanticBuilder.CollectionShape(query.Projection.Shape, Mapping<T>(mappingId), budget);
        var sort = query.Node switch { SelectNode n => n.OrderBy, SetNode n => n.OrderBy,
            _ => throw new KordaOrmException("KORM-NESTED-004", "Multiset", "Unsupported nested query shape.") };
        if (ordered && sort.IsEmpty)
            throw new KordaOrmException("KORM-NESTED-004", "Collect", "An ordered collection requires a nonempty explicit ORDER BY.");
        return new(CollectionType<T>(), new NestedMultisetNode(query.Node, sort, ordered, shape), query.Captured);
    }

    private static Field<ImmutableArray<T>> CollectionAggregate<T>(Projection<T> projection, string? mappingId, NestedBudget? budget, bool distinct)
    {
        var shape = SqlSemanticBuilder.CollectionShape(projection.Shape, Mapping<T>(mappingId), budget);
        var type = CollectionType<T>();
        var fields = QueryProjection.Items(projection).Select(x => x.Expression).ToImmutableArray();
        var n = SqlSemanticBuilder.AggregateCall(distinct ? AggregateId.MultisetAggDistinct : AggregateId.MultisetAgg,
            fields, distinct, null, [], type.Descriptor, null) with { CollectionShape = shape };
        return new(type, n, projection.Captured);
    }
}

internal static partial class SqlSemanticBuilder
{
    private static readonly NestedBudget DefaultNestedBudget = new(1_048_576, 10_000, 32);

    // jOOQ 3.21.10 Multiset, MultisetAgg and RowAsField, commit 3c58109e7ab69772de75e640852935ee7e284177.
    internal static NestedShapeDescriptor CollectionShape(ResultShape row, string mappingId, NestedBudget? requested)
    {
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
            m.Kind == ResultMemberKind.Scalar && (m.LogicalType != RelationalFieldType(call.Arguments[i]) ||
            m.ConversionId != EffectiveConversion(call.Arguments[i]))).Any())
            throw new KordaOrmException("KORM-NESTED-001", "MultisetAgg", "The aggregate requires the exact positional element shape.");
        return shape;
    }

    private static void WriteType(BinaryWriter data, SqlTypeDescriptor type)
    {
        data.Write(type.Id.Value); data.Write(type.ClrIdentity.CanonicalName); data.Write((int)type.Nullability);
        data.Write(type.Facets.Length ?? -1); data.Write(type.Facets.Precision ?? -1); data.Write(type.Facets.Scale ?? -1);
        data.Write(type.Facets.Domain ?? ""); data.Write(type.Facets.ElementType?.Value ?? "");
    }
}
