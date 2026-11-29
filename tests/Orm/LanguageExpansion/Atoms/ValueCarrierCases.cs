using System.Collections.Immutable;
using System.Numerics;
using Korda.Orm;

internal static class ValueCarrierCases
{
    internal static void Verify(string directory)
    {
        VerifyParameters();
        var huge = BigInteger.Parse("79228162514264337593543950337", System.Globalization.CultureInfo.InvariantCulture);
        var clock = new SqlOffsetTime(86_400_000_000_000, -1);
        var document = JsonText.Parse("""{"c":"O'Brien","n":1}""");
        var jsonb = JsonbText.Parse("""{"c":"O'Brien","n":1}""");
        var xml = SqlXml.ValueOf("<x>O'Brien</x>");
        Check(Sql.Value((sbyte)-128), Sql.Literal((sbyte)-128), SqlTypes.Int8);
        Check(Sql.Value((byte)255), Sql.Literal((byte)255), SqlTypes.UInt8);
        Check(Sql.Value(ushort.MaxValue), Sql.Literal(ushort.MaxValue), SqlTypes.UInt16);
        Check(Sql.Value(uint.MaxValue), Sql.Literal(uint.MaxValue), SqlTypes.UInt32);
        Check(Sql.Value(huge), Sql.Literal(huge), SqlTypes.DecimalInteger);
        Check(Sql.Value((sbyte?)null), Sql.Literal((sbyte?)null), SqlTypes.NullableInt8);
        Check(Sql.Value((byte?)null), Sql.Literal((byte?)null), SqlTypes.NullableUInt8);
        Check(Sql.Value((ushort?)null), Sql.Literal((ushort?)null), SqlTypes.NullableUInt16);
        Check(Sql.Value((uint?)null), Sql.Literal((uint?)null), SqlTypes.NullableUInt32);
        Check(Sql.Value((BigInteger?)null), Sql.Literal((BigInteger?)null), SqlTypes.NullableDecimalInteger);
        Check(Sql.Value(clock), Sql.Literal(clock), SqlTypes.OffsetTime);
        Check(Sql.Value(document), Sql.Literal(document), Sql.GetDataType<JsonText>());
        Check(Sql.Value(jsonb), Sql.Literal(jsonb), Sql.GetDataType<JsonbText>());
        Check(Sql.Value(xml), Sql.Literal(xml), Sql.GetDataType<SqlXml?>());
        if (!SqlTypes.UInt8.IsInteger() || SqlTypes.DecimalInteger.IsInteger() || !SqlTypes.DecimalInteger.IsDecimal() ||
            !SqlTypes.DecimalInteger.IsNumeric() || !Sql.GetDataType<JsonbText>().IsJson() || !SqlTypes.DayToSecond.IsInterval())
            throw new Exception("A01 classifications disagree with the pinned SQL data types.");

        foreach (var family in new[] { DatabaseFamily.PostgreSql, DatabaseFamily.MySql, DatabaseFamily.MariaDb, DatabaseFamily.Sqlite })
        {
            var writer = new FixtureWriter(family, new TemporalRules());
            string Render(IField field) => writer.Render(QueryProjection.Payload(field).Node);
            var rows = new List<string>
            {
                Render(Sql.Literal((sbyte)-128)), Render(Sql.Literal(byte.MaxValue)), Render(Sql.Literal(ushort.MaxValue)),
                Render(Sql.Literal(uint.MaxValue)), Render(Sql.Literal((BigInteger?)null)),
                Render(Sql.Literal(new BigInteger(long.MinValue))), Render(Sql.Literal(document)),
                Render(Sql.Literal<JsonText?>(null)), Render(Sql.Literal(TimeSpan.FromTicks(-123450)))
            };
            if (family == DatabaseFamily.Sqlite)
            {
                Reject(() => Render(Sql.Literal(huge)), "integer.literal.range");
                Reject(() => Render(Sql.Literal((BigInteger)long.MinValue - 1)), "integer.literal.range");
                Reject(() => Render(Sql.Literal((BigInteger)long.MaxValue + 1)), "integer.literal.range");
            }
            else
            {
                rows.Add(Render(Sql.Literal(huge)));
                int limit = family == DatabaseFamily.PostgreSql ? 131072 : 65;
                var firstInvalid = BigInteger.Pow(10, limit);
                if (!Render(Sql.Literal(firstInvalid - 1)).Contains(new string('9', limit), StringComparison.Ordinal))
                    throw new Exception("Exact whole-number literal upper boundary was lost.");
                Reject(() => Render(Sql.Literal(firstInvalid)), "integer.literal.range");
                Reject(() => Render(Sql.Literal(-firstInvalid)), "integer.literal.range");
            }
            if (family == DatabaseFamily.PostgreSql)
            {
                rows.Add(Render(Sql.Literal(clock)));
                rows.Add(Render(Sql.Literal(jsonb)));
                rows.Add(Render(Sql.Literal(xml)));
                Reject(() => Render(Sql.Literal(new SqlOffsetTime(0, 57600))), "atom.a02.literal.timetz");
                Reject(() => new FixtureWriter(family).Render(Sql.Literal(clock).Node), "atom.a02.literal.timetz");
            }
            else
            {
                Reject(() => Render(Sql.Literal(clock)), "atom.a02.literal.timetz");
                Reject(() => Render(Sql.Literal(jsonb)), "document.literal.pg.jsonb");
                Reject(() => Render(Sql.Literal(xml)), "document.literal.xml");
            }
            File.WriteAllLines(Path.Combine(directory, family + ".carriers.sql"), rows);
        }
    }

