using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Korda.Orm.ScalarTests;

internal static partial class Program
{
    public static void Main(string[] args)
    {
        Check(!RuntimeFeature.IsDynamicCodeSupported, "Scalar tests must run as a native executable.");
        if (args is ["--server", var profile, var outputPath])
        {
            var family = profile switch
            {
                "postgres" => DatabaseFamily.PostgreSql, "mysql" => DatabaseFamily.MySql,
                "mariadb" => DatabaseFamily.MariaDb, _ => throw new ArgumentException("Unknown scalar server.")
            };
            WriteServerCases(outputPath, family);
            return;
        }
        Expect("KORM-BIND-005", () => Sql.OffsetDateTime(DateTimeOffset.UnixEpoch.ToOffset(TimeSpan.FromHours(1))));
        Expect("KORM-DIALECT-001", () => Render(Sql.CurrentOffsetDateTime(), DatabaseFamily.PostgreSql));
        Expect("KORM-BIND-005", () => Sql.LocalTime("12:00:00.000000001"));
        Expect("KORM-BIND-005", () => Sql.OffsetDateTime("2024-02-29T12:34:56+01:00"));
        Expect("KORM-TYPE-001", () => Sql.Instant("2024-02-29 12:34:56"));
        Expect("KORM-TYPE-001", () => Sql.LocalDateTime("2024-02-29T12:34:56Z"));
        Expect("KORM-QUERY-002", () => Sql.CurrentTimestamp(7));
        Expect("KORM-QUERY-002", () => Sql.Now(Sql.Literal(-1, SqlTypes.Int32)));
        Check(Sql.CurrentLocalDateTime(Sql.Literal(2, SqlTypes.Int32)).TypeDescriptor.Facets.Precision == 2, "Structural clock precision");
        var extractDate = Sql.Literal(new DateOnly(2024, 2, 29), SqlTypes.Date);
        Check(extractDate.Extract(SqlDatePart.Day).Node is FunctionNode { Function: FunctionId.Extract }, "Receiver extract");
        Expect("KORM-QUERY-002", () => extractDate.Extract(SqlDatePart.Hour));
        Expect("KORM-QUERY-002", () => extractDate.Extract(SqlDatePart.Day, SqlTypes.Text));
        Expect("KORM-QUERY-002", () => Sql.ExtractNullable((DateOnly?)null, SqlDatePart.Day, SqlTypes.Int32));
        var unsupportedUnit = Sql.ExtractLarge(new TimeOnly(1, 0), SqlDatePart.Nanosecond);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
            FeatureRefused(unsupportedUnit.Node, family, "temporal.extractLarge", "Extract.Unit", "Extract");
        FeatureRefused(Sql.Md5("a").Node, DatabaseFamily.Sqlite, "sqlite.digest.md5-unavailable", "Function.Md5");
        FeatureRefused(Sql.RegexpReplaceFirst("a", "a", "b").Node, DatabaseFamily.MariaDb,
            "mariadb.regex.replacement-occurrence-unavailable", "Function.RegexpReplaceFirst");
        var compressed = Sql.VendorCompress(new byte[] { 42 });
        FeatureRefused(compressed.Node, DatabaseFamily.PostgreSql, "VendorCompress", "Function.VendorCompress");
        FeatureRefused(compressed.Node, DatabaseFamily.MySql, "VendorCompress", "Profile.Settings.have_compress");
        FeatureRefused(Sql.VendorAesEncrypt(new byte[] { 42 }, new byte[] { 41 }).Node,
            DatabaseFamily.MariaDb, "VendorAesEncrypt", "Profile.Settings.block_encryption_mode");
        FeatureRefused(Sql.VendorPassword("a").Node, DatabaseFamily.MariaDb, "VendorPassword", "Profile.Settings.old_passwords");
        Expect("KORM-DIALECT-001", () => Render(Sql.Extract(new DateOnly(2024, 1, 1), SqlDatePart.Year, SqlTypes.Decimal), DatabaseFamily.Sqlite));
        VerifyTextFactories();
        VerifyScalarModelEdges();
        VerifyOffsetTimes();
        VerifyDurations();
        if (args.Length > 1) WriteServerCases(args[1]);
        WriteSqliteMathCases(Path.Combine(Path.GetDirectoryName(args[0])!, "sqlite-math.json"));
        using var stream = File.Create(args[0]);
        using var output = new Utf8JsonWriter(stream);
        output.WriteStartArray();
        var integer = ExpressionOperand.Capture(-7, SqlTypes.Int32);
        Sqlite("arithmetic-divide", integer.IntegerDivide(2));
        Sqlite("arithmetic-zero", integer.IntegerDivide(0));
        Sqlite("arithmetic-remainder", integer.Modulo(2));
        Sqlite("promoted-abs-overflow", ExpressionOperand.Capture(long.MinValue, SqlTypes.Int64).Abs());
        Sqlite("promoted-abs-min-int", ExpressionOperand.Capture(int.MinValue, SqlTypes.Int32).Abs());
        Sqlite("promoted-abs-float", ExpressionOperand.Capture(-2.75D, SqlTypes.Float64).Abs());
        Sqlite("promoted-abs-null", ExpressionOperand.Capture((int?)null, SqlTypes.NullableInt32).Abs());
        Expect("KORM-DIALECT-001", () => Render(ExpressionOperand.Capture(decimal.MinValue, SqlTypes.Decimal).Abs(), DatabaseFamily.Sqlite));
        Sqlite("text-length64", ExpressionOperand.Capture("a😀é", SqlTypes.Text).Length());
        Sqlite("text-length64-null", ExpressionOperand.Capture((string?)null, SqlTypes.NullableText).LengthNullable());
        Sqlite("arithmetic-negative", integer.Negate());
        Sqlite("arithmetic-add", integer.Add(9));
        Sqlite("arithmetic-subtract", integer.Subtract(3));
        Sqlite("arithmetic-multiply", integer.Multiply(3));
        Sqlite("arithmetic-float-divide", ExpressionOperand.Capture(7D, SqlTypes.Float64).Divide(2D));
        var upperModel = Sql.Upper("before").GetScalarOperator(SqlTypes.Text);
        Sqlite("model-operator-upper", upperModel.WithArg1(Sql.Value("after", SqlTypes.Text)));
        Sqlite("model-operator-bit-swap", Sql.BitXor(5, 3).Swap());
        Sqlite("bits", Sql.BitAnd(6, 3));
        Sqlite("signed-and", Sql.BitAnd(int.MinValue, -1));
        Sqlite("signed-xor", Sql.BitXor(int.MinValue, -1));
        Sqlite("nand", Sql.BitNand(-1, int.MinValue));
        Sqlite("xnor", Sql.BitXNor(6, 3));
        Sqlite("popcount", Sql.BitCount(-1));
        Sqlite("popcount-null", Sql.BitCountNullable((int?)null));
        Sqlite("bit-get", Sql.BitGet(int.MinValue, 31));
        Sqlite("bit-set", Sql.BitSet(0, 31));
        Sqlite("bit-clear", Sql.BitSet(-1, 31, 0));
        Sqlite("invalid-bit-value", Sql.BitSet(7, 3, 2));
        Sqlite("negative", Sql.Minus(3.5));
        Sqlite("square", Sql.Square(-3.5));
        Sqlite("round", Sql.Round(1.23456, 2));
        Sqlite("upper", Sql.Upper("MiXeD"));
        var words = new string?[] { null, "a", "", "b", null };
        var joined = Sql.ConcatWs(":", words);
        words[1] = "changed";
        Sqlite("ws-frozen", joined);
        Sqlite("ws-null-separator", Sql.ConcatWs((string?)null, words));
        Sqlite("ws-null-values", Sql.ConcatWs(":", new string?[] { null, null }));
        Sqlite("empty-concat", Sql.Concat());
        Sqlite("concat-many", Sql.Concat(new string?[] { "a", "😀", "b" }));
        Sqlite("concat-only-null", Sql.Concat(new string?[] { null }));
        Sqlite("concat-characters", Sql.Concat(Sql.Upper("a"), "😀".ToCharArray()));
        Expect("KORM-QUERY-002", () => Sql.ConcatWs(":", Array.Empty<string?>()));
        Sqlite("concat-null", Sql.ConcatNullable("a", (string?)null));
        Sqlite("concat-number-text", NumberAndText(-42, "λ"));
        Sqlite("concat-null-number", NumberAndText(null, "λ"));
        Sqlite("concat-null-text", NumberAndText(-42, null));
        Sqlite("position-offset", Sql.Position("abcabc", "b", 4));
        Sqlite("position-absent", Sql.Position("abc", "d", 3));
        Sqlite("overlay", Sql.Overlay("abc", "z", 2));
        Sqlite("binary-overlay", Sql.BinaryOverlay(new byte[] { 0, 255, 65 }, new byte[] { 96, 0 }, 2, 1));
        Sqlite("binary-position", Sql.BinaryPosition(new byte[] { 0, 255, 65, 255 }, new byte[] { 255 }, 3));
        Sqlite("binary-trim", Sql.BinaryTrim(new byte[] { 0, 255, 65, 0 }, new byte[] { 255, 0 }));
        Sqlite("binary-ltrim", Sql.BinaryLtrim(new byte[] { 0, 255, 65, 0 }, new byte[] { 255, 0 }));
        Sqlite("binary-rtrim", Sql.BinaryRtrim(new byte[] { 0, 255, 65, 0 }, new byte[] { 255, 0 }));
        Sqlite("shift", Sql.Shl(1, 3));
        Sqlite("shift-width", Sql.Shl(1, 31));
        Sqlite("shift-right", Sql.Shr(-8, 2));
        Sqlite("null-bits", Sql.BitAndNullable((int?)null, 7));
        Sqlite("substring", Sql.Substring("a😀cd", 2, 2));
        Sqlite("substring-zero", Sql.Substring("a😀cd", 2, 0));
        Sqlite("replace", Sql.Replace("aabb", "a", "z"));
        Sqlite("digits", Sql.Digits(-43));
        Sqlite("digits-null", Sql.DigitsNullable((int?)null));
        Sqlite("digits-min", Sql.Digits(int.MinValue));
        Sqlite("length-alias", Sql.Length("a😀c"));
        Sqlite("trim-chars", Sql.Trim("a.b.inner.ab", "ab."));
        Sqlite("ltrim-chars", Sql.Ltrim("..inner..", "."));
        Sqlite("rtrim-chars", Sql.Rtrim("..inner..", "."));
        Sqlite("remove", Sql.Replace("aabb", "a"));
        Sqlite("bytes", Sql.OctetLength("😀"));
        byte[] bytes = [0, 65, 255];
        var frozen = Sql.BinarySubstring(bytes, 2, 2);
        bytes[1] = 42;
        Sqlite("binary", frozen);
        Sqlite("binary-length", Sql.BinaryLength(bytes));
        Sqlite("binary-cat", Sql.BinaryConcat(new byte[] { 0, 255 }, new byte[] { 65, 0 }));
        Sqlite("leap", Sql.DateAdd(new DateOnly(2024, 2, 28), 1));
        Sqlite("date-sub", Sql.DateSub(new DateOnly(2024, 3, 1), 1));
        Sqlite("date-null", Sql.DateAddNullable((DateOnly?)null, 3));
        Sqlite("year", Sql.Year(new DateOnly(2024, 2, 29)));
        var sunday = new DateOnly(2021, 1, 3);
        var leapDay = new DateOnly(2000, 2, 29);
        var endOfDay = new TimeOnly(23, 59, 59).Add(TimeSpan.FromTicks(9_999_990));
        Sqlite("date-diff", Sql.DateDiff(sunday, sunday.AddDays(1)));
        Sqlite("local-date-diff-null", Sql.LocalDateDiffNullable((DateOnly?)null, sunday));
        Sqlite("local-date-add", Sql.LocalDateAdd(leapDay, 1));
        Sqlite("local-date-sub", Sql.LocalDateSub(leapDay, 1));
        Sqlite("sunday", Sql.DayOfWeek(sunday));
        Sqlite("iso-sunday", Sql.IsoDayOfWeek(sunday));
        Sqlite("leap-day-number", Sql.DayOfYear(leapDay));
        Sqlite("iso-week-previous-year", Sql.Week(sunday));
        Sqlite("iso-week-next-year", Sql.Week(new DateOnly(2019, 12, 30)));
        Sqlite("quarter", Sql.Quarter(new DateOnly(2000, 12, 31)));
        Sqlite("century-boundary", Sql.Century(leapDay));
        Sqlite("millennium-boundary", Sql.Millennium(leapDay));
        Sqlite("decade", Sql.Decade(sunday));
        Sqlite("extract-date-year", Sql.Extract(leapDay, SqlDatePart.Year));
        Sqlite("extract-time-second", Sql.Extract(endOfDay, SqlDatePart.Second));
        Sqlite("extract-leap-doy", Sql.ExtractLarge(leapDay, SqlDatePart.DayOfYear));
        Sqlite("extract-iso-sunday", Sql.Extract(sunday, SqlDatePart.IsoDayOfWeek, SqlTypes.Float64));
        Sqlite("extract-big-epoch", Sql.ExtractLarge(new DateOnly(2100, 1, 1), SqlDatePart.Epoch));
        Sqlite("extract-null", Sql.ExtractNullable((DateTime?)null, SqlDatePart.Minute, SqlTypes.NullableInt16));
        Sqlite("epoch32-negative", Sql.Epoch(new DateOnly(1969, 12, 31)));
        Sqlite("epoch32-null", Sql.EpochNullable((DateOnly?)null));
        Sqlite("epoch32-overflow", Sql.Epoch(new DateOnly(2100, 1, 1)));
        Sqlite("epoch-negative", Sql.EpochLarge(new DateOnly(1969, 12, 31)));
        Sqlite("epoch-large", Sql.EpochLarge(new DateOnly(2100, 1, 1)));
        Sqlite("last-hour", Sql.Hour(endOfDay));
        Sqlite("last-minute", Sql.Minute(endOfDay));
        Sqlite("last-second", Sql.Second(endOfDay));
        Sqlite("shift-month-boundary", Sql.DateAdd(new DateOnly(2024, 1, 31), 1, SqlDatePart.Month));
        Sqlite("shift-year-boundary", Sql.LocalDateAdd(leapDay, 1, SqlDatePart.Year));
        Sqlite("shift-sub-month", Sql.DateSub(new DateOnly(2024, 3, 31), 1, SqlDatePart.Month));
        Sqlite("shift-below-midnight", Sql.LocalDateSub(leapDay, 1, SqlDatePart.Hour));
        var precise = leapDay.ToDateTime(endOfDay);
        var boundary = new DateTime(2024, 2, 29, 23, 59, 59).AddTicks(9_999_990);
        Sqlite("duration-midnight-positive", Sql.TimestampDiff(boundary.AddTicks(10), boundary), new TemporalGrammarRules());
        Sqlite("duration-midnight-negative", Sql.LocalDateTimeDiff(boundary, boundary.AddTicks(10)), new TemporalGrammarRules());
        Sqlite("duration-negative-days", Sql.TimestampDiff(boundary, boundary.AddDays(3).AddTicks(10)), new TemporalGrammarRules());
        Sqlite("duration-zero", Sql.LocalDateTimeDiff(boundary, boundary), new TemporalGrammarRules());
        Sqlite("duration-null", Sql.TimestampDiffNullable((DateTime?)null, boundary), new TemporalGrammarRules());
        Sqlite("difference-calendar-year", Sql.DateDiff(SqlDatePart.Year, new DateOnly(2023, 12, 31), new DateOnly(2024, 1, 1)));
        Sqlite("difference-calendar-month", Sql.LocalDateDiff(SqlDatePart.Month, new DateOnly(2024, 1, 31), new DateOnly(2023, 12, 31)));
        Sqlite("difference-negative-minute", Sql.TimestampDiff(SqlDatePart.Minute, precise, precise.AddSeconds(-119)));
        Sqlite("difference-cross-midnight", Sql.LocalDateTimeDiff(SqlDatePart.Second, precise, precise.AddTicks(10)));
        Sqlite("difference-null", Sql.DateDiffNullable(SqlDatePart.Day, (DateOnly?)null, leapDay));
        Sqlite("shift-ts-second", Sql.TimestampAdd(precise, 1, SqlDatePart.Second));
        Sqlite("shift-ts-day", Sql.LocalDateTimeSub(precise, 1));
        Sqlite("shift-ts-leap", Sql.TimestampSub(precise, 1, SqlDatePart.Year));
        Sqlite("shift-ts-null", Sql.LocalDateTimeAddNullable(precise, (int?)null, SqlDatePart.Month));
        Sqlite("trunc-leap-month", Sql.Trunc(leapDay, SqlDatePart.Month));
        Sqlite("trunc-timestamp-year", Sql.Trunc(leapDay.ToDateTime(endOfDay), SqlDatePart.Year));
        Sqlite("trunc-timestamp-second", Sql.Trunc(leapDay.ToDateTime(endOfDay), SqlDatePart.Second));
        Sqlite("trunc-timestamp-null", Sql.TruncNullable((DateTime?)null, SqlDatePart.Hour));
        Expect("KORM-QUERY-002", () => Sql.Trunc(leapDay, (SqlDatePart)1000));
        Sqlite("text-date-abbreviated", Sql.Date("2024-2-9"));
        Sqlite("text-date-prefix", Sql.LocalDate("2024-02-29 23:59:59"));
        Sqlite("text-invalid-date", Sql.Date("2024-13-32"));
        Sqlite("text-legacy-clock", Sql.Time("12:34:56.123456789"));
        Sqlite("text-local-clock", Sql.LocalTime("1:2:03.000001000"));
        Sqlite("text-timestamp", Sql.Timestamp("2024-02-29T23:59:59.000001"));
        Sqlite("text-local-datetime", Sql.LocalDateTime("2024-2-3"));
        Sqlite("text-instant", Sql.Instant("2024-02-29T23:59:59.123456-00:00:01"));
        Sqlite("text-invalid-instant", Sql.Instant("no date"));
        Sqlite("text-null-timestamp", Sql.Timestamp((string?)null));
        Sqlite("typed-date", Sql.Date(sunday));
        Sqlite("typed-local-date", Sql.LocalDate(leapDay));
        Sqlite("typed-time", Sql.Time(endOfDay));
        Sqlite("typed-local-time", Sql.LocalTime(endOfDay));
        Sqlite("typed-local-timestamp", Sql.LocalDateTime(leapDay.ToDateTime(endOfDay)));
        Sqlite("typed-timestamp", Sql.Timestamp(leapDay.ToDateTime(endOfDay)));
        Sqlite("server-date", Sql.CurrentLocalDate());
        Sqlite("server-time", Sql.CurrentTime());
        Sqlite("server-local-time", Sql.CurrentLocalTime());
        Sqlite("server-clock-precision", Sql.CurrentTimestamp(5));
        Sqlite("server-timestamp", Sql.CurrentTimestamp());
        Sqlite("server-local-timestamp", Sql.CurrentLocalDateTime());
        Sqlite("server-instant", Sql.CurrentInstant(), new TemporalGrammarRules());
        Sqlite("server-now", Sql.Now());
        Check(Render(Sql.CurrentInstant(), DatabaseFamily.PostgreSql).Sql == "CURRENT_TIMESTAMP", "PG instant uses server time.");
        Expect("KORM-DIALECT-001", () => Render(Sql.CurrentInstant(), DatabaseFamily.Sqlite));
        Check(Render(Sql.Week(sunday), DatabaseFamily.MySql).Sql == "WEEK(?, 3)", "MySQL ISO week uses mode three.");
        Check(Render(Sql.DateDiff(leapDay, sunday), DatabaseFamily.PostgreSql).Sql == "(? - ?)", "Days preserve argument order.");
        Check(SqlSemanticBuilder.Effects(Sql.Now().Node).Volatility == SqlVolatility.StablePerStatement,
            "The server clock is evaluated in SQL.");
        Sqlite("format-date-text", Sql.ToChar(leapDay));
        Expect("KORM-DIALECT-001", () => Render(Sql.ToChar(leapDay, "DD/MM/YYYY"), DatabaseFamily.Sqlite));
        Expect("KORM-DIALECT-001", () => Render(Sql.ToDate("29/02/2024", "DD/MM/YYYY"), DatabaseFamily.MySql));
        Sqlite("schema", Sql.CurrentSchema());
        var uuid = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");
        Sqlite("uuid-bytes", Sql.UuidToBin(uuid));
        Sqlite("uuid-roundtrip", Sql.BinToUuid(Sql.UuidToBin(uuid)));
        Sqlite("uuid-null", Sql.BinToUuidNullable((byte[]?)null));
        Sqlite("new-uuid", Sql.Uuid());
        Sqlite("portable-trunc", Sql.Trunc(-2.9));
        Sqlite("portable-trunc-integral", Sql.Trunc(1e150));
        Sqlite("portable-trunc-null", Sql.TruncNullable((double?)null));
        Sqlite("portable-ascii", Sql.Ascii("😀a"));
        Sqlite("portable-ascii-empty", Sql.Ascii(""));
        Sqlite("portable-reverse", Sql.Reverse("A😀\0ç"));
        Sqlite("portable-translate", Sql.Translate("a🎉b🎉c", "🎉acab", "😀X"));
        Sqlite("portable-translate-nul", Sql.Translate("a\0b", "\0", "x"));
        Sqlite("portable-split-negative", Sql.SplitPart("a::😀::::z","::",-2));
        Sqlite("portable-split-last", Sql.SplitPart("a::😀::::z","::",-1));
        Sqlite("portable-split-alignment", Sql.SplitPart("AA","䄀",1));
        Sqlite("portable-split-alignment-be", Sql.SplitPart("䄀䄀","A",1));
        Sqlite("portable-split-empty", Sql.SplitPart("abc","",1));
        Sqlite("portable-index-nul", Sql.SubstringIndex("a\0b\0c","\0",2));
        Sqlite("portable-index-negative", Sql.SubstringIndex("a::b::::c","::",-2));
        Sqlite("portable-index-over", Sql.SubstringIndex("abc","::",int.MinValue));
        Sqlite("portable-pi", Sql.Pi());
        Sqlite("portable-e", Sql.E());
        Sqlite("portable-tau", Sql.Tau());
        Sqlite("portable-rand", Sql.Rand());
        Sqlite("portable-deg", Sql.Deg(0D));
        Sqlite("portable-rad", Sql.Rad(180D));
        Sqlite("portable-sign", Sql.Sign(-2D));
        Sqlite("portable-ceil", Sql.Ceil(-1.9));
        Sqlite("portable-floor", Sql.Floor(-1.1));
        Sqlite("portable-huge", Sql.Floor(1e150));
        Sqlite("portable-left", Sql.Left("😀ab",2));
        Sqlite("portable-right", Sql.Right("ab😀",1));
        Sqlite("portable-repeat", Sql.Repeat("😀a",2));
        Sqlite("portable-space", Sql.Space(3));
        Sqlite("portable-lpad", Sql.Lpad("x",4,"λ😀"));
        Sqlite("portable-rpad", Sql.Rpad("x",4,"λ😀"));
        Sqlite("portable-hex", Sql.ToHex(-1));
        Sqlite("portable-bucket", Sql.WidthBucket(5D, 0D, 10D, 5));

        Check(SqlSemanticBuilder.Effects(Sql.Uuid().Node).Volatility == SqlVolatility.Volatile, "UUID must execute in SQL.");
        Check(SqlSemanticBuilder.Effects(Sql.CurrentSchema().Node).Volatility == SqlVolatility.StablePerStatement, "System operation volatility.");
        Check(Render(Sql.Power(2D, 3D), DatabaseFamily.PostgreSql).Sql == "POWER(?, ?)", "POWER has two data occurrences.");
        Check(Render(Sql.Sin(0D), DatabaseFamily.MySql).Sql == "SIN(?)", "SIN argument must be bound.");
        Check(Render(Sql.DateAdd(new DateOnly(2024, 2, 28), 1), DatabaseFamily.MariaDb).Sql ==
            "CAST(DATE_ADD(?, INTERVAL ? DAY) AS DATE)", "DATE_ADD days are data, the unit is grammar.");
        Check(Render(Sql.CurrentSchema(), DatabaseFamily.PostgreSql).Sql == "CAST(CURRENT_SCHEMA AS text)", "PG system expression.");
        Check(Render(Sql.CurrentSchema(), DatabaseFamily.MySql).Sql == "DATABASE()", "MySQL uses the active database.");
        Check(Render(Sql.UuidToBin(uuid), DatabaseFamily.PostgreSql).Sql ==
            "DECODE(REPLACE(CAST(? AS TEXT), '-', ''), 'hex')", "PG UUID network byte order.");
        Expect("KORM-QUERY-002", () => Sql.Shl(1, 32));
        Expect("KORM-QUERY-002", () => Sql.Shr(1, -1));
        Expect("KORM-DIALECT-001", () => Render(Sql.Sin(0D), DatabaseFamily.Sqlite));
        Expect("KORM-DIALECT-001", () => Render(Sql.BinaryMd5(bytes), DatabaseFamily.Sqlite));
        Expect("KORM-DIALECT-001", () => Render(Sql.Md5("a"), DatabaseFamily.Sqlite));
        Expect("KORM-DIALECT-001", () => Render(Sql.RegexpReplaceAll("aa","a","b"), DatabaseFamily.Sqlite));
        Expect("KORM-DIALECT-001", () => Render(Sql.RegexpReplaceFirst("aa","a","b"), DatabaseFamily.Sqlite));
        Expect("KORM-DIALECT-001", () => Render(Sql.RegexpReplaceFirst("aa","a","b"), DatabaseFamily.MariaDb));
        Expect("KORM-DIALECT-001", () => Render(Sql.Trunc(0.29,2), DatabaseFamily.Sqlite));
        Expect("KORM-DIALECT-001", () => Render(Sql.VendorAesEncrypt(bytes, bytes), DatabaseFamily.MySql));
        Expect("KORM-DIALECT-001", () => Render(Sql.VendorPassword("word"), DatabaseFamily.MariaDb));
        Expect("KORM-DIALECT-001", () => Render(Sql.VendorEncode(bytes, bytes), DatabaseFamily.MySql));
        Expect("KORM-DIALECT-001", () => Render(Sql.VendorCompress(bytes), DatabaseFamily.PostgreSql));
        Expect("KORM-DIALECT-001", () => Render(Sql.VendorCompress(bytes), DatabaseFamily.MySql));
        Expect("KORM-QUERY-002", () => Sql.CubridIncr(Sql.Literal(1, SqlTypes.Int32)));
        var stringColumn = Table.Define(new SqlName(["fixture"])).Column("scalar_value",SqlTypes.Text);
        Expect("KORM-DIALECT-001", () => Render(Sql.Translate(stringColumn,"a","A"),DatabaseFamily.MariaDb));
        var vendorColumn = Table.Define(new SqlName(["items"])).Column("id", SqlTypes.Int32);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
            Expect("KORM-DIALECT-001", () => Render(Sql.CubridDecr(vendorColumn), family));
        var column = Table.Define(new SqlName(["items"])).Column("id", SqlTypes.Int32);
        Expect("KORM-QUERY-002", () => SqlSemanticBuilder.ScalarFunction(FunctionId.BinaryLength,
            [column.Node], [column.TypeDescriptor], SqlTypes.Int32.Descriptor));
        Expect("KORM-QUERY-002", () => SqlSemanticBuilder.ScalarFunction(FunctionId.Sin,
            [], [], SqlTypes.NullableFloat64.Descriptor));
        Expect("KORM-QUERY-002", () => SqlSemanticBuilder.ScalarFunction(FunctionId.BitNot,
            [column.Node], [column.TypeDescriptor], SqlTypes.NullableInt32.Descriptor));
        int total = 0;
        CheckDeclarations(ref total);
        Check(total > 0, "Run Scalar/verify.py to compile language methods from the source catalogue.");
        output.WriteEndArray();

        void Sqlite<T>(string id, Field<T> field, IDialectRules? rules = null)
        {
            var writer = new Writer(DatabaseFamily.Sqlite, rules: rules);
            writer.Visit(field.Node, 0);
            output.WriteStartObject();
            output.WriteString("case", id);
            output.WriteString("sql", writer.Sql);
            output.WritePropertyName("arguments");
            output.WriteStartArray();
            var visitor = new Arguments(output);
            foreach (var occurrence in writer.Parameters)
                field.Captured.Accept(occurrence, visitor);
            output.WriteEndArray();
            output.WriteEndObject();
        }
    }

