// Independent SQL semantics informed by jOOQ 3.21.10 (Apache-2.0),
// ScalarSubquery.accept, Exists.accept and DerivedTable.accept at 3c58109e7ab69772de75e640852935ee7e284177.
namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Tests whether a query produces at least one row.</summary>
    public static Condition Exists<T>(Query<T> query) => new(SqlSemanticBuilder.Exists(query.Node), query.Captured);

    /// <summary>Uses a scalar value query as a field, yielding NULL for an empty result.</summary>
    public static Field<T?> Scalar<T>(Query<T> query) where T : struct =>
        MakeScalar(query, SqlTypes.Nullable(ScalarField(query).Type));

    /// <summary>Uses a nullable scalar value query as a field.</summary>
    public static Field<T?> Scalar<T>(Query<T?> query) where T : struct
    {
        var source = ScalarField(query).Type;
        var nullable = source.Descriptor.Nullability == SqlNullability.Nullable ? source :
            SqlTypes.Define(source.Descriptor with { Nullability = SqlNullability.Nullable }, source);
        return MakeScalar(query, nullable);
    }

    /// <summary>Uses a scalar reference query as a nullable SQL field.</summary>
    public static Field<T?> ScalarReference<T>(Query<T> query) where T : class? =>
        MakeScalar(query, SqlTypes.NullableReference(ScalarField(query).Type));

    private static Field<T> ScalarField<T>(Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var shape = query.Projection.Shape;
        if (shape.Columns.Length != 1 || shape.Members is not [{ Kind: ResultMemberKind.Scalar } member] ||
            query.Projection.Fields is not [Field<T> field] ||
            member.LogicalType != field.TypeDescriptor || shape.Columns[0].Type != field.TypeDescriptor)
            throw new KordaOrmException("KORM-QUERY-002", "Scalar", "A scalar subquery requires one scalar field of the query's carrier type.");
        return field;
    }

    private static Field<TResult> MakeScalar<T, TResult>(Query<T> query, SqlType<TResult> type) =>
        new(type, SqlSemanticBuilder.ScalarSubquery(query.Node, type.Descriptor, query.Projection.Shape.Columns[0].ConversionId), query.Captured);
}

public static partial class RelationalOperations
{
    /// <summary>Binds a fresh relation identity to this derived table and its projected aliases.</summary>
    public static DerivedTable<T> AsTable<T>(this Query<T> query, string alias) =>
        new(SqlSemanticBuilder.DerivedTable(query.Node, RelationId.Allocate(), SqlName.Segment(alias)), query.Projection.Shape, query.Captured);
}