    private static void VerifyParameters()
    {
        var named = Sql.Param("param", 42);
        var anonymous = Sql.Value(7);
        var literal = Sql.Literal(8);
        var replaced = named.WithValue(5);
        var oldSlot = named.GetBoundParameter();
        var newSlot = replaced.GetBoundParameter();
        if (oldSlot.Id == newSlot.Id || oldSlot.Name != newSlot.Name ||
            named.Captured.GetCaptured(oldSlot).Value != 42 || replaced.Captured.GetCaptured(newSlot).Value != 5 ||
            named.GetParamName() != "param" || named.GetParamMode() != RoutineParameterMode.Input ||
            named.GetParamType() != SqlParameterKind.Named || Sql.Value(oldSlot).GetBoundParameter().Id != oldSlot.Id ||
            Sql.Param<int>().GetParamName() is not null || anonymous.GetParamName() is not null ||
            anonymous.GetParamType() != SqlParameterKind.Indexed || named.IsInline() || !literal.IsInline() ||
            !literal.WithValue(11).IsInline() || literal.GetParamType() != SqlParameterKind.Inlined)
            throw new Exception("Named, anonymous and structural parameter modes must retain their separate identities.");

        var mutable = new byte[] { 1, 2 };
        var binary = Sql.Param("snapshot", mutable, SqlTypes.Binary);
        mutable[0] = 9;
        if (binary.Captured.GetCaptured(binary.GetBoundParameter()).Value[0] != 1)
            throw new Exception("A named parameter failed to freeze its original input.");
        var conversion = StaticConversion<string,int>.Create("fixture.string-int", SqlTypes.Text, SqlTypes.Int32,
            i => i.ToString(System.Globalization.CultureInfo.InvariantCulture),
            s => int.Parse(s, System.Globalization.CultureInfo.InvariantCulture));
        var converted = named.WithConvertedValue("29", conversion);
        if (converted.Captured.GetCaptured(converted.GetBoundParameter()).Value != 29 ||
            Sql.ValueAs((object)1, SqlTypes.Int32).IsInline() || !Sql.LiteralAs("17", conversion).IsInline() ||
            Sql.LiteralAs(null, SqlTypes.NullableInt32).Node is not LiteralNode { Value: TypedLiteral.NullValue })
            throw new Exception("A checked source conversion must retain the declared SQL type and value mode.");
        try { _ = Sql.ValueAs((object)9L, SqlTypes.Int32); }
        catch (KordaOrmException e) when (e.Code == "KORM-TYPE-003") { return; }
        throw new Exception("Cross-width boxed coercion requires an explicit conversion.");
    }

    private static void Check<T>(Field<T> bound, Field<T> literal, SqlType<T> type)
    {
        if (bound.Type.Descriptor != type.Descriptor || literal.Type.Descriptor != type.Descriptor ||
            Sql.GetDataType<T>().Descriptor != type.Descriptor || bound.Node is not ParameterNode parameter ||
            literal.Node is not LiteralNode)
            throw new Exception("A02 field/capture/literal identity diverged for " + type.Descriptor.Id);
        _ = bound.Captured.GetCaptured(new Param<T>(parameter.Slot, "verify", type));
    }

    private static void Reject(Action action, string reason)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == reason) { return; }
        throw new Exception("Missing exact profile rejection " + reason);
    }

    private sealed class TemporalRules : IDialectRules
    {
        public DialectCapabilitySet DescribeCapabilities(SqlProfile profile)
        {
            var prefix = profile.Family switch
            {
                DatabaseFamily.PostgreSql => "postgresql", DatabaseFamily.MariaDb => "mariadb",
                DatabaseFamily.MySql => "mysql", _ => "sqlite"
            };
            return new("fixture", "fixture", profile, [
                Row("interval-day-second", prefix + ".interval-day-second." + (prefix == "postgresql" ? "exact" : "micros") + ".v1"),
                Row("timetz", "postgresql.timetz.exact.v1")]);
        }
        private static DialectCapability Row(string type, string codec) => new("atom.a02.literal", "atom.a02.literal." + type,
            SqlCapabilityState.Native, [], null, ExpansionPhase.None, null, [codec], CommandTransportRequirement.Any);
        public SqlNode Lower(SqlNode root, SqlProfile profile) => throw new NotSupportedException();
        public void Write(SqlNode node, ISqlWriter writer, int precedence) => throw new NotSupportedException();
    }
}