    static partial void CheckDeclarations(ref int total);

    private static void VerifyScalarModelEdges()
    {
        string[] tokens = ["year", "month", "day", "hour", "minute", "second", "millisecond", "microsecond", "nanosecond",
            "millennium", "century", "decade", "epoch", "quarter", "week", "day_of_year", "day_of_week", "iso_day_of_week",
            "timezone", "timezone_hour", "timezone_minute"];
        foreach (var part in Enum.GetValues<SqlDatePart>())
            Check(part.ToSql() == tokens[(int)part] && part.ToKeyword().Text == part.ToSql() && part.ToName().Segment == part.ToSql() &&
                part.ToKeyword().Part == part && part.ToName().Part == part, "Date-part lexical identity");
        Expect("KORM-QUERY-002", () => ((SqlDatePart)21).ToKeyword());
        var first = ExpressionOperand.Capture(2D, SqlTypes.Float64);
        var other = ExpressionOperand.Capture(3D, SqlTypes.Float64);
        var repeated = Sql.Power(first, first);
        var changed = repeated.WithPowerBase(other);
        VerifyRole(changed.GetPowerBase(), other);
        VerifyRole(changed.GetPowerExponent(), first);
        Check(changed.Captured.SelectCaptured([((ParameterNode)first.Node).Slot]) != ParameterValues.Empty, "Retain repeated sibling input");
        Expect("KORM-QUERY-002", () => repeated.GetAtan2Y());
        Expect("KORM-QUERY-002", () => repeated.WithPowerBase(Sql.Literal("wrong", SqlTypes.Text)));
        Expect("KORM-TYPE-003", () => repeated.GetPowerBase().AsField(SqlTypes.Int32));
        var now = new DateTime(2024, 2, 29);
        var noUnit = Sql.TimestampAdd(now, 1);
        Check(noUnit.GetDateAddDatePart() is null && noUnit.WithDateAddDatePart(SqlDatePart.Day).GetDateAddDatePart() == SqlDatePart.Day &&
            noUnit.WithDateAddDatePart(SqlDatePart.Month).WithDateAddDatePart(null).GetDateAddDatePart() is null,
            "Omitted and stated timestamp shift unit remain independently inspectable");
        Check(Sql.Year(new DateOnly(2024, 1, 1)).GetExtractDatePart() == SqlDatePart.Year, "Canonical extraction aliases retain their unit");
    }

