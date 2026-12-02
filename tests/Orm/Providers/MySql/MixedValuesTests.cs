using Korda.Orm;
using Korda.Orm.Execution;

internal static class MixedValuesTests
{
    internal static void Run(OrmSession session)
    {
        Check(-1L, "雪", [0, 255, 0]);
        Check(long.MinValue, "", []);
        void Check(long number, string label, byte[] payload)
        {
            var rows = Read(session, number, label, payload);
            if (rows.Count != 3 || rows.Count(r => r is { Value1: 0, Value2: null, Value3: null }) != 1 ||
                rows.Count(r => r.Value1 == number + 1 && r.Value2 == label &&
                    r.Value3 is not null && r.Value3.SequenceEqual(payload)) != 2)
                throw new InvalidDataException("VALUES changed a computed integer, NULL-first wire type or duplicate row.");
        }
    }

    internal static List<Row<long, string?, byte[]?>> Read(OrmSession session, long number, string label, byte[] payload)
    {
        var captured = Sql.Row(Sql.Value(number).Add(Sql.Literal(1L)), Sql.Value(label, SqlTypes.NullableText),
            Sql.Value(payload, SqlTypes.NullableBinary));
        var relation = Sql.Values(Sql.Row(Sql.Literal(0L), Sql.Value<string?>(null, SqlTypes.NullableText),
            Sql.Value<byte[]?>(null, SqlTypes.NullableBinary)), captured, captured);
        var count = relation.Column("c1", SqlTypes.Int64);
        var text = relation.Column("c2", SqlTypes.NullableText);
        var bytes = relation.Column("c3", SqlTypes.NullableBinary);
        return Sql.Select(count, text, bytes).From(relation).ToList(session);
    }
}
