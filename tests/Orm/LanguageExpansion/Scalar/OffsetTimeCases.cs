namespace Korda.Orm.ScalarTests;

internal static partial class Program
{
    private static void VerifyOffsetTimes()
    {
        CheckCapture(Sql.OffsetTime("24:00Z"), new SqlOffsetTime(86_400_000_000_000, 0));
        CheckCapture(Sql.OffsetTime("01:02:03.123456000-00:00:01"), new SqlOffsetTime(3_723_123_456_000, -1));
        CheckCapture(Sql.OffsetTime("01:02+18:00"), new SqlOffsetTime(3_720_000_000_000, 64_800));
        CheckCapture(Sql.OffsetTime("00:00-18:00"), new SqlOffsetTime(0, -64_800));
        CheckCapture(Sql.OffsetTimeNullable((string?)null), null);
        CheckCapture(Sql.OffsetTimeNullable("00:00Z"), new SqlOffsetTime(0, 0));
        CheckCapture(Sql.OffsetTime(new SqlOffsetTime(1000, 1)), new SqlOffsetTime(1000, 1));
        foreach (string invalid in new[] { "", " 00:00Z", "1:00Z", "12:00", "12:00+03", "12:00:00.Z",
                     "12:00.1Z", "24:00:00.1Z", "12:60Z", "12:00:60Z", "12:00+18:01", "12:00+00:60",
                     "12:00+00:00:60", "00:00Z ", "00:00:00.0000000001Z", "００:００Z" })
            Expect("KORM-TYPE-001", () => Sql.OffsetTime(invalid));
        Expect("KORM-BIND-004", () => Sql.OffsetTime((string)null!));
        Expect("KORM-BIND-005", () => Sql.OffsetTime("12:00:00.000000001Z"));
        Expect("KORM-BIND-005", () => Sql.OffsetTime(new SqlOffsetTime(1, 0)));

        var exact = SqlTypes.Define<SqlOffsetTime>(SqlTypes.OffsetTime.Descriptor with { Facets = new(Precision: 9) }, v => v);
        var literal = Sql.Literal(new SqlOffsetTime(1, -1), exact);
        var preserved = Sql.OffsetTime(literal);
        Check(preserved.Type == exact && preserved.Node is FunctionNode f && f.Arguments[0] == literal.Node &&
            preserved.Captured == literal.Captured, "A timetz field preserves its exact precision, literal and captures.");
        var other = SqlTypes.Define<SqlOffsetTime>(new SqlTypeDescriptor(new("foreign-clock"), typeof(SqlOffsetTime),
            SqlNullability.NonNull, new()), v => v);
        Expect("KORM-TYPE-001", () => Sql.OffsetTime(Table.Define(new SqlName(["x"])).Column("clock", other)));
        Check(SqlSemanticBuilder.Effects(Sql.CurrentOffsetTime().Node).Volatility == SqlVolatility.StablePerStatement,
            "CurrentOffsetTime executes against the transaction clock.");
        foreach (var family in new[] { DatabaseFamily.MySql, DatabaseFamily.MariaDb, DatabaseFamily.Sqlite })
        {
            FeatureRefused(Sql.CurrentOffsetTime().Node, family, "scalar.currentOffsetTime", "Function.Type", "OffsetTime");
            FeatureRefused(preserved.Node, family, "scalar.offsetTime", "Function.Type", "OffsetTime");
            FeatureRefused(Sql.TimezoneHour(preserved).Node, family, "scalar.timezoneHour", "Function.Operand", "OffsetTime");
        }
        Expect("KORM-DIALECT-001", () => Render(preserved, DatabaseFamily.PostgreSql));
    }

    private static void CheckCapture<T>(Field<T> field, SqlOffsetTime? expected)
    {
        if (field.Node is not FunctionNode { Function: FunctionId.OffsetTime, Arguments: [ParameterNode p] })
            throw new InvalidOperationException("Expected one time parameter captured at the source call.");
        var visitor = new OffsetTimeVisitor();
        field.Captured.Accept(new ParameterOccurrence(p.Slot, -1, 0, "p0", p.Type), visitor);
        Check(visitor.Visited && Nullable.Equals(visitor.Value, expected), "Lossless timetz capture.");
    }

    // This row is an explicit test fixture for server grammar. The product provider
    // must supply its own closed bind/read implementation before advertising it.
    private sealed class TemporalGrammarRules : IDialectRules
    {
        public DialectCapabilitySet DescribeCapabilities(SqlProfile profile)
        {
            var durationCodec = profile.Family switch
            {
                DatabaseFamily.PostgreSql => "postgresql.interval-day-second.exact.v1",
                DatabaseFamily.MySql => "mysql.interval-day-second.micros.v1",
                DatabaseFamily.MariaDb => "mariadb.interval-day-second.micros.v1",
                DatabaseFamily.Sqlite => "sqlite.interval-day-second.micros.v1",
                _ => throw new InvalidOperationException()
            };
            return new("fixture", "fixture", profile, [
                Row("duration.localDateTimeDiff", durationCodec), Row("duration.timestampDiff", durationCodec),
                Row("scalar.currentInstant"), Row("scalar.currentOffsetDateTime"), Row("scalar.currentOffsetTime", "postgresql.timetz.exact.v1"),
                Row("scalar.offsetDateTime"), Row("scalar.offsetTime", "postgresql.timetz.exact.v1"),
                Row("scalar.timezone", "postgresql.timetz.exact.v1"), Row("scalar.timezoneHour", "postgresql.timetz.exact.v1"),
                Row("scalar.timezoneMinute", "postgresql.timetz.exact.v1"), Row("temporal.extract", "postgresql.timetz.exact.v1", "temporal.extract.timetz"),
                Row("temporal.extractLarge", "postgresql.timetz.exact.v1", "temporal.extractLarge.timetz")]);
        }
        private static DialectCapability Row(string id, string? codec = null, string? availability = null) =>
            new(id, availability ?? id, SqlCapabilityState.Native, [], null, ExpansionPhase.None, null,
                codec is null ? [] : [codec], CommandTransportRequirement.Any);
        public SqlNode Lower(SqlNode root, SqlProfile profile) => throw new NotSupportedException();
        public void Write(SqlNode node, ISqlWriter writer, int precedence) => throw new NotSupportedException();
    }

    private static string OffsetWireText(SqlOffsetTime time)
    {
        int clockSeconds = (int)(time.NanosecondsOfDay / 1_000_000_000);
        int micros = (int)(time.NanosecondsOfDay % 1_000_000_000) / 1000;
        int offset = Math.Abs(time.OffsetSeconds);
        return FormattableString.Invariant($"{clockSeconds / 3600:00}:{clockSeconds / 60 % 60:00}:{clockSeconds % 60:00}.{micros:000000}{(time.OffsetSeconds < 0 ? "-" : "+")}{offset / 3600:00}:{offset / 60 % 60:00}:{offset % 60:00}");
    }

    private sealed class OffsetTimeVisitor : IParameterValueVisitor
    {
        internal bool Visited { get; private set; }
        internal SqlOffsetTime? Value { get; private set; }
        public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence)
        {
            Visited = true;
            if (value is SqlOffsetTime time) Value = time;
            else if (value is not null) throw new InvalidOperationException("Unexpected timetz carrier.");
        }
    }
}