    private static void VerifyRole<T>(SqlFieldOperand? operand, Field<T> expected)
    {
        if (operand is null || operand.Type != expected.TypeDescriptor || operand.AsField(expected.Type).Node != expected.Node)
            throw new InvalidOperationException("Named getter returned the wrong scalar operand or descriptor.");
        var slots = QueryExpressions.CapturedSlots(expected.Node);
        foreach (var slot in slots)
            Check(operand.Captured.SelectCaptured([slot]) != ParameterValues.Empty, "Getter must preserve the child's captures.");
    }

    private static void VerifyModelCaptures<TResult, TValue>(Field<TResult> original, Field<TResult> rebuilt, Field<TValue> removed, Field<TValue> added)
    {
        var oldSlot = ((ParameterNode)removed.Node).Slot;
        var newSlot = ((ParameterNode)added.Node).Slot;
        Check(original.Captured.SelectCaptured([oldSlot]) != ParameterValues.Empty && original.Captured.SelectCaptured([newSlot]) == ParameterValues.Empty &&
            rebuilt.Captured.SelectCaptured([newSlot]) != ParameterValues.Empty && rebuilt.Captured.SelectCaptured([oldSlot]) == ParameterValues.Empty,
            "Immutable replacement prunes removed captures and adds precisely the new field.");
    }

