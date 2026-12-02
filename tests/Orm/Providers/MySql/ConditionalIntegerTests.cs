using Korda.Orm;
using Korda.Orm.Execution;

internal static class ConditionalIntegerTests
{
    internal static async Task Run(OrmSession session, SqlProfile profile)
    {
        foreach (int? middle in new int?[] { null, 2 })
        {
            var least = Sql.Least(Sql.Value((int?)int.MaxValue), Sql.Value(middle), Sql.Value((int?)int.MinValue));
            var greatest = Sql.Greatest(Sql.Value((short?)short.MinValue), Sql.Value((short?)middle), Sql.Value((short?)short.MaxValue)).As("high");
            var source = Sql.Select(greatest).AsTable("q");
            var wide = Sql.Greatest(Sql.Value((long?)long.MinValue), Sql.Value((long?)middle), Sql.Value((long?)long.MaxValue));
            if (await Sql.Select(least).SingleAsync(session) != (middle.HasValue ? int.MinValue : (int?)null) ||
                await Sql.Select(source.Column("high", SqlTypes.NullableInt16)).From(source).SingleAsync(session) != (middle.HasValue ? short.MaxValue : (short?)null) ||
                await Sql.Select(wide).SingleAsync(session) != (middle.HasValue ? long.MaxValue : (long?)null))
                throw new InvalidOperationException("A signed extremum changed its value, SQL NULL, or precision.");
        }
        var physical = Table.Define(Sql.Name("physical_extrema"));
        var column = physical.Column("stored", SqlTypes.Int32);
        var repeated = Sql.Field(Sql.Two(), Sql.One(), Sql.Two(), Sql.Two());
        var absent = Sql.Field(Sql.Two(), 12);
        var calculated = Sql.Select(repeated.As("position")).AsTable("p");
        var position = calculated.Column("position", SqlTypes.Int32);
        string? expectedReader = profile.Family == DatabaseFamily.MySql ? "cast.int32.checked" : null;
        if (await Sql.Select(position).From(calculated).SingleAsync(session) != 2 || await Sql.Select(absent).SingleAsync(session) != 0 ||
            SqlRenderer.Render(Sql.Select(position).From(calculated), profile).Result.Columns[0].ConversionId != expectedReader ||
            SqlRenderer.Render(Sql.Select(column).From(physical), profile).Result.Columns[0].ConversionId is not null)
            throw new InvalidOperationException("FIELD must return the first matching position or zero and preserve the physical column reader.");
        var matchOnly = Sql.Decode(Sql.One(), column, branches: [(Sql.Value(1), column)]);
        if (SqlRenderer.Render(Sql.Select(matchOnly).From(physical), profile).Result.Columns[0].ConversionId is not null)
            throw new InvalidOperationException("DECODE comparison inputs changed the physical result reader.");
        var branch = Sql.Decode(Sql.One(), Sql.Value((short)-11), branches: [(Sql.One(), Sql.Value(short.MaxValue))]);
        var fallback = Sql.Decode(Sql.Zero(), Sql.Value(short.MinValue), branches: [(Sql.One(), Sql.Value((short)22))]);
        if (await Sql.Select(branch).SingleAsync(session) != short.MaxValue ||
            await Sql.Select(fallback).SingleAsync(session) != short.MinValue)
            throw new InvalidOperationException("An Int16 DECODE branch or fallback lost its signed result.");
        var fallbackOnly = Sql.Decode(Sql.One(), Sql.Value(34), branches: [(Sql.One(), column)]);
        var actual = SqlRenderer.Render(Sql.Select(fallbackOnly).From(physical), profile).Result.Columns[0].ConversionId;
        if (actual != (profile.Family == DatabaseFamily.MySql ? "cast.int32.checked" : null))
            throw new InvalidOperationException("DECODE selected the wrong reader for an Int32 fallback.");
        var shape = SqlRenderer.Render(Sql.Select(Sql.Greatest(column, column)).From(physical), profile).Result!;
        if (shape.Columns.Single().ConversionId is not null)
            throw new InvalidOperationException("An extremum over only physical Int32 columns lost its declared reader.");
    }
}
