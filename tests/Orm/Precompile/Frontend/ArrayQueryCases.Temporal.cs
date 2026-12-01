using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    internal static void VerifyTemporal(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var postgres = profiles.First(p => p.Profile.Family == DatabaseFamily.PostgreSql);
        profiles = profiles.Add(postgres with { Name = "PostgreSQL-UTC",
            Profile = postgres.Profile with { Settings = postgres.Profile.Settings.SetItem("TimeZone", "UTC") } });
        VerifyCases(basis, profiles,
        [
            Case(() => Sql.Select(Sql.Extract(new System.DateOnly(2024, 2, 29), SqlDatePart.Month, SqlTypes.Int64))),
            Case(() => Sql.Select(Sql.Extract(Sql.Value(new System.DateOnly(2024, 2, 29), SqlTypes.Date), SqlDatePart.Month, SqlTypes.Int64))),
            Case(() => Sql.Select(Sql.ExtractNullable((System.DateOnly?)new System.DateOnly(2024, 2, 29), SqlDatePart.Month, SqlTypes.NullableInt64))),
            Case(() => Sql.Select(Sql.ExtractNullable(Sql.Value((System.DateOnly?)new System.DateOnly(2024, 2, 29), SqlTypes.NullableDate), SqlDatePart.Month, SqlTypes.NullableInt64))),
            Case(() => Sql.Select(Sql.Extract(new System.TimeOnly(15, 4), SqlDatePart.Hour, SqlTypes.Int64))),
            Case(() => Sql.Select(Sql.Extract(Sql.Value(new System.TimeOnly(15, 4), SqlTypes.Time), SqlDatePart.Hour, SqlTypes.Int64))),
            Case(() => Sql.Select(Sql.ExtractNullable((System.TimeOnly?)new System.TimeOnly(15, 4), SqlDatePart.Hour, SqlTypes.NullableInt64))),
            Case(() => Sql.Select(Sql.ExtractNullable(Sql.Value((System.TimeOnly?)new System.TimeOnly(15, 4), SqlTypes.NullableTime), SqlDatePart.Hour, SqlTypes.NullableInt64))),
            Case(() => Sql.Select(Sql.Extract(new System.DateTime(2024, 2, 29, 15, 4, 0), SqlDatePart.Day, SqlTypes.Int64))),
            Case(() => Sql.Select(Sql.Extract(Sql.Value(new System.DateTime(2024, 2, 29, 15, 4, 0), SqlTypes.Timestamp), SqlDatePart.Day, SqlTypes.Int64))),
            Case(() => Sql.Select(Sql.ExtractNullable((System.DateTime?)new System.DateTime(2024, 2, 29, 15, 4, 0), SqlDatePart.Day, SqlTypes.NullableInt64))),
            Case(() => Sql.Select(Sql.ExtractNullable(Sql.Value((System.DateTime?)new System.DateTime(2024, 2, 29, 15, 4, 0), SqlTypes.NullableTimestamp), SqlDatePart.Day, SqlTypes.NullableInt64))),
            Case(() => Sql.Select(Sql.Extract(new System.DateTimeOffset(2024, 2, 29, 15, 4, 0, System.TimeSpan.Zero), SqlDatePart.Day, SqlTypes.Int64))),
            Case(() => Sql.Select(Sql.Extract(Sql.Value(new System.DateTimeOffset(2024, 2, 29, 15, 4, 0, System.TimeSpan.Zero), SqlTypes.TimestampTz), SqlDatePart.Day, SqlTypes.Int64))),
            Case(() => Sql.Select(Sql.ExtractNullable((System.DateTimeOffset?)new System.DateTimeOffset(2024, 2, 29, 15, 4, 0, System.TimeSpan.Zero), SqlDatePart.Day, SqlTypes.NullableInt64))),
            Case(() => Sql.Select(Sql.ExtractNullable(Sql.Value((System.DateTimeOffset?)new System.DateTimeOffset(2024, 2, 29, 15, 4, 0, System.TimeSpan.Zero), SqlTypes.NullableTimestampTz), SqlDatePart.Day, SqlTypes.NullableInt64))),
            Case(() => Sql.Select(Sql.Extract(new SqlOffsetTime(54_000_000_000_000, 3600), SqlDatePart.Hour, SqlTypes.Int64))),
            Case(() => Sql.Select(Sql.Extract(Sql.Value(new SqlOffsetTime(54_000_000_000_000, 3600), SqlTypes.OffsetTime), SqlDatePart.Hour, SqlTypes.Int64))),
            Case(() => Sql.Select(Sql.ExtractNullable((SqlOffsetTime?)new SqlOffsetTime(54_000_000_000_000, 3600), SqlDatePart.Hour, SqlTypes.NullableInt64))),
            Case(() => Sql.Select(Sql.ExtractNullable(Sql.Value((SqlOffsetTime?)new SqlOffsetTime(54_000_000_000_000, 3600), SqlTypes.NullableOffsetTime), SqlDatePart.Hour, SqlTypes.NullableInt64))),
            Case(() => Sql.Select(Sql.Extract(new System.DateOnly(2024, 2, 29), SqlDatePart.Month, SqlTypes.Decimal).GetExtractField().AsField(SqlTypes.Date))),
            Case(() => Sql.Select(Sql.TimestampDiff(new System.DateTime(2024, 2, 29), new System.DateTime(2024, 1, 31)).GetTimestampDiffMinuend().AsField(SqlTypes.Timestamp))),
            Case(() => Sql.Select(Sql.TimestampDiff(new System.DateTime(2024, 2, 29), new System.DateTime(2024, 1, 31)).GetTimestampDiffSubtrahend().AsField(SqlTypes.Timestamp))),
        ], ["temporal.typed-extract", "temporal.model-operand"], "TypedTemporal");
        VerifyCases(basis, profiles,
        [
            Case(() => Sql.Select(Sql.Literal(SqlDatePart.IsoDayOfWeek.ToKeyword().Text))),
            Case(() => Sql.Select(Sql.Literal(SqlDatePart.TimezoneMinute.ToName().Segment))),
            Case(() => Sql.Select(Sql.Literal(SqlDatePart.DayOfYear.ToName().Part.ToKeyword().Part.ToSql()))),
            Case(() => Sql.Select(Sql.Literal(Sql.DateAdd(Sql.CurrentDate(), Sql.One(), SqlDatePart.Month).GetDateAddDatePart()!.Value.ToSql()))),
            Case(() => Sql.Select(Sql.Literal(Sql.DateAdd(Sql.CurrentDate(), Sql.One()).WithDateAddDatePart(null).GetDateAddDatePart().HasValue))),
            Case(() => Sql.Select(Sql.Literal(Sql.DateAdd(Sql.CurrentDate(), Sql.Two()).WithDateAddDatePart(SqlDatePart.Day).GetDateAddDatePart()!.Value.ToSql()))),
            Case(() => Sql.Select(Sql.Literal(Sql.Extract(Sql.CurrentDate(), SqlDatePart.Week).GetExtractDatePart().ToSql()))),
            Case(() => Sql.Select(Sql.CurrentLocalDateTime(Sql.Two()))),
            Case(() => Sql.Select(Sql.CurrentTimestamp(Sql.One()))),
            Case(() => Sql.Select(Sql.Now(Sql.Zero()))),
        ], ["temporal.closed-unit", "temporal.closed-model", "temporal.closed-clock"], "DatePartMetadata");
    }
}
