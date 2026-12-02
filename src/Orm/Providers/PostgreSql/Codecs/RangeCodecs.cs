using Korda.Orm.Execution;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

internal sealed partial class ScalarCodecs
{
    private void RegisterRanges()
    {
        Range<int>(AdvancedTypeCatalog.Int4Range, NpgsqlDbType.IntegerRange, "int4range", SqlTypes.Int32.Descriptor.Id);
        Range<long>(AdvancedTypeCatalog.Int8Range, NpgsqlDbType.BigIntRange, "int8range", SqlTypes.Int64.Descriptor.Id);
        DriverRange("daterange", NpgsqlDbType.DateRange, SqlTypes.Date, value => value != DateOnly.MinValue && value != DateOnly.MaxValue);
        DriverRange("numrange", NpgsqlDbType.NumericRange, SqlTypes.Decimal, _ => true);
        DriverRange("tsrange", NpgsqlDbType.TimestampRange, SqlTypes.Timestamp, value =>
            value.Kind == DateTimeKind.Unspecified && value != DateTime.MinValue && value != DateTime.MaxValue && value.Ticks % 10 == 0);
        DriverRange("tstzrange", NpgsqlDbType.TimestampTzRange, SqlTypes.TimestampTz, value =>
            value.Offset == TimeSpan.Zero && value != DateTimeOffset.MinValue && value != DateTimeOffset.MaxValue && value.Ticks % 10 == 0);
    }

    private void DriverRange<T>(string wire, NpgsqlDbType dbType, SqlType<T> element, Func<T,bool> exact) where T : struct
    {
        var id = SqlSemanticBuilder.QualifiedTypeId("pg.range", Sql.Name("pg_catalog", wire));
        string conversion = "pg." + wire;
        void Validate(NpgsqlRange<T> value)
        {
            if (!value.IsEmpty && ((!value.LowerBoundInfinite && !exact(value.LowerBound)) ||
                (!value.UpperBoundInfinite && !exact(value.UpperBound))))
                throw new KordaOrmException("KORM-BIND-005", "PostgreSqlRange",
                    "A finite range bound must fit the declared PostgreSQL subtype without loss.");
        }
        NpgsqlRange<T> Read(NpgsqlRange<T> value)
        {
            Validate(value);
            return value;
        }
        Add<NpgsqlRange<T>,NpgsqlRange<T>>(id.Value, dbType, [wire], value => value, Read, [conversion],
            element.Descriptor.Id, validateInput: Validate);
        Add<NpgsqlRange<T>?,NpgsqlRange<T>?>(id.Value, dbType, [wire], value => value, value => Read(value!.Value), [conversion],
            element.Descriptor.Id, validateInput: value => Validate(value!.Value));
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
