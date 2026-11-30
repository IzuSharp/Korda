using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

internal sealed partial class ScalarCodecs
{
    private void RegisterArrays()
    {
        Array(SqlTypes.Int32, NpgsqlDbType.Integer, "_int4");
        Array(SqlTypes.NullableInt32, NpgsqlDbType.Integer, "_int4");
        Array(SqlTypes.Int64, NpgsqlDbType.Bigint, "_int8");
        Array(SqlTypes.NullableInt64, NpgsqlDbType.Bigint, "_int8");
        Array(SqlTypes.NullableText, NpgsqlDbType.Text, "_text");
    }

    private void Array<T>(SqlType<T> element, NpgsqlDbType store, string wire)
    {
        const string id = "array";
        T[] Copy(SqlArray<T> values)
        {
            if (values.ElementType.Descriptor.Id != element.Descriptor.Id) throw Diagnostics.Conflict();
            var copy = new T[values.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = values[i];
            return copy;
        }
        Add<SqlArray<T>, T[]>(id, NpgsqlDbType.Array | store, [wire], Copy, v => SqlArray<T>.Create(element, v), element: element.Descriptor.Id);
        Add<SqlArray<T>?, T[]?>(id, NpgsqlDbType.Array | store, [wire], v => Copy(v!.Value), v => SqlArray<T>.Create(element, v!), element: element.Descriptor.Id);
    }
}
