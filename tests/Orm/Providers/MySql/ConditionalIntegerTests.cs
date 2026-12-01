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
        var shape = SqlRenderer.Render(Sql.Select(Sql.Greatest(column, column)).From(physical), profile).Result!;
        if (shape.Columns.Single().ConversionId is not null)
            throw new InvalidOperationException("An extremum over only physical Int32 columns lost its declared reader.");
    }
}