    private static void CheckBinding<T>(Field<T> value, FunctionId operation, string roles, SqlType<T> type, ref int total)
    {
        if (value.Node is not FunctionNode f || f.Function != operation || f.Arguments.Length != roles.Length ||
            f.ResultType != type.Descriptor || value.TypeDescriptor != type.Descriptor)
            throw new InvalidOperationException("Incorrect function or result rule for " + operation);
        var slots = new HashSet<SlotId>();
        for (int i = 0; i < roles.Length; i++)
        {
            if (roles[i] == 'C' && f.Arguments[i] is not ColumnNode ||
                roles[i] == 'F' && f.Arguments[i] is not LiteralNode ||
                roles[i] == 'V' && (f.Arguments[i] is not ParameterNode p || !slots.Add(p.Slot)))
                throw new InvalidOperationException("Incorrect argument identity at " + operation + "[" + i + "]");
        }
        total++;
    }

    private static void CheckNumeric<T>(Field<T> field, ArithmeticKind operation, string rhs, SqlType<T> type, ref int total)
    {
        if (field.Node is not ArithmeticNode n || n.Operation != operation || n.ResultType != type.Descriptor ||
            field.TypeDescriptor != type.Descriptor || n.ConversionId is not null)
            throw new InvalidOperationException("Invalid promoted numeric binding for " + operation);
        static SqlNode? Unwrap(SqlNode? v) => v is CastNode c ? c.Value : v;
        var right = Unwrap(n.Right);
        if (Unwrap(n.Left) is not LiteralNode || rhs == "unary" && right is not null ||
            rhs == "field" && right is not LiteralNode || rhs == "parameter" && right is not ParameterNode)
            throw new InvalidOperationException("Invalid numeric operand roles for " + operation);
        total++;
    }

