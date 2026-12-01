using Korda.Orm;
using Korda.Orm.Execution;

internal static class SignedBitTests
{
    internal static async Task Run(OrmSession session)
    {
        var signed = Sql.Select(Sql.BitXor(Sql.Value(int.MinValue), Sql.Value(7)).As("bits"));
        if (await signed.SingleAsync(session) != (int.MinValue ^ 7) ||
            await Sql.Select(Sql.BitOr(int.MinValue, int.MaxValue)).SingleAsync(session) != -1 ||
            await Sql.Select(Sql.BitAnd(-1, int.MaxValue)).SingleAsync(session) != int.MaxValue ||
            await Sql.Select(Sql.BitNot(int.MaxValue)).SingleAsync(session) != int.MinValue ||
            await Sql.Select(Sql.BitNand(int.MinValue, -1)).SingleAsync(session) != int.MaxValue ||
            await Sql.Select(Sql.BitNor(0, int.MaxValue)).SingleAsync(session) != int.MinValue ||
            await Sql.Select(Sql.BitXNor(int.MinValue, int.MaxValue)).SingleAsync(session) != 0 ||
            await Sql.Select(Sql.Shr(int.MinValue, 31)).SingleAsync(session) != -1 ||
            await Sql.Select(Sql.Shl(1, 31)).SingleAsync(session) != int.MinValue ||
            await Sql.Select(Sql.BitCount(-1)).SingleAsync(session) != 32 ||
            await Sql.Select(Sql.BitGet(int.MinValue, 31)).SingleAsync(session) != 1 ||
            await Sql.Select(Sql.BitSet(0, 31)).SingleAsync(session) != int.MinValue ||
            await Sql.Select(Sql.BitXorNullable((int?)null, 7)).SingleAsync(session) is not null)
            throw new InvalidOperationException("A signed bit result lost its Int32 value or SQL NULL.");

        // Only the right branch supplies rows. The outer column passes through both a
        // derived table and a CTE before the result binder sees the widened wire type.
        var empty = Sql.Select(Sql.Value(0).As("bits")).Where(Sql.Value(1).Eq(0));
        var derived = empty.UnionAll(signed).AsTable("d");
        var cte = Sql.Cte("bit_rows", Sql.Select(derived.Column("bits", SqlTypes.Int32)).From(derived));
        var source = cte.As("c");
        if (await Sql.Select(source.Column("bits", SqlTypes.Int32)).From(source).With(cte).SingleAsync(session) != (int.MinValue ^ 7))
            throw new InvalidOperationException("A projected bit result lost its checked reader across a query boundary.");
        if (await Sql.Select(Sql.BitXorNullable((int?)null, 7).Coalesce(13)).SingleAsync(session) != 13)
            throw new InvalidOperationException("A nullable bit projection did not retain its ordinary Coalesce fallback.");
    }
}
