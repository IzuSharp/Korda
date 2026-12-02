namespace Korda.Orm;

internal static class ValuesSqlWriter
{
    internal static void Write(CastNode cell, ISqlWriter writer, int parentPrecedence, DialectCapabilitySet capabilities)
    {
        var type = cell.ResultType;
        var mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        if (mysql && capabilities.Require("relation.values", "default") is not
            { State: SqlCapabilityState.Emulated, Phase: ExpansionPhase.BeforeDialect, LoweringRuleId: "values.typed-union-all" })
            throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire");
        if (Sql.ValuesCheckedConversion(type) is { } conversion && cell.ConversionId == conversion)
        {
            var row = capabilities.Require("relation.values", type.Id.Value);
            if (row.State != SqlCapabilityState.Emulated || !row.RequiredCodecIds.Contains(conversion))
                throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire");
            WriteCast(mysql ? "SIGNED" : writer.Profile.Family == DatabaseFamily.PostgreSql && type.Id.Value == "int16"
                ? "SMALLINT" : "INTEGER");
            return;
        }
        if (!mysql)
        {
            writer.Visit(cell.Value, parentPrecedence);
            return;
        }

        // A declared column with its own reader already has its wire representation.
        // The session resolves that exact conversion when materializing the outer result.
        if (cell.Value is ColumnNode { ConversionId: not null } source && source.Type == type &&
            source.ConversionId == cell.ConversionId)
        {
            writer.Visit(source, parentPrecedence);
            return;
        }
        var facets = type.Facets;
        if (facets.Domain is not null || facets.ElementType is not null || cell.ConversionId is not null)
            throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire");
        if (type.Id.Value is "timestamptz" or "interval-day-second")
        {
            bool elapsed = type.Id.Value == "interval-day-second";
            bool nullable = type.Nullability == SqlNullability.Nullable;
            var expected = elapsed
                ? (nullable ? SqlTypes.NullableDayToSecond.Descriptor : SqlTypes.DayToSecond.Descriptor)
                : (nullable ? SqlTypes.NullableTimestampTz.Descriptor : SqlTypes.TimestampTz.Descriptor);
            var dateTimeCarrier = nullable ? SqlTypes.NullableTimestamp.Descriptor.ClrIdentity : SqlTypes.Timestamp.Descriptor.ClrIdentity;
            if (type.Nullability == SqlNullability.Unknown || facets.Length is not null || facets.Scale is not null ||
                facets.Precision is < 0 or > 6 ||
                type.ClrIdentity != expected.ClrIdentity && (elapsed || type.ClrIdentity != dateTimeCarrier))
                throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire");
            string codec = (elapsed, writer.Profile.Family) switch
            {
                (false, _) => "clock.utc-datetime",
                (true, DatabaseFamily.MySql) => "mysql.interval-day-second.micros.v1",
                _ => "mariadb.interval-day-second.micros.v1"
            };
            var row = capabilities.Require("relation.values", type.Id.Value);
            if (row.State != SqlCapabilityState.Emulated || !row.RequiredCodecIds.Contains(codec))
                throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire");
            WriteCast(elapsed ? "SIGNED" : FormattableString.Invariant($"DATETIME({facets.Precision ?? 6})"));
            return;
        }
        if (type == SqlTypes.Uuid.Descriptor || type == SqlTypes.NullableUuid.Descriptor)
        {
            var row = capabilities.Require("relation.values", "uuid");
            if (row.State != SqlCapabilityState.Emulated || !row.RequiredCodecIds.Contains("values.uuid.canonical"))
                throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire");
            WriteCast("CHAR(36) CHARACTER SET ascii");
            return;
        }
        if (type == Sql.GetDataType<JsonText>().Descriptor || type == Sql.GetDataType<JsonText?>().Descriptor)
        {
            if (capabilities.Require("relation.values", "json").State != SqlCapabilityState.Emulated)
                throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire");
            if (writer.Profile.Family == DatabaseFamily.MySql) WriteCast("JSON");
            else
            {
                // MariaDB 11.8 represents JSON as text. Its root path keeps the complete document and SQL NULL.
                writer.Write("JSON_EXTRACT(");
                writer.Visit(cell.Value, 0);
                writer.Write(", '$')");
            }
            return;
        }
        if (type == SqlTypes.Float32.Descriptor || type == SqlTypes.NullableFloat32.Descriptor)
        {
            var row = capabilities.Require("relation.values", "float32");
            if (row.State != SqlCapabilityState.Emulated || !row.RequiredCodecIds.Contains("values.float32.exact"))
                throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire");
            WriteSingle(cell.Value, writer);
            return;
        }
        bool stringFacets = facets is { Precision: null, Scale: null } && facets.Length is null or > 0;
        bool clockFacets = facets is { Length: null, Scale: null } && facets.Precision is null or >= 0 and <= 6;
        var target = type.Id.Value switch
        {
            "boolean" when type == SqlTypes.Boolean.Descriptor || type == SqlTypes.NullableBoolean.Descriptor => "SIGNED",
            "int8" when type == SqlTypes.Int8.Descriptor || type == SqlTypes.NullableInt8.Descriptor => "SIGNED",
            "uint8" when type == SqlTypes.UInt8.Descriptor || type == SqlTypes.NullableUInt8.Descriptor => "UNSIGNED",
            "uint16" when type == SqlTypes.UInt16.Descriptor || type == SqlTypes.NullableUInt16.Descriptor => "UNSIGNED",
            "uint32" when type == SqlTypes.UInt32.Descriptor || type == SqlTypes.NullableUInt32.Descriptor => "UNSIGNED",
            "decimal-integer" when type == SqlTypes.DecimalInteger.Descriptor || type == SqlTypes.NullableDecimalInteger.Descriptor => "DECIMAL(65,0)",
            "int64" when type == SqlTypes.Int64.Descriptor || type == SqlTypes.NullableInt64.Descriptor => "SIGNED",
            "uint64" when type == SqlTypes.UInt64.Descriptor || type == SqlTypes.NullableUInt64.Descriptor => "UNSIGNED",
            "float64" when type == SqlTypes.Float64.Descriptor || type == SqlTypes.NullableFloat64.Descriptor => "DOUBLE",
            "text" when stringFacets && Carries(SqlTypes.Text.Descriptor, SqlTypes.NullableText.Descriptor) => "CHAR CHARACTER SET utf8mb4",
            "binary" when stringFacets && Carries(SqlTypes.Binary.Descriptor, SqlTypes.NullableBinary.Descriptor) => "BINARY",
            "date" when type == SqlTypes.Date.Descriptor || type == SqlTypes.NullableDate.Descriptor => "DATE",
            "time" when clockFacets && Carries(SqlTypes.Time.Descriptor, SqlTypes.NullableTime.Descriptor) =>
                FormattableString.Invariant($"TIME({facets.Precision ?? 6})"),
            "timestamp" when clockFacets && Carries(SqlTypes.Timestamp.Descriptor, SqlTypes.NullableTimestamp.Descriptor) =>
                FormattableString.Invariant($"DATETIME({facets.Precision ?? 6})"),
            // 29 integral digits plus 28 fractional digits cover the entire CLR Decimal domain.
            "decimal" when (type == SqlTypes.Decimal.Descriptor || type == SqlTypes.NullableDecimal.Descriptor) => "DECIMAL(57,28)",
            "decimal" when Carries(SqlTypes.Decimal.Descriptor, SqlTypes.NullableDecimal.Descriptor) &&
                facets is { Length: null, Precision: int precision and >= 1 and <= 38 } && (facets.Scale ?? 0) <= 30 =>
                FormattableString.Invariant($"DECIMAL({precision},{facets.Scale ?? 0})"),
            _ => throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire")
        };
        string availability = type.Id.Value is "int64" or "uint64" ? "integral" : type.Id.Value;
        if (capabilities.Require("relation.values", availability).State != SqlCapabilityState.Emulated)
            throw ExpansionSelect.Unsupported(writer.Profile, "values.parameter-result-wire");
        WriteCast(target);

        bool Carries(SqlTypeDescriptor required, SqlTypeDescriptor nullable) => type.Nullability switch
        {
            SqlNullability.NonNull => type.ClrIdentity == required.ClrIdentity,
            SqlNullability.Nullable => type.ClrIdentity == nullable.ClrIdentity,
            _ => false
        };

        void WriteCast(string storage)
        {
            // MariaDB can expose CAST(7 AS SIGNED) as LONG for literal or text-command inputs.
            // A typed unreachable arm fixes the wire width without visiting the input twice.
            bool pinWidth = writer.Profile.Family == DatabaseFamily.MariaDb && storage is "SIGNED" or "UNSIGNED";
            if (pinWidth) writer.Write("CASE WHEN TRUE THEN ");
            writer.Write("CAST(");
            writer.Visit(cell.Value, 0);
            writer.Write(" AS " + storage + ")");
            if (pinWidth) writer.Write(storage == "SIGNED" ? " ELSE CAST(9223372036854775807 AS SIGNED) END" :
                " ELSE CAST(18446744073709551615 AS UNSIGNED) END");
        }
    }

    internal static void WriteSingle(SqlNode value, ISqlWriter writer)
    {
        // A FLOAT column loses significant digits on text transport. First round to
        // binary32 on the server, then carry that exact value through a DOUBLE column.
        writer.Write("CAST(CAST(");
        if (value is ParameterNode or LiteralNode)
        {
            // MySqlConnector and structural literals print binary32's shortest decimal.
            // 3.4028235E38 rounds back to Single.MaxValue in C#, but both servers
            // reject that decimal before rounding. The CLR input is already binary32.
            writer.Write("LEAST(GREATEST(");
            writer.Visit(value, 0);
            writer.Write(", -3.4028234663852886E38), 3.4028234663852886E38)");
        }
        else writer.Visit(value, 0);
        writer.Write(" AS FLOAT) AS DOUBLE)");
    }
}