    private static void VerifyDurations()
    {
        var table = Table.Define(new SqlName(["duration_inputs"]));
        var p2 = SqlTypes.Define(SqlTypes.Timestamp.Descriptor with { Facets = new(Precision: 2) }, SqlTypes.Timestamp);
        var p4 = SqlTypes.Define(SqlTypes.Timestamp.Descriptor with { Facets = new(Precision: 4) }, SqlTypes.Timestamp);
        var a = table.Column("a", p2);
        var b = table.Column("b", SqlTypes.Nullable(p4));
        var elapsed = Sql.TimestampDiffNullable(a, b);
        Check(elapsed.TypeDescriptor == (SqlTypes.NullableDayToSecond.Descriptor with { Facets = new(Precision: 4) }),
            "Duration preserves mixed endpoint nullability and maximum precision");
        var foreign = SqlTypes.Define(SqlTypes.Timestamp.Descriptor with { Id = new("foreign_ts") }, SqlTypes.Timestamp);
        Expect("KORM-QUERY-002", () => Sql.LocalDateTimeDiff(a, table.Column("other", foreign)));
        var field = Sql.TimestampDiff(new DateTime(2024, 1, 1), new DateTime(2023, 12, 31));
        var node = (FunctionNode)field.Node;
        foreach (var family in new[] { DatabaseFamily.Sqlite, DatabaseFamily.PostgreSql, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            FeatureRefused(field.Node, family, "duration.timestampDiff", "Function.ResultType");
            var writer = new Writer(family, rules: new TemporalGrammarRules());
            writer.Visit(node, 0);
            int index = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? 1 : 0;
            Check(writer.Parameters.Count == 2 && writer.Parameters[0].Slot == ((ParameterNode)node.Arguments[index]).Slot &&
                writer.Parameters[1].Slot == ((ParameterNode)node.Arguments[1 - index]).Slot, "Ordered physical duration parameters");
            Expect("KORM-DIALECT-001", () => writer.Visit(node with
                { ResultType = node.ResultType with { Facets = new(Precision: 7) } }, 0));
        }
    }

    private sealed class Arguments(Utf8JsonWriter writer) : IParameterValueVisitor
    {
        public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence)
        {
            writer.WriteStartObject();
            writer.WriteString("type", type.Descriptor.Id.Value);
            switch (value)
            {
                case null: writer.WriteNull("value"); break;
                case long l: writer.WriteNumber("value", l); break;
                case int i: writer.WriteNumber("value", i); break;
                case decimal m: writer.WriteString("value", m.ToString(CultureInfo.InvariantCulture)); break;
                case double d: writer.WriteNumber("value", d); break;
                case string s: writer.WriteString("value", s); break;
                case DateOnly date: writer.WriteString("value", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); break;
                case TimeOnly time: writer.WriteString("value", time.ToString("HH:mm:ss.ffffff", CultureInfo.InvariantCulture)); break;
                case DateTime timestamp: writer.WriteString("value", timestamp.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture)); break;
                case DateTimeOffset instant: writer.WriteString("value", instant.ToString("O", CultureInfo.InvariantCulture)); break;
                case SqlOffsetTime time: writer.WriteString("value", OffsetWireText(time)); break;
                case byte[] bytes: writer.WriteString("value", Convert.ToHexString(bytes)); break;
                case Guid guid: writer.WriteString("value", guid.ToString("D")); break;
                default: throw new InvalidOperationException("Unexpected fixture carrier.");
            }
            writer.WriteEndObject();
        }
    }

    private static Field<string?> NumberAndText(int? number, string? suffix)
    {
        var numericField = Sql.Value(number, SqlTypes.NullableInt32);
        var textField = Sql.Value(suffix, SqlTypes.NullableText);
        return Sql.Concat(new[] { numericField.Cast(SqlTypes.NullableText), textField });
    }

    private static void VerifyTextFactories()
    {
        var left = Sql.Value("Ab", SqlTypes.Text);
        var right = Sql.Value("Z", SqlTypes.Text);
        var nullable = Sql.Value((string?)null, SqlTypes.NullableText);
        var suffix = Sql.Value((string?)"z", SqlTypes.NullableText);
        var mixed = NumberAndText(-42, "λ");
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var rendered = Render(mixed, family);
            var castType = SqlTypes.NullableText.GetCastTypeName(rendered.Profile);
            Check(rendered.Sql.Contains("CAST(? AS " + castType + ")", StringComparison.Ordinal) &&
                rendered.Parameters.Select(p => p.Type).SequenceEqual([SqlTypes.NullableInt32.Descriptor, SqlTypes.NullableText.Descriptor]),
                $"Mixed concatenation lost its explicit cast or ordered native parameters on {family}: {rendered.Sql}");
        }
        Same(left.Upper(), Sql.Upper(left), FunctionId.Upper);
        Same(left.Lower(), Sql.Lower(left), FunctionId.Lower);
        Same(left.Concat(right), Sql.Concat(left, right), FunctionId.Concat);
        Same(nullable.UpperNullable(), Sql.UpperNullable(nullable), FunctionId.Upper);
        Same(nullable.LowerNullable(), Sql.LowerNullable(nullable), FunctionId.Lower);
        Same(nullable.ConcatNullable(suffix), Sql.ConcatNullable(nullable, suffix), FunctionId.Concat);

        static void Same<T>(Field<T> receiver, Field<T> function, FunctionId operation)
        {
            Check(receiver.Node is FunctionNode r && function.Node is FunctionNode f && r.Function == operation &&
                  f.Function == operation && r.Arguments.SequenceEqual(f.Arguments) &&
                  r.ResultType == f.ResultType && receiver.TypeDescriptor == function.TypeDescriptor,
                  "Text factories disagree on operation, argument order or type");
            foreach (var family in Enum.GetValues<DatabaseFamily>())
            {
                var a = Render(receiver, family);
                var b = Render(function, family);
                Check(a.Sql == b.Sql && a.Parameters.SequenceEqual(b.Parameters) && a.Parameters.Count != 0,
                      "Text factories disagree on SQL or ordered bindings");
            }
        }
    }

    private static Writer Render<T>(Field<T> field, DatabaseFamily family)
    {
        var writer = new Writer(family);
        writer.Visit(field.Node, 0);
        return writer;
    }

    private sealed class Writer(DatabaseFamily family, bool numbered = false, IDialectRules? rules = null, bool vendorSettings = false, bool math = false) : ISqlWriter
    {
        private readonly StringBuilder output = new();
        public string Sql => output.ToString();
        public List<ParameterOccurrence> Parameters { get; } = [];
        public SqlProfile Profile { get; } = new(family,
            family switch { DatabaseFamily.PostgreSql => new(18, 0), DatabaseFamily.MySql => new(8, 4), DatabaseFamily.MariaDb => new(11, 8), _ => new(3, 45) },
            family == DatabaseFamily.PostgreSql ? new(19, 0) : math ? new(4, 0) : new(99, 0),
            PlaceholderStyle.Named, math ? ImmutableDictionary<string,string>.Empty.Add(SqliteMathWriter.Setting, "1") : vendorSettings
                ? ImmutableDictionary<string, string>.Empty.Add("TimeZone", "UTC").Add("block_encryption_mode", "aes-128-ecb").Add("old_passwords", "0").Add("have_compress", "YES")
                : ImmutableDictionary<string, string>.Empty) { Rules = rules };
        public void Write(string sql) => output.Append(sql);
        public void Visit(SqlNode node, int parentPrecedence)
        {
            switch (node)
            {
                case ColumnNode { Name.Segments: ["scalar_value"] }: Write("fixture.scalar_value"); return;
                case ParameterNode p: Write(NextParameter(p.Slot, -1, p.Type, ParameterValueConstraint.None)); return;
                case ArithmeticNode arithmetic: ArithmeticScalarWriter.Write(arithmetic, this); return;
                case CastNode cast when AtomSqlWriter.TryWrite(cast, this): return;
                case FunctionNode f when ScalarFunctionWriter.TryWrite(f, this): return;
                default: throw new InvalidOperationException("Unexpected scalar fixture node.");
            }
        }
        public string Quote(SqlName name) => throw new InvalidOperationException("No identifiers in fixture.");
        public void VisitCore(SqlNode node, int parentPrecedence) => Visit(node, parentPrecedence);
        public string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint)
        {
            Parameters.Add(new(slot, elementIndex, Parameters.Count, string.Empty, type) { Constraint = constraint });
            return numbered ? "$" + Parameters.Count.ToString(CultureInfo.InvariantCulture) : "?";
        }
    }

    private static void FeatureRefused(SqlNode node, DatabaseFamily family, string feature, string path, string? operation = null)
    {
        var writer = new Writer(family);
        try { writer.Visit(node, 0); }
        catch (KordaOrmException error)
        {
            Check(error.Code == "KORM-DIALECT-001" && error.Operation == (operation ?? feature) &&
                error.Profile == writer.Profile && error.ExpressionPath == path &&
                error.Message == $"Feature '{feature}' is not supported by profile '{family}'." &&
                writer.Sql.Length == 0 && writer.Parameters.Count == 0, $"Invalid refusal for {feature} on {family}");
            return;
        }
        throw new InvalidOperationException($"Expected a refusal for {feature} on {family}.");
    }

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == code) { return; }
        catch (ArgumentException error) when (Equals(error.Data["KordaCode"], code)) { return; }
        throw new InvalidOperationException("Missing diagnostic " + code);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
