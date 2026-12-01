using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

internal sealed partial class ScalarCodecs
{
    private void RegisterRanges()
    {
        Range<int>(AdvancedTypeCatalog.Int4Range, NpgsqlDbType.IntegerRange, "int4range", SqlTypes.Int32.Descriptor.Id);
        Range<long>(AdvancedTypeCatalog.Int8Range, NpgsqlDbType.BigIntRange, "int8range", SqlTypes.Int64.Descriptor.Id);
    }

    private void Range<T>(PostgresTypeDeclaration<SqlRange<T>> declaration, NpgsqlDbType store, string wire, SqlTypeId element) where T : struct
    {
        NpgsqlRange<T> Encode(SqlRange<T> range) => range.IsEmpty ? NpgsqlRange<T>.Empty :
            new(range.Lower.IsInfinite ? default : range.Lower.Value, range.Lower.IsInclusive, range.Lower.IsInfinite,
                range.Upper.IsInfinite ? default : range.Upper.Value, range.Upper.IsInclusive, range.Upper.IsInfinite);
        SqlRange<T> Decode(NpgsqlRange<T> range) => range.IsEmpty ? SqlRange<T>.Empty :
            SqlRange<T>.Create(range.LowerBoundInfinite ? RangeBound<T>.Infinite : RangeBound<T>.Finite(range.LowerBound, range.LowerBoundIsInclusive),
                range.UpperBoundInfinite ? RangeBound<T>.Infinite : RangeBound<T>.Finite(range.UpperBound, range.UpperBoundIsInclusive), Comparer<T>.Default);
        string id = declaration.Type.Descriptor.Id.Value;
        Add<SqlRange<T>, NpgsqlRange<T>>(id, store, [wire], Encode, Decode, [declaration.CodecId], element);
        Add<SqlRange<T>?, NpgsqlRange<T>?>(id, store, [wire], v => Encode(v!.Value), v => Decode(v!.Value), [declaration.CodecId], element);
    }
}
